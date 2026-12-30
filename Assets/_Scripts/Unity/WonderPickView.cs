using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using MtgPaiGow.Core;

namespace MtgPaiGow.Client
{
    // The Wonder Pick screen: one row per pick with its 5 cards face up (NEU badge on the ones you do not own yet).
    // Tapping a row shows its cards big, turns them over, shuffles them, and you tap one. The controller handles energy and the collection.
    public class WonderPickView : MonoBehaviour
    {
        private const float RowHeight = 650f, RowGap = 16f, CardW = 200f, CardH = 279f, CardStep = 222f, CardRowGap = 12f; // a row holds its cards as 3 + 2, like the big layout
        private const float NewBadgeScale = 0.6f;
        private const float BigScale = 1.475f, BigSpacing = 330f, BigRowOffset = 220f; // the 3 + 2 layout of the tapped pick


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
            foreach (var card in _cards) if (card != null) Destroy(card.gameObject); // lifted out of their row, so the row's destroy misses them
            _cards.Clear();
            _picked = null;
            foreach (var row in _rows) Destroy(row);
            _rows.Clear();
            _tapCatcher.gameObject.SetActive(false);
            _list.sizeDelta = new Vector2(0, 20 + picks.Count * (RowHeight + RowGap));
            _list.anchoredPosition = Vector2.zero; // scrolled back to the top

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

        // The tapped pick: the other rows fade out, its cards leave the row and move to a big 3 + 2 layout, still face up.
        public IEnumerator PresentRoutine(int rowIndex)
        {
            _chosenRow = _rows[rowIndex];
            _cards.Clear();
            foreach (Transform child in _chosenRow.transform)
            {
                var view = child.GetComponent<CardView>();
                if (view != null) _cards.Add(view);
            }
            foreach (var row in _rows)
            {
                row.GetComponent<Button>().interactable = false;
                StartCoroutine(Fade(row.GetComponent<CanvasGroup>(), 0.3f));
            }
            foreach (var card in _cards)
            {
                card.transform.SetParent(transform, true); // out of the row, so the fade does not touch them
                card.gameObject.AddComponent<CanvasGroup>(); // for fading the other four after the pick
            }

            int n = _cards.Count;
            var rects = new RectTransform[n];
            var from = new Vector2[n];
            for (int i = 0; i < n; i++) { rects[i] = (RectTransform)_cards[i].transform; from[i] = rects[i].anchoredPosition; }
            const float seconds = 0.45f;
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, t / seconds);
                for (int i = 0; i < n; i++)
                {
                    rects[i].anchoredPosition = Vector2.Lerp(from[i], Slot(i), k);
                    rects[i].localScale = Vector3.one * Mathf.Lerp(1f, BigScale, k);
                }
                yield return null;
            }
            for (int i = 0; i < n; i++) { rects[i].anchoredPosition = Slot(i); rects[i].localScale = Vector3.one * BigScale; }
        }

        // Turns the cards face-down and shuffles them (after PresentRoutine).
        public IEnumerator ShuffleRoutine()
        {
            foreach (var card in _cards) StartCoroutine(card.FlipBack());
            yield return new WaitForSeconds(0.4f);
            yield return Orbit();
        }

        // 3 cards on top, 2 below, around the middle of the screen.
        private Vector2 Slot(int i)
        {
            var root = (RectTransform)transform;
            float cx = root.rect.width / 2f, cy = root.rect.height / 2f;
            return i < 3 ? new Vector2(cx + (i - 1) * BigSpacing, cy + BigRowOffset)
                         : new Vector2(cx + (i - 3.5f) * BigSpacing, cy - BigRowOffset);
        }

        // Waits until the player taps one of the (face-down) cards; the result is in Picked.
        public IEnumerator WaitForCard()
        {
            _picked = null;
            foreach (var card in _cards)
            {
                // The card art does not catch clicks (its images are not raycast targets), so the button gets an invisible hit area.
                card.gameObject.AddComponent<Image>().color = Color.clear;
                var button = card.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                var captured = card;
                button.onClick.AddListener(() => _picked = captured);
            }
            while (_picked == null) yield return null;
            foreach (var card in _cards)
            {
                Destroy(card.GetComponent<Button>());
                Destroy(card.GetComponent<Image>()); // the invisible hit area
            }
        }

        // The picked card grows to the middle of the screen while the other four fade out.
        public IEnumerator EnlargePicked()
        {
            var rect = (RectTransform)_picked.transform;
            rect.SetAsLastSibling();
            var root = (RectTransform)transform;
            var start = rect.anchoredPosition;
            float startScale = rect.localScale.x;
            var end = new Vector2(root.rect.width / 2f, root.rect.height / 2f);
            const float seconds = 0.4f, endScale = 3f; // 200 px * 3 = 600 px wide, like a card in the pack reveal
            const float badgeOnScreen = 1.15f;          // the NEU pill is that big on a 600 px card there
            float badgeStart = NewBadgeScale * startScale;
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, t / seconds);
                rect.anchoredPosition = Vector2.Lerp(start, end, k);
                rect.localScale = Vector3.one * Mathf.Lerp(startScale, endScale, k);
                _picked.SetNewBadgeScale(Mathf.Lerp(badgeStart, badgeOnScreen, k) / rect.localScale.x); // the pill's own scale is relative to the card
                foreach (var card in _cards) if (card != _picked) card.GetComponent<CanvasGroup>().alpha = 1f - k;
                yield return null;
            }
            rect.anchoredPosition = end;
            rect.localScale = Vector3.one * endScale;
            _picked.SetNewBadgeScale(badgeOnScreen / endScale);
            foreach (var card in _cards) if (card != _picked) card.gameObject.SetActive(false);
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

            // The picks are taller than the screen allows for all four, so the list scrolls (drag up and down).
            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(RectMask2D), typeof(ScrollRect));
            viewport.transform.SetParent(rect, false);
            var viewportRect = (RectTransform)viewport.transform;
            viewportRect.anchorMin = Vector2.zero; viewportRect.anchorMax = Vector2.one;
            viewportRect.offsetMin = viewportRect.offsetMax = Vector2.zero;
            viewport.GetComponent<Image>().color = Color.clear; // catches drags in the gaps between the picks

            _list = new GameObject("Rows", typeof(RectTransform)).GetComponent<RectTransform>();
            _list.SetParent(viewportRect, false);
            _list.anchorMin = new Vector2(0, 1); _list.anchorMax = new Vector2(1, 1); _list.pivot = new Vector2(0.5f, 1);
            _list.offsetMin = _list.offsetMax = Vector2.zero;

            var scroll = viewport.GetComponent<ScrollRect>();
            scroll.content = _list;
            scroll.viewport = viewportRect;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 60f;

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

            var label = new GameObject("Count", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            label.transform.SetParent(rect, false);
            var labelRect = (RectTransform)label.transform;
            labelRect.anchorMin = new Vector2(0, 1); labelRect.anchorMax = new Vector2(1, 1); labelRect.pivot = new Vector2(0, 1);
            labelRect.offsetMin = new Vector2(24, -50); labelRect.offsetMax = new Vector2(-24, -4);
            var text = label.GetComponent<TextMeshProUGUI>();
            UiStyle.StyleText(text, theme.titleFont, UiStyle.Caption, UiStyle.Text, TextAlignmentOptions.Left);
            LocalizedText.Bind(text, () => (pick.IsPromo ? Loc.Get("wonder.promo") + " · " : "")
                + (newCount == 0 ? Loc.Get("wonder.noNew") : newCount == 1 ? Loc.Get("wonder.oneNew") : Loc.Get("wonder.manyNew", newCount)));
            text.color = isBest || pick.IsPromo ? UiStyle.Accent : newCount == 0 ? UiStyle.TextDim : UiStyle.Text;
            if (pick.IsPromo) panel.Style(UiStyle.SurfaceRaised, UiStyle.Surface, UiStyle.Accent, UiStyle.CornerRadius, 4f, 20f, 0.4f); // gold rim

            // what the pick costs, right-aligned in the same line as the header text
            var cost = new GameObject("Cost", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            cost.transform.SetParent(rect, false);
            var costRect = (RectTransform)cost.transform;
            costRect.anchorMin = new Vector2(0, 1); costRect.anchorMax = new Vector2(1, 1); costRect.pivot = new Vector2(1, 1);
            costRect.offsetMin = new Vector2(24, -50); costRect.offsetMax = new Vector2(-24, -4);
            var costText = cost.GetComponent<TextMeshProUGUI>();
            UiStyle.StyleText(costText, theme.titleFont, UiStyle.Caption, UiStyle.TextDim, TextAlignmentOptions.Right);
            LocalizedText.Bind(costText, () => Loc.Get("wonder.cost"));

            // Row cards are children of the row, so a tap on a card also reaches the row's button.
            for (int c = 0; c < pick.Cards.Count; c++)
            {
                var view = Instantiate(prefab, rect);
                var cardRect = (RectTransform)view.transform;
                cardRect.anchorMin = cardRect.anchorMax = Vector2.zero;
                cardRect.pivot = new Vector2(0.5f, 0.5f);
                cardRect.sizeDelta = new Vector2(CardW, CardH);
                // 3 cards on top, 2 below (anchors are at the row's bottom left, so y counts from the bottom)
                float midX = (rect.rect.width > 0 ? rect.rect.width : 1020f) / 2f;
                float bottomY = 20 + CardH / 2f;
                cardRect.anchoredPosition = c < 3 ? new Vector2(midX + (c - 1) * CardStep, bottomY + CardH + CardRowGap)
                                                  : new Vector2(midX + (c - 3.5f) * CardStep, bottomY);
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
            float seconds = calm ? 0.6f : 2.4f, turns = calm ? 0f : 2f, radiusX = 300f, radiusY = 190f;
            int first = int.MaxValue;
            foreach (var rect in rects) first = Mathf.Min(first, rect.GetSiblingIndex());
            var near = new float[n];
            var byDepth = new int[n];
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                float u = t / seconds;
                float angle = Mathf.SmoothStep(0, 1, u) * turns * 2f * Mathf.PI;
                float gather = Mathf.SmoothStep(0, 1, u / 0.2f);          // first 20 %: onto the ring
                float settle = Mathf.SmoothStep(0, 1, (u - 0.8f) / 0.2f); // last 20 %: into the row
                float fx = calm ? 0f : gather * (1f - settle);            // strength of the 3D look: zero at the start and the end
                float breathe = 1f + 0.22f * Mathf.Sin(u * 4f * Mathf.PI); // the ring swells and shrinks twice, so it is a swirl and not a rigid ring
                for (int i = 0; i < n; i++)
                {
                    float a = angle + i * 2f * Mathf.PI / n;
                    // An ellipse looks like a ring lying tilted in space: the top is far away, the bottom is near.
                    var ring = center + new Vector2(Mathf.Sin(a) * radiusX, Mathf.Cos(a) * radiusY) * breathe;
                    rects[i].anchoredPosition = Vector2.Lerp(Vector2.Lerp(start[i], ring, gather), end[i], settle);

                    near[i] = -Mathf.Cos(a);
                    float size = BigScale * (1f + fx * 0.2f * near[i]); // near cards are bigger
                    float squeeze = 1f - fx * 0.3f * (1f - Mathf.Abs(Mathf.Cos(a * 1.5f + i * 2.1f))); // a card turning edge-on a little
                    rects[i].localScale = new Vector3(size * squeeze, size, 1f);

                    // Each card also swings like a loose card, plus a fixed slant.
                    float tilt = fx * (Mathf.Sin(a + i * 1.7f) * 18f + (i - 2) * 5f);
                    rects[i].localRotation = Quaternion.Euler(0f, 0f, tilt);
                    byDepth[i] = i;
                }
                // Near cards are drawn on top of far ones: later sibling = drawn later.
                System.Array.Sort(byDepth, (x, y) => near[x].CompareTo(near[y]));
                for (int r = 0; r < n; r++) rects[byDepth[r]].SetSiblingIndex(first + r);
                yield return null;
            }
            for (int i = 0; i < n; i++)
            {
                rects[i].anchoredPosition = end[i];
                rects[i].localRotation = Quaternion.identity;
                rects[i].localScale = Vector3.one * BigScale;
            }
        }
    }
}
