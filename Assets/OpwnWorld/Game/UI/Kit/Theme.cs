using UnityEngine;

namespace OpwnWorld.Game
{
    /// <summary>Visual identity of the interface: soft off-white surfaces, dark ink, one teal accent, thin lines.</summary>
    public static class Theme
    {
        // Reference resolution (portrait). All sizes below are expressed in these units.
        public const float RefWidth = 1080f, RefHeight = 1920f;

        public static readonly Color Ink = Hex("#1F2933");
        public static readonly Color InkSoft = Hex("#40515B");
        public static readonly Color InkMuted = Hex("#56646D");
        public static readonly Color Panel = Hex("#FAF8F5");
        public static readonly Color PanelAlt = Hex("#F1EEE9");
        public static readonly Color Line = Hex("#E4E0DA");
        public static readonly Color Accent = Hex("#096D62");
        public static readonly Color AccentSoft = Hex("#D8EFEB");
        public static readonly Color Good = Hex("#146F4E");
        public static readonly Color Warn = Hex("#925408");
        public static readonly Color Danger = Hex("#B22F4C");
        public static readonly Color White = Color.white;
        public static readonly Color Clear = new Color(1f, 1f, 1f, 0f);
        public static readonly Color Dim = new Color(0.08f, 0.10f, 0.12f, 0.45f);
        public static readonly Color ToastBack = new Color(0.12f, 0.16f, 0.20f, 0.94f);

        public const int FontTitle = 46, FontHeading = 38, FontBody = 34, FontSmall = 28, FontTiny = 24;
        public const int Radius = 28, RadiusSmall = 16, RadiusLarge = 44;
        public const int Pad = 36, PadSmall = 20, Gap = 16;
        public const float RowMinHeight = 104f, HeaderHeight = 132f, IconButtonSize = 96f;

        static Font font;

        /// <summary>Built-in legacy font, falling back to an OS font.</summary>
        public static Font Font
        {
            get
            {
                if (font != null) return font;
                font=Resources.Load<Font>("Fonts/DejaVuSans");
                if(font!=null) return font;
                // Unity 2022.2+ ships LegacyRuntime.ttf; older versions ship Arial.ttf. Asking for the wrong one throws
                // or returns null depending on the version, so each attempt is guarded.
                try { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }
                catch (System.Exception) { font = null; }
                if (font == null)
                {
                    try { font = Resources.GetBuiltinResource<Font>("Arial.ttf"); }
                    catch (System.Exception) { font = null; }
                }
                if (font == null) font = Font.CreateDynamicFontFromOSFont("Arial", 16);
                return font;
            }
        }

        public static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;
        }

        public static Color WithAlpha(Color c, float a)
        {
            c.a = a;
            return c;
        }

        /// <summary>Green / amber / red by level, for need and progress bars.</summary>
        public static Color Level(float value01)
        {
            return value01 > 0.5f ? Good : value01 > 0.25f ? Warn : Danger;
        }
    }
}
