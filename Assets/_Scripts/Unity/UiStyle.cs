using TMPro;
using UnityEngine;
using MtgPaiGow.Core;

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

        // Colour roles (design/ui-baseline.md). Surface, SurfaceRaised and Border are the values the Impressum panel used before.
        public static readonly Color Surface = new Color(0.12f, 0.11f, 0.30f);        // panel bottom / opaque base
        public static readonly Color SurfaceRaised = new Color(0.20f, 0.18f, 0.45f);  // panel top / raised
        public static readonly Color Border = new Color(0.62f, 0.56f, 1f, 0.35f);
        public static readonly Color New = Accent;                                    // "new" marks: the gold accent
        public static readonly Color Danger = new Color(0.90f, 0.30f, 0.30f);         // errors, destructive actions
        public static readonly Color Scrim = new Color(0f, 0f, 0f, 0.82f);            // dims and blocks what is behind an overlay
        public static readonly Color Bar = new Color(0.04f, 0.04f, 0.10f, 0.96f);     // bottom tab bar, darker than the background
        public static readonly Color Track = new Color(0f, 0f, 0f, 0.45f);            // empty part of a progress bar

        // Type scale: the art director's proposal, NOT confirmed by the author yet (story 001, open decisions).
        public const int Display = 70, H1 = 54, H2 = 44, Body = 44, Caption = 34;

        // Spacing scale in canvas pixels.
        public const float Space8 = 8f, Space16 = 16f, Space24 = 24f, Space32 = 32f;

        public const float CornerRadius = 28f; // the one corner radius for panels
        public const float MinTouch = 120f;    // smallest tappable size

        // The one place that sets up a TextMeshPro label, so size, colour and wrapping stay the same everywhere.
        // font == null means TMP's default font (small text); pass the theme's Cinzel asset for titles and buttons.
        // minSize > 0 turns on auto-fit between minSize and size ("Uncommon" must not wrap at full size).
        public static TMP_Text StyleText(TMP_Text text, TMP_FontAsset font, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.Center, bool bold = false, float minSize = 0f)
        {
            if (font != null) text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = align;
            text.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Overflow;
            text.enableAutoSizing = minSize > 0f;
            if (minSize > 0f) { text.fontSizeMin = minSize; text.fontSizeMax = size; }
            text.raycastTarget = false;
            return text;
        }

        public static Color RarityColor(Rarity rarity)
        {
            switch (rarity)
            {
                case Rarity.Uncommon: return new Color(0.7f, 0.8f, 0.9f);
                case Rarity.Rare: return new Color(1f, 0.82f, 0.3f);
                case Rarity.Mythic: return new Color(1f, 0.4f, 0.15f);
                default: return new Color(0.45f, 0.45f, 0.5f);
            }
        }

        // Frames from the Kenney set are 48 px; shown at this multiplier their 16 px corners become about 64 px.
        public const float FrameScale = 0.25f;
        public const float SmallFrameScale = 0.4f; // for small buttons
    }
}
