using Unity.Profiling;
using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>
    /// Small performance panel for measuring on real phones: FPS, frame time (average and worst), draw calls and
    /// triangles when the player build exposes them, memory, the streamed world and the quality tier, with a button to
    /// switch the tier. Off by default; toggle with three fingers on the screen, or F3 on a keyboard. Text refreshes twice
    /// a second and nothing is allocated per frame while it is hidden.
    /// </summary>
    public class PerfOverlay : MonoBehaviour
    {
        public static bool Visible;

        GameController game;
        float accum, worst;
        int frames;
        // Sliding window, retained between refreshes but never across quality changes.
        readonly float[] history = new float[180], sorted = new float[180];
        int index, samples, gcStart;
        QualityTier measuredTier;
        int measuredRelief;
        string text = "";
        bool touchHeld;
        GUIStyle style, button;
        ProfilerRecorder drawCalls, triangles, setPass, systemMemory, gcMemory;

        void Awake() { game = GetComponent<GameController>(); }

        void OnEnable()
        {
            drawCalls = Start(ProfilerCategory.Render, "Draw Calls Count");
            triangles = Start(ProfilerCategory.Render, "Triangles Count");
            setPass = Start(ProfilerCategory.Render, "SetPass Calls Count");
            systemMemory = Start(ProfilerCategory.Memory, "System Used Memory");
            gcMemory = Start(ProfilerCategory.Memory, "GC Reserved Memory");
        }

        static ProfilerRecorder Start(ProfilerCategory category, string name)
        {
            try { return ProfilerRecorder.StartNew(category, name); }
            catch { return default(ProfilerRecorder); }
        }

        void OnDisable()
        {
            drawCalls.Dispose(); triangles.Dispose(); setPass.Dispose(); systemMemory.Dispose(); gcMemory.Dispose();
        }

        void Update()
        {
            // Three fingers down toggles (once per touch), F3 on a keyboard.
            bool three = Input.touchCount >= 3;
            if (three && !touchHeld) Visible = !Visible;
            touchHeld = three;
            if (Input.GetKeyDown(KeyCode.F3)) Visible = !Visible;
            if (!Visible || measuredTier != GraphicsQuality.Tier || measuredRelief != GraphicsQuality.Relief)
            {
                index = samples = frames = 0;
                accum = worst = 0f;
                text = "";
                if (!Visible) return;
            }
            if (samples == 0)
            {
                gcStart = System.GC.CollectionCount(0);
                measuredTier = GraphicsQuality.Tier;
                measuredRelief = GraphicsQuality.Relief;
            }

            float dt = Time.unscaledDeltaTime;
            history[index] = dt;
            index = (index+1) % history.Length;
            samples = Mathf.Min(history.Length, samples+1);
            accum += dt;
            worst = Mathf.Max(worst, dt);
            frames++;
            if (accum < 0.5f) return;
            float avg = accum / frames;
            System.Array.Copy(history, sorted, samples);
            System.Array.Sort(sorted, 0, samples);
            float p95 = sorted[(95*samples-1)/100] * 1000f;
            var world = game != null ? game.World : null;
            text = "FPS " + (1f / avg).ToString("0") + "  |  " + (avg * 1000f).ToString("0.0") + " ms (pior " + (worst * 1000f).ToString("0") + ")"
                + "\nP95 " + p95.ToString("0.0") + " ms em " + samples + " quadros  |  GC " + (System.GC.CollectionCount(0)-gcStart)
                + "\nDraw calls " + Counter(drawCalls) + "  SetPass " + Counter(setPass) + "  Triângulos " + Counter(triangles)
                + "\nMemória " + Megabytes(systemMemory, 0) + " sistema, " + Megabytes(gcMemory, System.GC.GetTotalMemory(false)) + " C#"
                + (world != null ? "\nMundo: " + world.ChunkCount + " pedaços de " + world.ChunkSize.ToString("0") + " m, " + world.buildings.Count + " prédios"
                    + (world.streamer != null && world.streamer.Busy ? " (carregando)" : "") : "")
                + "\nQualidade " + GraphicsQuality.Label(GraphicsQuality.Tier) + (GraphicsQuality.Relief > 0 ? " aliviada " + GraphicsQuality.Relief + "x" : "") + (QualityManager.Chosen ? " (escolhida)" : " (automática: " + GraphicsQuality.Label(QualityManager.Detected) + ")")
                + "\n" + SystemInfo.graphicsDeviceName + ", " + SystemInfo.systemMemorySize + " MB, " + Screen.width + "x" + Screen.height;
            frames = 0; accum = 0f; worst = 0f;
        }

        static string Counter(ProfilerRecorder r) => r.Valid && r.Count > 0 ? r.LastValue.ToString() : "n/d";

        static string Megabytes(ProfilerRecorder r, long fallback)
        {
            long bytes = r.Valid && r.Count > 0 ? r.LastValue : fallback;
            return bytes > 0 ? (bytes / 1048576f).ToString("0") + " MB" : "n/d";
        }

        void OnGUI()
        {
            if (!Visible) return;
            float scale = Mathf.Max(1f, Screen.height / 1280f);
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, wordWrap = false };
                style.normal.textColor = Color.white;
                button = new GUIStyle(GUI.skin.button);
            }
            style.fontSize = Mathf.RoundToInt(13 * scale);
            button.fontSize = Mathf.RoundToInt(13 * scale);
            float w = 360f * scale, h = 136f * scale;
            float y = Screen.height - Screen.safeArea.yMax + 70f * scale;
            GUI.Box(new Rect(8f * scale, y, w, h), text, style);
            string next = QualityManager.Chosen ? (GraphicsQuality.Tier == QualityTier.High ? "Automática" : "Qualidade: " + GraphicsQuality.Label(GraphicsQuality.Tier + 1))
                : "Qualidade: " + GraphicsQuality.Label(QualityTier.Low);
            if (QualityManager.Instance != null && GUI.Button(new Rect(8f * scale, y + h + 4f * scale, w * 0.6f, 34f * scale), next, button))
            {
                // Cycle: automatic -> Low -> Medium -> High -> automatic.
                QualityTier? choice = !QualityManager.Chosen ? QualityTier.Low : GraphicsQuality.Tier == QualityTier.High ? (QualityTier?)null : GraphicsQuality.Tier + 1;
                QualityManager.Instance.Choose(choice);
            }
            if (GUI.Button(new Rect(8f * scale + w * 0.62f, y + h + 4f * scale, w * 0.38f, 34f * scale), "Fechar", button)) Visible = false;
        }
    }
}
