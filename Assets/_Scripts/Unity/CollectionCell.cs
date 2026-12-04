using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using MtgPaiGow.Core;

namespace MtgPaiGow.Client
{
    // One slot of the collection grid, built in code. Owned: card image plus a count badge when you have several.
    // Not owned: a dark slot with "?" and a coloured strip that hints at the rarity. Only owned cards load an image.
    public class CollectionCell : MonoBehaviour, IPointerClickHandler
    {
        private const float FramePx = 5f;

        private RawImage _image;
        private Texture2D _texture;
        private Card _card;
        private int _count;

        // Raised when an owned card is tapped. A drag does not count as a tap, so scrolling never opens a card.
        public event Action<Card, int, Texture> Tapped;

        public static CollectionCell Create(Transform parent, Card card, int count, UiTheme theme)
        {
            var go = new GameObject(card.Name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            go.layer = parent.gameObject.layer;
            var cell = go.AddComponent<CollectionCell>();
            cell.Build(go, card, count, theme);
            return cell;
        }

        // Owned: a rarity-coloured frame with the card picture inset, plus a count pill when you have several.
        // Not owned: the same rounded slot, dark, with "?".
        private void Build(GameObject root, Card card, int count, UiTheme theme)
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            bool owned = count > 0;
            _card = card;
            _count = count;

            var bg = root.GetComponent<Image>(); // the frame
            bg.material = theme.cardPlain;
            bg.color = owned ? RarityColor(card.Rarity) : new Color(0.09f, 0.10f, 0.15f);
            bg.raycastTarget = owned; // only owned cards can be tapped; drags still bubble up to the ScrollRect

            var image = Child("Image", transform, 0, 0, 1, 1).gameObject.AddComponent<RawImage>();
            image.rectTransform.offsetMin = new Vector2(FramePx, FramePx);
            image.rectTransform.offsetMax = new Vector2(-FramePx, -FramePx);
            image.raycastTarget = false;
            image.material = theme.cardInner;
            image.enabled = false; // an empty RawImage would draw a white rectangle
            _image = image;

            if (!owned) AddText(Child("Unknown", transform, 0, 0.2f, 1, 0.8f), font, "?", 120, new Color(1, 1, 1, 0.12f));

            if (count > 1) AddPill(theme, font, "x" + count);

            if (owned) Load(card);
        }

        // A round-ended label in the bottom right corner.
        private void AddPill(UiTheme theme, Font font, string content)
        {
            var pill = Child("Badge", transform, 1, 0, 1, 0);
            pill.pivot = new Vector2(1, 0);
            pill.sizeDelta = new Vector2(104, 52);
            pill.anchoredPosition = new Vector2(-14, 14);
            var image = pill.gameObject.AddComponent<Image>();
            image.material = theme.badgePill;
            image.color = new Color(0.05f, 0.05f, 0.09f, 0.9f);
            image.raycastTarget = false;
            AddText(Child("Label", pill, 0, 0, 1, 1), font, content, 34, Color.white);
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (_count > 0 && _image.texture != null) Tapped?.Invoke(_card, _count, _image.texture);
        }

        private async void Load(Card card)
        {
            try
            {
                var texture = await ImageLoader.LoadAsync(card.ImageUrl);
                if (this == null)
                {
                    Destroy(texture);
                    return;
                }
                _texture = texture;
                _image.texture = texture;
                _image.enabled = true;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        private static Color RarityColor(Rarity rarity)
        {
            switch (rarity)
            {
                case Rarity.Uncommon: return new Color(0.7f, 0.8f, 0.9f);
                case Rarity.Rare: return new Color(1f, 0.82f, 0.3f);
                case Rarity.Mythic: return new Color(1f, 0.4f, 0.15f);
                default: return new Color(0.45f, 0.45f, 0.5f);
            }
        }

        private static RectTransform Child(string name, Transform parent, float xMin, float yMin, float xMax, float yMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(xMin, yMin);
            rect.anchorMax = new Vector2(xMax, yMax);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static void AddText(RectTransform rect, Font font, string content, int size, Color color)
        {
            var text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.text = content;
            text.fontSize = size;
            text.fontStyle = FontStyle.Bold;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
        }

        private void OnDestroy()
        {
            if (_texture != null) Destroy(_texture);
        }
    }
}
