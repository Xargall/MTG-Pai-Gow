using System;
using System.Collections;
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
        private GameObject _detail;
        private Func<Rarity, Material> _foilFor;
        private RawImage _detailImage;
        private Text _detailLabel;

        public void Show(IReadOnlyList<Card> allCards, Collection collection, UiTheme theme, Func<Rarity, Material> foilFor, ICollection<string> newIds)
        {
            _foilFor = foilFor;
            if (_content == null) Build();

            foreach (Transform child in _content) Destroy(child.gameObject); // frees the textures of the last visit
            _header.text = $"{collection.UniqueCount} von {allCards.Count} Karten · {collection.TotalCount} insgesamt";
            // owned cards first (in set order), then the ones still missing
            foreach (var card in allCards)
            {
                if (collection.CountOf(card.Id) == 0) continue;
                CollectionCell.Create(_content, card, collection.CountOf(card.Id), theme, newIds.Contains(card.Id)).Tapped += ShowDetail;
            }
            foreach (var card in allCards) if (collection.CountOf(card.Id) == 0) CollectionCell.Create(_content, card, 0, theme, false);

            _scroll.verticalNormalizedPosition = 1f; // back to the top
            _detail.SetActive(false);
            gameObject.SetActive(true);
        }

        // A tapped card shown big over a dimmed screen; a tap anywhere closes it. The texture belongs to the cell, so it is only shown here.
        private void ShowDetail(Card card, int count, Texture texture)
        {
            _detailImage.texture = texture;
            _detailImage.material = _foilFor(card.Rarity); // holographic for rare and mythic, rounded plain otherwise
            _detailLabel.text = count > 1 ? $"{card.Name}  (x{count})" : card.Name;
            _detail.SetActive(true);
            StartCoroutine(PopIn(_detailImage.rectTransform));
        }

        private static IEnumerator PopIn(RectTransform rect)
        {
            for (float t = 0f; t < 0.2f; t += Time.deltaTime)
            {
                float s = Mathf.Lerp(0.85f, 1f, Mathf.SmoothStep(0f, 1f, t / 0.2f));
                rect.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            rect.localScale = Vector3.one;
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

            // detail overlay, last child so it is drawn on top of everything
            var overlay = Stretch("Detail", transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            overlay.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.82f); // dims and catches the closing tap
            overlay.gameObject.AddComponent<Button>().onClick.AddListener(() => _detail.SetActive(false));
            _detail = overlay.gameObject;

            var card = Stretch("Card", overlay, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            card.sizeDelta = new Vector2(760, 1060); // card ratio 63:88 at a bigger size
            card.anchoredPosition = new Vector2(0, 40);
            _detailImage = card.gameObject.AddComponent<RawImage>();
            _detailImage.raycastTarget = false;

            var label = Stretch("Name", overlay, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, Vector2.zero);
            label.sizeDelta = new Vector2(0, 90);
            label.anchoredPosition = new Vector2(0, 35);
            _detailLabel = label.gameObject.AddComponent<Text>();
            _detailLabel.font = font;
            _detailLabel.fontSize = 44;
            _detailLabel.fontStyle = FontStyle.Bold;
            _detailLabel.color = UiStyle.Text;
            _detailLabel.alignment = TextAnchor.MiddleCenter;
            _detailLabel.raycastTarget = false;
            _detail.SetActive(false);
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
