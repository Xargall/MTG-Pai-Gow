using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using MtgPaiGow.Core;

namespace MtgPaiGow.Client
{
    // The set overview, like in Pokémon TCG Pocket: one booster with cover art per set, two to a row. Tapping one raises SetChosen.
    // shortcut: no scrolling (it fits about four sets on the screen); add a ScrollRect like the Wonder Pick when there are more.
    public class SetSelectView : MonoBehaviour
    {
        private static readonly Vector2 PackSize = new Vector2(560f, 1000f); // the size a PackView lays itself out for
        private const float PackScale = 0.72f;                               // shown at 403 x 720
        private const float CellWidth = 500f, CellHeight = 780f;

        private readonly List<GameObject> _cells = new List<GameObject>();

        /// <summary>Raised with the index (in the list given to Show) of the tapped set.</summary>
        public event Action<int> SetChosen;

        /// <summary>Builds one booster per set. Safe to call again; the old boosters are removed first.</summary>
        public void Show(IReadOnlyList<(string code, string name, Card cover)> sets, UiTheme theme)
        {
            var rect = (RectTransform)transform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(0, MainMenu.BarHeight);
            rect.offsetMax = new Vector2(0, -330); // below the header band, like the Wonder Pick

            foreach (var cell in _cells) Destroy(cell);
            _cells.Clear();

            int rows = (sets.Count + 1) / 2;
            float free = Mathf.Max(0f, rect.rect.height - rows * CellHeight); // few sets sit in the middle of the screen, not at the top
            for (int i = 0; i < sets.Count; i++)
            {
                int column = i % 2, row = i / 2;
                int inThisRow = Mathf.Min(2, sets.Count - row * 2); // a last row with one set is centred
                float x = (column - (inThisRow - 1) * 0.5f) * CellWidth;
                float y = -(free * 0.5f + (row + 0.5f) * CellHeight);
                _cells.Add(BuildCell(i, sets[i], theme, new Vector2(x, y)));
            }
        }

        private GameObject BuildCell(int index, (string code, string name, Card cover) set, UiTheme theme, Vector2 position)
        {
            var go = new GameObject("Set " + set.code, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.layer = gameObject.layer;
            go.transform.SetParent(transform, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(CellWidth, CellHeight);
            rect.anchoredPosition = position;
            go.GetComponent<Image>().color = Color.clear; // the whole cell takes the tap
            var button = go.GetComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => SetChosen?.Invoke(index));

            CreateBooster(rect, set.code, set.name, set.cover, index, theme, PackScale);
            return go;
        }

        /// <summary>
        /// One booster of a set (cover art, set name, its own foil colour) at the given scale of the 560 x 1000 pack, centred in parent.
        /// Used by this screen and by the Home screen.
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
