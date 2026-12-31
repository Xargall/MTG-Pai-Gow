using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using MtgPaiGow.Core;

namespace MtgPaiGow.Client
{
    /// <summary>
    /// The battle tab, built in code. First the choice of a set, then the deck builder: four mini-decks of three cards
    /// from the own pack (drag a card into a deck, or tap it for the marked one), then four rounds against the AI,
    /// shown on the <see cref="BattleStage"/>.
    /// </summary>
    // shortcut: a running battle lives in memory only, closing the app loses it (and the pack it cost); save it if that happens.
    public class BattleView : MonoBehaviour
    {
        private static readonly Vector2 CardSize = new Vector2(160, 223); // card ratio 63:88
        private const float SlotCardGap = 172f, DeckHeight = 300f, DeckWidth = 525f;

        private RectTransform _choose, _choices, _build;
        private Func<string, Pack[]> _openPacks;
        /// <summary>Loads a set before its packs are opened, false if it cannot; set by the controller.</summary>
        public Func<string, System.Threading.Tasks.Task<bool>> Load;
        private bool _beginning;
        private UiTheme _theme;
        private Pack _own, _ai;
        private Func<Card, IReadOnlyList<Ability>> _notes;

        private readonly List<CollectionCell> _cells = new List<CollectionCell>();
        private readonly RectTransform[] _homes = new RectTransform[14]; // the place of each card in the pack area
        private readonly List<int>[] _decks = new List<int>[Battle.Decks]; // indices into the own pack
        private readonly Image[] _deckImages = new Image[Battle.Decks];
        private readonly TMP_Text[] _deckTexts = new TMP_Text[Battle.Decks];
        private readonly RectTransform[,] _slots = new RectTransform[Battle.Decks, Battle.CardsPerDeck];
        private Button _fight;
        private TMP_Text _note;
        private int _active; // the deck a tapped card goes into

        // the rounds
        private BattleStage _stage;
        private readonly RectTransform[] _panels = new RectTransform[Battle.Decks]; // move from the builder to the rounds
        private readonly CardDrag[] _panelDrags = new CardDrag[Battle.Decks];
        private TMP_Text _chooseNote;
        private List<List<Card>> _aiDecks;
        private readonly List<Round> _rounds = new List<Round>();
        private readonly bool[] _fought = new bool[Battle.Decks];
        private readonly Outcome?[] _results = new Outcome?[Battle.Decks]; // per own deck, once its round is over
        private readonly GameObject[] _playedMarks = new GameObject[Battle.Decks];
        private BattleStage.Show _shown; // the fought round on the board; null while a deck is being chosen
        private Action<IReadOnlyList<Card>> _award;
        private Func<(System.Threading.Tasks.Task<(List<Card> cards, HashSet<string> fresh)> pack, int missing)> _countWin;
        private (List<Card> cards, HashSet<string> fresh) _promo; // cards won and not shown yet: they appear when the last round has been told
        private List<Card> _laid; // the deck on the table, in lane order; null while none is chosen
        private int _laidDeck;
        private bool _fighting;
        private bool _busy; // a round is being played out; the rules already have its result

        /// <summary>Creates the hidden view on the safe area, between the title and the bottom bar.</summary>
        /// <param name="openPacks">Given a set code, spends a pack and returns the player's and the AI's; null when there is none left.</param>
        /// <param name="award">Adds the cards the player won to the collection.</param>
        public static BattleView Create(Transform safeArea, UiTheme theme,
                                        Func<string, Pack[]> openPacks, Action<IReadOnlyList<Card>> award,
                                        Func<(System.Threading.Tasks.Task<(List<Card> cards, HashSet<string> fresh)> pack, int missing)> countWin)
        {
            var go = new GameObject("Battle", typeof(RectTransform), typeof(BattleView));
            go.layer = safeArea.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(safeArea, false);
            rect.SetAsFirstSibling(); // the bars stay on top
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(0, MainMenu.BarHeight);
            rect.offsetMax = new Vector2(0, -(TopBar.Height + 120f)); // room for the screen title
            var view = go.GetComponent<BattleView>();
            view._theme = theme;
            view._openPacks = openPacks;
            view._award = award;
            view._countWin = countWin;
            var words = new CardNotes(theme.cardWords.text);
            view._notes = new NoteBook(words, theme.cardNotes.Select(file => file.text)).For;
            view.BuildChoice();
            view.BuildDeckBuilder();
            view._stage = BattleStage.Create(rect, theme);
            view._stage.Notes = view._notes;
            view._stage.Next += view.Continue;
            view._stage.Fight += view.Play;
            view._stage.Asked += () => view._busy = false;
            view._stage.Swapped += (a, c) => (view._laid[a], view._laid[c]) = (view._laid[c], view._laid[a]);
            view._stage.gameObject.SetActive(false);
            go.SetActive(false);
            return view;
        }

        // Leaving the tab stops a running round (Unity ends its coroutine); coming back shows the result.
        private void OnEnable()
        {
            Loc.LanguageChanged += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            Loc.LanguageChanged -= Refresh;
            _busy = false;
        }

        private void BuildChoice()
        {
            _choose = Child("Choose", transform, Vector2.zero, Vector2.one);
            var hint = Text(_choose, "Hint", UiStyle.Body, new Vector2(0.5f, 0.93f), new Vector2(960, 140));
            LocalizedText.Bind(hint, () => Loc.Get("battle.choose"));

            _chooseNote = Text(_choose, "Note", UiStyle.Body, new Vector2(0.5f, 0.19f), new Vector2(960, 70));
            var help = Text(_choose, "Help", 30, new Vector2(0.5f, 0.09f), new Vector2(960, 230));
            help.color = UiStyle.TextDim;
            LocalizedText.Bind(help, () => Loc.Get("battle.help"));

            _choices = SetSelectView.ScrollArea(Child("Sets", _choose, new Vector2(0, 0.24f), new Vector2(1, 0.87f)));
            var grid = _choices.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(350, 625);
            grid.spacing = new Vector2(30, 35);
            grid.padding = new RectOffset(0, 0, 30, 30);
            grid.childAlignment = TextAnchor.UpperCenter;
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
        }

        /// <summary>The token cards of a set (and whose side asks), shown when a fight makes a token.</summary>
        public Func<string, bool, IReadOnlyList<Card>> TokenPictures { set => _stage.TokenPictures = value; }

        /// <summary>Shows one booster per set to fight with; call it again when the player got a new set.</summary>
        public void SetSets(IReadOnlyList<(string code, string name, Card cover)> sets)
        {
            foreach (Transform child in _choices) Destroy(child.gameObject);
            for (int i = 0; i < sets.Count; i++)
            {
                var (code, name, cover) = sets[i];
                var cell = Child("Battle " + code, _choices, new Vector2(0.5f, 1), new Vector2(0.5f, 1));
                cell.gameObject.AddComponent<Image>().color = Color.clear; // the whole booster takes the tap
                cell.gameObject.AddComponent<Button>().onClick.AddListener(() => Begin(code));
                SetSelectView.CreateBooster(cell, code, name, cover, i, _theme, 0.625f);
            }
        }

        private void BuildDeckBuilder()
        {
            _build = Child("Build", transform, Vector2.zero, Vector2.one);
            for (int d = 0; d < Battle.Decks; d++)
            {
                int deck = d;
                _decks[d] = new List<int>();
                var panel = Child("Deck " + (d + 1), _build, new Vector2(0.5f, 1), new Vector2(0.5f, 1));
                panel.sizeDelta = new Vector2(DeckWidth, DeckHeight);
                _deckImages[d] = panel.gameObject.AddComponent<Image>();
                panel.gameObject.AddComponent<Button>().onClick.AddListener(() => { if (_fighting) Lay(deck); else { _active = deck; Refresh(); } });
                _panels[d] = panel;
                _panelDrags[d] = CardDrag.Add(panel.gameObject, null); // the layer follows in MovePanels
                _panelDrags[d].Allowed = () => CanLay(deck);
                _panelDrags[d].Dropped += (screen, camera) => { if (_stage.IsOnTable(screen, camera)) Lay(deck); };
                _deckTexts[d] = Text(panel, "Stats", 30, new Vector2(0.5f, 1), new Vector2(DeckWidth - 20, 70));
                _deckTexts[d].rectTransform.anchoredPosition = new Vector2(0, -32);
                for (int s = 0; s < Battle.CardsPerDeck; s++)
                {
                    var slot = Child("Slot", panel, new Vector2(0.5f, 0), new Vector2(0.5f, 0));
                    slot.sizeDelta = new Vector2(160, 223);
                    slot.anchoredPosition = new Vector2((s - 1) * SlotCardGap, 122);
                    var image = slot.gameObject.AddComponent<Image>();
                    image.color = UiStyle.Track;
                    image.raycastTarget = false; // a tap on an empty slot selects the deck
                    _slots[d, s] = slot;
                }
            }

            float top = 2 * (DeckHeight + 10f) + 10f;
            for (int i = 0; i < _homes.Length; i++)
            {
                var home = Child("Home", _build, new Vector2(0.5f, 1), new Vector2(0.5f, 1));
                home.sizeDelta = CardSize;
                home.anchoredPosition = new Vector2((i % 5 - 2) * (CardSize.x + 14), -top - CardSize.y / 2f - (i / 5) * (CardSize.y + 10));
                var image = home.gameObject.AddComponent<Image>();
                image.color = UiStyle.Track;
                image.raycastTarget = false;
                _homes[i] = home;
            }

            _fight = MainMenu.AddButton("Fight", _build, _theme, new Vector2(560, UiStyle.MinTouch), new Vector2(0.5f, 0));
            ((RectTransform)_fight.transform).anchoredPosition = new Vector2(0, 70);
            var label = MainMenu.AddText("Label", (RectTransform)_fight.transform, UiStyle.H1, UiStyle.AccentText, new Vector2(0.5f, 0.5f), new Vector2(520, 100), _theme.titleFont);
            LocalizedText.Bind(label, () => Loc.Get("battle.fight"));
            _note = Text(_build, "Note", UiStyle.Caption, new Vector2(0.5f, 0), new Vector2(960, 60));
            _note.rectTransform.anchoredPosition = new Vector2(0, 160);
            _fight.onClick.AddListener(StartRounds);
            _build.gameObject.SetActive(false);
        }

        // Puts the four deck panels into the builder (top) or into the tray of the board (bottom).
        private void MovePanels(bool rounds)
        {
            for (int d = 0; d < Battle.Decks; d++)
            {
                var panel = _panels[d];
                _panelDrags[d].enabled = false; // ends a glide before the panel gets its new place
                panel.SetParent(rounds ? _stage.Tray : _build, false);
                _panelDrags[d].Layer = panel.parent;
                _panelDrags[d].enabled = rounds;
                panel.anchorMin = panel.anchorMax = new Vector2(0.5f, rounds ? 0 : 1);
                float row = DeckHeight + 10f, y = DeckHeight / 2f;
                panel.anchoredPosition = new Vector2(d % 2 == 0 ? -268 : 268,
                    rounds ? y + 10f + (1 - d / 2) * row : -y - (d / 2) * row);
                panel.GetComponent<CanvasGroup>().alpha = 1f;
            }
        }

        private void StartRounds()
        {
            if (!Battle.AreValid(_decks.Select(d => (IReadOnlyList<Card>)d.Select(i => _own.Cards[i]).ToList()).ToList(), _own.Cards)) return;
            _aiDecks = Battle.AiDecks(_ai.Cards, new System.Random());
            foreach (var card in _aiDecks.Concat(_decks.Select(d => d.Select(i => _own.Cards[i]).ToList())).SelectMany(d => d)) Preload(BattleTile.ArtUrl(card));
            _fighting = true;
            _rounds.Clear();
            _shown = null;
            Array.Clear(_fought, 0, _fought.Length);
            Array.Clear(_results, 0, _results.Length);
            _build.gameObject.SetActive(false);
            _stage.gameObject.SetActive(true);
            _laid = null;
            foreach (var cell in _cells) cell.GetComponent<CardDrag>().enabled = false; // from now on the whole deck is dragged
            MovePanels(true);
            Refresh();
        }

        // Puts the art into the disk cache, so that a card on the table does not show an empty frame.
        private static async void Preload(string url)
        {
            try { Destroy(await ImageLoader.LoadAsync(url)); }
            catch (Exception e) { Debug.LogException(e); }
        }

        private bool CanLay(int deck) => _fighting && !_busy && _shown == null && !_fought[deck];

        // The deck goes onto the table (and the one that lay there comes back). Its cards can then change lanes.
        private void Lay(int deck)
        {
            if (!CanLay(deck) || _laid != null && deck == _laidDeck) return; // laying it again would undo the lane order
            _laidDeck = deck;
            _laid = _decks[deck].Select(i => _own.Cards[i]).ToList();
            SfxPlayer.Flip();
            Refresh();
        }

        // The player starts the first round, then it alternates.
        private bool PlayerStarts => _rounds.Count % 2 == 0;

        // One round: the deck on the table against the AI's next one. Without a target choice the result is settled (and a
        // reward saved) right away, the animation only tells it. With one, every answer replays the rules from the start:
        // the same answers always give the same course, so the table just goes on where it stopped.
        private void Play()
        {
            if (_busy || _shown != null || _laid == null) return;
            var mine = _laid;
            var his = _aiDecks[_rounds.Count];
            bool starts = PlayerStarts;
            int number = _rounds.Count + 1;
            var picked = new List<int>();
            Round Fought()
            {
                int next = 0;
                return Battle.Fight(mine, his, starts, _notes, _ => next < picked.Count ? picked[next++] : (int?)null);
            }
            var show = new BattleStage.Show { Mine = mine, Ai = his };
            int deck = _laidDeck;
            void Judge()
            {
                var round = show.Round = Fought();
                if (round.Pending != null) return;
                show.Banner = () => Loc.Get("battle.round" + round.Outcome, number);
                show.Detail = () => round.Outcome == Outcome.Draw ? Loc.Get("battle.stall")
                    : round.PlayerPoison >= Battle.DeadlyPoison || round.AiPoison >= Battle.DeadlyPoison ? Loc.Get("battle.poisoned")
                    : Loc.Get("battle.life", round.PlayerLife, round.AiLife);
                show.Next = () => Loc.Get("battle.next");
                _rounds.Add(round);
                _results[deck] = round.Outcome;
                if (number < Battle.Decks) return;
                var outcome = Battle.Judge(_rounds);
                var won = Battle.Reward(outcome, _own.Cards, _ai.Cards);
                if (won.Count > 0) _award(won); // saved at once, like the cards of an opened pack
                show.Match = outcome;
                show.Banner = () => Loc.Get("battle.match" + outcome);
                int missing = 0;
                if (outcome == Outcome.Win)
                {
                    var promo = _countWin();
                    missing = promo.missing;
                    if (promo.pack != null) AwaitPromo(promo.pack);
                }
                show.Detail = () => Loc.Get("battle.cards", won.Count) + (missing > 0 ? "\n" + Loc.Get("promo.missing", missing) : "");
                show.Next = () => Loc.Get("battle.again");
            }
            show.Pick = answer =>
            {
                if (_busy || show.Round.Pending == null) return;
                picked.Add(answer);
                Judge();
                _busy = true;
                _stage.Resume(show, Done);
            };

            _laid = null;
            _fought[_laidDeck] = true;
            Judge();
            _shown = show;
            _busy = true;
            _stage.Play(show, number, Done);
        }

        // no Refresh: it would rebuild the table and end the effects
        private void Done()
        {
            _busy = false;
            ShowScore();
            ShowPromo();
        }

        private async void AwaitPromo(System.Threading.Tasks.Task<(List<Card> cards, HashSet<string> fresh)> pack)
        {
            var promo = await pack;
            if (this == null || promo.cards.Count == 0) return;
            _promo = promo;
            if (!_busy) ShowPromo(); // else the end of the effects shows it
        }

        private void ShowPromo()
        {
            if (_promo.cards == null || _shown == null || _shown.Match == null) return;
            PromoPackOverlay.Show(GetComponentInParent<Canvas>().rootCanvas.transform, _theme, _promo.cards, card => _promo.fresh.Contains(card.Id));
            _promo = default;
        }

        // The button under a finished round: on to the next one, or back to the choice of a set.
        private void Continue()
        {
            if (_busy) return;
            _shown = null;
            if (_rounds.Count == Battle.Decks)
            {
                _own = null;
                _fighting = false;
                _stage.gameObject.SetActive(false);
                _choose.gameObject.SetActive(true);
                return;
            }
            Refresh();
        }

        private async void Begin(string setCode)
        {
            if (_beginning) return; // a second tap while the set is still loading
            _beginning = true;
            bool ready = Load == null || await Load(setCode);
            _beginning = false;
            if (this == null || !ready) return; // the controller has said why
            var packs = _openPacks(setCode);
            LocalizedText.Bind(_chooseNote, () => packs == null ? Loc.Get("battle.noPack") : "");
            if (packs == null) return;
            MovePanels(false);
            _own = packs[0];
            _ai = packs[1];
            foreach (var cell in _cells) Destroy(cell.gameObject);
            _fighting = false;
            _cells.Clear();
            foreach (var deck in _decks) deck.Clear();
            _active = 0;
            _note.text = "";

            for (int i = 0; i < _own.Cards.Count; i++)
            {
                int index = i;
                var card = _own.Cards[i];
                var cell = CollectionCell.Create(_homes[i], card, 1, _theme, false);
                Fill((RectTransform)cell.transform);
                cell.Tapped += (_, __, ___) => Tap(index);

                var drag = CardDrag.Add(cell.gameObject, _build);
                drag.Dropped += (screen, camera) => Drop(index, screen, camera);

                BattleStage.AddValue(cell.transform, card, _notes);
                _cells.Add(cell);
            }
            _choose.gameObject.SetActive(false);
            _build.gameObject.SetActive(true);
            Refresh();
        }

        // A card in a deck goes home, a card at home goes into the marked deck (if that one has room).
        private void Tap(int index)
        {
            var holder = _decks.FirstOrDefault(d => d.Contains(index));
            if (_fighting) // in the rounds a tap on a card chooses its deck
            {
                if (holder != null) Lay(Array.IndexOf(_decks, holder));
                return;
            }
            if (holder != null)
            {
                holder.Remove(index);
                _active = Array.IndexOf(_decks, holder);
            }
            else
            {
                if (_decks[_active].Count == Battle.CardsPerDeck) return;
                _decks[_active].Add(index);
                if (_decks[_active].Count == Battle.CardsPerDeck) // full: on to the next one with room
                    for (int d = 0; d < Battle.Decks; d++)
                        if (_decks[d].Count < Battle.CardsPerDeck) { _active = d; break; }
            }
            _note.text = "";
            Refresh();
        }

        // A dragged card goes into the deck under the pointer if that has room, and home when dropped outside all decks.
        private void Drop(int index, Vector2 screen, Camera camera)
        {
            int target = Array.FindIndex(_panels, p => RectTransformUtility.RectangleContainsScreenPoint(p, screen, camera));
            if (target >= 0 && (_decks[target].Contains(index) || _decks[target].Count == Battle.CardsPerDeck)) return; // glides back
            foreach (var deck in _decks) deck.Remove(index);
            if (target >= 0) _decks[target].Add(index);
            Refresh();
        }

        // Puts every card where it belongs and updates the deck values, the marked deck and the button.
        private void Refresh()
        {
            if (_own == null) return;
            for (int i = 0; i < _cells.Count; i++) Place(_cells[i], _homes[i]);
            for (int d = 0; d < Battle.Decks; d++)
            {
                for (int s = 0; s < _decks[d].Count; s++) Place(_cells[_decks[d][s]], _slots[d, s]);
                _deckTexts[d].text = Loc.Get("battle.deck", d + 1);
                _deckImages[d].color = !_fighting && d == _active ? new Color(UiStyle.Accent.r, UiStyle.Accent.g, UiStyle.Accent.b, 0.35f) : UiStyle.Secondary;
            }
            _fight.interactable = _decks.All(d => d.Count == Battle.CardsPerDeck);
            _fight.GetComponent<SmoothPanel>().color = _fight.interactable ? Color.white : new Color(1f, 1f, 1f, 0.4f);
            if (_fighting && !_busy) RefreshRounds();
        }

        private void ShowScore() =>
            _stage.SetScore(Loc.Get("battle.score", _rounds.Count(r => r.Outcome == Outcome.Win), _rounds.Count(r => r.Outcome == Outcome.Loss)));

        // The board as it is between two animations.
        private void RefreshRounds()
        {
            // a round whose animation was cut short counts as shown; its score appears with it
            ShowScore();
            if (_shown != null && _shown.Round.Pending != null) // still open: play it again up to the choice
            {
                _busy = true;
                _stage.Play(_shown, _rounds.Count + 1, Done);
            }
            else if (_shown != null)
            {
                _stage.ShowResult(_shown, _rounds.Count);
                ShowPromo(); // the tab was left while the last round was still being told
            }
            else
                _stage.ShowChoice(_aiDecks[_rounds.Count], _rounds.Count, _laid,
                    Loc.Get(PlayerStarts ? "battle.youStart" : "battle.aiStarts") + "\n" + Loc.Get("battle.pick"),
                    Loc.Get(PlayerStarts ? "battle.attack" : "battle.defend"));
            for (int d = 0; d < Battle.Decks; d++)
                _panels[d].GetComponent<CanvasGroup>().alpha = _fought[d] ? 0.25f : _laid != null && d == _laidDeck ? 0.5f : 1f;
            for (int d = 0; d < Battle.Decks; d++) MarkPlayed(d);
        }

        // "Played: win" over a used deck, at full strength although the panel under it is pale.
        private void MarkPlayed(int deck)
        {
            if (_playedMarks[deck] != null) Destroy(_playedMarks[deck]);
            if (!_results[deck].HasValue) return;
            var mark = Child("Played", _panels[deck], new Vector2(0, 0.5f), new Vector2(1, 0.5f));
            mark.sizeDelta = new Vector2(0, 90);
            mark.gameObject.AddComponent<CanvasGroup>().ignoreParentGroups = true;
            var back = mark.gameObject.AddComponent<Image>();
            back.color = new Color(0f, 0f, 0.05f, 0.9f);
            back.raycastTarget = false;
            var text = Text(mark, "Result", UiStyle.Body, new Vector2(0.5f, 0.5f), new Vector2(DeckWidth - 20, 80));
            text.text = Loc.Get("battle.played" + _results[deck]);
            text.raycastTarget = false;
            _playedMarks[deck] = mark.gameObject;
        }

        private static void Place(CollectionCell cell, RectTransform parent)
        {
            if (cell.transform.parent != parent) cell.GetComponent<CardDrag>().GlideInto(parent);
        }

        private static void Fill(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static RectTransform Child(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin; rect.anchorMax = anchorMax;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static TMP_Text Text(RectTransform parent, string name, int size, Vector2 anchor, Vector2 area)
        {
            var text = MainMenu.AddText(name, parent, size, UiStyle.Text, anchor, area);
            text.raycastTarget = false;
            return text;
        }
    }
}
