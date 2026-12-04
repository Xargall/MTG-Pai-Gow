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
        private RawImage _image;
        private Texture2D _texture;
        private Card _card;
        private int _count;

        // Raised when an owned card is tapped. A drag does not count as a tap, so scrolling never opens a card.
        public event Action<Card, int, Texture> Tapped;

        public static CollectionCell Create(Transform parent, Card card, int count, Material cardMaterial)
        {
            var go = new GameObject(card.Name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            go.layer = parent.gameObject.layer;
            var cell = go.AddComponent<CollectionCell>();
            cell.Build(go, card, count, cardMaterial);
            return cell;
        }

        private void Build(GameObject root, Card card, int count, Material cardMaterial)
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            bool owned = count > 0;
            _card = card;
            _count = count;

            var bg = root.GetComponent<Image>();
            bg.color = owned ? new Color(0.16f, 0.17f, 0.24f) : new Color(0.09f, 0.10f, 0.15f);
            bg.raycastTarget = owned; // only owned cards can be tapped; drags still bubble up to the ScrollRect

            var image = Child("Image", transform, 0, 0, 1, 1).gameObject.AddComponent<RawImage>();
            image.raycastTarget = false;
            image.material = cardMaterial;
            image.enabled = false; // an empty RawImage would draw a white rectangle
            _image = image;

            if (!owned) AddText(Child("Unknown", transform, 0, 0.2f, 1, 0.8f), font, "?", 120, new Color(1, 1, 1, 0.12f));

            // rarity strip at the bottom
            var strip = Child("Rarity", transform, 0, 0, 1, 0.02f).gameObject.AddComponent<Image>();
            strip.color = RarityColor(card.Rarity) * (owned ? 1f : 0.6f);
            strip.raycastTarget = false;

            if (count > 1)
            {
                var badge = Child("Badge", transform, 0.66f, 0.03f, 0.98f, 0.13f).gameObject.AddComponent<Image>();
                badge.color = new Color(0, 0, 0, 0.8f);
                badge.raycastTarget = false;
                AddText(Child("Label", badge.transform, 0, 0, 1, 1), font, "x" + count, 40, Color.white);
            }

            if (owned) Load(card);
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
