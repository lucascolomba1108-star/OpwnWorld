using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>Quality tiers. Low aims at the weakest phones (2 GB of RAM, old GLES 3.0 GPUs); High is the full look.</summary>
    public enum QualityTier { Low = 0, Medium = 1, High = 2 }

    /// <summary>
    /// What each quality tier turns on: the builders read these values while generating the world, the runtime
    /// (QualityManager) applies the rendering ones (shadows, MSAA, render scale, frame rate). Pure data and a pure
    /// device heuristic, so the export tool can build any tier without the engine.
    /// </summary>
    public static class GraphicsQuality
    {
        public static QualityTier Tier { get; private set; } = QualityTier.High;

        // ---- world content (read while building; a tier change shows on chunks built afterwards)
        /// <summary>Surface textures (asphalt grain, bricks, planks...). Off: flat colours, all merged into one palette material.</summary>
        public static bool SurfaceTextures = true;
        /// <summary>Grass tufts, clover, pebbles and small flowers on lawns and along edges.</summary>
        public static bool GroundScatter = true;
        /// <summary>Share of that scatter kept (0..1].</summary>
        public static float ScatterDensity = 1f;
        /// <summary>Distance (meters, on the ground) around the camera focus within which the world is built.</summary>
        public static float StreamRadius = 62f;
        /// <summary>Distance within which people are shown and cars drive.</summary>
        public static float PeopleRadius = 40f;
        /// <summary>Most neighbours shown at once around the player (people the player knows are always shown).</summary>
        public static int MaxPeople = 36;
        /// <summary>Most cars driving at once around the player.</summary>
        public static int MaxCars = 14;
        /// <summary>Cheapest character detail allowed (0 = full, 1 = medium, 2 = cheap).</summary>
        public static int MinCharacterDetail = 0;
        /// <summary>
        /// Relief too fine to read from the game camera on a small screen (each roof tile as its own half-pipe, the log
        /// ends of a cabin): the surface texture already draws it. Off below the top tier.
        /// </summary>
        public static bool RoofRelief = true;
        /// <summary>0 = full prop models; 1 = lighter hedges, bushes and tree crowns (same shapes and colours); 2 = the low-detail trees as well.</summary>
        public static int PropDetail = 0;
        /// <summary>Canopies, water and swings moving in the wind.</summary>
        public static bool AmbientMotion = true;

        // ---- rendering (applied at runtime)
        public static bool Shadows = true;
        public static int ShadowResolution = 2048;
        public static float ShadowDistance = 60f;
        public static int Msaa = 2;
        public static float RenderScale = 1f;
        public static int TargetFrameRate = 60;
        /// <summary>Widest zoom (orthographic size) the player may use: less ground on screen on weak phones.</summary>
        public static float MaxZoom = 16f;
        /// <summary>Milliseconds per frame the streamer may spend building chunks.</summary>
        public static float BuildBudgetMs = 6f;

        /// <summary>Name shown to the player.</summary>
        public static string Label(QualityTier tier) => tier == QualityTier.Low ? "Baixa" : tier == QualityTier.Medium ? "Média" : "Alta";

        public static void Set(QualityTier tier)
        {
            Tier = tier;
            Relief = 0;
            switch (tier)
            {
                case QualityTier.Low:
                    SurfaceTextures = false; GroundScatter = false; ScatterDensity = 0.5f; RoofRelief = false; PropDetail = 2;
                    StreamRadius = 36f; PeopleRadius = 26f; MaxPeople = 12; MaxCars = 4; MinCharacterDetail = 2; AmbientMotion = false;
                    Shadows = false; ShadowResolution = 512; ShadowDistance = 0f; Msaa = 1; RenderScale = 0.8f; TargetFrameRate = 30;
                    MaxZoom = 11f; BuildBudgetMs = 4f;
                    break;
                case QualityTier.Medium:
                    SurfaceTextures = true; GroundScatter = true; ScatterDensity = 0.6f; RoofRelief = false; PropDetail = 1;
                    StreamRadius = 48f; PeopleRadius = 32f; MaxPeople = 22; MaxCars = 8; MinCharacterDetail = 1; AmbientMotion = true;
                    Shadows = true; ShadowResolution = 1024; ShadowDistance = 40f; Msaa = 1; RenderScale = 0.9f; TargetFrameRate = 30;
                    MaxZoom = 13f; BuildBudgetMs = 5f;
                    break;
                default:
                    SurfaceTextures = true; GroundScatter = true; ScatterDensity = 1f; RoofRelief = true; PropDetail = 0;
                    StreamRadius = 62f; PeopleRadius = 40f; MaxPeople = 36; MaxCars = 14; MinCharacterDetail = 0; AmbientMotion = true;
                    Shadows = true; ShadowResolution = 2048; ShadowDistance = 60f; Msaa = 2; RenderScale = 1f; TargetFrameRate = 60;
                    MaxZoom = 16f; BuildBudgetMs = 6f;
                    break;
            }
        }

        /// <summary>How many times the tier was lightened since it was set (<see cref="Lighten"/>).</summary>
        public static int Relief { get; private set; }

        /// <summary>
        /// One step lighter, for a device that does not hold the frame rate with the current settings: first what is
        /// seen least (frame rate above 30, resolution, shadow reach), then the next tier down, and below the lowest
        /// tier a smaller world with fewer people. With <paramref name="keepTier"/> (the player picked the tier) only
        /// the steps inside the tier are taken. Returns what was done, for the log; "" when nothing lighter is left.
        /// </summary>
        public static string Lighten(bool keepTier)
        {
            switch (Tier)
            {
                case QualityTier.High:
                    if (Relief == 0) { Relief = 1; TargetFrameRate = 30; return "30 quadros por segundo"; }
                    if (Relief == 1) { Relief = 2; RenderScale = 0.85f; ShadowResolution = 1024; ShadowDistance = 45f; Msaa = 1; return "resolução 85% e sombras mais curtas"; }
                    if (keepTier) return "";
                    Set(QualityTier.Medium);
                    return "qualidade Média";
                case QualityTier.Medium:
                    if (Relief == 0) { Relief = 1; RenderScale = 0.8f; ShadowDistance = 30f; return "resolução 80% e sombras mais curtas"; }
                    if (keepTier) return "";
                    Set(QualityTier.Low);
                    return "qualidade Baixa";
                default:
                    if (Relief == 0) { Relief = 1; RenderScale = 0.7f; MaxPeople = 10; MaxCars = 3; return "resolução 70% e menos gente na rua"; }
                    if (Relief == 1)
                    {
                        Relief = 2;
                        RenderScale = 0.6f; StreamRadius = 30f; PeopleRadius = 22f; MaxPeople = 8; MaxCars = 2; MaxZoom = 10f;
                        return "resolução 60% e mundo menor ao redor";
                    }
                    return "";
            }
        }

        /// <summary>"low" / "baixa" / "0", "medium" / "media" / "1", "high" / "alta" / "2" (any case).</summary>
        public static bool TryParse(string text, out QualityTier tier)
        {
            tier = QualityTier.High;
            if (string.IsNullOrEmpty(text)) return false;
            switch (text.Trim().ToLowerInvariant())
            {
                case "low": case "baixa": case "0": tier = QualityTier.Low; return true;
                case "medium": case "media": case "média": case "1": tier = QualityTier.Medium; return true;
                case "high": case "alta": case "2": tier = QualityTier.High; return true;
                default: return false;
            }
        }

        /// <summary>
        /// Tier for a device from what SystemInfo reports. Memory decides first (a 2 GB phone cannot afford the full
        /// world whatever its GPU), then the CPU, the graphics API level and GPUs known to be slow. A guess: the
        /// player can override it, and the performance overlay shows how it really runs.
        /// </summary>
        public static QualityTier Detect(int systemMemoryMB, int processorCount, int shaderLevel, string gpuName, int maxTextureSize)
        {
            string gpu = (gpuName ?? "").ToLowerInvariant();
            bool weakGpu = gpu.Contains("mali-4") || gpu.Contains("mali-t6") || gpu.Contains("mali-t7") || gpu.Contains("mali-t8")
                || gpu.Contains("mali-g31") || gpu.Contains("mali-g51") || gpu.Contains("mali-g52 mc1")
                || gpu.Contains("adreno (tm) 3") || gpu.Contains("adreno (tm) 4") || gpu.Contains("adreno (tm) 50") || gpu.Contains("adreno (tm) 51")
                || gpu.Contains("powervr ge8") || gpu.Contains("powervr sgx") || gpu.Contains("powervr rogue ge");
            if (systemMemoryMB > 0 && systemMemoryMB <= 2300) return QualityTier.Low;
            if (processorCount > 0 && processorCount <= 2) return QualityTier.Low;
            if (shaderLevel > 0 && shaderLevel < 35) return QualityTier.Low;
            if (maxTextureSize > 0 && maxTextureSize < 4096) return QualityTier.Low;
            if (weakGpu) return systemMemoryMB > 0 && systemMemoryMB <= 3500 ? QualityTier.Low : QualityTier.Medium;
            if (systemMemoryMB > 0 && systemMemoryMB <= 4500) return QualityTier.Medium;
            if (processorCount > 0 && processorCount <= 4) return QualityTier.Medium;
            return QualityTier.High;
        }
    }
}
