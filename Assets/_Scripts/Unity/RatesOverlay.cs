using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using MtgPaiGow.Core;

namespace MtgPaiGow.Client
{
    /// <summary>
    /// The drop rates of a pack over a dimmed screen; the numbers come from <see cref="PackGenerator"/>, so they match the packs.
    /// Usage: <c>var rates = RatesOverlay.Create(canvas, theme); rates.Open();</c>
    /// </summary>
    public class RatesOverlay : MonoBehaviour
    {
        private TMP_Text _body;

        /// <summary>Shows the rates in the current language (the overlay covers the gear, so it cannot change while open).</summary>
        /// <param name="mythics">False for old sets without mythics: their share goes to the rares.</param>
        public void Open(bool mythics)
        {
            var text = new StringBuilder();
            text.AppendLine(Loc.Get("rates.intro")).AppendLine();
            text.Append("<b>").Append(Loc.Get("rates.fixed")).AppendLine("</b>");
            text.Append(PackGenerator.CommonSlots).Append("x ").AppendLine(Loc.RarityName(Rarity.Common));
            text.Append(PackGenerator.UncommonSlots).Append("x ").AppendLine(Loc.RarityName(Rarity.Uncommon));
            text.AppendLine(Loc.Get("rates.land")).AppendLine();

            int mythic = mythics ? (int)Math.Round(100.0 / PackGenerator.MythicOneIn) : 0;
            text.Append("<b>").Append(Loc.Get("rates.rareSlot")).AppendLine("</b>");
            text.AppendLine($"{Loc.RarityName(Rarity.Rare)} {100 - mythic} %" + (mythics ? $"  ·  {Loc.RarityName(Rarity.Mythic)} {mythic} %" : "")).AppendLine();

            text.Append("<b>").Append(Loc.Get("rates.wildcards", PackGenerator.WildcardSlots)).AppendLine("</b>");
            foreach (Rarity rarity in Enum.GetValues(typeof(Rarity)))
            {
                if (rarity == Rarity.Mythic && !mythics) continue;
                int extra = rarity == Rarity.Rare && !mythics ? PackGenerator.WildcardPercent(Rarity.Mythic) : 0;
                text.AppendLine($"{Loc.RarityName(rarity)} {PackGenerator.WildcardPercent(rarity) + extra} %");
            }
            text.AppendLine();

            if (mythics) text.AppendLine(Loc.Get("rates.mythic", (int)Math.Round(100 * PackGenerator.MythicChance()))).AppendLine();
            text.Append("<size=80%>").Append(Loc.Get("rates.note")).Append("</size>");
            _body.text = text.ToString();
            transform.SetAsLastSibling(); // on top of the bars
            gameObject.SetActive(true);
        }

        /// <summary>Builds the (hidden) overlay on the full canvas, so its dimming also covers the unsafe edges.</summary>
        public static RatesOverlay Create(Transform canvas, UiTheme theme)
        {
            var go = new GameObject("Rates", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(RatesOverlay));
            go.transform.SetParent(canvas, false);
            var overlay = go.GetComponent<RatesOverlay>();
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            go.GetComponent<Image>().color = UiStyle.Scrim; // dims and blocks taps behind it

            var panelGo = new GameObject("Panel", typeof(RectTransform), typeof(CanvasRenderer), typeof(SmoothPanel));
            panelGo.transform.SetParent(rect, false);
            var panelRect = (RectTransform)panelGo.transform;
            panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.sizeDelta = new Vector2(960, 1500);
            var panel = panelGo.GetComponent<SmoothPanel>();
            panel.material = theme.smoothPanel; panel.raycastTarget = false;
            panel.Style(UiStyle.SurfaceRaised, UiStyle.Surface, UiStyle.Border, UiStyle.CornerRadius, 2f, 20f, 0.4f);

            var title = MainMenu.AddText("Title", panelRect, UiStyle.H1, UiStyle.Text, new Vector2(0.5f, 1f), new Vector2(860, 100), theme.titleFont);
            title.rectTransform.anchoredPosition = new Vector2(0, -100f);
            LocalizedText.Bind(title, () => Loc.Get("rates.button"));

            overlay._body = MainMenu.AddText("Body", panelRect, UiStyle.Body, UiStyle.Text, new Vector2(0.5f, 0.52f), new Vector2(860, 1100));

            var close = MainMenu.AddButton("Close", panelRect, theme, new Vector2(460, UiStyle.MinTouch), new Vector2(0.5f, 0f));
            ((RectTransform)close.transform).anchoredPosition = new Vector2(0, 90);
            var closeLabel = MainMenu.AddText("Label", (RectTransform)close.transform, UiStyle.H1, UiStyle.AccentText, new Vector2(0.5f, 0.5f), new Vector2(420, 100), theme.titleFont);
            LocalizedText.Bind(closeLabel, () => Loc.Get("legal.close"));
            close.onClick.AddListener(() => go.SetActive(false));

            go.SetActive(false);
            return overlay;
        }
    }
}
