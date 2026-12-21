using System;
using System.Collections;
using System.Collections.Generic;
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
        [SerializeField] private Text statusText;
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
        [SerializeField] private string setCode = "fra";

        private static readonly Vector2 StackCardSize = new Vector2(600, 836); // card ratio 63:88

        private const int PackChoices = 15; // packs shown in the carousel, like in Pokémon TCG Pocket
        private const int WonderPicks = 4;  // rows on the Wonder Pick screen
        private const string EnergyKey = "energy", EnergySinceKey = "energySince";

        // Editor and development builds never run out of energy; only a release build counts it.
        private static bool UnlimitedEnergy => Debug.isDebugBuild;

        private PackGenerator _generator;
        private Collection _collection;
        private CollectionStore _store;
        private IReadOnlyList<Card> _cards;
        private string _setName;
        private bool _tapped;
        private MainMenu _menu;
        private Text _hint;
        private WonderPickView _wonder;
        private Energy _energy;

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
            openPackButton.onClick.RemoveListener(OnButtonClicked);
            carousel.PackChosen -= OnPackChosen;
            cardStack.onClick.RemoveListener(OnStackTapped);
        }

        // async void is only acceptable for Unity's own entry points like Start: nobody can await it,
        // so every failure must be caught here, or it would vanish silently.
        private async void Start()
        {
            Loc.Init(reveal.Theme); // before the first text
            openPackButton.gameObject.SetActive(false); // opening a pack is a tap on the pack itself; the button only comes back as "New pack"
            var buttonRect = (RectTransform)openPackButton.transform; // pivot is at its bottom edge: sits just above the bottom bar, below the last card row
            buttonRect.sizeDelta = new Vector2(700, 140);
            buttonRect.anchoredPosition = new Vector2(0, MainMenu.BarHeight + 32);
            collectionView.gameObject.SetActive(false);
            _store = new CollectionStore(Application.persistentDataPath);
            _collection = _store.Load();
            _energy = LoadEnergy();
            cardStack.gameObject.SetActive(false);
            cardGrid.gameObject.SetActive(false);
            carousel.gameObject.SetActive(false);
            tear.gameObject.SetActive(false);
            SetStatus(() => (Loc.Get("status.loadingSet", setCode), ""));
            try
            {
                var source = new CachedCardSource(new ScryfallCardSource(), Application.persistentDataPath, TimeSpan.FromDays(7));
                var cards = await source.GetSetCardsAsync(setCode);

                if (this == null) return; // the scene was closed while we were loading
                var random = new System.Random();
                _generator = new PackGenerator(setCode, cards, random);
                _cards = cards;
                _setName = cards[0].SetName;
                carousel.Setup(setCode, _setName, PickKeyArt(cards, random, PackChoices));
                // created before the menu, so the bottom bar is drawn above it
                _wonder = new GameObject("WonderPick", typeof(RectTransform), typeof(WonderPickView)).GetComponent<WonderPickView>();
                _wonder.transform.SetParent(statusText.canvas.transform, false);
                _wonder.gameObject.SetActive(false);
                _menu = MainMenu.Create(statusText.canvas.transform, reveal.Theme);
                _menu.HomeSelected += ShowHome;
                _menu.CollectionSelected += ShowCollection;
                _menu.WonderSelected += ShowWonder;
                _menu.OpenPacksPressed += ShowCarousel;
                ShowHome();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (this != null) SetStatus("status.loadFailed");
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

        private void OnPackChosen(int index) => OpenPack();

        // Home: the main menu with the big "Packs öffnen" button.
        private void ShowHome()
        {
            collectionView.gameObject.SetActive(false);
            openPackButton.gameObject.SetActive(false);
            carousel.gameObject.SetActive(false);
            ClearGrid();
            _menu.SetBarVisible(true);
            _menu.SetTab(0);
            _menu.ShowHome(_collection.UniqueCount, _cards.Count, parent => carousel.SpawnCopy(0, parent));
            SetStatus(() => (_setName, "")); // Scryfall data, not translated
        }

        private void ShowCollection()
        {
            ClearGrid();
            carousel.gameObject.SetActive(false);
            openPackButton.gameObject.SetActive(false);
            _menu.HideHome();
            _menu.SetTab(1);
            collectionView.Show(_cards, _collection, reveal.Theme, reveal.FoilFor, _newIds);
            SetStatus("status.collection");
        }

        private void ShowCarousel()
        {
            collectionView.gameObject.SetActive(false);
            openPackButton.gameObject.SetActive(false);
            _menu.HideHome();
            _menu.SetTab(0);
            ClearGrid();
            carousel.gameObject.SetActive(true);
            SetStatus("status.packs", "status.packsHint");
        }

        private void ClearGrid()
        {
            if (_wonder != null) _wonder.gameObject.SetActive(false); // every other screen starts by clearing, so this hides Wonder Pick too
            foreach (Transform child in cardGrid) Destroy(child.gameObject);
            cardGrid.gameObject.SetActive(false);
        }

        // Wonder Pick: a few rows of 5 cards; pick a row (1 energy), the cards are shuffled face-down, pick one card.
        private void ShowWonder()
        {
            collectionView.gameObject.SetActive(false);
            openPackButton.gameObject.SetActive(false);
            carousel.gameObject.SetActive(false);
            ClearGrid();
            _menu.HideHome();
            _menu.SetBarVisible(true);
            _menu.SetTab(2);

            var picks = new List<Pack>();
            for (int i = 0; i < WonderPicks; i++) picks.Add(_generator.OpenWonderPick());
            bool canPick = UnlimitedEnergy || _energy.Current(DateTime.UtcNow) > 0;
            _wonder.gameObject.SetActive(true);
            _wonder.Show(picks, _collection, reveal.Theme, cardPrefab, reveal.FoilFor, canPick, row => StartCoroutine(WonderRoutine(row)));
            SetStatus(() => (Loc.Get("status.wonder"), Loc.Get(canPick ? "wonder.pickRow" : "wonder.noEnergy") + " · " + EnergyText()));
        }

        private IEnumerator WonderRoutine(int row)
        {
            if (!UnlimitedEnergy)
            {
                if (!_energy.TrySpend(DateTime.UtcNow)) yield break;
                SaveEnergy();
            }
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

        private string EnergyText()
        {
            if (UnlimitedEnergy) return Loc.Get("energy.unlimited");
            var now = DateTime.UtcNow;
            int current = _energy.Current(now);
            if (current >= Energy.Max) return Loc.Get("energy.full", current, Energy.Max);
            var wait = _energy.UntilNext(now);
            return Loc.Get("energy.next", current, Energy.Max, (int)wait.TotalHours, wait.Minutes);
        }

        private static Energy LoadEnergy()
        {
            var now = DateTime.UtcNow;
            if (!PlayerPrefs.HasKey(EnergyKey)) return new Energy(Energy.Max, now);
            long ticks = long.TryParse(PlayerPrefs.GetString(EnergySinceKey), out var parsed) ? parsed : now.Ticks;
            return new Energy(PlayerPrefs.GetInt(EnergyKey), new DateTime(ticks, DateTimeKind.Utc));
        }

        private void SaveEnergy()
        {
            PlayerPrefs.SetInt(EnergyKey, _energy.StoredRaw);
            PlayerPrefs.SetString(EnergySinceKey, _energy.Since.Ticks.ToString());
            PlayerPrefs.Save();
        }

        private string _buttonLabelKey;

        private void SetButtonLabel(string key)
        {
            _buttonLabelKey = key;
            openPackButton.GetComponentInChildren<Text>().text = Loc.Get(key);
        }

        private void OpenPack() => StartCoroutine(OpenRoutine());

        // Choose, tear open, then the cards come out: three steps as one little script.
        private IEnumerator OpenRoutine()
        {
            var pack = _generator.Open();
            int chosen = carousel.SelectedIndex;
            bool fromFront = !carousel.IsFlipped(chosen); // opened from the front, the first card is face up at once
            openPackButton.gameObject.SetActive(false); // hidden while a pack is being opened: a greyed-out button only looks broken
            _menu.SetBarVisible(false);
            carousel.gameObject.SetActive(false);
            SetStatus("open.title", "open.swipe");

            tear.gameObject.SetActive(true);
            yield return tear.Run(parent => carousel.SpawnCopy(chosen, parent));
            tear.gameObject.SetActive(false);

            // The cards are yours from the moment the pack is open, even if the game is closed during the reveal.
            // Which cards of this pack you did not own before (a second copy inside the same pack is no longer new).
            _newIds.Clear();
            _packIsNew = new bool[pack.Cards.Count];
            for (int i = 0; i < pack.Cards.Count; i++)
                _packIsNew[i] = _collection.CountOf(pack.Cards[i].Id) == 0 && _newIds.Add(pack.Cards[i].Id);
            _collection.Add(pack.Cards);
            try { _store.Save(_collection); }
            catch (Exception e) { Debug.LogException(e); }

            ShowStack(pack, fromFront);
        }

        private void ShowStack(Pack pack, bool fromFront)
        {
            // Remove the previous pack first; each CardView frees its own texture in OnDestroy.
            foreach (Transform child in cardStack.transform) Destroy(child.gameObject);
            foreach (Transform child in cardGrid) Destroy(child.gameObject);
            cardGrid.gameObject.SetActive(false);
            cardStack.gameObject.SetActive(true);

            // Created from the last card to the first: a later sibling is drawn on top,
            // so the first card of the pack ends up on top of the stack.
            var views = new List<CardView>();
            for (int i = pack.Cards.Count - 1; i >= 0; i--)
            {
                var view = Instantiate(cardPrefab, cardStack.transform);
                var rect = (RectTransform)view.transform;
                rect.sizeDelta = StackCardSize;
                int depth = Mathf.Min(i, 3); // the first cards peek out below the top one, so it looks like a stack
                rect.anchoredPosition = new Vector2(depth * 6, -depth * 6);
                view.Show(pack.Cards[i]);
                views.Insert(0, view); // keep pack order: views[0] is the top card
            }

            StartCoroutine(RevealRoutine(views, fromFront));
        }

        // One coroutine runs the whole reveal as a simple script: wait for a tap, flip, wait, send away, repeat.
        private IEnumerator RevealRoutine(List<CardView> views, bool fromFront)
        {
            // Opened from the front, every card of the pack lies face up; from the back they are all hidden until flipped.
            foreach (var view in views)
            {
                view.SetFoil(reveal.FoilFor(view.Card.Rarity)); // before showing the face, so it never shows square corners
                if (fromFront) view.ShowFace();
            }

            for (int i = 0; i < views.Count; i++)
            {
                if (fromFront) views[i].BeginSpecial(); // its glow starts when it is the top card
                else
                {
                    int n = i + 1, total = views.Count;
                    SetStatus(() => (Loc.Get("reveal.cardOf", n, total), Loc.Get("reveal.tapFlip")));
                    yield return WaitForTap();
                    SfxPlayer.Flip();
                    yield return views[i].Flip();
                }
                if (_packIsNew[i]) views[i].MarkNew(reveal.Theme);
                reveal.Play((RectTransform)views[i].transform, views[i].Card.Rarity);

                var rarity = views[i].Card.Rarity;
                int cardNo = i + 1, cardTotal = views.Count;
                SetStatus(() => (Loc.Get("reveal.cardOf", cardNo, cardTotal), rarity >= Rarity.Rare ? Loc.Get("reveal.rareNext", Loc.RarityName(rarity)) : Loc.Get("reveal.tapNext")));
                yield return WaitForTap();
                SfxPlayer.Away();
                yield return views[i].Dismiss();
            }
            ShowOverview(views);
        }

        // Taps during an animation are dropped, because _tapped is cleared before we start waiting.
        private IEnumerator WaitForTap()
        {
            _tapped = false;
            while (!_tapped) yield return null;
        }

        private void OnStackTapped() => _tapped = true;

        // Reuses the same card objects (and their loaded textures) in the grid.
        private void ShowOverview(List<CardView> views)
        {
            foreach (var view in views)
            {
                view.transform.SetParent(cardGrid, false);
                view.ResetForGrid();
            }
            cardStack.gameObject.SetActive(false);
            cardGrid.gameObject.SetActive(true);
            int count = views.Count;
            SetStatus(() => (Loc.Get("overview.title"), Loc.Get("overview.count", count)));
            SetButtonLabel("overview.newPack");
            _menu.SetBarVisible(true);
            openPackButton.gameObject.SetActive(true);
            openPackButton.interactable = true;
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
            if (_buttonLabelKey != null) openPackButton.GetComponentInChildren<Text>().text = Loc.Get(_buttonLabelKey);
        }

        private Text CreateHint()
        {
            var go = new GameObject("Hint", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(statusText.transform.parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(0f, 1f); rect.anchorMax = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(0f, -292f);
            rect.sizeDelta = new Vector2(-120f, 44f);
            var text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); // the hint is small text: plain font
            text.fontSize = 38;
            text.color = UiStyle.TextDim;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            return text;
        }
    }
}
