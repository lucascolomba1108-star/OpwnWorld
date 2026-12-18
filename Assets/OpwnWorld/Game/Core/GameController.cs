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
        /// <summary>Cars driving through the district on screen (rebuilt with it).</summary>
        public TrafficManager Traffic { get; private set; }
        public NpcVisualManager Npcs { get; private set; }
        public InteractionController Interaction { get; private set; }
        /// <summary>Arranging the furniture of the home by hand.</summary>
        public DecorController Decor { get; private set; }
        public StreetEventMarkers Street { get; private set; }
        public GameUI UI { get; private set; }
        public string ActiveSlot { get; private set; } = SaveSerializer.DefaultSlot;
        public FileSaveStorage Storage { get; private set; }

        public bool Busy { get; private set; }
        /// <summary>World input is ignored while an action plays or a full-screen panel is open.</summary>
        public bool InputBlocked => Busy || UI.ModalOpen || Sim == null || Sim.state.meta.gameOver;

        public int Playback { get; private set; } = 1;
        public void SetPlayback(int rate)
        {
            Playback = rate == 0 || rate == 2 || rate == 4 ? rate : 1;
            Time.timeScale = Playback;
        }

        void OnDestroy() { Time.timeScale = 1f; }

        float clockAccumulator;
        float appliedDaylight = -1f, appliedHour = -1f, appliedCloud = -1f;
        bool lampsLit, lampsApplied;
        float nextLampUpdate;
        long lastSavedDay = -1;
        InputRouter input;
        Transform worldRoot;
        string builtDistrict = "";
        int builtRevision;
        readonly FarmYard farmYard = new FarmYard();
        /// <summary>Home whose furniture in the 3D world differs from the original layout ("" = none).</summary>
        string builtCustom = "";
        int appliedPlacement;

        /// <summary>The simulation moved the player (bus, routine...) and the 3D world has not caught up yet.</summary>
        public bool PlacementPending => Sim != null && Sim.travel.Placement != appliedPlacement;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            var go = new GameObject("OpwnWorld");
            go.AddComponent<GameController>();
        }

        void Awake()
        {
            // Quality tier (frame rate, shadows, how much world is kept around the player) and the performance panel.
            gameObject.AddComponent<QualityManager>();
            gameObject.AddComponent<PerfOverlay>();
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

            worldRoot = new GameObject("World").transform;
            worldRoot.SetParent(transform, false);
            BuildWorld(Content.world.Start);
            Rig = IsoCameraRig.Create(transform);
            Rig.streetPitch=(feet,yaw)=>World?.StreetPitch(feet,yaw)??0f;
            Rig.AdoptScene(cameras.ToArray(), lights.ToArray());
            Rig.SetBounds(World.bounds);

            Interaction = new InteractionController(this);
            Decor = new DecorController(this);
            Street = new StreetEventMarkers(this);
            gameObject.AddComponent<Atmosphere>().Init(this);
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

        // ------------------------------------------------------------------ districts

        /// <summary>Only one district exists in 3D at a time: the previous one is thrown away and this one is built from data.</summary>
        void BuildWorld(WorldLayoutDef layout)
        {
            if (World != null && World.root != null)
            {
                World.root.gameObject.SetActive(false);   // Destroy only takes effect at the end of the frame
                Destroy(World.root.gameObject);
                StartCoroutine(ReleaseOldWorld());
            }
            PropBuilder.ClearRuntime();
            lampsApplied = false;
            // Only the chunks around the camera are built (spread over frames) and the far ones are released.
            World = WorldBuilder.Begin(layout, Content, worldRoot);
            World.paint=Sim?.state.paint;
            var spawn = new Vector3(layout.spawnX, 0f, layout.spawnZ);
            WorldStreamer.Attach(World, () => Player != null ? Player.transform.position : Rig != null && Rig.target != null ? Rig.FocusPoint : spawn);
            PathMover.Ground = (x, z) => World != null ? World.GroundHeight(x, z) : 0f;
            builtDistrict = layout.id;
            builtRevision=Sim?.state.development.revision??0;
            Traffic = TrafficManager.Create(World, layout,
                () => Sim != null ? GameCalendar.MinuteOfDay(Sim.Now) / 60f : 12f,
                list =>
                {
                    if (Player != null) list.Add(Player.transform.position);
                    if (Npcs != null) Npcs.CollectPositions(list);
                });
            if (Rig != null) Rig.SetBounds(World.bounds);
        }

        /// <summary>Once the old district is really gone, frees what only it used (its combined static meshes).</summary>
        IEnumerator ReleaseOldWorld()
        {
            yield return null;
            yield return Resources.UnloadUnusedAssets();
        }

        void CreateNpcs()
        {
            if (Npcs != null)
            {
                Npcs.gameObject.SetActive(false);
                Destroy(Npcs.gameObject);
            }
            var npcGo = new GameObject("NPCs");
            npcGo.transform.SetParent(transform, false);
            Npcs = npcGo.AddComponent<NpcVisualManager>();
        }

        /// <summary>
        /// Follows the simulation after it moved the player by itself (bus ride, routine, being carried home): shows the
        /// district the player is now in, with its own people, and puts the avatar where the simulation says.
        /// </summary>
        public void SyncPlacement()
        {
            if (!PlacementPending) return;
            appliedPlacement = Sim.travel.Placement;
            var meta = Sim.state.meta;
            if (Sim.world.DistrictId == builtDistrict) { Player.Teleport(meta.posX, meta.posZ); return; }
            UI.HideInteraction();
            BuildWorld(Sim.world.layout);
            // Same order as a new session: the NPC manager must exist before the player reports which building it is in.
            CreateNpcs();
            Player.OnWorldRebuilt();
            Player.Teleport(meta.posX, meta.posZ);
            Npcs.Init(this);
        }

        // ------------------------------------------------------------------ session lifecycle

        public void NewGame(NewGameOptions options, string slot=SaveSerializer.DefaultSlot)
        {
            var next=Simulation.NewGame(Content,options);
            ActiveSlot=slot;
            BeginSession(next);
            Save();
            UI.Toast("Toque no chão para andar. Toque em pessoas, objetos e lugares para interagir.");
        }

        public bool ContinueGame(string slot=SaveSerializer.DefaultSlot,bool restore=false)
        {
            try
            {
                var sim=restore
                    ? Simulation.FromState(Content,SaveSerializer.FromJson(Storage.Previous(slot)))
                    : SaveSerializer.Load(Content,Storage,slot);
                if (sim == null) return false;
                ActiveSlot=slot;
                BeginSession(sim);
                if(restore) UI.Toast("Gravação anterior recuperada.");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("Não foi possível carregar o save: " + e);
                return false;
            }
        }

        /// <summary>The life being played ended: goes on as a descendant, in the same world.</summary>
        public bool ContinueAs(string heirId)
        {
            var next = Sim != null ? Sim.kin.ContinueAs(heirId) : null;
            if (next == null) return false;
            BeginSession(next);
            StartCoroutine(GenerationFade());
            Save();
            UI.Toast("A história continua com " + next.Player.firstName + ".");
            return true;
        }

        IEnumerator GenerationFade()
        {
            var panel=UI.Safe;
            var veil=Ui.Stretch(Ui.Panel(panel,Theme.Panel,0).rectTransform);
            var group=veil.gameObject.AddComponent<CanvasGroup>();
            Ui.Stretch(Ui.Label(veil,Sim.Player.FullName+"\n"+Sim.PlayerAge+" anos",Theme.FontHeading,Theme.Ink,TextAnchor.MiddleCenter,true).rectTransform);
            for(float t=0;t<1.6f;t+=Time.unscaledDeltaTime)
            {
                group.alpha=Mathf.Clamp01((1.6f-t)*1.45f);
                yield return null;
            }
            Destroy(veil.gameObject);
        }

        bool PresentEmergency()
        {
            if(Busy || (!Sim.state.emergency.pending && !Sim.state.emergency.funeral && string.IsNullOrEmpty(Sim.state.visitGrave))) return false;
            StartCoroutine(EmergencyRoutine());
            return true;
        }

        IEnumerator EmergencyRoutine()
        {
            Busy=true;
            Player.Stop();
            UI.CloseForWorld();
            var visit=Sim.GetCharacter(Sim.state.visitGrave);
            Sim.state.visitGrave="";
            var episode=Sim.state.emergency;
            Save();
            var screen=new EmergencyScreen();
            try { yield return screen.Play(this,visit); }
            finally { screen.End(); Busy=false; }
            if(visit==null)
            {
                if(episode.funeral) episode.pending=episode.funeral=false;
                else episode.Discharge(Sim);
                Save();
            }
            AfterTimeChanged(true);
        }

        void BeginSession(Simulation sim)
        {
            farmYard.Clear();
            if (Decor.Active) Decor.End();
            if (Sim != null)
            {
                Sim.neighborhood.Painted-=OnFurnitureChanged;
                Sim.OnNotify -= OnNotify;
                Sim.OnLog -= OnLog;
                Sim.furniture.Changed -= OnFurnitureChanged;
                Sim.furniture.EditRequested -= Decor.Request;
            }
            if (Player != null) Destroy(Player.gameObject);
            // The furniture of the player's home is part of the save: a world built for another layout is built again.
            string custom = sim.furniture.CustomizedPlace;
            bool repaint=sim.state.paint.Count>0 || (World.paint!=null && World.paint.Count>0);
            Sim=sim;
            tipDelay=Time.unscaledTime+15;
            if (sim.world.DistrictId != builtDistrict || custom != "" || builtCustom != "" || repaint || builtRevision!=0 || sim.state.development.revision!=0) BuildWorld(sim.world.layout);
            World.paint=sim.state.paint;
            builtCustom = custom;
            foreach (var b in World.buildings.Values) b.SetCutaway(false);

            SetPlayback(1);
            Sim.neighborhood.Painted+=OnFurnitureChanged;
            appliedPlacement = Sim.travel.Placement;
            Sim.OnNotify += OnNotify;
            Sim.OnLog += OnLog;
            Sim.furniture.Changed += OnFurnitureChanged;
            Sim.furniture.EditRequested += Decor.Request;
            lastSavedDay = Sim.Today;
            clockAccumulator = 0f;

            CreateNpcs();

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
            if (PresentEmergency()) return;
            if (Sim.state.meta.gameOver) UI.ShowGameOver();
            else
            {
                var pending=MatchScreen.Resume(this);
                if(pending==null) UI.ShowEventIfPending();
                else StartCoroutine(ActionRoutine("Jogando",()=>ActionResult.Ok(),null,"resume",null,pending));
            }
        }

        /// <summary>Saves and returns with the save on disk.</summary>
        public bool Save()
        {
            if (Sim == null) return false;
            if(!Storage.TryWrite(ActiveSlot,SaveSerializer.ToJson(Sim)))
            {
                UI.Toast("Falha ao salvar. Confira o espaço livre antes de sair.");
                return false;
            }
            lastSavedDay = Sim.Today;
            return true;
        }

        /// <summary>The save of each new day: the text is made here, the file is written on another thread.</summary>
        void SaveDay()
        {
            if (Sim == null) return;
            Storage.WriteInBackground(ActiveSlot, SaveSerializer.ToJson(Sim));
            lastSavedDay = Sim.Today;
        }

        internal int Interruptions { get; private set; }
        void OnApplicationFocus(bool focused) { if(!focused) Interruptions++; }
        void OnApplicationPause(bool paused)
        {
            if(!paused) return;
            Interruptions++;
            Save();
        }
        void OnApplicationQuit() { Save(); }

        void OnNotify(string text) => UI.Toast(text);

        /// <summary>The simulation changed the furniture of a place: build that one building again.</summary>
        void OnFurnitureChanged(string placeId)
        {
            builtCustom = Sim.furniture.CustomizedPlace;
            if (World == null || Sim.world.DistrictId != builtDistrict) return;
            var building = Sim.world.Building(placeId);
            if (building == null || !WorldBuilder.RebuildBuilding(World, building, Content)) return;
            if (Player != null) Player.OnBuildingRebuilt(placeId);
            if (Npcs != null) Npcs.Resync(true);
        }

        void OnLog(LogEntry e)
        {
            // During a life skip the summary screen reports what happened; otherwise important news pop up as toasts.
            if (e.important && !Sim.skipper.Running && !Busy) UI.Toast(e.text);
        }

        // ------------------------------------------------------------------ frame loop

        float tipDelay;
        void ContextTip()
        {
            var meta=Sim.state.meta;
            if(meta.tipsOff || tipDelay>Time.unscaledTime || Sim.skipper.Running) return;
            int bit=0;
            string text=null;
            if(Sim.Player.needs.energy<20 && (meta.shownTips&1)==0)
            { bit=1; text="Pouca energia. Toque em uma cama para dormir."; }
            else if(Rig.Indoor && (meta.shownTips&2)==0)
            { bit=2; text="Toque nos móveis para ver as ações disponíveis."; }
            else if(Player.IsMoving && (meta.shownTips&4)==0)
            { bit=4; text="Segure o toque em alguém para abrir as opções de interação."; }
            else if((meta.shownTips&8)==0 && Sim.PlayerAge<18)
            { bit=8; text="No celular, abra Agenda e Vida no bairro para ver projetos e convites."; }
            if(bit==0) return;
            meta.shownTips|=bit;
            tipDelay=Time.unscaledTime+32;
            UI.Toast(text);
        }

        void Update()
        {
            if (Sim == null) return;
            if (!Busy && builtDistrict=="cidade" && Sim.world.DistrictId==builtDistrict && Player!=null && builtRevision!=Sim.state.development.revision)
            {
                var pos=Player.transform.position;
                int x=(int)pos.x, z=(int)pos.z;
                if(!Sim.world.grid.Walkable(x,z) && Sim.world.grid.NearestWalkable(ref x,ref z))
                { pos.x=x+.5f; pos.z=z+.5f; }
                BuildWorld(Sim.world.layout);
                World.paint=Sim.state.paint;
                CreateNpcs();
                Player.OnWorldRebuilt();
                Player.Teleport(pos.x,pos.z);
                Npcs.Init(this);
            }
            if (builtDistrict == "campo") farmYard.Refresh(World, Sim);
            if(Storage.BackgroundFailed)
            {
                Storage.BackgroundFailed=false;
                UI.Toast("O salvamento automático falhou. Verifique o espaço do aparelho.");
            }
            if (!Busy && (!string.IsNullOrEmpty(Sim.state.visitGrave) || (Sim.state.meta.gameOver && Sim.state.emergency.funeral && !UI.ModalOpen)) && PresentEmergency()) return;
            Interaction.Tick();
            Decor.Tick();
            // Arranging furniture is a pause: the clock waits, like with any panel open.
            if (Busy || UI.ModalOpen || Decor.Active || Sim.state.meta.gameOver) return;

            ContextTip();
            clockAccumulator += Time.deltaTime * GameMinutesPerRealSecond;
            if (clockAccumulator < 1f) return;
            int minutes = (int)clockAccumulator;
            clockAccumulator -= minutes;
            Sim.time.Advance(minutes);
            AfterTimeChanged(false);

            if (Sim.Player.alive && Sim.Player.needs.energy <= 1.5f) StartCoroutine(Collapse());
        }

        void LateUpdate()
        {
            // Towers between the camera and the player become see-through so the street behind them stays visible.
            if (World != null && Player != null && Rig != null && Rig.Cam != null)
                World.UpdateOcclusion(Player.transform.position, -Rig.Cam.transform.forward);
        }

        /// <summary>Refreshes everything that depends on simulation time. <paramref name="jumped"/> = more than a few minutes passed at once.</summary>
        public void AfterTimeChanged(bool jumped)
        {
            if (Sim == null) return;
            SyncPlacement();
            Street.Sync();
            Player.Refresh();
            if (jumped) Npcs.Resync(true);
            ApplyDaylight();
            UI.RefreshHud();
            // Turning a whole life into text takes a moment on a weak phone. The day's save waits for a time when a short
            // pause does not show (the end of an activity, or the player standing still) instead of a step in mid-walk;
            // leaving the game always saves.
            if (Sim.Today != lastSavedDay && (jumped || Player == null || !Player.IsMoving)) SaveDay();
            if (PresentEmergency()) return;
            if (Sim.state.meta.gameOver) { Save(); UI.ShowGameOver(); return; }
            if (!Busy) UI.ShowEventIfPending();
        }

        void ApplyDaylight()
        {
            float hour = GameCalendar.MinuteOfDay(Sim.Now) / 60f;
            // 0 = night, 1 = full day, with soft dawn (5h-8h) and dusk (17h30-20h30).
            float day = Mathf.Clamp01(Mathf.InverseLerp(5f, 8f, hour)) * Mathf.Clamp01(Mathf.InverseLerp(20.5f, 17.5f, hour));
            if (World != null) World.SetNight(1f - day);   // window glow and lamp lights; cheap, only acts on change
            bool lampsOn = day < 0.48f;
            if (lampsOn != lampsLit || !lampsApplied) { lampsLit = lampsOn; lampsApplied = true; PropBuilder.SetLampsLit(lampsOn); nextLampUpdate=0; }
            if(lampsOn && Time.unscaledTime>=nextLampUpdate)
            {
                PropBuilder.FocusLamps(Rig.FocusPoint);
                nextLampUpdate=Time.unscaledTime+.25f;
            }
            float cloud = Atmosphere.Active != null ? Atmosphere.Active.Clouds : 0f;
            if (Mathf.Abs(day - appliedDaylight) < .004f && Mathf.Abs(hour - appliedHour) < .08f && Mathf.Abs(cloud - appliedCloud) < .02f) return;
            appliedHour = hour;
            appliedCloud = cloud;
            appliedDaylight = day;
            var sun = Rig.Sun;
            if (sun != null)
            {
                float arc = Mathf.Clamp01((hour - 5) / 15.5f);
                float high = Mathf.Sin(arc * Mathf.PI);
                float warmth = (1-high)*day*(1-cloud);
                sun.transform.rotation = Quaternion.Euler(24 + 39 * high, Mathf.Lerp(-49, 82, arc), 0);
                sun.shadowStrength = (.24f + .39f * day) * (1 - .72f * cloud);
                sun.intensity = Mathf.Lerp(.25f, .88f, day) * (1 - .49f * cloud);
                sun.color = Color.Lerp(new Color(0.62f, 0.70f, 1f), new Color(1f, 0.96f, 0.88f), day);
                sun.color = Color.Lerp(sun.color, new Color(1f,.62f,.32f), warmth);
            }
            // The rig sets a three-colour ambient; at night it is dimmed and pushed towards blue.
            Color tint = Color.Lerp(new Color(0.44f, 0.52f, 0.72f), Color.Lerp(Color.white, new Color(.79f,.85f,.95f), cloud), day);
            RenderSettings.ambientSkyColor = new Color(0.60f, 0.68f, 0.79f) * tint;
            RenderSettings.ambientEquatorColor = new Color(0.58f, 0.59f, 0.60f) * tint;
            RenderSettings.ambientGroundColor = new Color(0.43f, 0.39f, 0.34f) * tint;
            if (Rig.Cam != null) Rig.Cam.backgroundColor = Color.Lerp(new Color(0.10f, 0.13f, 0.22f), new Color(0.74f, 0.87f, 0.93f), day);
        }

        // ------------------------------------------------------------------ actions

        public void RunAction(InteractionOption option, InteractionTarget target = null, Action<ActionResult> done = null)
        {
            if (Busy || option?.execute == null) return;
            string verb = string.IsNullOrEmpty(option.progressVerb) ? option.label : option.progressVerb;
            StartCoroutine(ActionRoutine(verb, option.execute, done, option.id, target));
        }

        public void RunAction(string verb, Func<ActionResult> execute, Action<ActionResult> done = null)
        {
            if (Busy || execute == null) return;
            StartCoroutine(ActionRoutine(verb, execute, done, "travel", null));
        }

        IEnumerator ActionRoutine(string verb, Func<ActionResult> execute, Action<ActionResult> done,
            string id, InteractionTarget target, MatchScreen resumed = null)
        {
            if (Playback == 0) SetPlayback(1);
            Busy = true;
            Player.Stop();
            long before = Sim.Now;
            var match = resumed ?? MatchScreen.For(this,id);
            var scene = new ActivityScene(this,id,target);
            UI.ShowActionProgress(verb, before);
            ActionResult result=null;
            long after=before;
            try
            {
                if(id=="drive_car" || (id != null && id.StartsWith("auto_shop_")))
                {
                    bool driving=id=="drive_car";
                    var car=driving ? Sim.travel.Vehicle : Sim.vehicles.Find(id.Substring("auto_shop_".Length));
                    var screen=new CarScreen();
                    try
                    {
                        if(Sim.vehicles.Def(car)?.kind!="car") result=ActionResult.Fail("Carro indisponível.");
                        else if(driving)
                        {
                            yield return screen.Drive(this,car);
                            if(!screen.Arrived) result=ActionResult.Fail(screen.Reason);
                        }
                        else yield return screen.Shop(this,car,target?.placeId);
                    }
                    finally { screen.End(); }
                }
                else if(id=="farm_route")
                {
                    var plot=Sim.state.farms.Find(p=>p.ownerId==Sim.Player.id && p.placeId==target?.placeId);
                    var route=FarmShipment.Next(plot,Sim.Now);
                    var freight=new FreightScreen();
                    try { if(route!=null) yield return freight.Play(this,route); }
                    finally { freight.End(); }
                    if(!freight.Complete) result=ActionResult.Fail("Visualização encerrada. Consulte a entrega na cooperativa.");
                }
                else if(id=="farm_milk")
                {
                    var pump=new DairyScreen();
                    try { yield return pump.Play(this); }
                    finally { pump.End(); }
                    if(!pump.Complete) result=ActionResult.Fail("Ordenha cancelada. Nenhum leite adicionado.");
                }
                else if(id=="farm_planter_corn" || id=="farm_planter_soy" || id=="farm_till" || id=="farm_field0_till" || id=="farm_field1_till")
                {
                    var drive=new TractorScreen();
                    try { yield return drive.Play(this,target?.placeId,id.StartsWith("farm_planter_")); }
                    finally { drive.End(); }
                    if(!drive.Complete) result=ActionResult.Fail("Operação cancelada sem cobrança.");
                }
                else if (match == null) yield return scene.Play();
                if(result==null)
                {
                    try { result = execute() ?? ActionResult.Ok(); }
                    catch (Exception e)
                    {
                        Debug.LogException(e);
                        result = ActionResult.Fail("Algo deu errado.");
                    }
                    if (match != null && result.success)
                    {
                        yield return match.Present(result);
                        match.End();
                        match = null;
                    }
                    after = Sim.Now;
                    SyncPlacement();
                    yield return UI.PlayClockJump(before, after, result);
                }
                else UI.Toast(result.message);
            }
            finally
            {
                match?.End();
                scene.End();
                UI.HideActionProgress();
                Busy = false;
                Npcs.Engage(null);
            }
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
            Sim.travel.Relocate(Sim.housing.PlayerHome);   // carried home, whatever the district
            SyncPlacement();
            yield return UI.PlayClockJump(before, Sim.Now, ActionResult.Ok("Você acordou em casa."));
            UI.HideActionProgress();
            Busy = false;
            AfterTimeChanged(true);
        }

        /// <summary>After a life skip: the routine left the player at home, school or work, maybe in another district; show it.</summary>
        public void AfterSkip()
        {
            AfterTimeChanged(true);
            Save();
        }

        public void SetBusy(bool busy) => Busy = busy;
    }
}
