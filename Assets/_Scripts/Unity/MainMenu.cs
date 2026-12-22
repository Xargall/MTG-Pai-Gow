using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MtgPaiGow.Client
{
    // The main menu like in Pokémon TCG Pocket: a bottom bar with the tabs (Home, Sammlung) and the home screen
    // with the big "open packs" button. All texts come from Loc and are re-applied when the language changes. Built in code, so the scene needs no extra objects.
    public class MainMenu : MonoBehaviour
    {
        public const float BarHeight = 150f;
        private const float BoosterWidth = 350f, BoosterHeight = 625f; // a booster on Home: the 560 x 1000 pack at 0.625

        public event Action HomeSelected, CollectionSelected, WonderSelected;
        /// <summary>A booster on Home was tapped; the argument is the index of its set.</summary>
        public event Action<int> SetPressed;

        private TMP_Text _homeLabel, _collectionLabel, _wonderLabel;
        private Image _homeMark, _collectionMark, _wonderMark, _homeIcon, _collectionIcon, _wonderIcon;
        private GameObject _bar, _home, _legal;
        private TMP_Text _progress;
        private RectTransform _progressFill;
        private RectTransform _boosterRow;
        private readonly System.Collections.Generic.List<Button> _boosters = new System.Collections.Generic.List<Button>();
        private bool _packSpawned;
        private int _owned, _total;
        private TMP_Text _closeLabel, _legalBody;
        private StateBadge _openState;
        private TopBar _topBar;
        private SettingsOverlay _settings;
        private PacingStore _pacing;

        private void OnEnable() => Loc.LanguageChanged += ApplyTexts;
        private void OnDisable() => Loc.LanguageChanged -= ApplyTexts;

        // Re-applies every static label and the progress line.
        private void ApplyTexts()
        {
            _homeLabel.text = Loc.Get("tab.home");
            _collectionLabel.text = Loc.Get("tab.collection");
            _wonderLabel.text = Loc.Get("tab.wonder");
            _closeLabel.text = Loc.Get("legal.close");
            if (_legalMissing) SetLegalBody(); // the Impressum file itself is not translated
            if (_packSpawned) _progress.text = Loc.Get("home.progress", _owned, _total);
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
            if (canOpen) _openState.Clear();
            else _openState.Set(StateKind.DisabledCountdown, Loc.Get("pack.empty", TopBar.Countdown(_pacing.Packs.UntilNext(now))));
        }

        public void SetBarVisible(bool visible) { _bar.SetActive(visible); _topBar.Root.SetActive(visible); }

        // Highlights the tab; -1 = none (while a pack is selected or opened).
        public void SetTab(int tab)
        {
            Mark(_homeLabel, _homeMark, _homeIcon, tab == 0);
            Mark(_collectionLabel, _collectionMark, _collectionIcon, tab == 1);
            Mark(_wonderLabel, _wonderMark, _wonderIcon, tab == 2);
        }

        // sets: the boosters shown on Home, one per set (cover art from the card). They are made once and then stay.
        // shortcut: the boosters stand in one row, which fits three; with more sets the row needs to scroll sideways.
        public void ShowHome(int owned, int total, System.Collections.Generic.IReadOnlyList<(string code, string name, MtgPaiGow.Core.Card cover)> sets, UiTheme theme)
        {
            if (!_packSpawned)
            {
                _packSpawned = true;
                for (int i = 0; i < sets.Count; i++)
                {
                    int index = i;
                    var cell = new GameObject("Booster " + sets[i].code, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(CanvasGroup));
                    cell.transform.SetParent(_boosterRow, false);
                    var cellRect = (RectTransform)cell.transform;
                    cellRect.anchorMin = cellRect.anchorMax = new Vector2(0.5f, 0.5f);
                    cellRect.sizeDelta = new Vector2(BoosterWidth, BoosterHeight);
                    cellRect.anchoredPosition = new Vector2((i - (sets.Count - 1) * 0.5f) * (BoosterWidth + 30f), 0f);
                    cell.GetComponent<Image>().color = Color.clear; // the whole booster takes the tap
                    var button = cell.GetComponent<Button>();
                    button.transition = Selectable.Transition.None;
                    button.onClick.AddListener(() => SetPressed?.Invoke(index));
                    SetSelectView.CreateBooster(cellRect, sets[i].code, sets[i].name, sets[i].cover, i, theme, BoosterWidth / 560f);
                    _boosters.Add(button);
                }
                RefreshPacing(DateTime.UtcNow);
            }
            _owned = owned; _total = total;
            _progress.text = Loc.Get("home.progress", owned, total);
            _progressFill.anchorMax = new Vector2(total == 0 ? 0f : (float)owned / total, 1f);
            _home.SetActive(true);
        }

        public void HideHome() => _home.SetActive(false);

        private void BuildHome(UiTheme theme)
        {
            _home = new GameObject("Home", typeof(RectTransform));
            _home.transform.SetParent(transform, false);
            var rect = (RectTransform)_home.transform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(0, BarHeight); rect.offsetMax = Vector2.zero;

            // As on Pocket's home screen: all sets stand side by side as boosters on one glass panel; tapping one opens its packs.
            var panelGo = new GameObject("Boosters", typeof(RectTransform), typeof(CanvasRenderer), typeof(SmoothPanel));
            panelGo.transform.SetParent(rect, false);
            _boosterRow = (RectTransform)panelGo.transform;
            _boosterRow.anchorMin = _boosterRow.anchorMax = new Vector2(0.5f, 0.57f);
            _boosterRow.sizeDelta = new Vector2(1000, 760);
            var panel = panelGo.GetComponent<SmoothPanel>();
            panel.material = theme.smoothPanel;
            panel.StyleGlass();
            panel.raycastTarget = false;

            _progress = AddText("Progress", rect, UiStyle.Body, UiStyle.Text, new Vector2(0.5f, 0.275f), new Vector2(980, 70));

            // thin collection bar under the text: dark track, gold fill that grows to the right
            var track = new GameObject("Track", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            track.transform.SetParent(rect, false);
            var trackRect = (RectTransform)track.transform;
            trackRect.anchorMin = trackRect.anchorMax = new Vector2(0.5f, 0.245f);
            trackRect.sizeDelta = new Vector2(600, 16);
            var trackImage = track.GetComponent<Image>();
            trackImage.color = UiStyle.Track;
            trackImage.raycastTarget = false;
            var fill = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            fill.transform.SetParent(track.transform, false);
            _progressFill = (RectTransform)fill.transform;
            _progressFill.anchorMin = Vector2.zero; _progressFill.anchorMax = Vector2.one;
            _progressFill.offsetMin = _progressFill.offsetMax = Vector2.zero;
            var fillImage = fill.GetComponent<Image>();
            fillImage.color = UiStyle.Accent;
            fillImage.raycastTarget = false;

            _openState = StateBadge.Create(rect, new Vector2(0.5f, 0.17f), new Vector2(980, 70)); // the countdown, when there is no pack to open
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
            SetTab(0);
        }

        private void BuildTab(RectTransform bar, UiTheme theme, string key, Sprite icon, int index, out TMP_Text label, out Image mark, out Image iconImage, Action onClick)
        {
            var go = new GameObject(key, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(bar, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(index / 3f, 0); rect.anchorMax = new Vector2((index + 1) / 3f, 1);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            go.GetComponent<Image>().color = Color.clear; // invisible, only there to catch taps
            go.GetComponent<Button>().onClick.AddListener(() => onClick());

            label = AddText("Label", rect, 38, UiStyle.TextDim, new Vector2(0.5f, 0.28f), new Vector2(320, 60), theme.titleFont);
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
