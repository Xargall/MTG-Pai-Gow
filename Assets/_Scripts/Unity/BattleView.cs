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
    /// from the own pack (a tap puts a card into the marked deck or takes it back), then four rounds against Kai.
    /// </summary>
    // shortcut: a running battle lives in memory only, closing the app loses it (and the pack it cost); save it if that happens.
    public class BattleView : MonoBehaviour
    {
        private static readonly Vector2 CardSize = new Vector2(160, 223); // card ratio 63:88
        private const float SlotCardGap = 172f, DeckHeight = 300f, DeckWidth = 525f;

        private RectTransform _choose, _build;
        private Func<string, Pack[]> _openPacks;
        private UiTheme _theme;
        private Pack _own, _kai;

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
        private RectTransform _fightRoot, _kaiArea;
        private readonly RectTransform[] _panels = new RectTransform[Battle.Decks]; // move from the builder to the rounds
        private readonly RectTransform[] _kaiSlots = new RectTransform[Battle.CardsPerDeck];
        private TMP_Text _score, _kaiText, _message, _chooseNote;
        private Button _again;
        private List<List<Card>> _kaiDecks;
        private readonly List<Round> _rounds = new List<Round>();
        private readonly bool[] _fought = new bool[Battle.Decks];
        private Func<string> _say, _kaiSay; // kept so that a language switch can write the texts again
        private Action<IReadOnlyList<Card>> _award;
        private bool _fighting;

        /// <summary>Creates the hidden view on the safe area, between the title and the bottom bar.</summary>
        /// <param name="openPacks">Given a set code, spends a pack and returns the player's and Kai's; null when there is none left.</param>
        /// <param name="award">Adds the cards the player won to the collection.</param>
        public static BattleView Create(Transform safeArea, UiTheme theme, IReadOnlyList<(string code, string name, Card cover)> sets,
                                        Func<string, Pack[]> openPacks, Action<IReadOnlyList<Card>> award)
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
            view.BuildChoice(sets);
            view.BuildDeckBuilder();
            view.BuildRounds();
            go.SetActive(false);
            return view;
        }

        private void OnEnable() => Loc.LanguageChanged += Refresh;
        private void OnDisable() => Loc.LanguageChanged -= Refresh;

        private void BuildChoice(IReadOnlyList<(string code, string name, Card cover)> sets)
        {
            _choose = Child("Choose", transform, Vector2.zero, Vector2.one);
            var hint = Text(_choose, "Hint", UiStyle.Body, new Vector2(0.5f, 0.93f), new Vector2(960, 140));
            LocalizedText.Bind(hint, () => Loc.Get("battle.choose"));

            _chooseNote = Text(_choose, "Note", UiStyle.Body, new Vector2(0.5f, 0.12f), new Vector2(960, 140));

            // shortcut: two boosters per row without scrolling, like Home; add the ScrollRect with the fifth set.
            for (int i = 0; i < sets.Count; i++)
            {
                var (code, name, cover) = sets[i];
                var cell = Child("Battle " + code, _choose, new Vector2(0.5f, 1), new Vector2(0.5f, 1));
                cell.sizeDelta = new Vector2(350, 625);
                cell.anchoredPosition = new Vector2(i % 2 == 0 ? -190 : 190, -510 - 660 * (i / 2));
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
                panel.gameObject.AddComponent<CanvasGroup>();
                panel.gameObject.AddComponent<Button>().onClick.AddListener(() => { if (_fighting) Play(deck); else { _active = deck; Refresh(); } });
                _panels[d] = panel;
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

        private void BuildRounds()
        {
            _fightRoot = Child("Rounds", transform, Vector2.zero, Vector2.one);
            _score = Text(_fightRoot, "Score", UiStyle.H1, new Vector2(0.5f, 1), new Vector2(960, 70));
            _score.rectTransform.anchoredPosition = new Vector2(0, -45);

            _kaiArea = Child("Kai", _fightRoot, new Vector2(0.5f, 1), new Vector2(0.5f, 1));
            _kaiArea.sizeDelta = new Vector2(700, 360);
            _kaiArea.anchoredPosition = new Vector2(0, -270);
            var back = _kaiArea.gameObject.AddComponent<Image>();
            back.color = UiStyle.Secondary;
            back.raycastTarget = false;
            _kaiText = Text(_kaiArea, "Stats", 34, new Vector2(0.5f, 1), new Vector2(680, 60));
            _kaiText.rectTransform.anchoredPosition = new Vector2(0, -36);
            for (int s = 0; s < Battle.CardsPerDeck; s++)
            {
                var slot = Child("Slot", _kaiArea, new Vector2(0.5f, 0), new Vector2(0.5f, 0));
                slot.sizeDelta = new Vector2(190, 265);
                slot.anchoredPosition = new Vector2((s - 1) * 205f, 145);
                var image = slot.gameObject.AddComponent<Image>();
                image.color = UiStyle.Track;
                image.raycastTarget = false;
                _kaiSlots[s] = slot;
            }

            _message = Text(_fightRoot, "Message", UiStyle.Body, new Vector2(0.5f, 1), new Vector2(980, 330));
            _message.rectTransform.anchoredPosition = new Vector2(0, -640);

            _again = MainMenu.AddButton("Again", _fightRoot, _theme, new Vector2(560, UiStyle.MinTouch), new Vector2(0.5f, 0));
            ((RectTransform)_again.transform).anchoredPosition = new Vector2(0, 300);
            var label = MainMenu.AddText("Label", (RectTransform)_again.transform, UiStyle.H1, UiStyle.AccentText, new Vector2(0.5f, 0.5f), new Vector2(520, 100), _theme.titleFont);
            LocalizedText.Bind(label, () => Loc.Get("battle.again"));
            _again.onClick.AddListener(() =>
            {
                _own = null;
                _fighting = false;
                _fightRoot.gameObject.SetActive(false);
                _choose.gameObject.SetActive(true);
            });
            _fightRoot.gameObject.SetActive(false);
        }

        // Puts the four deck panels into the builder (top) or into the rounds (bottom).
        private void MovePanels(bool rounds)
        {
            for (int d = 0; d < Battle.Decks; d++)
            {
                var panel = _panels[d];
                panel.SetParent(rounds ? _fightRoot : _build, false);
                panel.anchorMin = panel.anchorMax = new Vector2(0.5f, rounds ? 0 : 1);
                float row = DeckHeight + 10f, y = DeckHeight / 2f;
                panel.anchoredPosition = new Vector2(d % 2 == 0 ? -268 : 268,
                    rounds ? y + 10f + (1 - d / 2) * row : -y - (d / 2) * row);
                panel.gameObject.SetActive(true);
                panel.GetComponent<CanvasGroup>().alpha = 1f;
            }
        }

        private void StartRounds()
        {
            if (!Battle.AreValid(_decks.Select(d => (IReadOnlyList<Card>)d.Select(i => _own.Cards[i]).ToList()).ToList(), _own.Cards)) return;
            _kaiDecks = Battle.KaiDecks(_kai.Cards, new System.Random());
            _fighting = true;
            _rounds.Clear();
            Array.Clear(_fought, 0, _fought.Length);
            ClearKai();
            _kaiSay = () => Loc.Get("battle.kaiHidden");
            _say = () => Loc.Get("battle.pick");
            _build.gameObject.SetActive(false);
            _fightRoot.gameObject.SetActive(true);
            _again.gameObject.SetActive(false);
            MovePanels(true);
            Refresh();
        }

        private void ClearKai()
        {
            foreach (var slot in _kaiSlots)
                foreach (Transform child in slot) Destroy(child.gameObject);
        }

        // One round: the chosen deck against Kai's next one.
        private void Play(int deck)
        {
            if (_fought[deck] || _rounds.Count == Battle.Decks) return;
            _fought[deck] = true;
            var mine = _decks[deck].Select(i => _own.Cards[i]).ToList();
            var his = _kaiDecks[_rounds.Count];
            var round = Battle.Fight(mine, his);
            _rounds.Add(round);

            ClearKai();
            for (int s = 0; s < his.Count; s++)
            {
                var cell = CollectionCell.Create(_kaiSlots[s], his[s], 1, _theme, false);
                Fill((RectTransform)cell.transform);
                AddValue(cell.transform, his[s]);
            }
            var a = Battle.Strength(mine);
            var b = Battle.Strength(his);
            _kaiSay = () => "Kai   " + Loc.Get("battle.stats", b.attack, b.defense);

            _panels[deck].GetComponent<CanvasGroup>().alpha = 0.35f; // used up
            string Result() => Loc.Get("battle.round" + round.Outcome, _rounds.Count);
            string Blows() => Loc.Get("battle.blows", Math.Max(0, a.attack - b.defense), Math.Max(0, b.attack - a.defense));
            string Lives() => Loc.Get("battle.life", round.PlayerLife, round.KaiLife);
            _say = () => Result() + "\n" + Blows() + "\n" + Lives();

            if (_rounds.Count == Battle.Decks) Finish(Result, Blows, Lives);
            Refresh();
        }

        private void Finish(Func<string> result, Func<string> blows, Func<string> lives)
        {
            var outcome = Battle.Judge(_rounds);
            var won = Battle.Reward(outcome, _own.Cards, _kai.Cards);
            if (won.Count > 0) _award(won); // saved at once, like the cards of an opened pack
            _say = () => result() + "\n" + blows() + "\n" + lives() + "\n\n<b>" + Loc.Get("battle.match" + outcome) + "</b>\n" + Loc.Get("battle.cards", won.Count);
            foreach (var panel in _panels) panel.gameObject.SetActive(false); // make room for the result
            _again.gameObject.SetActive(true);
        }

        private void Begin(string setCode)
        {
            var packs = _openPacks(setCode);
            _chooseNote.text = packs == null ? Loc.Get("battle.noPack") : "";
            if (packs == null) return;
            MovePanels(false);
            _own = packs[0];
            _kai = packs[1];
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

                AddValue(cell.transform, card);
                _cells.Add(cell);
            }
            _choose.gameObject.SetActive(false);
            _build.gameObject.SetActive(true);
            Refresh();
        }

        // What the card does in a fight, readable without reading the card.
        private static void AddValue(Transform cell, Card card)
        {
            var (attack, defense) = Battle.Strength(new[] { card });
            var chip = Child("Value", cell, new Vector2(0.5f, 1), new Vector2(0.5f, 1));
            chip.sizeDelta = new Vector2(100, 44);
            chip.anchoredPosition = new Vector2(0, -66); // over the art, the name stays readable
            var back = chip.gameObject.AddComponent<Image>();
            back.color = new Color(0f, 0f, 0.05f, 0.92f);
            back.raycastTarget = false;
            var value = Text(chip, "Text", 32, new Vector2(0.5f, 0.5f), chip.sizeDelta);
            value.text = card.Power != null || card.TypeLine.Contains("Creature") ? attack + "/" + defense : card.IsLand ? "–" : "+" + attack;
        }

        // A card in a deck goes home, a card at home goes into the marked deck (if that one has room).
        private void Tap(int index)
        {
            var holder = _decks.FirstOrDefault(d => d.Contains(index));
            if (_fighting) // in the rounds a tap on a card chooses its deck
            {
                if (holder != null) Play(Array.IndexOf(_decks, holder));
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

        // Puts every card where it belongs and updates the deck values, the marked deck and the button.
        private void Refresh()
        {
            if (_own == null) return;
            for (int i = 0; i < _cells.Count; i++) Place(_cells[i], _homes[i]);
            for (int d = 0; d < Battle.Decks; d++)
            {
                for (int s = 0; s < _decks[d].Count; s++) Place(_cells[_decks[d][s]], _slots[d, s]);
                var (attack, defense) = Battle.Strength(_decks[d].Select(i => _own.Cards[i]));
                _deckTexts[d].text = Loc.Get("battle.deck", d + 1) + "   " + Loc.Get("battle.stats", attack, defense);
                _deckImages[d].color = !_fighting && d == _active ? new Color(UiStyle.Accent.r, UiStyle.Accent.g, UiStyle.Accent.b, 0.35f) : UiStyle.Secondary;
            }
            _fight.interactable = _decks.All(d => d.Count == Battle.CardsPerDeck);
            _fight.GetComponent<SmoothPanel>().color = _fight.interactable ? Color.white : new Color(1f, 1f, 1f, 0.4f);
            if (!_fighting) return;
            _score.text = Loc.Get("battle.score", _rounds.Count(r => r.Outcome == Outcome.Win), _rounds.Count(r => r.Outcome == Outcome.Loss));
            _kaiText.text = _kaiSay();
            _message.text = _say();
        }

        private static void Place(CollectionCell cell, RectTransform parent)
        {
            if (cell.transform.parent == parent) return;
            cell.transform.SetParent(parent, false);
            Fill((RectTransform)cell.transform);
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
