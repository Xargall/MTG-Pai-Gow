using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using MtgPaiGow.Core;

namespace MtgPaiGow.Client
{
    /// <summary>
    /// The cards of a promo pack over a dimmed screen; a tap closes it. The cards are already in the collection.
    /// Usage: <c>PromoPackOverlay.Show(canvas, theme, cards, isNew);</c>
    /// </summary>
    public static class PromoPackOverlay
    {
        public static void Show(Transform canvas, UiTheme theme, IReadOnlyList<Card> cards, System.Func<Card, bool> isNew)
        {
            var go = new GameObject("PromoPack", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(canvas, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            go.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.97f); // covers the table, also catches the closing tap
            go.GetComponent<Button>().onClick.AddListener(() => Object.Destroy(go)); // the cells free their textures with it

            var title = MainMenu.AddText("Title", rect, UiStyle.H1, UiStyle.Accent, new Vector2(0.5f, 0.5f), new Vector2(960, 100), theme.titleFont);
            title.rectTransform.anchoredPosition = new Vector2(0, 340);
            LocalizedText.Bind(title, () => Loc.Get("promo.title"));

            for (int i = 0; i < cards.Count; i++)
            {
                var cell = CollectionCell.Create(rect, cards[i], 1, theme, isNew(cards[i]));
                cell.GetComponent<Image>().raycastTarget = false; // the tap goes to the overlay
                var cellRect = (RectTransform)cell.transform;
                cellRect.sizeDelta = new Vector2(320, 447);
                cellRect.anchoredPosition = new Vector2((i - (cards.Count - 1) / 2f) * 340f, 0f);
            }

            var hint = MainMenu.AddText("Hint", rect, UiStyle.Caption, UiStyle.TextDim, new Vector2(0.5f, 0.5f), new Vector2(960, 60));
            hint.rectTransform.anchoredPosition = new Vector2(0, -340);
            LocalizedText.Bind(hint, () => Loc.Get("collection.closeHint"));
        }
    }
}
