using System.Collections.Generic;
using UnityEngine;
using OpwnWorld.Sim;

namespace OpwnWorld.Game
{
    /// <summary>
    /// Picks the quality tier at start (the player's saved choice, otherwise a guess from <see cref="SystemInfo"/>) and
    /// applies its rendering side: frame rate, shadows, MSAA and render scale (URP asset, set by reflection so nothing
    /// here depends on the URP assembly), the widest zoom and the ambient motion. The builders read the content side
    /// from <see cref="GraphicsQuality"/>. Changing the tier at runtime rebuilds the streamed world around the player.
    /// </summary>
    public class QualityManager : MonoBehaviour
    {
        const string PrefKey = "opwn.quality";
        /// <summary>Lowest tier the automatic choice came down to on this device (kept between sessions).</summary>
        const string AutoKey = "opwn.quality.auto";
        readonly FrameGovernor governor = new FrameGovernor();
        public static QualityManager Instance { get; private set; }
        /// <summary>True when the player picked the tier (false: automatic).</summary>
        public static bool Chosen { get; private set; }
        public static QualityTier Detected { get; private set; }

        GameController game;
        Light litSun;
        bool sunHadShadows = true;
        LightShadows sunShadows = LightShadows.Soft;
        readonly Dictionary<string, object> pipelineOriginal = new Dictionary<string, object>();

        void Awake()
        {
            Instance = this;
            game = GetComponent<GameController>();
            Detected = GraphicsQuality.Detect(SystemInfo.systemMemorySize, SystemInfo.processorCount, SystemInfo.graphicsShaderLevel,
                SystemInfo.graphicsDeviceName, SystemInfo.maxTextureSize);
            var tier = Detected;
            Chosen = PlayerPrefs.HasKey(PrefKey);
            if (Chosen) tier = (QualityTier)Mathf.Clamp(PlayerPrefs.GetInt(PrefKey), 0, 2);
            // What this device showed it can hold last time counts for more than the guess from its specs.
            else if (PlayerPrefs.HasKey(AutoKey)) tier = (QualityTier)Mathf.Clamp(Mathf.Min((int)tier, PlayerPrefs.GetInt(AutoKey)), 0, 2);
            GraphicsQuality.Set(tier);
            ApplyRendering();
            Debug.Log("[OpwnWorld] Qualidade " + GraphicsQuality.Label(tier) + (Chosen ? " (escolhida)" : " (automática)")
                + " | RAM " + SystemInfo.systemMemorySize + " MB, " + SystemInfo.processorCount + " núcleos, GPU " + SystemInfo.graphicsDeviceName);
        }

        /// <summary>Sets and saves a tier; null goes back to the automatic choice.</summary>
        public void Choose(QualityTier? tier)
        {
            if (tier.HasValue) { PlayerPrefs.SetInt(PrefKey, (int)tier.Value); Chosen = true; }
            // Back to automatic: the device is judged afresh, from its specs and then from its frame rate.
            else { PlayerPrefs.DeleteKey(PrefKey); PlayerPrefs.DeleteKey(AutoKey); Chosen = false; }
            PlayerPrefs.Save();
            GraphicsQuality.Set(tier ?? Detected);
            ApplyRendering();
            governor.Rest();
            litSun = null;
            // World content (textures, scatter, radius) belongs to the chunks: rebuild them around the player.
            if (game != null && game.World != null && game.World.streamer != null) game.World.streamer.RebuildAll();
        }

        /// <summary>
        /// The device decides in the end: when the frame rate stays below the target for several seconds, the game takes
        /// one step lighter (see <see cref="GraphicsQuality.Lighten"/>), and again later if that was not enough. It never
        /// climbs back by itself, so the picture does not swing; "Automática" in the overlay starts the judging afresh.
        /// </summary>
        void Update()
        {
            if (!governor.Tick(Time.unscaledDeltaTime, GraphicsQuality.TargetFrameRate)) return;
            var before = GraphicsQuality.Tier;
            float average = governor.LastAverageMs;
            string done = GraphicsQuality.Lighten(Chosen);
            if (done == "") return;
            ApplyRendering();
            litSun = null;
            if (GraphicsQuality.Tier != before)
            {
                // Remembered on the phone, not in the editor (a busy development machine says nothing about the game).
                if (!Application.isEditor)
                {
                    PlayerPrefs.SetInt(AutoKey, (int)GraphicsQuality.Tier);
                    PlayerPrefs.Save();
                }
                if (game != null && game.World != null && game.World.streamer != null) game.World.streamer.RebuildAll();
            }
            Debug.Log("[OpwnWorld] Quadros lentos (" + average.ToString("0.0") + " ms em média): " + done);
        }

        void ApplyRendering()
        {
            Application.targetFrameRate = GraphicsQuality.TargetFrameRate;
            QualitySettings.vSyncCount = 0;
            OutdoorAmbient.Enabled = GraphicsQuality.AmbientMotion;
            var pipeline = QualitySettings.renderPipeline != null ? (object)QualitySettings.renderPipeline : UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            if (pipeline != null)
            {
                SetPipeline(pipeline, "msaaSampleCount", GraphicsQuality.Msaa);
                SetPipeline(pipeline, "renderScale", GraphicsQuality.RenderScale);
                SetPipeline(pipeline, "shadowDistance", GraphicsQuality.Shadows ? GraphicsQuality.ShadowDistance : 0f);
                SetPipeline(pipeline, "mainLightShadowmapResolution", GraphicsQuality.ShadowResolution);
            }
            else
            {
                QualitySettings.antiAliasing = GraphicsQuality.Msaa > 1 ? GraphicsQuality.Msaa : 0;
                QualitySettings.shadowDistance = GraphicsQuality.ShadowDistance;
            }
        }

        /// <summary>Sets a property of the URP asset when this version has it (remembering the value to restore in the editor).</summary>
        void SetPipeline(object pipeline, string name, object value)
        {
            try
            {
                var p = pipeline.GetType().GetProperty(name);
                if (p == null || !p.CanWrite) return;
                if (!pipelineOriginal.ContainsKey(name)) pipelineOriginal[name] = p.GetValue(pipeline, null);
                var t = p.PropertyType;
                object v = t.IsEnum ? System.Enum.ToObject(t, System.Convert.ToInt32(value)) : System.Convert.ChangeType(value, t);
                p.SetValue(pipeline, v, null);
            }
            catch { /* optional setting */ }
        }

        void LateUpdate()
        {
            if (game == null || game.Rig == null) return;
            // The widest zoom of the tier (less ground on screen on weak phones).
            if (game.Rig.Zoom > GraphicsQuality.MaxZoom) game.Rig.Zoom = GraphicsQuality.MaxZoom;
            var sun = game.Rig.Sun;
            if (sun != null && sun != litSun)
            {
                if (litSun == null) { sunShadows = sun.shadows; sunHadShadows = sunShadows != LightShadows.None; }
                litSun = sun;
                sun.shadows = GraphicsQuality.Shadows && sunHadShadows ? sunShadows : LightShadows.None;
                if (game.Rig.Cam != null) game.Rig.Cam.allowMSAA = GraphicsQuality.Msaa > 1;
            }
        }

        void OnDestroy()
        {
            // In the editor the pipeline asset is a file on disk: put back what the tier changed.
            if (!Application.isEditor) return;
            var pipeline = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            if (pipeline == null) return;
            foreach (var kv in pipelineOriginal)
            {
                try { pipeline.GetType().GetProperty(kv.Key)?.SetValue(pipeline, kv.Value, null); }
                catch { }
            }
        }
    }
}
