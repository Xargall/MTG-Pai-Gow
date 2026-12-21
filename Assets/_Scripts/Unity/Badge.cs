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

            var labelGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
            labelGo.layer = go.layer;
            var rect = (RectTransform)labelGo.transform;
            rect.SetParent(pill, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var label = labelGo.GetComponent<Text>();
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.text = text;
            label.fontSize = 34;
            label.fontStyle = FontStyle.Bold;
            label.color = textColor;
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            return pill;
        }

        // Size and corner margin both follow the scale, so a pill keeps its proportions on a smaller card.
        public static void Rescale(RectTransform pill, float scale)
        {
            pill.localScale = new Vector3(scale, scale, 1f);
            pill.anchoredPosition = new Vector2(pill.anchorMin.x > 0.5f ? -14 : 14, pill.anchorMin.y < 0.5f ? 14 : -14) * scale;
        }

        public static RectTransform Count(Transform parent, UiTheme theme, int count, float scale = 1f) =>
            Create(parent, theme, "x" + count, new Color(0.05f, 0.05f, 0.09f, 0.9f), Color.white, true, true, scale);

        public static RectTransform New(Transform parent, UiTheme theme, float scale = 1f)
        {
            var pill = Create(parent, theme, Loc.Get("badge.new"), UiStyle.Accent, UiStyle.AccentText, false, true, scale); // bottom left: top left would cover the card name
            LocalizedText.Bind(pill.GetComponentInChildren<Text>(), () => Loc.Get("badge.new"));
            return pill;
        }
    }
}
