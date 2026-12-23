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
    /// from the own pack. A tap on a card puts it into the marked deck, a tap in a deck takes it back.
    /// </summary>
    // shortcut: the rounds, the pack cost and the reward follow in the next step; until then nothing is spent or saved.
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

        /// <summary>Creates the hidden view on the safe area, between the title and the bottom bar.</summary>
        /// <param name="openPacks">Given a set code, returns the player's pack and Kai's.</param>
        public static BattleView Create(Transform safeArea, UiTheme theme, IReadOnlyList<(string code, string name, Card cover)> sets,
                                        Func<string, Pack[]> openPacks)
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
            view.BuildChoice(sets);
            view.BuildDeckBuilder();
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
                panel.anchoredPosition = new Vector2(d % 2 == 0 ? -268 : 268, -DeckHeight / 2f - (d / 2) * (DeckHeight + 10f));
                _deckImages[d] = panel.gameObject.AddComponent<Image>();
                panel.gameObject.AddComponent<Button>().onClick.AddListener(() => { _active = deck; Refresh(); });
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
            _fight.onClick.AddListener(() => _note.text = Loc.Get("battle.soon"));
            _build.gameObject.SetActive(false);
        }

        private void Begin(string setCode)
        {
            var packs = _openPacks(setCode);
            _own = packs[0];
            _kai = packs[1];
            foreach (var cell in _cells) Destroy(cell.gameObject);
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

                // what the card does in a fight, readable without reading the card
                var (attack, defense) = Battle.Strength(new[] { card });
                var chip = Child("Value", cell.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1));
                chip.sizeDelta = new Vector2(100, 44);
                chip.anchoredPosition = new Vector2(0, -66); // over the art, the name stays readable
                var back = chip.gameObject.AddComponent<Image>();
                back.color = new Color(0f, 0f, 0.05f, 0.92f);
                back.raycastTarget = false;
                var value = Text(chip, "Text", 32, new Vector2(0.5f, 0.5f), chip.sizeDelta);
                value.text = card.Power != null || card.TypeLine.Contains("Creature") ? attack + "/" + defense : card.IsLand ? "–" : "+" + attack;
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
                _deckImages[d].color = d == _active ? new Color(UiStyle.Accent.r, UiStyle.Accent.g, UiStyle.Accent.b, 0.35f) : UiStyle.Secondary;
            }
            _fight.interactable = _decks.All(d => d.Count == Battle.CardsPerDeck);
            _fight.GetComponent<SmoothPanel>().color = _fight.interactable ? Color.white : new Color(1f, 1f, 1f, 0.4f);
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
