using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using MtgPaiGow.Core;

namespace MtgPaiGow.Client
{
    // The Wonder Pick screen: one row per pick with its 5 cards face up (NEU badge on the ones you do not own yet).
    // Tapping a row turns its cards over, shuffles them, and you tap one. The controller handles energy and the collection.
    public class WonderPickView : MonoBehaviour
    {
        private const float RowHeight = 330f, RowGap = 16f, CardW = 190f, CardH = 265f, CardGap = 10f;
        private const float NewBadgeScale = 0.55f;

        private readonly List<GameObject> _rows = new List<GameObject>();
        private readonly List<CardView> _cards = new List<CardView>(); // the cards of the tapped row
        private RectTransform _list;
        private Button _tapCatcher;
        private CardView _picked;
        private GameObject _chosenRow;
        private bool _tapped;

        public CardView Picked => _picked;

        // Builds one row per pick. canPick = false (no energy) shows the rows but ignores taps.
        public void Show(IReadOnlyList<Pack> picks, Collection collection, UiTheme theme, CardView prefab, Func<Rarity, Material> foilFor, bool canPick, Action<int> onRowTapped)
        {
            EnsureBuilt();
            if (_picked != null) Destroy(_picked.gameObject); // it was lifted out of its row, so the row's destroy would miss it
            _picked = null;
            foreach (var row in _rows) Destroy(row);
            _rows.Clear();
            _tapCatcher.gameObject.SetActive(false);

            var newCounts = new int[picks.Count];
            int best = 0;
            for (int i = 0; i < picks.Count; i++)
            {
                foreach (var card in picks[i].Cards) if (collection.CountOf(card.Id) == 0) newCounts[i]++;
                best = Mathf.Max(best, newCounts[i]);
            }
            for (int i = 0; i < picks.Count; i++)
                _rows.Add(BuildRow(i, picks[i], newCounts[i], newCounts[i] == best && best > 0, collection, theme, prefab, foilFor, canPick, onRowTapped));
        }

        // The tapped row stays and moves to the middle, the others fade out; then its cards turn over and are shuffled.
        public IEnumerator ShuffleRoutine(int rowIndex)
        {
            var chosen = _chosenRow = _rows[rowIndex];
            _cards.Clear();
            foreach (Transform child in chosen.transform)
            {
                var view = child.GetComponent<CardView>();
                if (view != null) _cards.Add(view);
            }
            foreach (var row in _rows) row.GetComponent<Button>().interactable = false;
            for (int i = 0; i < _rows.Count; i++)
                if (i != rowIndex) StartCoroutine(Fade(_rows[i].GetComponent<CanvasGroup>(), 0.25f));
            chosen.transform.Find("Count").gameObject.SetActive(false);
            yield return MoveRow((RectTransform)chosen.transform, 0.3f);

            foreach (var card in _cards) StartCoroutine(card.FlipBack());
            yield return new WaitForSeconds(0.4f);

            yield return Orbit();
        }

        // Waits until the player taps one of the (face-down) cards; the result is in Picked.
        public IEnumerator WaitForCard()
        {
            _picked = null;
            foreach (var card in _cards)
            {
                var button = card.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                var captured = card;
                button.onClick.AddListener(() => _picked = captured);
            }
            while (_picked == null) yield return null;
            foreach (var card in _cards) Destroy(card.GetComponent<Button>());
        }

        // The picked card leaves its row and grows to the middle of the screen while the row fades out.
        public IEnumerator EnlargePicked()
        {
            var rect = (RectTransform)_picked.transform;
            rect.SetParent(transform, true); // out of the row, so it does not fade with it
            var group = _chosenRow.GetComponent<CanvasGroup>();
            var root = (RectTransform)transform;
            var start = rect.anchoredPosition;
            var end = new Vector2(root.rect.width / 2f, root.rect.height / 2f);
            const float seconds = 0.4f, endScale = 3f;
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, t / seconds);
                rect.anchoredPosition = Vector2.Lerp(start, end, k);
                rect.localScale = Vector3.one * Mathf.Lerp(1f, endScale, k);
                group.alpha = 1f - k;
                yield return null;
            }
            rect.anchoredPosition = end;
            rect.localScale = Vector3.one * endScale;
            _chosenRow.SetActive(false);
        }

        // Taps anywhere on the screen (used after the card was revealed).
        public IEnumerator WaitForTap()
        {
            _tapped = false;
            _tapCatcher.gameObject.SetActive(true);
            _tapCatcher.transform.SetAsLastSibling(); // above the enlarged card, which would otherwise swallow the tap
            while (!_tapped) yield return null;
            _tapCatcher.gameObject.SetActive(false);
        }

        private void EnsureBuilt()
        {
            if (_list != null) return;
            var rect = (RectTransform)transform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(0, MainMenu.BarHeight);
            rect.offsetMax = new Vector2(0, -330); // below the header band

            _list = new GameObject("Rows", typeof(RectTransform)).GetComponent<RectTransform>();
            _list.SetParent(rect, false);
            _list.anchorMin = Vector2.zero; _list.anchorMax = Vector2.one;
            _list.offsetMin = _list.offsetMax = Vector2.zero;

            var catcher = new GameObject("TapCatcher", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            catcher.transform.SetParent(rect, false);
            var catcherRect = (RectTransform)catcher.transform;
            catcherRect.anchorMin = Vector2.zero; catcherRect.anchorMax = Vector2.one;
            catcherRect.offsetMin = catcherRect.offsetMax = Vector2.zero;
            catcher.GetComponent<Image>().color = Color.clear;
            _tapCatcher = catcher.GetComponent<Button>();
            _tapCatcher.transition = Selectable.Transition.None;
            _tapCatcher.onClick.AddListener(() => _tapped = true);
        }

        private GameObject BuildRow(int index, Pack pick, int newCount, bool isBest, Collection collection, UiTheme theme, CardView prefab, Func<Rarity, Material> foilFor, bool canPick, Action<int> onRowTapped)
        {
            var go = new GameObject("Pick " + (index + 1), typeof(RectTransform), typeof(CanvasRenderer), typeof(SmoothPanel), typeof(Button), typeof(CanvasGroup));
            go.transform.SetParent(_list, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(0, 1); rect.anchorMax = new Vector2(1, 1); rect.pivot = new Vector2(0.5f, 1);
            rect.offsetMin = new Vector2(30, 0); rect.offsetMax = new Vector2(-30, 0);
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, RowHeight);
            rect.anchoredPosition = new Vector2(0, -20 - index * (RowHeight + RowGap));

            var panel = go.GetComponent<SmoothPanel>();
            panel.material = theme.smoothPanel;
            panel.StyleGlass();
            var button = go.GetComponent<Button>();
            button.interactable = canPick;
            button.onClick.AddListener(() => onRowTapped(index));
            go.GetComponent<CanvasGroup>().alpha = canPick ? 1f : 0.55f;

            var label = new GameObject("Count", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            label.transform.SetParent(rect, false);
            var labelRect = (RectTransform)label.transform;
            labelRect.anchorMin = new Vector2(0, 1); labelRect.anchorMax = new Vector2(1, 1); labelRect.pivot = new Vector2(0, 1);
            labelRect.offsetMin = new Vector2(24, -50); labelRect.offsetMax = new Vector2(-24, -4);
            var text = label.GetComponent<Text>();
            text.font = theme.titleFont != null ? theme.titleFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 34;
            text.alignment = TextAnchor.MiddleLeft;
            text.raycastTarget = false;
            text.text = newCount == 0 ? "Keine neuen Karten" : newCount == 1 ? "1 neue Karte" : newCount + " neue Karten";
            text.color = isBest ? UiStyle.Accent : newCount == 0 ? UiStyle.TextDim : UiStyle.Text;

            // Row cards are children of the row, so a tap on a card also reaches the row's button.
            for (int c = 0; c < pick.Cards.Count; c++)
            {
                var view = Instantiate(prefab, rect);
                var cardRect = (RectTransform)view.transform;
                cardRect.anchorMin = cardRect.anchorMax = Vector2.zero;
                cardRect.pivot = new Vector2(0.5f, 0.5f);
                cardRect.sizeDelta = new Vector2(CardW, CardH);
                float startX = (rect.rect.width > 0 ? rect.rect.width : 1020f) / 2f - (5 * CardW + 4 * CardGap) / 2f + CardW / 2f;
                cardRect.anchoredPosition = new Vector2(startX + c * (CardW + CardGap), 12 + CardH / 2f);
                var card = pick.Cards[c];
                view.Show(card);
                view.SetFoil(foilFor(card.Rarity)); // before the face is shown, so it never has square corners
                view.ShowFace();
                if (collection.CountOf(card.Id) == 0) view.MarkNew(theme, NewBadgeScale);
                view.gameObject.name = "Card " + c;
            }
            return go;
        }

        private static IEnumerator Fade(CanvasGroup group, float seconds)
        {
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                group.alpha = 1f - t / seconds;
                yield return null;
            }
            group.gameObject.SetActive(false);
        }

        private IEnumerator MoveRow(RectTransform row, float seconds)
        {
            var start = row.anchoredPosition;
            var end = new Vector2(0, -(_list.rect.height - RowHeight) / 2f);
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                row.anchoredPosition = Vector2.Lerp(start, end, Mathf.SmoothStep(0, 1, t / seconds));
                yield return null;
            }
            row.anchoredPosition = end;
        }

        // One continuous movement, computed from the time every frame (no steps, so it stays smooth):
        // the cards gather on a ring, circle with an eased start and stop, and settle into the row in a random order.
        private IEnumerator Orbit()
        {
            int n = _cards.Count;
            var rects = new RectTransform[n];
            var start = new Vector2[n];
            var end = new Vector2[n];
            Vector2 center = Vector2.zero;
            for (int i = 0; i < n; i++)
            {
                rects[i] = (RectTransform)_cards[i].transform;
                start[i] = rects[i].anchoredPosition;
                center += start[i] / n;
            }
            var order = new List<int>();
            for (int i = 0; i < n; i++) order.Add(i);
            for (int i = n - 1; i > 0; i--) // Fisher-Yates: card i ends up where card order[i] was
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }
            for (int i = 0; i < n; i++) end[i] = start[order[i]];

            bool calm = GameSettings.ReduceMotion; // short and without circling
            float seconds = calm ? 0.6f : 2.4f, turns = calm ? 0f : 2f, radius = 250f;
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                float u = t / seconds;
                float angle = Mathf.SmoothStep(0, 1, u) * turns * 2f * Mathf.PI;
                float gather = Mathf.SmoothStep(0, 1, u / 0.2f);          // first 20 %: onto the ring
                float settle = Mathf.SmoothStep(0, 1, (u - 0.8f) / 0.2f); // last 20 %: into the row
                for (int i = 0; i < n; i++)
                {
                    float a = angle + i * 2f * Mathf.PI / n;
                    var ring = center + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * radius;
                    rects[i].anchoredPosition = Vector2.Lerp(Vector2.Lerp(start[i], ring, gather), end[i], settle);
                }
                yield return null;
            }
            for (int i = 0; i < n; i++) rects[i].anchoredPosition = end[i];
        }
    }
}
