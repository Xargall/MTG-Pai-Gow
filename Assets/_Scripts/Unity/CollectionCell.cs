using System;
using TMPro;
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

        // Raised when a missing card is tapped that can be bought (price > 0).
        public event Action<Card> Wanted;
        private int _price;

        public static CollectionCell Create(Transform parent, Card card, int count, UiTheme theme, bool isNew, int price = 0)
        {
            var go = new GameObject(card.Name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            go.layer = parent.gameObject.layer;
            var cell = go.AddComponent<CollectionCell>();
            cell._price = price;
            cell.Build(go, card, count, theme, isNew);
            return cell;
        }

        // Owned: a rarity-coloured frame with the card picture inset, a count pill when you have several, NEU for cards of the last pack.
        // Not owned: the same rounded slot, dark, with "?".
        private void Build(GameObject root, Card card, int count, UiTheme theme, bool isNew)
        {
            bool owned = count > 0;
            _card = card;
            _count = count;

            var bg = root.GetComponent<Image>(); // the frame
            bg.material = theme.cardPlain;
            bg.color = owned ? UiStyle.RarityColor(card.Rarity) : new Color(0.09f, 0.10f, 0.15f);
            bg.raycastTarget = owned || _price > 0; // drags still bubble up to the ScrollRect

            var image = Child("Image", transform, 0, 0, 1, 1).gameObject.AddComponent<RawImage>();
            image.rectTransform.offsetMin = new Vector2(FramePx, FramePx);
            image.rectTransform.offsetMax = new Vector2(-FramePx, -FramePx);
            image.raycastTarget = false;
            image.material = theme.cardInner;
            image.enabled = false; // an empty RawImage would draw a white rectangle
            _image = image;

            // Missing: the card back, dimmed so the owned cards stand out. Without the local picture (not in git) a "?".
            var back = owned ? null : Resources.Load<Sprite>("Local/CardBack");
            if (back != null)
            {
                var picture = Child("Back", transform, 0, 0, 1, 1).gameObject.AddComponent<Image>();
                picture.rectTransform.offsetMin = new Vector2(FramePx, FramePx);
                picture.rectTransform.offsetMax = new Vector2(-FramePx, -FramePx);
                picture.sprite = back;
                picture.material = theme.cardInner;
                picture.color = new Color(0.55f, 0.55f, 0.6f);
                picture.raycastTarget = false;
            }
            else if (!owned) AddText(Child("Unknown", transform, 0, 0.2f, 1, 0.8f), "?", 120, new Color(1, 1, 1, 0.12f));

            if (!owned && _price > 0)
            {
                Strip(0.76f, 0.97f);
                Strip(0.03f, 0.18f);
                AddText(Child("Name", transform, 0.05f, 0.76f, 0.95f, 0.97f), card.Name, 30, UiStyle.Text);
                AddText(Child("Price", transform, 0.05f, 0.03f, 0.95f, 0.18f), Loc.Get("shop.points", _price), 34, UiStyle.Accent);
            }

            if (owned) Badge.RarityMark(transform, theme, card.Rarity, CardView.RarityMarkScale);
            if (count > 1) Badge.Count(transform, theme, count);
            if (isNew) Badge.New(transform, theme);

            if (owned) Load(card);
        }

        // A dark band behind a text on the card back.
        private void Strip(float yMin, float yMax)
        {
            var band = Child("Strip", transform, 0.03f, yMin, 0.97f, yMax).gameObject.AddComponent<Image>();
            band.color = new Color(0f, 0f, 0f, 0.75f);
            band.raycastTarget = false;
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (_count > 0 && _image.texture != null) Tapped?.Invoke(_card, _count, _image.texture);
            else if (_count == 0 && _price > 0) Wanted?.Invoke(_card);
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

        private static void AddText(RectTransform rect, string content, int size, Color color)
        {
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            UiStyle.StyleText(text, null, size, color, bold: true);
            text.text = content;
        }

        private void OnDestroy()
        {
            if (_texture != null) Destroy(_texture);
        }
    }
}
