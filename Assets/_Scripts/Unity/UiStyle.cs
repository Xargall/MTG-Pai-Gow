using UnityEngine;

namespace MtgPaiGow.Client
{
    // The colour palette of the whole app in one place, so every screen looks like it belongs together.
    // Dark blue-violet background, one warm gold as the accent, cream text.
    public static class UiStyle
    {
        public static readonly Color BackgroundTop = new Color(0.15f, 0.13f, 0.30f);
        public static readonly Color BackgroundBottom = new Color(0.05f, 0.05f, 0.12f);
        public static readonly Color Glow = new Color(0.45f, 0.35f, 0.85f);
        public static readonly Color Accent = new Color(0.96f, 0.76f, 0.28f);   // gold: the main button
        public static readonly Color AccentText = new Color(0.16f, 0.10f, 0.22f); // dark text on gold
        public static readonly Color Secondary = new Color(0.31f, 0.33f, 0.58f);  // second buttons
        public static readonly Color Text = new Color(0.98f, 0.94f, 0.84f);       // cream
        public static readonly Color TextDim = new Color(0.98f, 0.94f, 0.84f, 0.65f);
        public static readonly Color PanelGlass = new Color(0.17f, 0.15f, 0.40f, 0.92f);

        // Frames from the Kenney set are 48 px; shown at this multiplier their 16 px corners become about 64 px.
        public const float FrameScale = 0.25f;
        public const float SmallFrameScale = 0.4f; // for small buttons
    }
}
