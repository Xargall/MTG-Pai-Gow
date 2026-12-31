using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using MtgPaiGow.Core;

namespace MtgPaiGow.Client
{
    // The collection screen: a scrollable grid with every card of the set, owned ones with image and count.
    // The scroll area is built in code: ScrollRect (does the dragging) > Viewport (RectMask2D clips) > Content (the grid).
    public class CollectionView : MonoBehaviour
    {
        private static readonly string[] FilterNames = { "All", "Common", "Uncommon", "Rare", "Mythic" }; // object names; index 0 = all, else rarity + 1
        private static string FilterText(int filter) => filter == 0 ? Loc.Get("collection.all") : Loc.RarityName((Rarity)(filter - 1));

        /// <summary>Key of the section with the owned tokens of all sets.</summary>
        public const string TokensKey = "#tokens";

        private TMP_Text _header;
        private RectTransform _progressFill;
        private Image _progressFillImage;
        private readonly Image[] _chipImages = new Image[FilterNames.Length];
        private readonly TMP_Text[] _chipTexts = new TMP_Text[FilterNames.Length];
        private readonly Image[] _chipIcons = new Image[FilterNames.Length]; // null for "All"
        private readonly RectTransform[] _chipRects = new RectTransform[FilterNames.Length];  // the 120 px hit areas
        private readonly RectTransform[] _pillRects = new RectTransform[FilterNames.Length];  // the visible pills
        private const float ChipIcon = 36f;
        private int _filter; // index into FilterNames
        private const float SectionHeaderHeight = 190f;
        private readonly HashSet<string> _expanded = new HashSet<string>(); // the sets that are folded open (kept while the screen is closed)
        private Func<List<(string key, string name, bool special, List<Card> cards)>> _source;
        private List<(string key, string name, bool special, List<Card> cards)> _sections;
        private Func<string, Task<bool>> _load; // loads what a section still lacks; true if that changed anything
        private Collection _collection;
        private UiTheme _theme;
        private ICollection<string> _newIds;
        private ScrollRect _scroll;
        private RectTransform _content;
        private GameObject _detail;
        private Func<Rarity, Material> _foilFor;
        private RawImage _detailImage;
        private TMP_Text _detailLabel, _detailInfo, _useLabel;
        private Button _use;            // "use in battle", only for a token with more than one owned picture
        private Card _shownCard;

        public void Show(Func<List<(string key, string name, bool special, List<Card> cards)>> sections, Collection collection, UiTheme theme, Func<Rarity, Material> foilFor, ICollection<string> newIds, Func<string, Task<bool>> load)
        {
            _foilFor = foilFor;
            _source = sections;
            _load = load;
            _collection = collection;
            _theme = theme;
            _newIds = newIds;
            _filter = 0; // a fresh visit starts unfiltered
            if (_content == null) Build();

            Refresh();
            _detail.SetActive(false);
            gameObject.SetActive(true);
        }

        private void OnEnable() => Loc.LanguageChanged += OnLanguageChanged;
        private void OnDisable()
        {
            Loc.LanguageChanged -= OnLanguageChanged;
            if (_detail != null) _detail.SetActive(false); // the overlay lives on the canvas, it must not outlive this screen
        }

        // shortcut: the whole grid is rebuilt (scroll position resets), fine for a rare language switch; refresh only the texts if it ever annoys.
        private void OnLanguageChanged() { if (_content != null) Refresh(); }

        // Rebuilds the grid for the current filter and updates the header, the progress bar and the chips.
        private void Refresh()
        {
            foreach (Transform child in _content)
            {
                child.gameObject.SetActive(false); // Destroy waits for the frame's end, the layout must not count them
                Destroy(child.gameObject); // frees the textures of the last view
            }

            // One section per set and one for its special cards; each can be folded open and shut like in Pokémon TCG Pocket.
            _sections = _source();
            if (_expanded.Count == 0 && _sections.Count > 0) _expanded.Add(_sections[0].key); // the first set starts open

            var shown = new List<Card>(); // the header counts what packs hold; special cards only count in their own section
            int owned = 0;
            foreach (var section in _sections)
            {
                var cards = section.cards.Where(c => _filter == 0 || (int)c.Rarity == _filter - 1).ToList();
                int ownedHere = cards.Count(c => _collection.CountOf(c.Id) > 0);
                if (!section.special)
                {
                    owned += ownedHere;
                    shown.AddRange(cards);
                }
                // the rarity row counts the whole section, whatever the filter hides
                var (ownedBy, totalBy) = _collection.CountByRarity(section.cards);
                BuildSection(section.key, section.name, section.special, cards, ownedHere, ownedBy, totalBy);
            }

            _header.text = _filter == 0
                ? Loc.Get("collection.header", owned, shown.Count,
                    _sections.Where(s => s.key != TokensKey).SelectMany(s => s.cards).Sum(c => _collection.CountOf(c.Id))) // not TotalCount: that has the tokens too
                : Loc.Get("collection.headerFiltered", owned, shown.Count, FilterText(_filter));
            _progressFill.anchorMax = new Vector2(shown.Count == 0 ? 0f : (float)owned / shown.Count, 1f);
            _progressFillImage.color = _filter == 0 ? UiStyle.Accent : UiStyle.RarityColor((Rarity)(_filter - 1));

            for (int i = 0; i < FilterNames.Length; i++)
            {
                // Only the chosen rarity shows its name; the others are just their shape, so all five chips fit at a readable text size.
                bool open = i == 0 || i == _filter;
                float width = i == 0 ? 130f : open ? 310f : 120f;
                _chipRects[i].sizeDelta = new Vector2(width, UiStyle.MinTouch);
                _pillRects[i].sizeDelta = new Vector2(width, 75);
                _chipTexts[i].enabled = open;
                if (_chipIcons[i] != null) ((RectTransform)_chipIcons[i].transform).anchoredPosition = new Vector2(open ? 20f : (width - ChipIcon) / 2f, 0f);
                _chipTexts[i].text = FilterText(i);
                _chipImages[i].color = i == _filter ? UiStyle.Accent : UiStyle.Secondary;
                _chipTexts[i].color = i == _filter ? UiStyle.AccentText : UiStyle.Text;
                if (_chipIcons[i] != null) // rarity colour on the dark pill; on the gold pill the dark text colour, gold on gold would vanish
                    _chipIcons[i].color = i == _filter ? UiStyle.AccentText : Color.Lerp(UiStyle.RarityColor((Rarity)(i - 1)), Color.white, 0.55f); // 0.55: every shape reaches 3.8:1 or more on the pill (common alone was 2.8:1 at 0.35)
            }
            LayoutRebuilder.MarkLayoutForRebuild((RectTransform)_chipRects[0].parent); // the chips changed width
            _scroll.verticalNormalizedPosition = 1f; // back to the top
        }

        // The header of one set (name, rarity counts, "Complete!") and under it the grid of its cards. The cards of a closed set are not
        // even created, so a long collection stays cheap; opening the set builds them.
        private void BuildSection(string code, string name, bool category, List<Card> cards, int owned, int[] ownedBy, int[] totalBy)
        {
            var section = Stretch("Set " + code, _content, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var sectionLayout = section.gameObject.AddComponent<VerticalLayoutGroup>();
            sectionLayout.childControlWidth = sectionLayout.childControlHeight = true;
            sectionLayout.childForceExpandWidth = true;
            sectionLayout.childForceExpandHeight = false;

            var header = Stretch("Header", section, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            header.gameObject.AddComponent<LayoutElement>().preferredHeight = SectionHeaderHeight;
            header.gameObject.AddComponent<Image>().color = Color.clear; // the whole band takes the tap
            var button = header.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;

            var panelRect = Stretch("Panel", header, Vector2.zero, Vector2.one, new Vector2(30, 8), new Vector2(-30, -8));
            var panel = panelRect.gameObject.AddComponent<SmoothPanel>();
            panel.material = _theme.smoothPanel;
            panel.StyleGlass();
            panel.raycastTarget = false;

            var title = Stretch("Name", panelRect, new Vector2(0, 0.52f), new Vector2(1, 1), new Vector2(230, 0), new Vector2(-230, -10));
            var titleText = title.gameObject.AddComponent<TextMeshProUGUI>();
            UiStyle.StyleText(titleText, _theme.titleFont, 40, UiStyle.Text, TextAlignmentOptions.Center, bold: true, minSize: 22); // long names shrink instead of running into the pills
            titleText.raycastTarget = false;
            titleText.text = name;

            // a category only lists what is owned, so it has no total and is never complete
            bool complete = !category && cards.Count > 0 && owned == cards.Count;
            var count = Stretch("Count", panelRect, new Vector2(0, 0.52f), new Vector2(1, 1), new Vector2(34, 0), new Vector2(-230, -10));
            var countText = count.gameObject.AddComponent<TextMeshProUGUI>();
            UiStyle.StyleText(countText, null, 36, complete ? UiStyle.Accent : UiStyle.Text, TextAlignmentOptions.Left, bold: true);
            countText.raycastTarget = false;
            countText.text = complete ? Loc.Get("collection.complete") : category ? owned.ToString() : owned + "/" + cards.Count;

            var fold = Stretch("Fold", panelRect, new Vector2(1, 0.52f), new Vector2(1, 1), new Vector2(-70, 0), new Vector2(-14, -10));
            var foldText = fold.gameObject.AddComponent<TextMeshProUGUI>();
            UiStyle.StyleText(foldText, null, 48, UiStyle.TextDim, TextAlignmentOptions.Center, bold: true);
            foldText.raycastTarget = false;

            // one pill per rarity: its shape (as on the filter chips) and how many different cards of it are owned; gold when complete
            for (int i = 0; i < totalBy.Length; i++)
            {
                float left = i / (float)totalBy.Length, right = (i + 1) / (float)totalBy.Length;
                var slot = Stretch("Rarity " + FilterNames[i + 1], panelRect, new Vector2(left, 0.09f), new Vector2(right, 0.52f),
                    new Vector2(i == 0 ? 24 : 8, 0), new Vector2(i == totalBy.Length - 1 ? -24 : -8, 0));
                var pill = slot.gameObject.AddComponent<SmoothPanel>();
                pill.material = _theme.smoothPanel;
                pill.StyleGlass();
                pill.raycastTarget = false;
                bool all = !category && totalBy[i] > 0 && ownedBy[i] == totalBy[i];
                if (_theme.iconRarity != null && _theme.iconRarity.Length > i)
                {
                    var iconRect = Stretch("Icon", slot, new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero);
                    iconRect.sizeDelta = new Vector2(ChipIcon, ChipIcon);
                    iconRect.anchoredPosition = new Vector2(40, 0);
                    var icon = iconRect.gameObject.AddComponent<Image>();
                    icon.sprite = _theme.iconRarity[i];
                    icon.color = Color.Lerp(UiStyle.RarityColor((Rarity)i), Color.white, 0.55f); // same tint as on the chips
                    icon.preserveAspect = true;
                    icon.raycastTarget = false;
                }
                var number = Stretch("Number", slot, Vector2.zero, Vector2.one, new Vector2(64, 0), new Vector2(-16, 0));
                var numberText = number.gameObject.AddComponent<TextMeshProUGUI>();
                UiStyle.StyleText(numberText, null, 34, all ? UiStyle.Accent : UiStyle.Text, TextAlignmentOptions.Center, bold: true, minSize: 22);
                numberText.raycastTarget = false;
                numberText.text = category ? ownedBy[i].ToString() : ownedBy[i] + "/" + totalBy[i];
            }

            var grid = Stretch("Cards", section, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var layout = grid.gameObject.AddComponent<GridLayoutGroup>();
            layout.cellSize = new Vector2(320, 447); // card ratio 63:88
            layout.spacing = new Vector2(15, 15);
            layout.padding = new RectOffset(20, 20, 10, 20);
            layout.childAlignment = TextAnchor.UpperCenter; // centred, the rows are a bit narrower than the screen
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = 3;

            bool built = false;
            void Apply()
            {
                bool open = _expanded.Contains(code);
                foldText.text = open ? "−" : "+";
                grid.gameObject.SetActive(open);
                if (open && !built)
                {
                    built = true;
                    // only indexed so far (no names, no pictures): load the set, which rebuilds the view
                    if (cards.Any(c => c.Name.Length == 0)) { LoadThenRebuild(code); return; }
                    // owned cards first (in set order), then the ones still missing
                    foreach (var card in cards)
                    {
                        int n = _collection.CountOf(card.Id);
                        if (n > 0) CollectionCell.Create(grid, card, n, _theme, _newIds.Contains(card.Id)).Tapped += ShowDetail;
                    }
                    foreach (var card in cards) if (_collection.CountOf(card.Id) == 0) CollectionCell.Create(grid, card, 0, _theme, false);
                }
            }
            button.onClick.AddListener(() =>
            {
                if (!_expanded.Remove(code)) _expanded.Add(code);
                Apply();
                LayoutRebuilder.MarkLayoutForRebuild(_content);
            });
            Apply();
        }

        // An opened section with cards of a set that is only indexed has no names or pictures yet: load it and rebuild in place.
        private async void LoadThenRebuild(string key)
        {
            if (!await _load(key) || this == null) return;
            float y = _content.anchoredPosition.y;
            Refresh();
            Canvas.ForceUpdateCanvases();
            _content.anchoredPosition = new Vector2(_content.anchoredPosition.x, y);
        }

        private void SetFilter(int filter)
        {
            if (filter == _filter) return;
            _filter = filter;
            Refresh();
        }

        // A tapped card shown big over a dimmed screen; a tap anywhere closes it. The texture belongs to the cell, so it is only shown here.
        private void ShowDetail(Card card, int count, Texture texture)
        {
            _detailImage.texture = texture;
            _shownCard = card;
            RefreshUse();
            _detailImage.material = _foilFor(card.Rarity); // holographic for rare and mythic, rounded plain otherwise
            _detailLabel.text = card.Name;
            var rarity = Loc.RarityName(card.Rarity);
            _detailInfo.text = count > 1 ? $"x{count} · {rarity}" : rarity;
            _detail.transform.SetAsLastSibling(); // on top of the bars, whatever was added to the canvas since
            _detail.SetActive(true);
            StartCoroutine(PopIn(_detailImage.rectTransform));
        }

        // The owned pictures of the shown token; empty for everything that cannot lie on the battle table.
        private List<Card> Pictures()
        {
            if (!_shownCard.TypeLine.StartsWith("Token") || !Battle.Fights(_shownCard)) return new List<Card>();
            return _sections.Where(s => s.key == TokensKey).SelectMany(s => s.cards)
                .Where(c => _collection.CountOf(c.Id) > 0 && PackGenerator.SameToken(c) == PackGenerator.SameToken(_shownCard)).ToList();
        }

        private void RefreshUse()
        {
            bool choice = Pictures().Count > 1;
            _use.gameObject.SetActive(choice);
            if (!choice) return;
            bool used = GameSettings.TokenPictures.Contains(_shownCard.Id);
            _use.interactable = !used;
            _use.GetComponent<SmoothPanel>().color = used ? new Color(1f, 1f, 1f, 0.8f) : Color.white;
            _useLabel.text = Loc.Get(used ? "token.used" : "token.use");
        }

        private void UseShown()
        {
            GameSettings.TokenPictures = Battle.ChoosePicture(GameSettings.TokenPictures, _shownCard, Pictures());
            RefreshUse();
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

            var header = Stretch("Header", transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -60), Vector2.zero);
            _header = header.gameObject.AddComponent<TextMeshProUGUI>();
            UiStyle.StyleText(_header, null, 36, UiStyle.Text); // full cream: this line is information, not decoration

            // progress bar: a dark track with a coloured fill that grows to the right
            var track = Stretch("Progress", transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -80), new Vector2(-40, -64));
            var trackImage = track.gameObject.AddComponent<Image>();
            trackImage.color = UiStyle.Track;
            trackImage.raycastTarget = false;
            _progressFill = Stretch("Fill", track, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _progressFillImage = _progressFill.gameObject.AddComponent<Image>();
            _progressFillImage.raycastTarget = false;

            // filter chips: round-ended pills (the BadgePill material is made for a 2:1 shape)
            var row = Stretch("Filters", transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -212), new Vector2(0, -92)); // 120 px high: the chips' hit areas
            var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = 10f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = layout.childControlHeight = false;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;
            for (int i = 0; i < FilterNames.Length; i++)
            {
                int index = i;
                // the hit area is 120 px high, the visible pill stays 75 px
                var chip = Stretch(FilterNames[i], row, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
                chip.anchorMin = chip.anchorMax = new Vector2(0.5f, 0.5f);
                float width = i == 0 ? 130f : 120f; // Refresh sets the real width: the chosen chip is wide, the others icon-only
                _chipRects[i] = chip;
                chip.sizeDelta = new Vector2(width, UiStyle.MinTouch);
                chip.gameObject.AddComponent<Image>().color = Color.clear;
                chip.gameObject.AddComponent<Button>().onClick.AddListener(() => SetFilter(index));
                var pill = Stretch("Pill", chip, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                pill.sizeDelta = new Vector2(width, 75);
                _pillRects[i] = pill;
                _chipImages[i] = pill.gameObject.AddComponent<Image>();
                _chipImages[i].material = _theme.badgePill;
                _chipImages[i].raycastTarget = false;
                bool hasIcon = i > 0 && _theme.iconRarity != null && _theme.iconRarity.Length >= i;
                var chipLabel = Stretch("Label", pill, Vector2.zero, Vector2.one, new Vector2(hasIcon ? 64 : 16, 0), new Vector2(-16, 0)); // room left and right of the text, and for the icon
                if (hasIcon)
                {
                    var iconRect = Stretch("Icon", pill, new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero);
                    iconRect.pivot = new Vector2(0, 0.5f);
                    iconRect.sizeDelta = new Vector2(ChipIcon, ChipIcon);
                    iconRect.anchoredPosition = new Vector2(20, 0);
                    _chipIcons[i] = iconRect.gameObject.AddComponent<Image>();
                    _chipIcons[i].sprite = _theme.iconRarity[i - 1];
                    _chipIcons[i].preserveAspect = true;
                    _chipIcons[i].raycastTarget = false;
                }
                _chipTexts[i] = chipLabel.gameObject.AddComponent<TextMeshProUGUI>();
                UiStyle.StyleText(_chipTexts[i], null, 34, UiStyle.Text, bold: true, minSize: 22); // 22 is the floor for readability; the chosen chip is wide enough for "Ungewöhnlich" at 34
            }

            var scrollRect = Stretch("Scroll", transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0, -222));
            scrollRect.gameObject.AddComponent<Image>().color = Color.clear; // something to hit, so drags are received
            _scroll = scrollRect.gameObject.AddComponent<ScrollRect>();
            _scroll.horizontal = false;
            _scroll.scrollSensitivity = 40f;

            var viewport = Stretch("Viewport", scrollRect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            viewport.gameObject.AddComponent<RectMask2D>();

            _content = Stretch("Content", viewport, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, Vector2.zero);
            _content.pivot = new Vector2(0.5f, 1f); // grows downwards from the top edge
            var sections = _content.gameObject.AddComponent<VerticalLayoutGroup>(); // one section per set (see BuildSection)
            sections.childControlWidth = sections.childControlHeight = true;
            sections.childForceExpandWidth = true;
            sections.childForceExpandHeight = false;
            sections.spacing = 6f;
            _content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _scroll.viewport = viewport;
            _scroll.content = _content;

            // detail overlay: a child of the root canvas (not of this view), so the scrim also covers the top bar and the tab bar
            var canvasRoot = GetComponentInParent<Canvas>().rootCanvas.transform;
            var overlay = Stretch("Detail", canvasRoot, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            overlay.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.97f); // darker than the usual scrim (colour space is linear, so 0.93 still looks half-bright): name and hint sit on it; also catches the closing tap
            overlay.gameObject.AddComponent<Button>().onClick.AddListener(() => _detail.SetActive(false));
            _detail = overlay.gameObject;

            var card = Stretch("Card", overlay, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            card.sizeDelta = new Vector2(760, 1060); // card ratio 63:88 at a bigger size
            card.anchoredPosition = new Vector2(0, 40);
            _detailImage = card.gameObject.AddComponent<RawImage>();
            _detailImage.raycastTarget = false;

            // name and info line right under the card, so the picture stays free; both centred on the canvas
            var label = Stretch("Name", overlay, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, Vector2.zero);
            label.sizeDelta = new Vector2(-80, 80);
            label.anchoredPosition = new Vector2(0, 40 - 530 - 60);
            _detailLabel = label.gameObject.AddComponent<TextMeshProUGUI>();
            UiStyle.StyleText(_detailLabel, null, UiStyle.H2, UiStyle.Text, bold: true);
            var info = Stretch("Info", overlay, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, Vector2.zero);
            info.sizeDelta = new Vector2(-80, 60);
            info.anchoredPosition = new Vector2(0, 40 - 530 - 60 - 70);
            _detailInfo = info.gameObject.AddComponent<TextMeshProUGUI>();
            UiStyle.StyleText(_detailInfo, null, UiStyle.Caption, UiStyle.TextDim);
            var hint = Stretch("Hint", overlay, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, Vector2.zero);
            hint.sizeDelta = new Vector2(-80, 60);
            hint.anchoredPosition = new Vector2(0, 130);
            _use = MainMenu.AddButton("Use", overlay, _theme, new Vector2(620, UiStyle.MinTouch), new Vector2(0.5f, 0f));
            ((RectTransform)_use.transform).anchoredPosition = new Vector2(0, 240);
            _useLabel = MainMenu.AddText("Label", (RectTransform)_use.transform, UiStyle.Body, UiStyle.AccentText, new Vector2(0.5f, 0.5f), new Vector2(580, 100), _theme.titleFont);
            _useLabel.raycastTarget = false;
            _use.onClick.AddListener(UseShown);
            var hintText = hint.gameObject.AddComponent<TextMeshProUGUI>();
            UiStyle.StyleText(hintText, null, UiStyle.Caption, UiStyle.TextDim);
            LocalizedText.Bind(hintText, () => Loc.Get("collection.closeHint"));
            _detail.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_detail != null) Destroy(_detail);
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
