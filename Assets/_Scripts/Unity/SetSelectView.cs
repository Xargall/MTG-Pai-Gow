using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using MtgPaiGow.Core;

namespace MtgPaiGow.Client
{
    // The list of all sets (Assets/Data/sets.txt), newest first; sets the player already has are gold. Tapping one raises SetChosen.
    // shortcut: no search field, 170 rows are scrolled; add one if finding a set gets tedious.
    public class SetSelectView : MonoBehaviour
    {
        private static readonly Vector2 PackSize = new Vector2(560f, 1000f); // the size a PackView lays itself out for

        private readonly List<(string code, TMP_Text name)> _rows = new List<(string, TMP_Text)>();

        /// <summary>Raised with the code of the tapped set.</summary>
        public event Action<string> SetChosen;

        /// <summary>Shows the list; the rows are built once, later calls only refresh which sets are marked as owned.</summary>
        public void Show(IReadOnlyList<(string code, string year, string name)> sets, ICollection<string> owned, UiTheme theme)
        {
            if (_rows.Count == 0) Build(sets, theme);
            foreach (var (code, label) in _rows) label.color = owned.Contains(code) ? UiStyle.Accent : UiStyle.Text;
        }

        private void Build(IReadOnlyList<(string code, string year, string name)> sets, UiTheme theme)
        {
            var rect = (RectTransform)transform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(0, MainMenu.BarHeight);
            rect.offsetMax = new Vector2(0, -330); // below the header band, like the Wonder Pick
            var content = ScrollArea(rect);
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(50, 50, 10, 30);
            layout.spacing = 12;
            layout.childControlWidth = layout.childForceExpandWidth = true;
            layout.childControlHeight = layout.childForceExpandHeight = false;

            foreach (var (code, year, name) in sets)
            {
                var row = new GameObject("Set " + code, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
                row.transform.SetParent(content, false);
                var rowRect = (RectTransform)row.transform;
                rowRect.sizeDelta = new Vector2(0, UiStyle.MinTouch);
                row.GetComponent<Image>().color = UiStyle.SurfaceRaised;
                row.GetComponent<Button>().onClick.AddListener(() => SetChosen?.Invoke(code));

                var label = MainMenu.AddText("Name", rowRect, UiStyle.Body, UiStyle.Text, new Vector2(0.43f, 0.5f), new Vector2(780, 100));
                label.alignment = TextAlignmentOptions.Left;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.enableAutoSizing = true; // long names shrink instead of breaking
                label.fontSizeMax = UiStyle.Body;
                label.fontSizeMin = 28;
                label.text = name;
                var when = MainMenu.AddText("Year", rowRect, UiStyle.Caption, UiStyle.TextDim, new Vector2(0.92f, 0.5f), new Vector2(120, 100));
                when.text = year;
                _rows.Add((code, label));
            }
        }

        /// <summary>Makes the area scroll vertically and returns its content, which grows downwards with its layout group.</summary>
        public static RectTransform ScrollArea(RectTransform area)
        {
            area.gameObject.AddComponent<Image>().color = Color.clear; // something to hit, so drags between the entries count too
            area.gameObject.AddComponent<RectMask2D>();
            var content = (RectTransform)new GameObject("Content", typeof(RectTransform), typeof(ContentSizeFitter)).transform;
            content.SetParent(area, false);
            content.anchorMin = new Vector2(0, 1); content.anchorMax = Vector2.one;
            content.pivot = new Vector2(0.5f, 1f);
            content.offsetMin = content.offsetMax = Vector2.zero;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = area.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.scrollSensitivity = 40f;
            scroll.viewport = area;
            scroll.content = content;
            return content;
        }

        /// <summary>
        /// One booster of a set (cover art, set name, its own foil colour) at the given scale of the 560 x 1000 pack, centred in parent.
        /// Used by the Home screen and the battle.
        /// </summary>
        public static PackView CreateBooster(Transform parent, string code, string name, Card cover, int index, UiTheme theme, float scale)
        {
            var packGo = new GameObject("Pack", typeof(RectTransform));
            packGo.layer = parent.gameObject.layer;
            packGo.transform.SetParent(parent, false);
            var packRect = (RectTransform)packGo.transform;
            packRect.sizeDelta = PackSize;
            packRect.localScale = Vector3.one * scale;
            var view = packGo.AddComponent<PackView>();
            view.Setup(code, name, cover);
            float hue = Mathf.Repeat(0.75f + index * 0.28f, 1f); // every set gets its own foil colour
            view.SetFoilColors(Color.HSVToRGB(hue, 0.7f, 1f), Color.HSVToRGB(hue, 0.9f, 0.55f));
            view.SetGloss(theme.packGloss);
            return view;
        }
    }
}
