using System;
using UnityEngine;
using UnityEngine.UI;
using MtgPaiGow.Core;

namespace MtgPaiGow.Client
{
    /// <summary>
    /// The fixed bar at the top: pack stock and countdown on the left, Wonder Pick energy icons and the settings gear on the right.
    /// It has its own sub-canvas, so the animated backdrop does not force it to rebuild every frame.
    /// Usage: <c>var bar = TopBar.Create(safeArea, theme); bar.Refresh(pacing, DateTime.UtcNow);</c> (about once per second).
    /// </summary>
    public class TopBar
    {
        /// <summary>Height of the bar (the gear is a full-height tap target).</summary>
        public const float Height = UiStyle.MinTouch;

        private const float IconSize = 56f;

        /// <summary>Raised when the gear is tapped.</summary>
        public event Action SettingsPressed;

        /// <summary>The bar's root object (for showing and hiding).</summary>
        public GameObject Root { get; private set; }

        private Text _stock, _next;
        private readonly Image[] _energy = new Image[Energy.Max];

        /// <summary>Builds the bar stretched along the top edge of <paramref name="parent"/>.</summary>
        public static TopBar Create(RectTransform parent, UiTheme theme)
        {
            var bar = new TopBar();
            var go = new GameObject("TopBar", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            go.GetComponent<Canvas>().additionalShaderChannels = parent.GetComponentInParent<Canvas>().additionalShaderChannels;
            bar.Root = go;
            var rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(0, 1); rect.anchorMax = new Vector2(1, 1); rect.pivot = new Vector2(0.5f, 1);
            rect.sizeDelta = new Vector2(0, Height);
            rect.anchoredPosition = Vector2.zero;
            go.GetComponent<Image>().color = UiStyle.Surface;

            // left: "Packs 3/4" and, while not full, the time to the next pack
            bar._stock = MainMenu.AddText("Stock", rect, UiStyle.Body, UiStyle.Text, new Vector2(0, 1), new Vector2(520, 64), theme.titleFont);
            bar._next = MainMenu.AddText("Next", rect, UiStyle.Caption, UiStyle.TextDim, new Vector2(0, 1), new Vector2(520, 44));
            Place(bar._stock, UiStyle.Space24, -4f);
            Place(bar._next, UiStyle.Space24, -68f);
            bar._stock.alignment = bar._next.alignment = TextAnchor.MiddleLeft;

            // right: gear at the far end, energy icons and a "+" to its left
            var gear = new GameObject("Settings", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            gear.transform.SetParent(rect, false);
            var gearRect = (RectTransform)gear.transform;
            gearRect.anchorMin = gearRect.anchorMax = gearRect.pivot = new Vector2(1, 0.5f);
            gearRect.sizeDelta = new Vector2(UiStyle.MinTouch, UiStyle.MinTouch);
            gearRect.anchoredPosition = new Vector2(-UiStyle.Space8, 0);
            gear.GetComponent<Image>().color = Color.clear; // the tap area; the icon is a child
            gear.GetComponent<Button>().onClick.AddListener(() => bar.SettingsPressed?.Invoke());
            var icon = Icon("Icon", gearRect, theme.iconGear, 72f);
            icon.color = UiStyle.Text;

            var row = new GameObject("Energy", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(rect, false);
            var rowRect = (RectTransform)row.transform;
            rowRect.anchorMin = rowRect.anchorMax = rowRect.pivot = new Vector2(1, 0.5f);
            rowRect.sizeDelta = new Vector2(Energy.Max * (IconSize + UiStyle.Space8) + 40f, UiStyle.MinTouch);
            rowRect.anchoredPosition = new Vector2(-(UiStyle.Space8 + UiStyle.MinTouch + UiStyle.Space8), 0);
            var layout = row.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = UiStyle.Space8;
            layout.childAlignment = TextAnchor.MiddleRight;
            layout.childControlWidth = layout.childControlHeight = false;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            var star = theme.sparkles != null && theme.sparkles.Length > 0 ? theme.sparkles[0] : null; // shortcut: a particle star stands in for an energy icon, replace with own art when the author picks icons
            for (int i = 0; i < Energy.Max; i++) bar._energy[i] = Icon("Energy " + (i + 1), rowRect, star, IconSize);
            var plus = MainMenu.AddText("Plus", rowRect, UiStyle.Body, UiStyle.TextDim, new Vector2(0.5f, 0.5f), new Vector2(40, 64));
            plus.text = "+";
            return bar;
        }

        /// <summary>Updates the texts and icons from the pacing state; cheap, but call it once per second, not per frame.</summary>
        public void Refresh(PacingStore pacing, DateTime now)
        {
            int packs = pacing.Packs.Current(now);
            _stock.text = Loc.Get("pack.stock", packs, PackStock.Max);
            _next.gameObject.SetActive(packs < PackStock.Max); // nothing to count down while full
            if (packs < PackStock.Max) _next.text = Loc.Get("pack.next", Countdown(pacing.Packs.UntilNext(now)));

            int energy = pacing.Energy.Current(now);
            for (int i = 0; i < _energy.Length; i++) _energy[i].color = i < energy ? UiStyle.Accent : UiStyle.TextDim;
        }

        /// <summary>A time span as h:mm:ss, rounded up ("5:12:30").</summary>
        public static string Countdown(TimeSpan span)
        {
            int s = (int)Math.Ceiling(Math.Max(0, span.TotalSeconds));
            return string.Format("{0}:{1:00}:{2:00}", s / 3600, s % 3600 / 60, s % 60);
        }

        private static void Place(Text text, float x, float y)
        {
            var rect = text.rectTransform;
            rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, y);
        }

        private static Image Icon(string name, RectTransform parent, Sprite sprite, float size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(size, size);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }
    }
}
