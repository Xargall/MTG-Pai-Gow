using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using MtgPaiGow.Core;

namespace MtgPaiGow.Client
{
    // The main menu like in Pokémon TCG Pocket: a bottom bar with the tabs (Home, Sammlung) and the home screen
    // with the big "open packs" button. All texts come from Loc and are re-applied when the language changes. Built in code, so the scene needs no extra objects.
    public class MainMenu : MonoBehaviour
    {
        public const float BarHeight = 150f;
        private const float BoosterWidth = 310f, BoosterHeight = 554f; // a booster on Home: the 560 x 1000 pack, three side by side

        public event Action HomeSelected, CollectionSelected, WonderSelected, BattleSelected, ShopSelected, AllSetsSelected;
        /// <summary>A booster on Home was tapped; the argument is the index of its set.</summary>
        public event Action<int> SetPressed;

        private TMP_Text _battleLabel;
        private Image _battleMark, _battleIcon;
        private TMP_Text _homeLabel, _collectionLabel, _wonderLabel;
        private Image _homeMark, _collectionMark, _wonderMark, _homeIcon, _collectionIcon, _wonderIcon;
        private GameObject _bar, _home, _legal;
        private RectTransform _boosterRow;
        private TMP_Text _stock, _energy;
        private string _shownSets;
        private readonly System.Collections.Generic.List<Button> _boosters = new System.Collections.Generic.List<Button>();
        private TMP_Text _closeLabel, _legalBody;
        private TopBar _topBar;
        private SettingsOverlay _settings;
        private PacingStore _pacing;

        private void OnEnable() => Loc.LanguageChanged += ApplyTexts;
        private void OnDisable() => Loc.LanguageChanged -= ApplyTexts;

        // Re-applies every static label.
        private void ApplyTexts()
        {
            _homeLabel.text = Loc.Get("tab.home");
            _collectionLabel.text = Loc.Get("tab.collection");
            _wonderLabel.text = Loc.Get("tab.wonder");
            _battleLabel.text = Loc.Get("tab.battle");
            _closeLabel.text = Loc.Get("legal.close");
            if (_legalMissing) SetLegalBody(); // the Impressum file itself is not translated
            RefreshPacing(DateTime.UtcNow);
        }

        private bool _legalMissing;

        private void SetLegalBody()
        {
            var file = Resources.Load<TextAsset>("Impressum");
            _legalMissing = file == null;
            _legalBody.text = file != null ? file.text : Loc.Get("legal.missing");
        }

        /// <summary>The Home screen's root object, for <see cref="ScreenControl"/>.</summary>
        public GameObject HomeRoot => _home;

        // Creates the menu on the safe-area root (as the last child, so it is drawn above the other screens' backgrounds
        // but below nothing important: the bar sits at the very bottom where no other screen draws).
        // The Impressum overlay hangs on the full canvas instead, so its dimming also covers the unsafe edges.
        public static MainMenu Create(Transform canvas, Transform safeArea, UiTheme theme, PacingStore pacing)
        {
            var root = new GameObject("MainMenu", typeof(RectTransform), typeof(MainMenu));
            root.transform.SetParent(safeArea, false);
            var menu = root.GetComponent<MainMenu>();
            var rect = (RectTransform)root.transform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            menu._pacing = pacing;
            menu.BuildHome(theme);
            menu.BuildBar(theme);
            menu._topBar = TopBar.Create(rect, theme);
            menu._topBar.SettingsPressed += () => menu._settings.Open();
            menu.BuildLegal(canvas, theme); // before the settings: the settings' Impressum link needs it, and it is drawn above them
            menu._settings = SettingsOverlay.Create(canvas, theme, () => menu._legal.SetActive(true));
            menu._legal.transform.SetAsLastSibling();
            menu.RefreshPacing(DateTime.UtcNow);
            return menu;
        }

        /// <summary>
        /// Updates the top bar and the Home button from the pacing state: with an empty stock the button is disabled and a
        /// countdown shows under it. Call about once per second and after every spend. Usage: <c>menu.RefreshPacing(DateTime.UtcNow);</c>
        /// </summary>
        public void RefreshPacing(DateTime now)
        {
            if (_pacing == null) return;
            _topBar.Refresh(_pacing, now);
            bool canOpen = _pacing.CanOpenPack(now);
            foreach (var booster in _boosters)
            {
                booster.interactable = canOpen;
                booster.GetComponent<CanvasGroup>().alpha = canOpen ? 1f : 0.45f; // no pack to open: the boosters wait, the countdown says why
            }
            _stock.text = canOpen
                ? Loc.Get("pack.stock", PacingStore.Unlimited ? PackStock.Max : _pacing.Packs.Current(now), PackStock.Max)
                : Loc.Get("pack.empty", TopBar.Countdown(_pacing.Packs.UntilNext(now)));
            _energy.text = Loc.Get("home.energy", PacingStore.Unlimited ? Energy.Max : _pacing.Energy.Current(now), Energy.Max);
        }

        public void SetBarVisible(bool visible) { _bar.SetActive(visible); _topBar.Root.SetActive(visible); }

        // Highlights the tab; -1 = none (while a pack is selected or opened).
        public void SetTab(int tab)
        {
            Mark(_homeLabel, _homeMark, _homeIcon, tab == 0);
            Mark(_collectionLabel, _collectionMark, _collectionIcon, tab == 1);
            Mark(_wonderLabel, _wonderMark, _wonderIcon, tab == 2);
            Mark(_battleLabel, _battleMark, _battleIcon, tab == 3);
        }

        // The boosters in the middle of Home, at most three, left to right. They are only rebuilt when they changed.
        public void ShowHome(System.Collections.Generic.IReadOnlyList<(string code, string name, Card cover)> sets, UiTheme theme)
        {
            var shown = "";
            foreach (var set in sets) shown += set.code + " ";
            if (shown != _shownSets)
            {
                _shownSets = shown;
                foreach (var booster in _boosters) Destroy(booster.gameObject);
                _boosters.Clear();
                for (int i = 0; i < sets.Count; i++)
                {
                    int index = i;
                    var cell = new GameObject("Booster " + sets[i].code, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(CanvasGroup));
                    cell.transform.SetParent(_boosterRow, false);
                    var cellRect = (RectTransform)cell.transform;
                    cellRect.sizeDelta = new Vector2(BoosterWidth, BoosterHeight);
                    cellRect.anchoredPosition = new Vector2((i - (sets.Count - 1) / 2f) * (BoosterWidth + 18f), 0f);
                    cell.GetComponent<Image>().color = Color.clear; // the whole booster takes the tap
                    var button = cell.GetComponent<Button>();
                    button.transition = Selectable.Transition.None;
                    button.onClick.AddListener(() => SetPressed?.Invoke(index));
                    // the foil colour follows the place, so the three always differ
                    SetSelectView.CreateBooster(cellRect, sets[i].code, sets[i].name, sets[i].cover, i, theme, BoosterWidth / 560f);
                    _boosters.Add(button);
                }
                RefreshPacing(DateTime.UtcNow);
            }
            _home.SetActive(true);
        }

        public void HideHome() => _home.SetActive(false);

        // Home after Pocket's: a panel with three boosters, the pack stock under them, then two tiles.
        private void BuildHome(UiTheme theme)
        {
            _home = new GameObject("Home", typeof(RectTransform));
            _home.transform.SetParent(transform, false);
            var rect = (RectTransform)_home.transform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(0, BarHeight); rect.offsetMax = Vector2.zero;

            var panel = Card("Boosters", rect, theme, new Vector2(1030, 880), new Vector2(0, -170));
            _boosterRow = new GameObject("Row", typeof(RectTransform)).GetComponent<RectTransform>();
            _boosterRow.SetParent(panel, false);
            _boosterRow.anchorMin = _boosterRow.anchorMax = new Vector2(0.5f, 0.5f);

            var all = AddButton("AllSets", panel, theme, new Vector2(330, UiStyle.MinTouch), new Vector2(1f, 1f));
            ((RectTransform)all.transform).anchoredPosition = new Vector2(-190, -75);
            Bound((RectTransform)all.transform, theme, UiStyle.Body, UiStyle.AccentText, 0.5f, () => Loc.Get("home.allSets"));
            all.onClick.AddListener(() => AllSetsSelected?.Invoke());

            _stock = AddText("Stock", panel, UiStyle.H2, UiStyle.Accent, new Vector2(0.5f, 0f), new Vector2(980, 70));
            _stock.rectTransform.anchoredPosition = new Vector2(0, 75);

            _energy = Tile(rect, theme, -260, theme.iconShuffle, "tab.wonder", () => WonderSelected?.Invoke());
            var shop = Tile(rect, theme, 260, theme.iconCards, "home.shop", () => ShopSelected?.Invoke());
            LocalizedText.Bind(shop, () => Loc.Get("shop.title"));
        }

        // A glass panel hanging from the top of the home screen.
        private static RectTransform Card(string name, RectTransform parent, UiTheme theme, Vector2 size, Vector2 position)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(SmoothPanel));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            var panel = go.GetComponent<SmoothPanel>();
            panel.material = theme.smoothPanel;
            panel.StyleGlass();
            return rect;
        }

        // A square tile under the boosters: icon, name, one line of state (returned for the caller to fill).
        private TMP_Text Tile(RectTransform parent, UiTheme theme, float x, Sprite icon, string key, Action onClick)
        {
            var rect = Card(key, parent, theme, new Vector2(500, 450), new Vector2(x, -1090));
            rect.gameObject.AddComponent<Button>().onClick.AddListener(() => onClick());
            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            iconGo.transform.SetParent(rect, false);
            var iconRect = (RectTransform)iconGo.transform;
            iconRect.anchorMin = iconRect.anchorMax = new Vector2(0.5f, 0.66f);
            iconRect.sizeDelta = new Vector2(190, 190);
            var image = iconGo.GetComponent<Image>();
            image.sprite = icon;
            image.color = UiStyle.Accent;
            image.preserveAspect = true;
            image.raycastTarget = false;
            Bound(rect, theme, UiStyle.H2, UiStyle.Text, 0.28f, () => Loc.Get(key));
            var state = AddText("State", rect, UiStyle.Body, UiStyle.TextDim, new Vector2(0.5f, 0.12f), new Vector2(460, 60));
            state.raycastTarget = false;
            return state;
        }

        private static void Bound(RectTransform parent, UiTheme theme, int size, Color color, float height, Func<string> text)
        {
            var label = AddText("Label", parent, size, color, new Vector2(0.5f, height), new Vector2(460, 80), theme.titleFont);
            label.raycastTarget = false;
            LocalizedText.Bind(label, text);
        }

        // The legal notice: a full-screen overlay (opened from the settings) with the text
        // from Resources/Impressum.txt (edit that file, no code needed).
        private void BuildLegal(Transform canvas, UiTheme theme)
        {
            _legal = new GameObject("Legal", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            _legal.transform.SetParent(canvas, false);
            var rect = (RectTransform)_legal.transform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            _legal.GetComponent<Image>().color = UiStyle.Scrim; // dims and blocks taps behind it

            var panelGo = new GameObject("Panel", typeof(RectTransform), typeof(CanvasRenderer), typeof(SmoothPanel));
            panelGo.transform.SetParent(rect, false);
            var panelRect = (RectTransform)panelGo.transform;
            panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.sizeDelta = new Vector2(960, 1300);
            var panel = panelGo.GetComponent<SmoothPanel>();
            panel.material = theme.smoothPanel; panel.raycastTarget = false;
            panel.Style(UiStyle.SurfaceRaised, UiStyle.Surface, UiStyle.Border, UiStyle.CornerRadius, 2f, 20f, 0.4f); // opaque: the text behind must not shine through

            var body = AddText("Text", panelRect, 36, UiStyle.Text, new Vector2(0.5f, 0.55f), new Vector2(860, 1000));
            body.alignment = TextAlignmentOptions.TopLeft;
            _legalBody = body;
            SetLegalBody();

            var close = AddButton("Close", panelRect, theme, new Vector2(460, 120), new Vector2(0.5f, 0f));
            ((RectTransform)close.transform).anchoredPosition = new Vector2(0, 90);
            var closeLabel = AddText("Label", (RectTransform)close.transform, UiStyle.H1, UiStyle.AccentText, new Vector2(0.5f, 0.5f), new Vector2(420, 100), theme.titleFont);
            closeLabel.text = Loc.Get("legal.close");
            _closeLabel = closeLabel;

            close.onClick.AddListener(() => _legal.SetActive(false));
            _legal.SetActive(false);
        }

        private void BuildBar(UiTheme theme)
        {
            _bar = new GameObject("Bar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            _bar.transform.SetParent(transform, false);
            var rect = (RectTransform)_bar.transform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = new Vector2(1, 0);
            rect.pivot = new Vector2(0.5f, 0);
            rect.sizeDelta = new Vector2(0, BarHeight);
            _bar.GetComponent<Image>().color = UiStyle.Bar;

            BuildTab(rect, theme, "tab.home", theme.iconHome, 0, out _homeLabel, out _homeMark, out _homeIcon, () => HomeSelected?.Invoke());
            BuildTab(rect, theme, "tab.collection", theme.iconCards, 1, out _collectionLabel, out _collectionMark, out _collectionIcon, () => CollectionSelected?.Invoke());
            BuildTab(rect, theme, "tab.wonder", theme.iconShuffle, 2, out _wonderLabel, out _wonderMark, out _wonderIcon, () => WonderSelected?.Invoke());
            BuildTab(rect, theme, "tab.battle", theme.iconBattle, 3, out _battleLabel, out _battleMark, out _battleIcon, () => BattleSelected?.Invoke());
            SetTab(0);
        }

        private void BuildTab(RectTransform bar, UiTheme theme, string key, Sprite icon, int index, out TMP_Text label, out Image mark, out Image iconImage, Action onClick)
        {
            var go = new GameObject(key, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(bar, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(index / 4f, 0); rect.anchorMax = new Vector2((index + 1) / 4f, 1);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            go.GetComponent<Image>().color = Color.clear; // invisible, only there to catch taps
            go.GetComponent<Button>().onClick.AddListener(() => onClick());

            label = AddText("Label", rect, 38, UiStyle.TextDim, new Vector2(0.5f, 0.28f), new Vector2(260, 60), theme.titleFont);
            label.textWrappingMode = TextWrappingModes.NoWrap; // four tabs: "Wunderwahl" shrinks to fit its 270 px
            label.enableAutoSizing = true;
            label.fontSizeMax = 38;
            label.fontSizeMin = 24;
            label.text = Loc.Get(key);

            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            iconGo.transform.SetParent(rect, false);
            var iconRect = (RectTransform)iconGo.transform;
            iconRect.anchorMin = iconRect.anchorMax = new Vector2(0.5f, 0.68f);
            iconRect.sizeDelta = new Vector2(72, 72);
            iconImage = iconGo.GetComponent<Image>();
            iconImage.sprite = icon;
            iconImage.preserveAspect = true;
            iconImage.raycastTarget = false;

            var markGo = new GameObject("Mark", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            markGo.transform.SetParent(rect, false);
            var markRect = (RectTransform)markGo.transform;
            markRect.anchorMin = new Vector2(0.25f, 1); markRect.anchorMax = new Vector2(0.75f, 1);
            markRect.pivot = new Vector2(0.5f, 1);
            markRect.sizeDelta = new Vector2(0, 8);
            mark = markGo.GetComponent<Image>();
            mark.raycastTarget = false;
        }

        // Active tab: cream text and a gold line on top, like Pocket's highlighted icon.
        private static void Mark(TMP_Text label, Image mark, Image icon, bool active)
        {
            label.color = icon.color = active ? UiStyle.Accent : UiStyle.TextDim;
            mark.color = active ? UiStyle.Accent : Color.clear;
        }

        internal static TMP_Text AddText(string name, RectTransform parent, int size, Color color, Vector2 anchor, Vector2 sizeDelta, TMP_FontAsset font = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.sizeDelta = sizeDelta;
            return UiStyle.StyleText(go.GetComponent<TextMeshProUGUI>(), font, size, color);
        }

        // A gold smooth button; the SmoothPanel is its target graphic, so the hover and press tints work.
        internal static Button AddButton(string name, RectTransform parent, UiTheme theme, Vector2 size, Vector2 anchor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(SmoothPanel), typeof(Button));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = anchor;
            rect.sizeDelta = size;
            var panel = go.GetComponent<SmoothPanel>();
            panel.material = theme.smoothPanel;
            panel.StyleGold();
            return go.GetComponent<Button>();
        }
    }
}
