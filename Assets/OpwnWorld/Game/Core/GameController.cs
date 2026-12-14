using System;
using System.Collections;
using System.Collections.Generic;
using OpwnWorld.Sim;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OpwnWorld.Game
{
    /// <summary>
    /// Entry point of the playable prototype. Creates itself at startup (no scene setup required), builds the 3D world
    /// from data and connects the simulation to the visual layer and the UI. It holds no game rules: those live in the
    /// engine-independent simulation assembly.
    /// </summary>
    public class GameController : MonoBehaviour
    {
        /// <summary>While exploring, one real second is one simulated minute. Animations and movement keep natural speed.</summary>
        public const float GameMinutesPerRealSecond = 1f;

        public ContentDatabase Content { get; private set; }
        public Simulation Sim { get; private set; }
        public WorldView World { get; private set; }
        public IsoCameraRig Rig { get; private set; }
        public PlayerController Player { get; private set; }
        public NpcVisualManager Npcs { get; private set; }
        public InteractionController Interaction { get; private set; }
        public GameUI UI { get; private set; }
        public FileSaveStorage Storage { get; private set; }

        public bool Busy { get; private set; }
        /// <summary>World input is ignored while an action plays or a full-screen panel is open.</summary>
        public bool InputBlocked => Busy || UI.ModalOpen || Sim == null || Sim.state.meta.gameOver;

        float clockAccumulator;
        float appliedDaylight = -1f;
        long lastSavedDay = -1;
        InputRouter input;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            var go = new GameObject("OpwnWorld");
            go.AddComponent<GameController>();
        }

        void Awake()
        {
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            Screen.sleepTimeout = SleepTimeout.SystemSetting;

            Content = ContentDatabase.Load(LoadContentFile);
            Storage = new FileSaveStorage();

            // Whatever the scene contains (default camera/light), the game brings its own.
            var cameras = new List<Camera>();
            var lights = new List<Light>();
            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                cameras.AddRange(root.GetComponentsInChildren<Camera>(true));
                lights.AddRange(root.GetComponentsInChildren<Light>(true));
            }

            var worldRoot = new GameObject("World").transform;
            worldRoot.SetParent(transform, false);
            World = WorldBuilder.Build(Content.world, Content, worldRoot);
            Rig = IsoCameraRig.Create(transform);
            Rig.AdoptScene(cameras.ToArray(), lights.ToArray());
            Rig.SetBounds(World.bounds);

            Interaction = new InteractionController(this);
            UI = GameUI.Create(this);
            input = gameObject.AddComponent<InputRouter>();
            input.Init(this);

            UI.ShowStart(SaveSerializer.ReadSummary(Storage));
        }

        static string LoadContentFile(string name)
        {
            var asset = Resources.Load<TextAsset>("Content/" + name);
            if (asset == null) throw new InvalidOperationException("Conteúdo não encontrado: Resources/Content/" + name + ".json");
            return asset.text;
        }

        // ------------------------------------------------------------------ session lifecycle

        public void NewGame(NewGameOptions options)
        {
            BeginSession(Simulation.NewGame(Content, options));
            Save();
            UI.Toast("Toque no chão para andar. Toque em pessoas, objetos e lugares para interagir.");
        }

        public bool ContinueGame()
        {
            try
            {
                var sim = SaveSerializer.Load(Content, Storage);
                if (sim == null) return false;
                BeginSession(sim);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("Não foi possível carregar o save: " + e);
                return false;
            }
        }

        void BeginSession(Simulation sim)
        {
            if (Sim != null)
            {
                Sim.OnNotify -= OnNotify;
                Sim.OnLog -= OnLog;
            }
            if (Player != null) Destroy(Player.gameObject);
            if (Npcs != null) Destroy(Npcs.gameObject);
            foreach (var b in World.buildings.Values) b.SetCutaway(false);

            Sim = sim;
            Sim.OnNotify += OnNotify;
            Sim.OnLog += OnLog;
            lastSavedDay = Sim.Today;
            clockAccumulator = 0f;

            var npcGo = new GameObject("NPCs");
            npcGo.transform.SetParent(transform, false);
            Npcs = npcGo.AddComponent<NpcVisualManager>();

            var playerGo = new GameObject("Player");
            playerGo.transform.SetParent(transform, false);
            Player = playerGo.AddComponent<PlayerController>();

            // NPC manager must exist before the player reports which building it is in.
            Npcs.enabled = false;
            Rig.target = playerGo.transform;
            Player.Init(this);
            Npcs.enabled = true;
            Npcs.Init(this);
            Rig.Snap();
            ApplyDaylight();

            UI.OnSessionStarted();
            UI.RefreshHud();
            if (Sim.state.meta.gameOver) UI.ShowGameOver();
            else UI.ShowEventIfPending();
        }

        public void Save()
        {
            if (Sim == null) return;
            SaveSerializer.Save(Sim, Storage);
            lastSavedDay = Sim.Today;
        }

        void OnApplicationPause(bool paused) { if (paused) Save(); }
        void OnApplicationQuit() { Save(); }

        void OnNotify(string text) => UI.Toast(text);

        void OnLog(LogEntry e)
        {
            // During a life skip the summary screen reports what happened; otherwise important news pop up as toasts.
            if (e.important && !Sim.skipper.Running && !Busy) UI.Toast(e.text);
        }

        // ------------------------------------------------------------------ frame loop

        void Update()
        {
            if (Sim == null) return;
            Interaction.Tick();
            if (Busy || UI.ModalOpen || Sim.state.meta.gameOver) return;

            clockAccumulator += Time.deltaTime * GameMinutesPerRealSecond;
            if (clockAccumulator < 1f) return;
            int minutes = (int)clockAccumulator;
            clockAccumulator -= minutes;
            Sim.time.Advance(minutes);
            AfterTimeChanged(false);

            if (Sim.Player.alive && Sim.Player.needs.energy <= 1.5f) StartCoroutine(Collapse());
        }

        /// <summary>Refreshes everything that depends on simulation time. <paramref name="jumped"/> = more than a few minutes passed at once.</summary>
        public void AfterTimeChanged(bool jumped)
        {
            if (Sim == null) return;
            Player.Refresh();
            if (jumped) Npcs.Resync(true);
            ApplyDaylight();
            UI.RefreshHud();
            if (Sim.Today != lastSavedDay) Save();
            if (Sim.state.meta.gameOver) { Save(); UI.ShowGameOver(); return; }
            if (!Busy) UI.ShowEventIfPending();
        }

        void ApplyDaylight()
        {
            float hour = GameCalendar.MinuteOfDay(Sim.Now) / 60f;
            // 0 = night, 1 = full day, with soft dawn (5h-8h) and dusk (17h30-20h30).
            float day = Mathf.Clamp01(Mathf.InverseLerp(5f, 8f, hour)) * Mathf.Clamp01(Mathf.InverseLerp(20.5f, 17.5f, hour));
            if (Mathf.Abs(day - appliedDaylight) < 0.004f) return;
            appliedDaylight = day;
            var sun = Rig.Sun;
            if (sun != null)
            {
                sun.intensity = Mathf.Lerp(0.32f, 1.15f, day);
                sun.color = Color.Lerp(new Color(0.62f, 0.70f, 1f), new Color(1f, 0.96f, 0.88f), day);
            }
            // The rig sets a three-colour ambient; at night it is dimmed and pushed towards blue.
            Color tint = Color.Lerp(new Color(0.40f, 0.46f, 0.68f), Color.white, day);
            RenderSettings.ambientSkyColor = new Color(0.80f, 0.86f, 0.95f) * tint;
            RenderSettings.ambientEquatorColor = new Color(0.72f, 0.73f, 0.74f) * tint;
            RenderSettings.ambientGroundColor = new Color(0.56f, 0.53f, 0.48f) * tint;
            if (Rig.Cam != null) Rig.Cam.backgroundColor = Color.Lerp(new Color(0.10f, 0.13f, 0.22f), new Color(0.74f, 0.87f, 0.93f), day);
        }

        // ------------------------------------------------------------------ actions

        /// <summary>Plays a short "doing it" moment, then executes the action and jumps the simulated clock.</summary>
        public void RunAction(InteractionOption option)
        {
            if (Busy || option == null || option.execute == null) return;
            StartCoroutine(ActionRoutine(option.progressVerb != "" ? option.progressVerb : option.label, option.execute, null));
        }

        public void RunAction(string verb, Func<ActionResult> execute, Action<ActionResult> done = null)
        {
            if (Busy || execute == null) return;
            StartCoroutine(ActionRoutine(verb, execute, done));
        }

        IEnumerator ActionRoutine(string verb, Func<ActionResult> execute, Action<ActionResult> done)
        {
            Busy = true;
            Player.Stop();
            long before = Sim.Now;
            UI.ShowActionProgress(verb, before);
            yield return new WaitForSecondsRealtime(0.85f);
            ActionResult result;
            try { result = execute() ?? ActionResult.Ok(); }
            catch (Exception e)
            {
                Debug.LogException(e);
                result = ActionResult.Fail("Algo deu errado.");
            }
            long after = Sim.Now;
            yield return UI.PlayClockJump(before, after, result);
            UI.HideActionProgress();
            Busy = false;
            Npcs.Engage(null);
            AfterTimeChanged(after - before > 5);
            done?.Invoke(result);
        }

        IEnumerator Collapse()
        {
            if (Busy) yield break;
            Busy = true;
            Player.Stop();
            UI.HideInteraction();
            UI.Toast("Você desmaiou de cansaço e foi levado para casa.");
            long before = Sim.Now;
            UI.ShowActionProgress("Recuperando as forças", before);
            yield return new WaitForSecondsRealtime(1.0f);
            var sleep = Sim.content.activities["sleep"];
            Sim.Player.needs.Add("health", -4);
            Sim.activities.Perform(sleep, Mathf.Max(360, Sim.activities.ManualMinutes(sleep)));
            Player.TeleportToPlace(Sim.housing.PlayerHome);
            yield return UI.PlayClockJump(before, Sim.Now, ActionResult.Ok("Você acordou em casa."));
            UI.HideActionProgress();
            Busy = false;
            AfterTimeChanged(true);
        }

        /// <summary>After a life skip: put the avatar somewhere sensible and resync the world.</summary>
        public void AfterSkip()
        {
            Player.TeleportToPlace(Sim.housing.PlayerHome);
            AfterTimeChanged(true);
            Save();
        }

        public void SetBusy(bool busy) => Busy = busy;
    }
}
