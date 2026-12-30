using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using MtgPaiGow.Core;

namespace MtgPaiGow.Client
{
    /// <summary>
    /// The points shop of one set, laid out like Pocket's: balance on top, the missing cards in three columns, a cross to close.
    /// Only the rows in view exist, so hundreds of cards do not mean hundreds of pictures in memory.
    /// The arrows change the set. Usage: <c>ShopView.Open(canvas, theme, sets, 0, collection, card => Save());</c>
    /// </summary>
    public class ShopView : MonoBehaviour
    {
        private const int Columns = 3;
        private const float CardW = 300f, CardH = 419f, ColumnStep = 345f, RowHeight = 640f;

        private UiTheme _theme;
        private IReadOnlyList<(string code, string name)> _sets;
        private Func<string, Task<(List<Card> booster, List<Card> special)>> _cards;
        private int _index;
        private TMP_Text _setName;
        private string _set;
        private IReadOnlyList<Card> _booster, _special, _shown;
        private Collection _collection;
        private Action<Card> _bought;
        private bool _showSpecial;
        private int _balance;
        private TMP_Text _points;
        private ScrollRect _scroll;
        private RectTransform _content, _viewport;
        private readonly Image[] _tabs = new Image[2];
        private readonly Dictionary<int, GameObject> _cells = new Dictionary<int, GameObject>(); // by index in _shown
        private readonly List<int> _gone = new List<int>();

        public static void Open(Transform canvas, UiTheme theme,
                                IReadOnlyList<(string code, string name)> sets, int start,
                                Func<string, Task<(List<Card> booster, List<Card> special)>> cards,
                                Collection collection, Action<Card> bought)
        {
            var go = new GameObject("Shop", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(ShopView));
            go.transform.SetParent(canvas, false);
            var view = go.GetComponent<ShopView>();
            view._theme = theme;
            view._sets = sets;
            view._cards = cards;
            view._index = start;
            view._collection = collection;
            view._bought = bought;
            view.Build();
            view.Turn(0);
        }

        private async void Turn(int step)
        {
            _index = (_index + step + _sets.Count) % _sets.Count;
            int index = _index;
            var set = _sets[index];
            _set = set.code;
            _setName.text = set.name;
            _content.anchoredPosition = Vector2.zero;
            _booster = _special = new List<Card>(); // empty while a set is loading
            Rebuild();
            var cards = await _cards(set.code);
            if (this == null || index != _index) return; // closed or turned on meanwhile
            (_booster, _special) = cards;
            Rebuild();
        }

        private void Build()
        {
            var rect = (RectTransform)transform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            GetComponent<Image>().color = UiStyle.Surface; // covers the pack screen, also the bars

            var title = MainMenu.AddText("Title", rect, UiStyle.H1, UiStyle.Text, new Vector2(0.5f, 1f), new Vector2(900, 100), _theme.titleFont);
            title.rectTransform.anchoredPosition = new Vector2(0, -110);
            LocalizedText.Bind(title, () => Loc.Get("shop.title"));
            _points = MainMenu.AddText("Points", rect, UiStyle.H2, UiStyle.Accent, new Vector2(0.5f, 1f), new Vector2(900, 70));
            _points.rectTransform.anchoredPosition = new Vector2(0, -300);

            _setName = MainMenu.AddText("Set", rect, UiStyle.H2, UiStyle.Text, new Vector2(0.5f, 1f), new Vector2(700, 80), _theme.titleFont);
            _setName.rectTransform.anchoredPosition = new Vector2(0, -215);
            _setName.enableAutoSizing = true; _setName.fontSizeMin = 24; _setName.fontSizeMax = UiStyle.H2;
            foreach (int step in new[] { -1, 1 })
            {
                var arrow = MainMenu.AddButton(step < 0 ? "Previous" : "Next", rect, _theme, new Vector2(UiStyle.MinTouch, UiStyle.MinTouch), new Vector2(0.5f, 1f));
                ((RectTransform)arrow.transform).anchoredPosition = new Vector2(step * 440, -215);
                var sign = MainMenu.AddText("Label", (RectTransform)arrow.transform, UiStyle.H1, UiStyle.AccentText, new Vector2(0.5f, 0.5f), new Vector2(100, 100), _theme.titleFont);
                sign.text = step < 0 ? "<" : ">";
                arrow.onClick.AddListener(() => Turn(step));
            }

            for (int i = 0; i < _tabs.Length; i++)
            {
                bool special = i == 1;
                var tab = Block(special ? "Special" : "Booster", rect, new Vector2(0.5f, 1f), new Vector2(440, UiStyle.MinTouch));
                tab.anchoredPosition = new Vector2(special ? 230 : -230, -410);
                _tabs[i] = tab.gameObject.AddComponent<Image>();
                _tabs[i].material = _theme.badgePill;
                tab.gameObject.AddComponent<Button>().onClick.AddListener(() =>
                {
                    _showSpecial = special;
                    _content.anchoredPosition = Vector2.zero;
                    Rebuild();
                });
                var label = MainMenu.AddText("Label", tab, UiStyle.Body, UiStyle.Text, new Vector2(0.5f, 0.5f), new Vector2(400, 80), _theme.titleFont);
                label.raycastTarget = false;
                LocalizedText.Bind(label, () => Loc.Get(special ? "shop.special" : "shop.booster"));
            }

            _viewport = Block("Viewport", rect, Vector2.zero, Vector2.zero);
            _viewport.anchorMax = Vector2.one;
            _viewport.offsetMin = new Vector2(0, 200); _viewport.offsetMax = new Vector2(0, -485);
            _viewport.gameObject.AddComponent<Image>().color = Color.clear; // something to hit, so drags are received
            _viewport.gameObject.AddComponent<RectMask2D>();
            _content = Block("Content", _viewport, new Vector2(0, 1), Vector2.zero);
            _content.anchorMax = Vector2.one;
            _content.pivot = new Vector2(0.5f, 1f);
            _scroll = _viewport.gameObject.AddComponent<ScrollRect>();
            _scroll.viewport = _viewport;
            _scroll.content = _content;
            _scroll.horizontal = false;
            _scroll.scrollSensitivity = 40f;
            _scroll.onValueChanged.AddListener(_ => Sync());

            var close = MainMenu.AddButton("Close", rect, _theme, new Vector2(UiStyle.MinTouch, UiStyle.MinTouch), new Vector2(0.5f, 0f));
            ((RectTransform)close.transform).anchoredPosition = new Vector2(0, 100);
            var cross = MainMenu.AddText("Label", (RectTransform)close.transform, UiStyle.H1, UiStyle.AccentText, new Vector2(0.5f, 0.5f), new Vector2(100, 100), _theme.titleFont);
            cross.text = "X";
            close.onClick.AddListener(() => Destroy(gameObject));
        }

        // New list and balance: at the start, after a tab switch and after a purchase.
        private void Rebuild()
        {
            _balance = PointShop.Balance(_collection, _set, _booster.Concat(_special));
            _points.text = Loc.Get("shop.have", _balance);
            _shown = (_showSpecial ? _special : _booster).Where(c => _collection.CountOf(c.Id) == 0).ToList();
            for (int i = 0; i < _tabs.Length; i++) _tabs[i].color = (i == 1) == _showSpecial ? UiStyle.SurfaceRaised : UiStyle.Secondary;
            foreach (var cell in _cells.Values) Destroy(cell);
            _cells.Clear();
            _content.sizeDelta = new Vector2(0, (_shown.Count + Columns - 1) / Columns * RowHeight);
            Canvas.ForceUpdateCanvases(); // the viewport needs its height before the first Sync
            Sync();
        }

        // Creates the cells of the rows in view (and one around them) and drops the others with their pictures.
        private void Sync()
        {
            float top = Mathf.Max(0f, _content.anchoredPosition.y);
            int first = Mathf.Max(0, Mathf.FloorToInt(top / RowHeight) - 1) * Columns;
            int end = Mathf.Min(_shown.Count, (Mathf.CeilToInt((top + _viewport.rect.height) / RowHeight) + 1) * Columns);

            _gone.Clear();
            foreach (var index in _cells.Keys) if (index < first || index >= end) _gone.Add(index);
            foreach (var index in _gone) { Destroy(_cells[index]); _cells.Remove(index); }
            for (int i = first; i < end; i++) if (!_cells.ContainsKey(i)) _cells[i] = BuildCell(i);
        }

        private GameObject BuildCell(int index)
        {
            var card = _shown[index];
            int price = PointShop.Price(card.Rarity, _showSpecial);
            var cell = Block(card.Name, _content, new Vector2(0.5f, 1f), new Vector2(CardW, RowHeight - 20f));
            cell.anchoredPosition = new Vector2((index % Columns - 1) * ColumnStep, -(index / Columns * RowHeight + RowHeight / 2f));
            cell.gameObject.AddComponent<Image>().color = Color.clear; // the whole slot takes the tap; drags still scroll
            cell.gameObject.AddComponent<Button>().onClick.AddListener(() => Offer(card, price));

            var picture = CollectionCell.Create(cell, card, 1, _theme, false);
            picture.GetComponent<Image>().raycastTarget = false;
            var pictureRect = (RectTransform)picture.transform;
            pictureRect.anchorMin = pictureRect.anchorMax = new Vector2(0.5f, 1f);
            pictureRect.sizeDelta = new Vector2(CardW, CardH);
            pictureRect.anchoredPosition = new Vector2(0, -CardH / 2f - 20f);

            if (_balance >= price)
            {
                var badge = Block("Affordable", cell, new Vector2(0.5f, 1f), new Vector2(220, 56));
                badge.anchoredPosition = new Vector2(-40, -20);
                var pill = badge.gameObject.AddComponent<Image>();
                pill.material = _theme.badgePill;
                pill.color = UiStyle.Accent;
                pill.raycastTarget = false;
                Label(badge, Loc.Get("shop.affordable"), 28, UiStyle.AccentText, new Vector2(200, 50));
            }
            var name = Block("Name", cell, new Vector2(0.5f, 1f), new Vector2(CardW, 80));
            name.anchoredPosition = new Vector2(0, -CardH - 65f);
            Label(name, card.Name, 30, UiStyle.Text, new Vector2(CardW, 80));
            var tag = Block("Price", cell, new Vector2(0.5f, 1f), new Vector2(CardW, 70));
            tag.anchoredPosition = new Vector2(0, -CardH - 150f);
            var tagImage = tag.gameObject.AddComponent<Image>();
            tagImage.material = _theme.badgePill;
            tagImage.color = UiStyle.Secondary;
            tagImage.raycastTarget = false;
            Label(tag, Loc.Get("shop.points", price), 34, UiStyle.Accent, new Vector2(CardW - 20, 60));
            return cell.gameObject;
        }

        private void Offer(Card card, int price) =>
            ShopOverlay.Show(transform, _theme, card, price, _balance, () =>
            {
                if (!PointShop.TryBuy(_collection, _set, _booster.Concat(_special), card, _showSpecial)) return;
                _bought(card);
                Rebuild(); // the card leaves the list, the scroll position stays
            });

        private static void Label(RectTransform parent, string content, int size, Color color, Vector2 box)
        {
            var text = MainMenu.AddText("Label", parent, size, color, new Vector2(0.5f, 0.5f), box);
            text.raycastTarget = false;
            text.text = content;
        }

        private static RectTransform Block(string name, Transform parent, Vector2 anchor, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.sizeDelta = size;
            return rect;
        }
    }
}
