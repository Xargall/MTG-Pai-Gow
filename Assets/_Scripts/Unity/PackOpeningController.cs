using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using MtgPaiGow.Core;

namespace MtgPaiGow.Client
{
    // Connects the UI to the game logic: loads the set once, then opens a pack per button click.
    // The 14 cards lie face-down in a stack; tapping flips the top card, tapping again sends it away.
    // After the last card the overview grid shows the whole pack.
    public class PackOpeningController : MonoBehaviour
    {
        // Private fields marked [SerializeField] show up in the Inspector, where we drag the UI objects in.
        [SerializeField] private Button openPackButton;
        [SerializeField] private TMP_Text statusText;
        [SerializeField] private CardView cardPrefab;
        [SerializeField] private Transform cardGrid;
        [SerializeField] private Button cardStack; // the tappable area the cards are stacked in
        [SerializeField] private PackCarousel carousel; // the rotating pack selection
        [SerializeField] private PackTearView tear;     // the chosen pack, torn open by a swipe
        [SerializeField] private CollectionView collectionView;
        // shortcut: "new" is remembered for the last pack of this session only; persist it if it should survive a restart.
        private readonly HashSet<string> _newIds = new HashSet<string>();
        private bool[] _packIsNew;
        [SerializeField] private RevealFx reveal; // sparks and light for rare and mythic cards

        private static readonly Vector2 StackCardSize = new Vector2(600, 836); // card ratio 63:88

        private const int PackChoices = 15; // packs shown in the carousel, like in Pokémon TCG Pocket
        private const float TitleHeight = 64f;
        private List<Pack> _offers;   // the Wonder Pick rows; they stay until one is picked, or switching tabs would reroll them
        private SetData _offersSet;
        private const int WonderPicks = 4;  // rows on the Wonder Pick screen

        // One loaded set: its cards, its own pack generator and the key art for its carousel.
        // A set the player has. Until something needs its cards it is only what its index says (see SetIndex).
        private class SetData
        {
            public string code, name;
            public List<Card> keyArt;
            public List<Card> booster, special; // what the packs hold; promos and the like. Not loaded: id and rarity only
            public List<Card> tokens;            // every token the set's cards create, likewise
            public IReadOnlyList<Card> cards;   // null until loaded, like the generator
            public PackGenerator generator;
            public Task loading;
            public bool promoOnly; // only here for special cards from a promo pack
            public bool Loaded => generator != null;
        }

        private readonly List<SetData> _sets = new List<SetData>();
        private IEnumerable<SetData> Chosen => _sets.Where(s => !s.promoOnly); // the sets whose boosters the player has
        private CachedCardSource _source, _specialSource, _tokenSource;
        private readonly System.Random _random = new System.Random();
        private BattleView _battle;
        private bool _addingSet;
        private SetData _current;            // the set whose packs the carousel shows and the next pack is opened from
        private PackGenerator _generator;
        private Collection _collection;
        private CollectionStore _store;
        private IReadOnlyList<Card> _cards;
        private string _setName;
        private bool _tapped, _skip; // _skip: "reveal all" was pressed, the rest of the pack is shown without ceremony
        private Button _skipButton;
        private TMP_Text _shopLabel;
        private List<SetData> _homeSets; // the sets of the boosters on Home, left to right
        private MainMenu _menu;
        private TMP_Text _hint;
        private WonderPickView _wonder;
        private SetSelectView _setSelect;
        private PacingStore _pacing;
        private readonly ScreenControl _screens = new ScreenControl();
        private SafeAreaRoot _safeArea;

        private void OnEnable()
        {
            Loc.LanguageChanged += ApplyStatus;
            openPackButton.onClick.AddListener(OnButtonClicked);
            carousel.PackChosen += OnPackChosen;
            cardStack.onClick.AddListener(OnStackTapped);
        }

        private void OnDisable()
        {
            Loc.LanguageChanged -= ApplyStatus;
            Loc.LanguageChanged -= RefreshShopLabel;
            openPackButton.onClick.RemoveListener(OnButtonClicked);
            carousel.PackChosen -= OnPackChosen;
            cardStack.onClick.RemoveListener(OnStackTapped);
        }

        // async void is only acceptable for Unity's own entry points like Start: nobody can await it,
        // so every failure must be caught here, or it would vanish silently.
        private async void Start()
        {
            Loc.Init(reveal.Theme); // before the first text
            // Opening a pack is a tap on the pack itself; the button only comes back as "New pack" (Overview).
            _screens.Register(AppScreen.Collection, collectionView.gameObject);
            _screens.Register(AppScreen.PackCarousel, carousel.gameObject);
            _screens.Register(AppScreen.PackOpening, tear.gameObject);
            _screens.Register(AppScreen.Reveal, cardStack.gameObject);
            _screens.Register(AppScreen.Overview, cardGrid.gameObject, openPackButton.gameObject);
            _screens.Show(AppScreen.Loading);
            var buttonRect = (RectTransform)openPackButton.transform; // pivot is at its bottom edge: sits just above the bottom bar, below the last card row
            buttonRect.sizeDelta = new Vector2(700, 140);
            buttonRect.anchoredPosition = new Vector2(0, MainMenu.BarHeight + UiStyle.Space32);
            _store = new CollectionStore(Application.persistentDataPath);
            _collection = _store.Load();
            _pacing = new PacingStore();
            try
            {
                // 30 days: printed sets hardly change, and every expired set is a download at the start
                _source = new CachedCardSource(new ScryfallCardSource(), Application.persistentDataPath, TimeSpan.FromDays(30));
                _specialSource = new CachedCardSource(new ScryfallCardSource(special: true),
                    System.IO.Path.Combine(Application.persistentDataPath, "special"), TimeSpan.FromDays(30));
                _tokenSource = new CachedCardSource(new ScryfallTokenSource(_source),
                    System.IO.Path.Combine(Application.persistentDataPath, "tokens"), TimeSpan.FromDays(30));
                ImageLoader.Trim(ImageLoader.MaxCacheBytes);
                var codes = GameSettings.Sets;
                // Home shows three boosters: fill up with these until the player has chosen that many
                codes = codes.Concat(new[] { "fra", "hob", "fin" }.Except(codes)).Take(Math.Max(3, codes.Length)).ToArray();
                // only the three sets of Home are loaded (and refreshed) now, the others when something needs them
                var recent = GameSettings.Recent;
                var home = codes.OrderBy(c => Array.IndexOf(recent, c) is var at && at < 0 ? int.MaxValue : at).Take(3).ToList();
                foreach (var code in codes)
                {
                    try
                    {
                        var set = home.Contains(code) ? null : Stub(code);
                        if (set == null) // on Home, or never indexed: load it in full
                        {
                            SetStatus(() => (Loc.Get("status.loadingSet", code), ""));
                            set = await LoadSet(code);
                        }
                        if (this == null) return; // the scene was closed while we were loading
                        _sets.Add(set);
                    }
                    catch (Exception e) when (_sets.Count > 0 || code != codes[codes.Length - 1])
                    {
                        Debug.LogException(e); // one set failing to load must not take the others down
                    }
                }
                if (!_sets.Any(s => s.Loaded)) throw new InvalidOperationException("No set could be loaded.");
                foreach (var code in GameSettings.PromoSets.Except(codes))
                {
                    try
                    {
                        var set = Stub(code) ?? await LoadSet(code);
                        if (this == null) return;
                        set.promoOnly = true;
                        _sets.Add(set);
                    }
                    catch (Exception e) { Debug.LogException(e); } // its cards are missing from the collection until it loads again
                }
                SelectSet(ByRecency().First(s => s.Loaded));
                // created before the menu, so the bottom bar is drawn above it
                _wonder = new GameObject("WonderPick", typeof(RectTransform), typeof(WonderPickView)).GetComponent<WonderPickView>();
                _wonder.transform.SetParent(statusText.canvas.transform, false);
                _screens.Register(AppScreen.WonderPick, _wonder.gameObject);
                _setSelect = new GameObject("SetSelect", typeof(RectTransform), typeof(SetSelectView)).GetComponent<SetSelectView>();
                _setSelect.transform.SetParent(statusText.canvas.transform, false);
                _screens.Register(AppScreen.SetSelect, _setSelect.gameObject);
                _setSelect.SetChosen += OnListedSetChosen;
                _safeArea = SafeAreaRoot.Create(statusText.canvas.transform).GetComponent<SafeAreaRoot>(); // the bars and all screens hang on it; the backdrop stays full screen
                MoveIntoSafeArea(statusText.canvas.transform, _safeArea.transform);
                LayoutTitle();
                _menu = MainMenu.Create(statusText.canvas.transform, _safeArea.transform, reveal.Theme, _pacing);
                _screens.Register(AppScreen.Home, _menu.HomeRoot);
                CreateSkipButton(reveal.Theme);
                CreateOtherSetsButton(reveal.Theme);
                _menu.HomeSelected += ShowHome;
                _menu.CollectionSelected += ShowCollection;
                _menu.WonderSelected += ShowWonder;
                _menu.ShopSelected += () => OpenShop(_current);
                _menu.AllSetsSelected += ShowSetSelect;
                _battle = BattleView.Create(_safeArea.transform, reveal.Theme, BattlePacks, AwardCards, CountBattleWin);
                _battle.Load = async code =>
                {
                    await EnsureLoaded(code);
                    return _sets.Find(s => s.code == code).Loaded;
                };
                _battle.TokenPictures = TokenPictures;
                _battle.SetSets(SetCovers());
                _screens.Register(AppScreen.Battle, _battle.gameObject);
                _menu.BattleSelected += ShowBattle;
                _menu.SetPressed += OnHomeSetPressed;
                ShowHome();
                StartCoroutine(PacingTick());
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (this != null) SetStatus("status.loadFailed");
            }
        }

        private async Task<SetData> LoadSet(string code)
        {
            var cards = await _source.GetSetCardsAsync(code);
            var tokens = (await LoadTokens(code)).OrderBy(t => t.Name).ToList();
            var generator = new PackGenerator(code, cards, _random, tokens);
            var specials = await LoadSpecials(code);
            var set = new SetData
            {
                code = code, name = cards[0].SetName, cards = cards, generator = generator, tokens = tokens,
                keyArt = PickKeyArt(cards, _random, PackChoices),
                booster = cards.Where(generator.InPacks).ToList(),
                special = cards.Where(c => !generator.InPacks(c)).Concat(specials).ToList()
            };
            try { File.WriteAllText(IndexPath(code), new SetIndex(set.name, set.keyArt[0], set.booster, set.special, set.tokens).Write()); }
            catch (Exception e) { Debug.LogException(e); } // without it the set is just loaded in full next time
            return set;
        }

        private static string IndexPath(string code) => Path.Combine(Application.persistentDataPath, $"index_{code}.txt");

        private static SetData Stub(string code)
        {
            var path = IndexPath(code);
            var index = File.Exists(path) ? SetIndex.Parse(code, File.ReadAllText(path)) : null;
            return index == null ? null : new SetData
            {
                code = code, name = index.Name, keyArt = new List<Card> { index.Cover },
                booster = index.Booster.ToList(), special = index.Special.ToList(), tokens = index.Tokens.ToList()
            };
        }

        // Loads a set that is only indexed so far. True if it was loaded just now; false if it already was or could not be.
        private async Task<bool> EnsureLoaded(string code)
        {
            var set = _sets.Find(s => s.code == code);
            if (set == null || set.Loaded) return false;
            var loading = set.loading ??= Fill(set); // a second caller waits for the same download
            try { await loading; }
            catch (Exception e)
            {
                Debug.LogException(e);
                set.loading = null; // try again next time
                if (this != null) ShowLoadError();
                return false;
            }
            return set.Loaded;
        }

        private GameObject _loadError;

        // Over everything (shop, collection, battle), because any of them can be the one that needed the set. A tap closes it.
        private void ShowLoadError()
        {
            if (_loadError != null) return; // one is enough when several sets fail at once
            _loadError = new GameObject("LoadError", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            _loadError.transform.SetParent(statusText.canvas.transform, false);
            var rect = (RectTransform)_loadError.transform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            _loadError.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.95f);
            _loadError.GetComponent<Button>().onClick.AddListener(() => Destroy(_loadError));
            var text = MainMenu.AddText("Text", rect, UiStyle.H2, UiStyle.Danger, new Vector2(0.5f, 0.5f), new Vector2(940, 400));
            LocalizedText.Bind(text, () => Loc.Get("error.load"));
        }

        private async Task Fill(SetData set)
        {
            var full = await LoadSet(set.code);
            (set.name, set.cards, set.generator, set.keyArt, set.booster, set.special, set.tokens) =
                (full.name, full.cards, full.generator, full.keyArt, full.booster, full.special, full.tokens);
        }

        // Never worth losing the set over: without them the collection just has no special section for it.
        private async Task<IReadOnlyList<Card>> LoadSpecials(string code)
        {
            try { return await _specialSource.GetSetCardsAsync(code); }
            catch (Exception e)
            {
                Debug.LogWarning($"No special cards for '{code}': {e.Message}");
                return new Card[0];
            }
        }

        // Like the specials: without them the set just has packs without tokens.
        private async Task<IReadOnlyList<Card>> LoadTokens(string code)
        {
            try { return await _tokenSource.GetSetCardsAsync(code); }
            catch (Exception e)
            {
                Debug.LogWarning($"No tokens for '{code}': {e.Message}");
                return new Card[0];
            }
        }

        private static string Key(SpecialKind kind) => "#" + kind;

        // The player's sets with what their packs hold, then every special card they own, sorted into categories across all sets.
        private List<(string key, string name, bool special, List<Card> cards)> CollectionSections()
        {
            var sections = new List<(string, string, bool, List<Card>)>();
            foreach (var set in Chosen) sections.Add((set.code, set.name, false, set.booster));
            foreach (SpecialKind kind in Enum.GetValues(typeof(SpecialKind)))
            {
                var cards = OwnedSpecials(kind).Select(o => o.card).ToList();
                if (cards.Count > 0) sections.Add((Key(kind), Loc.Get("category." + kind), true, cards));
            }
            // like the specials: only what is owned, from all sets in one section
            var tokens = _sets.SelectMany(OwnedTokens).GroupBy(t => t.Id).Select(g => g.First()).OrderBy(t => t.Name).ToList();
            if (tokens.Count > 0) sections.Add((CollectionView.TokensKey, Loc.Get("category.Tokens"), true, tokens));
            return sections;
        }

        private IEnumerable<(SetData set, Card card)> OwnedSpecials(SpecialKind kind) =>
            _sets.SelectMany(s => s.special.Where(c => _collection.CountOf(c.Id) > 0 && SpecialSets.Kind(s.code, c.SetCode) == kind)
                                           .Select(c => (s, c)));

        // The set's tokens give the default picture. The player's chosen ones go first, also those of other sets:
        // the battle takes the first that fits.
        // shortcut: a choice from a set that is not loaded in this session is ignored.
        private IReadOnlyList<Card> TokenPictures(string code, bool mine)
        {
            var own = (IEnumerable<Card>)_sets.Find(s => s.code == code)?.tokens ?? new Card[0];
            if (!mine) return own.ToList();
            var chosen = new HashSet<string>(GameSettings.TokenPictures);
            var picked = _sets.SelectMany(s => s.tokens).Where(t => t.ImageUrl != "" && chosen.Contains(t.Id));
            return picked.Concat(own).ToList();
        }

        private IEnumerable<Card> OwnedTokens(SetData set) => set.tokens.Where(t => _collection.CountOf(t.Id) > 0);

        // Loads what a section of the collection still lacks; true if that changed anything.
        // shortcut: a category loads every set it has a card of; keep names and picture links in the index if that gets slow.
        private async Task<bool> LoadSection(string key)
        {
            var codes = key == CollectionView.TokensKey
                ? _sets.Where(s => OwnedTokens(s).Any()).Select(s => s.code).ToList()
                : key.StartsWith("#")
                ? OwnedSpecials((SpecialKind)Enum.Parse(typeof(SpecialKind), key.Substring(1))).Select(o => o.set.code).Distinct().ToList()
                : new List<string> { key };
            bool loaded = false;
            foreach (var code in codes) loaded |= await EnsureLoaded(code);
            return loaded;
        }

        // The packs of this set are the ones the carousel shows and the next pack comes from.
        private void SelectSet(SetData set)
        {
            _current = set;
            _generator = set.generator;
            _cards = set.cards;
            _setName = set.name;
            carousel.Setup(set.code, set.name, set.keyArt);
        }

        // Everything the scene put on the canvas, except the backdrop, moves under the safe-area root. SetParent(.., false) keeps
        // the anchors, so without insets nothing moves; the sibling order (and so the draw order) is kept too.
        private static void MoveIntoSafeArea(Transform canvas, Transform safeArea)
        {
            var banner = canvas.Find("StatusPanel"); // the empty title banner: replaced by the top bar
            if (banner != null) banner.gameObject.SetActive(false);
            var children = new List<Transform>();
            foreach (Transform child in canvas) children.Add(child);
            foreach (var child in children)
                if (child != safeArea && child.GetComponent<BackdropView>() == null) child.SetParent(safeArea, false);
        }

        // The screen title is a small line right under the top bar (the hint line follows in CreateHint).
        private void LayoutTitle()
        {
            var rect = statusText.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f); rect.anchorMax = new Vector2(1f, 1f); rect.pivot = new Vector2(0.5f, 1f);
            rect.sizeDelta = new Vector2(-120f, TitleHeight);
            rect.anchoredPosition = new Vector2(0f, -(TopBar.Height + UiStyle.Space8));
            statusText.fontSize = UiStyle.H2;
            statusText.enableAutoSizing = false;
        }

        // "Reveal all": a quiet button under the card stack; 14 taps in a row are a lot when you only want to see the result.
        private void CreateSkipButton(UiTheme theme)
        {
            _skipButton = MainMenu.AddButton("RevealAll", (RectTransform)_safeArea.transform, theme, new Vector2(560, UiStyle.MinTouch), new Vector2(0.5f, 0f));
            ((RectTransform)_skipButton.transform).anchoredPosition = new Vector2(0, 90f + UiStyle.MinTouch / 2f);
            _skipButton.GetComponent<SmoothPanel>().Style(UiStyle.SurfaceRaised, UiStyle.Surface, UiStyle.Border, UiStyle.CornerRadius, 2f, 20f, 0.4f);
            var label = MainMenu.AddText("Label", (RectTransform)_skipButton.transform, UiStyle.Body, UiStyle.Text, new Vector2(0.5f, 0.5f), new Vector2(520, 100), theme.titleFont);
            LocalizedText.Bind(label, () => Loc.Get("reveal.skip"));
            _skipButton.onClick.AddListener(() => _skip = true);
            _screens.Register(AppScreen.Reveal, cardStack.gameObject, _skipButton.gameObject);
            _skipButton.gameObject.SetActive(false);
        }

        private void RefreshShopLabel()
        {
            if (_shopLabel == null || _current == null) return;
            int points = PointShop.Balance(_collection, _current.code, _current.booster.Concat(_current.special));
            _shopLabel.text = Loc.Get("shop.button", points);
        }

        private void OpenShop(SetData set) => ShopView.Open(statusText.canvas.transform, reveal.Theme,
            Chosen.Select(s => (s.code, s.name)).ToList(), Chosen.ToList().IndexOf(set), async code =>
            {
                await EnsureLoaded(code);
                var shown = _sets.Find(s => s.code == code);
                return shown.Loaded ? (shown.booster, shown.special) : (new List<Card>(), new List<Card>());
            }, _collection, card =>
            {
                _newIds.Add(card.Id);
                SaveCollection();
                RefreshShopLabel();
            });

        // "Other sets" under the carousel, like Pocket's "Andere Boosterpacks": back to the overview of all sets.
        private void CreateOtherSetsButton(UiTheme theme)
        {
            var button = MainMenu.AddButton("OtherSets", (RectTransform)_safeArea.transform, theme, new Vector2(490, UiStyle.MinTouch), new Vector2(0.5f, 0f));
            ((RectTransform)button.transform).anchoredPosition = new Vector2(255, MainMenu.BarHeight + 24f + UiStyle.MinTouch / 2f);
            button.GetComponent<SmoothPanel>().Style(UiStyle.SurfaceRaised, UiStyle.Surface, UiStyle.Border, UiStyle.CornerRadius, 2f, 20f, 0.4f);
            var label = MainMenu.AddText("Label", (RectTransform)button.transform, UiStyle.Body, UiStyle.Text, new Vector2(0.5f, 0.5f), new Vector2(450, 100), theme.titleFont);
            LocalizedText.Bind(label, () => Loc.Get("packs.otherSets"));
            button.onClick.AddListener(ShowSetSelect);

            // left of it, as on Pocket: the drop rates
            var rates = RatesOverlay.Create(statusText.canvas.transform, theme);
            var ratesButton = MainMenu.AddButton("Rates", (RectTransform)_safeArea.transform, theme, new Vector2(490, UiStyle.MinTouch), new Vector2(0.5f, 0f));
            ((RectTransform)ratesButton.transform).anchoredPosition = new Vector2(-255, MainMenu.BarHeight + 24f + UiStyle.MinTouch / 2f);
            ratesButton.GetComponent<SmoothPanel>().Style(UiStyle.SurfaceRaised, UiStyle.Surface, UiStyle.Border, UiStyle.CornerRadius, 2f, 20f, 0.4f);
            var ratesLabel = MainMenu.AddText("Label", (RectTransform)ratesButton.transform, UiStyle.Body, UiStyle.Text, new Vector2(0.5f, 0.5f), new Vector2(450, 100), theme.titleFont);
            ratesLabel.textWrappingMode = TMPro.TextWrappingModes.NoWrap; // one long word in German: shrink it instead of breaking it
            ratesLabel.enableAutoSizing = true;
            ratesLabel.fontSizeMax = UiStyle.Body;
            ratesLabel.fontSizeMin = 24;
            LocalizedText.Bind(ratesLabel, () => Loc.Get("rates.button"));
            ratesButton.onClick.AddListener(() => rates.Open(_generator.HasMythics));

            // bottom right above "other sets", as on Pocket: the points shop of this set
            var shop = MainMenu.AddButton("Shop", (RectTransform)_safeArea.transform, theme, new Vector2(330, UiStyle.MinTouch), new Vector2(0.5f, 0f));
            ((RectTransform)shop.transform).anchoredPosition = new Vector2(335, MainMenu.BarHeight + 48f + UiStyle.MinTouch * 1.5f);
            shop.GetComponent<SmoothPanel>().Style(UiStyle.SurfaceRaised, UiStyle.Surface, UiStyle.Accent, UiStyle.CornerRadius, 2f, 20f, 0.4f);
            _shopLabel = MainMenu.AddText("Label", (RectTransform)shop.transform, UiStyle.Body, UiStyle.Accent, new Vector2(0.5f, 0.5f), new Vector2(310, 100), theme.titleFont);
            Loc.LanguageChanged += RefreshShopLabel;
            shop.onClick.AddListener(() => OpenShop(_current));

            _screens.Register(AppScreen.PackCarousel, carousel.gameObject, button.gameObject, ratesButton.gameObject, shop.gameObject);
            shop.gameObject.SetActive(false);
            button.gameObject.SetActive(false);
            ratesButton.gameObject.SetActive(false);
        }

        // A booster on Home was tapped: to that set's packs (or back to Home with the countdown when there is no pack to open).
        private void OnHomeSetPressed(int index)
        {
            if (!_pacing.CanOpenPack(DateTime.UtcNow)) { ShowHome(); return; }
            OnSetChosen(_sets.IndexOf(_homeSets[index]));
        }

        private List<SetData> ByRecency()
        {
            var recent = GameSettings.Recent;
            return Chosen.OrderBy(s => Array.IndexOf(recent, s.code) is var at && at < 0 ? int.MaxValue : at).ToList(); // stable: the rest keeps its order
        }

        // Once per second: counts the timers down in the top bar and on the Home button (not per frame, the text would be rebuilt for nothing).
        private IEnumerator PacingTick()
        {
            var wait = new WaitForSeconds(1f);
            while (true)
            {
                _menu.RefreshPacing(DateTime.UtcNow);
                yield return wait;
            }
        }

        // Key art for the packs: random cards, rares and mythics first because they have the best art.
        // shortcut: simple shuffle of the rare pool, later sets with fewer rares will just repeat cards, fine for now.
        private static List<Card> PickKeyArt(IReadOnlyList<Card> cards, System.Random random, int count)
        {
            var pool = new List<Card>();
            foreach (var card in cards) if (card.Rarity >= Rarity.Rare && !card.IsLand) pool.Add(card);
            if (pool.Count < count) foreach (var card in cards) if (!pool.Contains(card)) pool.Add(card);

            for (int i = pool.Count - 1; i > 0; i--) // Fisher-Yates shuffle
            {
                int j = random.Next(i + 1);
                (pool[i], pool[j]) = (pool[j], pool[i]);
            }
            return pool.GetRange(0, Mathf.Min(count, pool.Count));
        }

        // Only visible after a pack was opened ("New pack"): brings the carousel back.
        private void OnButtonClicked() => ShowCarousel();

        private void OnPackChosen(int index)
        {
            var now = DateTime.UtcNow;
            if (!_pacing.TrySpendPack(now)) { ShowHome(); return; } // empty stock: Home shows the disabled button with the countdown
            _menu.RefreshPacing(now);
            OpenPack();
        }

        // Home: the main menu with the big "Packs öffnen" button.
        private void ShowHome()
        {
            _screens.Show(AppScreen.Home);
            ClearGrid();
            _menu.SetBarVisible(true);
            _menu.SetTab(0);
            // three boosters, the last opened in the middle
            _homeSets = ByRecency().Take(3).ToList();
            if (_homeSets.Count == 3) (_homeSets[0], _homeSets[1]) = (_homeSets[1], _homeSets[0]);
            _menu.ShowHome(_homeSets.Select(s => (s.code, s.name, s.keyArt[0])).ToList(), reveal.Theme);
            _menu.RefreshPacing(DateTime.UtcNow);
            SetStatus(() => ("", "")); // no title, as on Pocket
        }

        private void ShowCollection()
        {
            _screens.Show(AppScreen.Collection);
            ClearGrid();
            _menu.SetTab(1);
            collectionView.Show(CollectionSections, _collection, reveal.Theme, reveal.FoilFor, _newIds, LoadSection);
            SetStatus("status.collection");
        }

        // The list of all sets. Choosing one fills the carousel with that set's packs.
        private void ShowSetSelect()
        {
            if (!_pacing.CanOpenPack(DateTime.UtcNow)) { ShowHome(); return; } // no pack to open: show why instead
            _screens.Show(AppScreen.SetSelect);
            _menu.SetTab(0);
            _menu.SetBarVisible(true);
            ClearGrid();
            _setSelect.Show(SetList.Parse(reveal.Theme.setList.text), Chosen.Select(s => s.code).ToList(), reveal.Theme);
            SetStatus("status.sets", "status.setsHint");
        }

        // One cover per set (name, code, a card with good art): for the boosters on Home and in the battle.
        private List<(string code, string name, Card cover)> SetCovers()
        {
            var list = new List<(string, string, Card)>();
            foreach (var set in Chosen) list.Add((set.code, set.name, set.keyArt[0]));
            return list;
        }

        // A set from the list of all sets. A new one is loaded first (a few seconds) and from then on belongs to the player's sets.
        // shortcut: a set cannot be removed again; add that when Home gets crowded.
        private async void OnListedSetChosen(string code)
        {
            if (_addingSet) return;
            int index = _sets.FindIndex(s => s.code == code);
            if (index < 0)
            {
                _addingSet = true;
                SetStatus(() => (Loc.Get("status.loadingSet", code.ToUpperInvariant()), ""));
                try
                {
                    var set = await LoadSet(code);
                    if (this == null) return; // the scene was closed while we were loading
                    _sets.Add(set);
                    GameSettings.Sets = GameSettings.Sets.Append(code).ToArray(); // not from _sets: one that failed to load today must stay
                    _battle.SetSets(SetCovers());
                    index = _sets.Count - 1;
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    if (this != null && _setSelect.gameObject.activeSelf) { SetStatus("status.loadFailed"); ShowLoadError(); }
                    return;
                }
                finally { _addingSet = false; }
                if (!_setSelect.gameObject.activeSelf) return; // the player went elsewhere meanwhile; the set waits on Home
            }
            else if (_sets[index].promoOnly)
            {
                _sets[index].promoOnly = false;
                GameSettings.Sets = GameSettings.Sets.Append(code).ToArray();
                await EnsureLoaded(code); // the battle list needs a real cover
                if (this == null) return;
                _battle.SetSets(SetCovers());
            }
            OnSetChosen(index);
        }

        private async void OnSetChosen(int index)
        {
            if (!_sets[index].Loaded)
            {
                SetStatus(() => (Loc.Get("status.loadingSet", _sets[index].name), ""));
                await EnsureLoaded(_sets[index].code);
                if (this == null) return;
                if (!_sets[index].Loaded) { SetStatus("status.loadFailed"); return; }
            }
            var code = _sets[index].code;
            GameSettings.Recent = new[] { code }.Concat(GameSettings.Recent.Where(c => c != code)).ToArray();
            if (!ReferenceEquals(_current, _sets[index])) SelectSet(_sets[index]);
            ShowCarousel();
        }

        private void ShowCarousel()
        {
            if (!_pacing.CanOpenPack(DateTime.UtcNow)) { ShowHome(); return; } // no pack to open: show why instead
            _screens.Show(AppScreen.PackCarousel);
            RefreshShopLabel();
            _menu.SetTab(0);
            ClearGrid();
            SetStatus("status.packs", "status.packsHint");
        }

        // The battle tab keeps its state while you look elsewhere.
        private void ShowBattle()
        {
            _screens.Show(AppScreen.Battle);
            ClearGrid();
            _menu.SetBarVisible(true);
            _menu.SetTab(3);
            SetStatus("status.battle");
        }

        // A battle costs the player one pack (the AI's is free). Null when the stock is empty.
        private Pack[] BattlePacks(string setCode)
        {
            var now = DateTime.UtcNow;
            var generator = _sets.Find(s => s.code == setCode).generator;
            if (generator == null || !_pacing.TrySpendPack(now)) return null; // not loadable: nothing is spent
            _menu.RefreshPacing(now);
            return new[] { generator.Open(), generator.Open() }; // the player's and the AI's
        }

        private void AwardCards(IReadOnlyList<Card> cards)
        {
            _collection.Add(cards);
            SaveCollection();
        }

        private void SaveCollection()
        {
            try { _store.Save(_collection); }
            catch (Exception e) { Debug.LogException(e); }
        }

        private const string WinsKey = "winsToPromo"; // won battles since the last promo pack, kept across restarts

        // A won battle; every third one brings a promo pack out of the special cards of every set there is.
        // Returns the pack being drawn (null if none is due) and the wins still missing.
        private (Task<(List<Card> cards, HashSet<string> fresh)> pack, int missing) CountBattleWin()
        {
            int wins = PlayerPrefs.GetInt(WinsKey) + 1;
            PlayerPrefs.SetInt(WinsKey, wins);
            PlayerPrefs.Save();
            return wins >= SpecialSets.WinsPerPack ? (DrawPromoPack(), 0) : (null, SpecialSets.WinsPerPack - wins);
        }

        private const int PromoTries = 20; // older sets may have no special cards, then another one is drawn

        // Every card: first a set out of the whole list, then one of its special cards. A set the player did not have yet
        // is remembered for those cards only (PromoSets): it gets no booster.
        private async Task<(List<Card> cards, HashSet<string> fresh)> DrawPromoPack()
        {
            var codes = SetList.Parse(reveal.Theme.setList.text).Select(s => s.code).ToList();
            var cards = new List<Card>();
            var fresh = new HashSet<string>(); // ids the player did not own before
            var newSets = new List<SetData>();
            for (int i = 0; i < PromoTries && cards.Count < SpecialSets.CardsPerPack; i++)
            {
                var code = codes[_random.Next(codes.Count)];
                var set = _sets.Concat(newSets).FirstOrDefault(s => s.code == code);
                try
                {
                    if (set == null) set = await LoadSet(code);
                    else if (!set.Loaded) await EnsureLoaded(code); // says itself why it failed
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    if (this != null) ShowLoadError();
                }
                if (set == null || !set.Loaded) return (new List<Card>(), fresh); // the pack stays due

                var card = SpecialSets.PromoPack(set.special.Where(c => cards.All(d => d.Id != c.Id)).ToList(), _random, 1).FirstOrDefault();
                if (card == null) continue;
                cards.Add(card);
                if (!_sets.Contains(set) && !newSets.Contains(set)) newSets.Add(set);
            }
            if (cards.Count == 0) return (cards, fresh);

            foreach (var set in newSets.Where(n => _sets.All(s => s.code != n.code)))
            {
                set.promoOnly = true;
                _sets.Add(set);
                GameSettings.PromoSets = GameSettings.PromoSets.Append(set.code).ToArray();
            }

            PlayerPrefs.SetInt(WinsKey, 0);
            PlayerPrefs.Save();
            foreach (var card in cards) if (_collection.CountOf(card.Id) == 0 && fresh.Add(card.Id)) _newIds.Add(card.Id);
            AwardCards(cards);
            return (cards, fresh);
        }

        // Frees the cards of the last overview; whether the grid is shown is up to _screens.
        private void ClearGrid()
        {
            foreach (Transform child in cardGrid) Destroy(child.gameObject);
        }

        // Wonder Pick: a few rows of 5 cards; pick a row (1 energy), the cards are shuffled face-down, pick one card.
        private void ShowWonder()
        {
            _screens.Show(AppScreen.WonderPick);
            ClearGrid();
            _menu.SetBarVisible(true);
            _menu.SetTab(2);

            // shortcut: the offers live until the app closes, so a restart rerolls them; save them if that gets abused
            if (_offers == null || _offersSet != _current)
            {
                var special = _current.special;
                _offersSet = _current;
                _offers = new List<Pack>();
                for (int i = 0; i < WonderPicks; i++)
                    _offers.Add(SpecialSets.PromoOffer(_current.code, special, _random) ?? _generator.OpenWonderPick());
            }
            var picks = _offers;
            bool canPick = _pacing.HasEnergy(DateTime.UtcNow);
            _wonder.Show(picks, _collection, reveal.Theme, cardPrefab, reveal.FoilFor, canPick, row => StartCoroutine(WonderRoutine(row)));
            SetStatus(() => (Loc.Get("status.wonder"), Loc.Get(canPick ? "wonder.pickRow" : "wonder.noEnergy")));
        }

        private IEnumerator WonderRoutine(int row)
        {
            if (!_pacing.TrySpendEnergy(DateTime.UtcNow)) yield break;
            _offers = null; // used up: the next visit brings new rows
            _menu.RefreshPacing(DateTime.UtcNow);
            _menu.SetBarVisible(false); // no tab switch in the middle of a pick
            SetStatus("status.wonder", "wonder.present");
            yield return _wonder.PresentRoutine(row);
            yield return new WaitForSeconds(1.2f); // time to look at them before they are turned over
            SetStatus("status.wonder", "wonder.shuffling");
            yield return _wonder.ShuffleRoutine();

            SetStatus("status.wonder", "wonder.pickCard");
            yield return _wonder.WaitForCard();
            var view = _wonder.Picked;

            // Yours from the moment you picked it, like with packs.
            _collection.Add(new List<Card> { view.Card });
            try { _store.Save(_collection); }
            catch (Exception e) { Debug.LogException(e); }

            SfxPlayer.Flip();
            yield return view.Flip();
            yield return _wonder.EnlargePicked();
            reveal.Play((RectTransform)view.transform, view.Card.Rarity);
            SetStatus(() => (Loc.Get("wonder.receive"), view.Card.Name));
            yield return _wonder.WaitForTap();
            ShowWonder();
        }

        private string _buttonLabelKey;

        private void SetButtonLabel(string key)
        {
            _buttonLabelKey = key;
            openPackButton.GetComponentInChildren<TMP_Text>().text = Loc.Get(key);
        }

        private void OpenPack() => StartCoroutine(OpenRoutine());

        // Choose, tear open, then the cards come out: three steps as one little script.
        private IEnumerator OpenRoutine()
        {
            var pack = _generator.Open();
            int chosen = carousel.SelectedIndex;
            bool fromFront = !carousel.IsFlipped(chosen); // opened from the front, the first card is face up at once
            _menu.SetBarVisible(false);
            _screens.Show(AppScreen.PackOpening); // hides the carousel and the "New pack" button
            SetStatus("open.title", "open.swipe");

            var best = Rarity.Common; // the burst of the tear matches the best card inside
            foreach (var card in pack.Cards) if (card.Rarity > best) best = card.Rarity;

            // Remove the previous pack first; each CardView frees its own texture in OnDestroy.
            foreach (Transform child in cardStack.transform) Destroy(child.gameObject);
            ClearGrid();

            // The cards are built while the pack is still closed and rise out of it during the burst;
            // at the end of the burst the tear view hands them over to cardStack, at the position they rest in.
            List<CardView> views = null;
            tear.dimWhileTearing = new Graphic[] { statusText, _hint }; // the strip curls over the title: it gets quieter
            yield return tear.Run(parent => carousel.SpawnCopy(chosen, parent), best,
                parent => { views = BuildStack(pack, parent, fromFront); return views.ConvertAll(v => (RectTransform)v.transform); },
                cardStack.transform);

            // The cards are yours from the moment the pack is open, even if the game is closed during the reveal.
            // Which cards of this pack you did not own before (a second copy inside the same pack is no longer new).
            _newIds.Clear();
            var all = Everything(pack);
            _packIsNew = new bool[all.Count];
            for (int i = 0; i < all.Count; i++)
                _packIsNew[i] = _collection.CountOf(all[i].Id) == 0 && _newIds.Add(all[i].Id);
            _collection.Add(all);
            try { _store.Save(_collection); }
            catch (Exception e) { Debug.LogException(e); }

            _screens.Show(AppScreen.Reveal);
            StartCoroutine(RevealRoutine(views, fromFront));
        }

        // What lies in an opened booster: the cards, then the tokens.
        private static List<Card> Everything(Pack pack) => pack.Cards.Concat(pack.Tokens).ToList();

        // Builds the cards of one pack as a stack inside parent (positions are those of cardStack).
        // Opened from the front, every card of the pack lies face up; from the back they are all hidden until flipped.
        private List<CardView> BuildStack(Pack pack, Transform parent, bool fromFront)
        {
            // Created from the last card to the first: a later sibling is drawn on top,
            // so the first card of the pack ends up on top of the stack.
            var views = new List<CardView>();
            var all = Everything(pack);
            for (int i = all.Count - 1; i >= 0; i--)
            {
                var view = Instantiate(cardPrefab, parent);
                var rect = (RectTransform)view.transform;
                rect.sizeDelta = StackCardSize;
                int depth = Mathf.Min(i, 3); // the first cards peek out below the top one, so it looks like a stack
                rect.anchoredPosition = new Vector2(depth * 6, -depth * 6);
                view.Show(all[i]);
                view.SetFoil(reveal.FoilFor(view.Card.Rarity)); // before showing the face, so it never shows square corners
                if (fromFront) view.ShowFace();
                views.Insert(0, view); // keep pack order: views[0] is the top card
            }
            return views;
        }

        // One coroutine runs the whole reveal as a simple script: wait for a tap, flip, wait, send away, repeat.
        private IEnumerator RevealRoutine(List<CardView> views, bool fromFront)
        {
            _skip = false;
            int revealed = 0; // the cards before this index were shown one by one
            for (int i = 0; i < views.Count && !_skip; i++)
            {
                if (fromFront) views[i].BeginSpecial(); // its glow starts when it is the top card
                else
                {
                    int n = i + 1, total = views.Count;
                    SetStatus(() => (Loc.Get("reveal.cardOf", n, total), Loc.Get("reveal.tapFlip")));
                    yield return WaitForTap();
                    if (_skip) break;
                    SfxPlayer.Flip();
                    yield return views[i].Flip();
                }
                if (_packIsNew[i]) views[i].MarkNew(reveal.Theme);
                revealed = i + 1;
                reveal.Play((RectTransform)views[i].transform, views[i].Card.Rarity);

                var rarity = views[i].Card.Rarity;
                int cardNo = i + 1, cardTotal = views.Count;
                SetStatus(() => (Loc.Get("reveal.cardOf", cardNo, cardTotal), rarity >= Rarity.Rare ? Loc.Get("reveal.rareNext", Loc.RarityName(rarity)) : Loc.Get("reveal.tapNext")));
                yield return WaitForTap();
                if (_skip) break;
                SfxPlayer.Away();
                yield return views[i].Dismiss();
            }
            // After "reveal all" the rest of the pack goes straight to the overview, faces up (ResetForGrid turns them), with their NEW pills.
            for (int j = revealed; j < views.Count; j++)
                if (_packIsNew[j]) views[j].MarkNew(reveal.Theme);
            ShowOverview(views);
        }

        // Taps during an animation are dropped, because _tapped is cleared before we start waiting.
        private IEnumerator WaitForTap()
        {
            _tapped = false;
            while (!_tapped && !_skip) yield return null;
        }

        private void OnStackTapped() => _tapped = true;

        // Reuses the same card objects (and their loaded textures) in the grid.
        private void ShowOverview(List<CardView> views)
        {
            foreach (var view in views)
            {
                view.transform.SetParent(cardGrid, false);
                view.ResetForGrid(reveal.Theme);
            }
            _screens.Show(AppScreen.Overview);
            int count = views.Count;
            FitGrid(count);
            SetStatus(() => (Loc.Get("overview.title"), Loc.Get("overview.count", count)));
            SetButtonLabel("overview.newPack");
            _menu.SetBarVisible(true);
            openPackButton.interactable = true;
        }

        // The overview has room for 4 rows of 4; a booster with more tokens gets 5 columns and, past 20, smaller cards.
        private void FitGrid(int count)
        {
            var grid = cardGrid.GetComponent<GridLayoutGroup>();
            int columns = count > 16 ? 5 : 4, rows = (count + columns - 1) / columns;
            float room = ((RectTransform)cardGrid).rect.height - (rows - 1) * grid.spacing.y;
            float height = Mathf.Min(room / rows, columns == 4 ? 309f : 278f);
            grid.constraintCount = columns;
            grid.cellSize = new Vector2(height * 222f / 309f, height);
        }

        // The band shows the title of the screen; the small line under it says what to do.
        // The status is kept as a function, so it can be rebuilt in the other language when Loc.LanguageChanged fires.
        // Keys are the common case; the lambda form is for lines with arguments or data (set name, card name).
        private Func<(string title, string hint)> _status;

        private void SetStatus(string titleKey, string hintKey = null) =>
            SetStatus(() => (Loc.Get(titleKey), hintKey == null ? "" : Loc.Get(hintKey)));

        private void SetStatus(Func<(string title, string hint)> status)
        {
            _status = status;
            ApplyStatus();
        }

        private void ApplyStatus()
        {
            if (_status == null) return;
            var (title, hint) = _status();
            statusText.text = title;
            if (_hint == null) _hint = CreateHint();
            _hint.text = hint;
            if (_buttonLabelKey != null) openPackButton.GetComponentInChildren<TMP_Text>().text = Loc.Get(_buttonLabelKey);
        }

        private TMP_Text CreateHint()
        {
            var go = new GameObject("Hint", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(statusText.transform.parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(0f, 1f); rect.anchorMax = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(0f, -(TopBar.Height + UiStyle.Space8 + TitleHeight + UiStyle.Space8 + 22f)); // just under the title
            rect.sizeDelta = new Vector2(-120f, 44f);
            var text = go.GetComponent<TextMeshProUGUI>();
            UiStyle.StyleText(text, null, UiStyle.Caption, UiStyle.TextDim); // the hint is small text: TMP default font
            return text;
        }
    }
}
