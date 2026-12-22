using MtgPaiGow.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MtgPaiGow.Client
{
    // One look for every small label on a card (count, NEW): a round-ended pill in a corner of its parent.
    // Built at 104 x 52 (the BadgePill material is made for that ratio) and enlarged with scale for big cards.
    public static class Badge
    {
        public static RectTransform Create(Transform parent, UiTheme theme, string text, Color fill, Color textColor, bool right, bool bottom, float scale)
        {
            var go = new GameObject("Badge " + text, typeof(RectTransform), typeof(Image));
            go.layer = parent.gameObject.layer;
            var pill = (RectTransform)go.transform;
            pill.SetParent(parent, false);
            var corner = new Vector2(right ? 1 : 0, bottom ? 0 : 1);
            pill.anchorMin = pill.anchorMax = pill.pivot = corner;
            pill.sizeDelta = new Vector2(104, 52);
            Rescale(pill, scale);

            var image = go.GetComponent<Image>();
            image.material = theme.badgePill;
            image.color = fill;
            image.raycastTarget = false;

            var labelGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            labelGo.layer = go.layer;
            var rect = (RectTransform)labelGo.transform;
            rect.SetParent(pill, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var label = labelGo.GetComponent<TextMeshProUGUI>();
            UiStyle.StyleText(label, null, 34, textColor, bold: true);
            label.text = text;
            return pill;
        }

        // Size and corner margin both follow the scale, so a pill keeps its proportions on a smaller card.
        public static void Rescale(RectTransform pill, float scale)
        {
            pill.localScale = new Vector3(scale, scale, 1f);
            pill.anchoredPosition = new Vector2(pill.anchorMin.x > 0.5f ? -14 : 14, pill.anchorMin.y < 0.5f ? 14 : -14) * scale;
        }

        // The rarity as a shape (circle, diamond, hexagon, star) at the bottom centre: the frame colour alone is not enough, uncommon and rare frames look alike.
        public static RectTransform RarityMark(Transform parent, UiTheme theme, Rarity rarity, float scale = 1f)
        {
            int index = (int)rarity;
            if (theme.iconRarity == null || index >= theme.iconRarity.Length) return null;
            var go = new GameObject("Badge " + rarity, typeof(RectTransform), typeof(Image));
            go.layer = parent.gameObject.layer;
            var pill = (RectTransform)go.transform;
            pill.SetParent(parent, false);
            pill.anchorMin = pill.anchorMax = pill.pivot = new Vector2(0.5f, 0f);
            pill.sizeDelta = new Vector2(104, 52);
            pill.localScale = new Vector3(scale, scale, 1f);
            pill.anchoredPosition = new Vector2(0f, 14f * scale);
            var image = go.GetComponent<Image>();
            image.material = theme.badgePill;
            image.color = new Color(0.05f, 0.05f, 0.09f, 0.9f);
            image.raycastTarget = false;

            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGo.layer = go.layer;
            var iconRect = (RectTransform)iconGo.transform;
            iconRect.SetParent(pill, false);
            iconRect.anchorMin = iconRect.anchorMax = new Vector2(0.5f, 0.5f);
            iconRect.sizeDelta = new Vector2(34, 34);
            var icon = iconGo.GetComponent<Image>();
            icon.sprite = theme.iconRarity[index];
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.color = Color.Lerp(UiStyle.RarityColor(rarity), Color.white, 0.55f); // the same tint as the filter chips
            return pill;
        }

        public static RectTransform Count(Transform parent, UiTheme theme, int count, float scale = 1f) =>
            Create(parent, theme, "x" + count, new Color(0.05f, 0.05f, 0.09f, 0.9f), Color.white, true, true, scale);

        public static RectTransform New(Transform parent, UiTheme theme, float scale = 1f)
        {
            var pill = Create(parent, theme, Loc.Get("badge.new"), UiStyle.Accent, UiStyle.AccentText, false, true, scale); // bottom left: top left would cover the card name
            LocalizedText.Bind(pill.GetComponentInChildren<TMP_Text>(), () => Loc.Get("badge.new"));
            return pill;
        }
    }
}
