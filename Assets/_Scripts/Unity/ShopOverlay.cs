using System;
using UnityEngine;
using UnityEngine.UI;
using MtgPaiGow.Core;

namespace MtgPaiGow.Client
{
    /// <summary>
    /// A missing card over a dimmed screen with a buy button; the cross or a tap beside closes it.
    /// Usage: <c>ShopOverlay.Show(canvas, theme, card, price, balance, () => Buy(card));</c>
    /// </summary>
    public static class ShopOverlay
    {
        public static void Show(Transform canvas, UiTheme theme, Card card, int price, int balance, Action buy)
        {
            var go = new GameObject("Shop", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(canvas, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            go.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.97f);
            go.GetComponent<Button>().onClick.AddListener(() => UnityEngine.Object.Destroy(go));

            var panelGo = new GameObject("Panel", typeof(RectTransform), typeof(CanvasRenderer), typeof(SmoothPanel));
            panelGo.transform.SetParent(rect, false);
            ((RectTransform)panelGo.transform).sizeDelta = new Vector2(940, 1540);
            ((RectTransform)panelGo.transform).anchoredPosition = new Vector2(0, -20);
            var panel = panelGo.GetComponent<SmoothPanel>();
            panel.material = theme.smoothPanel;
            panel.Style(UiStyle.SurfaceRaised, UiStyle.Surface, UiStyle.Border, UiStyle.CornerRadius, 2f, 20f, 0.4f);

            var close = MainMenu.AddButton("Close", rect, theme, new Vector2(UiStyle.MinTouch, UiStyle.MinTouch), new Vector2(0.5f, 0.5f));
            ((RectTransform)close.transform).anchoredPosition = new Vector2(0, -690);
            var cross = MainMenu.AddText("Label", (RectTransform)close.transform, UiStyle.H1, UiStyle.AccentText, new Vector2(0.5f, 0.5f), new Vector2(100, 100), theme.titleFont);
            cross.text = "X";
            close.onClick.AddListener(() => UnityEngine.Object.Destroy(go));

            var cell = CollectionCell.Create(rect, card, 1, theme, false);
            cell.GetComponent<Image>().raycastTarget = false;
            var cellRect = (RectTransform)cell.transform;
            cellRect.sizeDelta = new Vector2(640, 894); // card ratio 63:88
            cellRect.anchoredPosition = new Vector2(0, 160);

            var name = MainMenu.AddText("Name", rect, UiStyle.H2, UiStyle.Text, new Vector2(0.5f, 0.5f), new Vector2(960, 80));
            name.rectTransform.anchoredPosition = new Vector2(0, -340);
            name.text = card.Name;
            var points = MainMenu.AddText("Points", rect, UiStyle.Body, UiStyle.TextDim, new Vector2(0.5f, 0.5f), new Vector2(960, 60));
            points.rectTransform.anchoredPosition = new Vector2(0, -420);
            points.text = Loc.Get("shop.have", balance);

            bool affordable = balance >= price;
            var button = MainMenu.AddButton("Buy", rect, theme, new Vector2(760, UiStyle.MinTouch), new Vector2(0.5f, 0.5f));
            ((RectTransform)button.transform).anchoredPosition = new Vector2(0, -540);
            button.interactable = affordable;
            if (!affordable) button.GetComponent<SmoothPanel>().color = new Color(1f, 1f, 1f, 0.4f);
            var label = MainMenu.AddText("Label", (RectTransform)button.transform, UiStyle.H2, UiStyle.AccentText, new Vector2(0.5f, 0.5f), new Vector2(720, 100), theme.titleFont);
            label.text = Loc.Get(affordable ? "shop.buy" : "shop.poor", price);
            button.onClick.AddListener(() => { UnityEngine.Object.Destroy(go); buy(); });
        }
    }
}
