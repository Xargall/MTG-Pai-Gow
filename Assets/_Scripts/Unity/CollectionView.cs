using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using MtgPaiGow.Core;

namespace MtgPaiGow.Client
{
    // The collection screen: a scrollable grid with every card of the set, owned ones with image and count.
    // The scroll area is built in code: ScrollRect (does the dragging) > Viewport (RectMask2D clips) > Content (the grid).
    public class CollectionView : MonoBehaviour
    {
        private Text _header;
        private ScrollRect _scroll;
        private RectTransform _content;

        public void Show(IReadOnlyList<Card> allCards, Collection collection)
        {
            if (_content == null) Build();

            foreach (Transform child in _content) Destroy(child.gameObject); // frees the textures of the last visit
            _header.text = $"{collection.UniqueCount} von {allCards.Count} Karten · {collection.TotalCount} insgesamt";
            // owned cards first (in set order), then the ones still missing
            foreach (var card in allCards) if (collection.CountOf(card.Id) > 0) CollectionCell.Create(_content, card, collection.CountOf(card.Id));
            foreach (var card in allCards) if (collection.CountOf(card.Id) == 0) CollectionCell.Create(_content, card, 0);

            _scroll.verticalNormalizedPosition = 1f; // back to the top
            gameObject.SetActive(true);
        }

        private void Build()
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var header = Stretch("Header", transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -80), Vector2.zero);
            _header = header.gameObject.AddComponent<Text>();
            _header.font = font;
            _header.fontSize = 38;
            _header.color = UiStyle.TextDim;
            _header.alignment = TextAnchor.MiddleCenter;
            _header.raycastTarget = false;

            var scrollRect = Stretch("Scroll", transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0, -90));
            scrollRect.gameObject.AddComponent<Image>().color = Color.clear; // something to hit, so drags are received
            _scroll = scrollRect.gameObject.AddComponent<ScrollRect>();
            _scroll.horizontal = false;
            _scroll.scrollSensitivity = 40f;

            var viewport = Stretch("Viewport", scrollRect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            viewport.gameObject.AddComponent<RectMask2D>();

            _content = Stretch("Content", viewport, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, Vector2.zero);
            _content.pivot = new Vector2(0.5f, 1f); // grows downwards from the top edge
            var grid = _content.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(320, 447); // card ratio 63:88
            grid.spacing = new Vector2(15, 15);
            grid.padding = new RectOffset(20, 20, 10, 20);
            grid.childAlignment = TextAnchor.UpperCenter; // centred, the rows are a bit narrower than the screen
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 3;
            _content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _scroll.viewport = viewport;
            _scroll.content = _content;
        }

        // A child that is stretched by anchors, with pixel offsets (min/max) added.
        private RectTransform Stretch(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            return rect;
        }
    }
}
