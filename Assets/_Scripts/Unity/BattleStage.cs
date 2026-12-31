using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using MtgPaiGow.Core;

namespace MtgPaiGow.Client
{
    /// <summary>
    /// The table of the rounds: the AI on top, the player below, three lanes in which card faces card. It shows what
    /// the rules decided and asks for the player's targets. A tap skips the animation; the deck panels live in <see cref="Tray"/>.
    /// </summary>
    public class BattleStage : MonoBehaviour, IPointerClickHandler
    {
        /// <summary>Everything about one fought round that the table needs.</summary>
        public class Show
        {
            public IReadOnlyList<Card> Mine, Ai;
            public Round Round;
            public Outcome? Match;          // set after the last round
            public Func<string> Banner, Detail, Next;
            public Action<int> Pick;        // the player's answer to Round.Pending: which target or mode
        }

        // One side of the table: its three places, what lies on them and the header with the life.
        private class Side
        {
            public RectTransform Header;
            public readonly RectTransform[] Places = new RectTransform[Battle.CardsPerDeck];
            public readonly BattleTile[] Tiles = new BattleTile[Battle.CardsPerDeck];
            public RectTransform Grave; // the fallen cards of the round, the last one on top
            public readonly Image[] Stones = new Image[Battle.Life];
            public TMP_Text Life, Initial, Poison;
            public Color Color;
            public int Toward; // the direction of the other side: 1 up, -1 down
        }

        private const float LaneGap = 336f, TileWidth = 306f;
        private const string FastKey = "battleFast";

        private UiTheme _theme;
        private RectTransform _board, _table, _line, _band;
        private readonly Side _mine = new Side { Color = new Color(0.35f, 0.7f, 1f), Toward = 1 };
        private readonly Side _ai = new Side { Color = new Color(1f, 0.4f, 0.55f), Toward = -1 };
        private readonly GameObject[] _covers = new GameObject[Battle.CardsPerDeck];
        private readonly CanvasGroup[] _aiPiles = new CanvasGroup[Battle.Decks];
        private TMP_Text _score, _message, _banner, _speedLabel, _nextLabel, _fightLabel, _myName;
        private Button _next, _fight;
        private GameObject _detail;
        private RawImage _detailImage, _surface;
        private BattleFx _fx;
        private bool _skip;
        private bool _dealt; // the cards of the round lie on the table (a lane can be empty again)
        private Show _playing;
        private int _played, _me, _him; // steps of the round already shown, and the life after them
        private readonly List<GameObject> _marks = new List<GameObject>(); // outlines of a pending choice

        /// <summary>The card texts, for the values on the tiles.</summary>
        public Func<Card, IReadOnlyList<Ability>> Notes;

        /// <summary>The token cards that can show a token of this set, for the player (true) or the AI.</summary>
        public Func<string, bool, IReadOnlyList<Card>> TokenPictures;

        /// <summary>The place for the deck panels, at the bottom; it slides away while a round is played.</summary>
        public RectTransform Tray { get; private set; }

        /// <summary>The button under a finished round (next round or new battle) was tapped.</summary>
        public event Action Next;

        /// <summary>The button on the table was tapped: the laid deck fights.</summary>
        public event Action Fight;

        /// <summary>The round stopped and waits for a target.</summary>
        public event Action Asked;

        /// <summary>The player moved a card into another lane; the two cards change places.</summary>
        public event Action<int, int> Swapped;

        private static float Speed => PlayerPrefs.GetInt(FastKey, 0) == 1 ? 2f : 1f;

        public static BattleStage Create(Transform parent, UiTheme theme)
        {
            var root = Child("Rounds", parent, Vector2.zero, Vector2.one);
            var stage = root.gameObject.AddComponent<BattleStage>();
            stage._theme = theme;
            stage.Build(root);
            return stage;
        }

        private void Build(RectTransform root)
        {
            var catcher = root.gameObject.AddComponent<Image>(); // a tap anywhere on the table skips
            catcher.color = Color.clear;

            _board = Child("Board", root, Vector2.zero, Vector2.one);
            _table = At(Child("Table", _board, Top, Top), 0, 0, 1050, 0);
            // the AI's red light falls on the table from above, the player's blue from below
            Panel(_table, new Color(0.30f, 0.10f, 0.20f, 0.96f), new Color(0.07f, 0.17f, 0.33f, 0.96f), new Color(0.96f, 0.76f, 0.28f, 0.55f), 44f, 4f);
            var surface = Child("Surface", _table, Vector2.zero, Vector2.one).gameObject.AddComponent<RawImage>();
            surface.rectTransform.offsetMin = new Vector2(4, 4); // inside the gold border
            surface.rectTransform.offsetMax = new Vector2(-4, -4);
            surface.material = new Material(_theme.cardPlain); // own copy: Arrange sets the corners to the table's shape
            surface.texture = _theme.tableSurface;
            surface.color = new Color(1f, 1f, 1f, 0.5f); // the red and blue light shines through
            surface.raycastTarget = false;
            _surface = surface;
            _line = At(Child("CentreLine", _board, Top, Top), 0, 0, 980, 3);
            var line = _line.gameObject.AddComponent<Image>();
            line.color = new Color(0.96f, 0.76f, 0.28f, 0.35f);
            line.raycastTarget = false;

            BuildSide(_ai, "Ai");
            BuildSide(_mine, "Mine");
            for (int s = 0; s < Battle.CardsPerDeck; s++)
            {
                var cover = Child("Cover", _ai.Places[s], Vector2.zero, Vector2.one);
                CardBack(cover, 22f);
                Label(cover, "Mark", 90, 0, 200, Middle).text = "?";
                _covers[s] = cover.gameObject;
            }
            for (int i = 0; i < _aiPiles.Length; i++) // his four mini-decks; a fought one turns pale
            {
                var pile = At(Child("Pile", _ai.Header, Middle, Middle), 185 + i * 44, 0, 38, 54);
                CardBack(pile, 6f);
                _aiPiles[i] = pile.gameObject.AddComponent<CanvasGroup>();
            }
            Label(_ai.Header, "Name", 38, 0, 110, Middle).rectTransform.anchoredPosition = new Vector2(-375, 0);
            _myName = Label(_mine.Header, "Name", 38, 0, 110, Middle);
            _myName.rectTransform.anchoredPosition = new Vector2(-375, 0);
            _score = Label(_mine.Header, "Score", 38, 0, 320, Middle);
            _score.rectTransform.anchoredPosition = new Vector2(270, 0);

            Tray = Child("Tray", root, Vector2.zero, Vector2.one);

            var fx = Child("Fx", root, Vector2.zero, Vector2.one);
            _fx = fx.gameObject.AddComponent<BattleFx>();
            _fx.Init(_theme, _board);

            _band = At(Child("Band", root, Top, Top), 0, 0, 1000, 0);
            _message = Label(_band, "Message", 36, 0, 960, Middle);
            _banner = Label(_band, "Banner", UiStyle.Display, 34, 980, Middle);
            _banner.font = _theme.titleFont;
            _banner.textWrappingMode = TextWrappingModes.NoWrap; // one line: longer texts shrink
            _banner.enableAutoSizing = true;
            _banner.fontSizeMax = UiStyle.Display;
            _banner.fontSizeMin = 36;
            _fight = MainMenu.AddButton("Attack", _band, _theme, new Vector2(520, UiStyle.MinTouch), Middle);
            _fightLabel = MainMenu.AddText("Label", (RectTransform)_fight.transform, UiStyle.H1, UiStyle.AccentText, Middle, new Vector2(480, 100), _theme.titleFont);
            _fight.onClick.AddListener(() => Fight?.Invoke());

            var speed = MainMenu.AddButton("Speed", root, _theme, new Vector2(110, 84), new Vector2(1, 1));
            ((RectTransform)speed.transform).anchoredPosition = new Vector2(-75, -50);
            speed.GetComponent<SmoothPanel>().StyleGlass(); // quiet: gold up there pulled the eye off the table
            _speedLabel = Label((RectTransform)speed.transform, "Label", UiStyle.Caption, 0, 110, Middle);
            speed.onClick.AddListener(() =>
            {
                PlayerPrefs.SetInt(FastKey, Speed > 1f ? 0 : 1);
                _speedLabel.text = Speed > 1f ? "2x" : "1x";
            });
            _speedLabel.text = Speed > 1f ? "2x" : "1x";

            _next = MainMenu.AddButton("Next", root, _theme, new Vector2(560, UiStyle.MinTouch), new Vector2(0.5f, 0));
            ((RectTransform)_next.transform).anchoredPosition = new Vector2(0, 110);
            _nextLabel = MainMenu.AddText("Label", (RectTransform)_next.transform, UiStyle.H1, UiStyle.AccentText, Middle, new Vector2(520, 100), _theme.titleFont);
            _next.onClick.AddListener(() => Next?.Invoke());

            BuildDetail(root);
            Arrange(0);
        }

        private void BuildSide(Side side, string name)
        {
            side.Header = At(Child(name + "Header", _board, Top, Top), 0, 0, 1000, 90);
            var portrait = At(Child("Portrait", side.Header, Middle, Middle), -465, 0, 84, 84);
            Panel(portrait, side.Color, side.Color * 0.45f + new Color(0, 0, 0, 0.55f), Color.white, 42f, 3f);
            side.Initial = Label(portrait, "Initial", 50, 0, 84, Middle);
            side.Initial.font = _theme.titleFont;
            for (int i = 0; i < side.Stones.Length; i++)
            {
                var stone = At(Child("Stone", side.Header, Middle, Middle), -280 + i * 58, 0, 52, 52);
                side.Stones[i] = stone.gameObject.AddComponent<Image>();
                side.Stones[i].sprite = _theme.iconRarity[1]; // the diamond
                side.Stones[i].raycastTarget = false;
            }
            side.Life = Label(side.Header, "Life", 48, 0, 90, Middle);
            side.Life.fontStyle = FontStyles.Bold;
            side.Life.rectTransform.anchoredPosition = new Vector2(35, 0);
            side.Poison = Label(side.Header, "Poison", 34, 0, 170, Middle);
            side.Poison.rectTransform.anchoredPosition = new Vector2(130, 0);
            side.Poison.color = new Color(0.55f, 0.9f, 0.35f);

            side.Grave = At(Child("Graveyard", side.Header, Middle, Middle), side == _ai ? 372 : 458, 0, 66, 90); // the speed button sits top right
            Panel(side.Grave, new Color(0, 0, 0, 0.45f), new Color(0, 0, 0, 0.45f), new Color(1, 1, 1, 0.25f), 8f, 2f);

            for (int s = 0; s < side.Places.Length; s++)
            {
                side.Places[s] = At(Child(name + " lane " + (s + 1), _board, Top, Top), (s - 1) * LaneGap, 0, TileWidth, 0);
                var outline = Child("Outline", side.Places[s], Vector2.zero, Vector2.one);
                Panel(outline, new Color(0, 0, 0, 0.28f), new Color(0, 0, 0, 0.28f), new Color(side.Color.r, side.Color.g, side.Color.b, 0.4f), 22f, 3f);
            }
        }

        // The whole card over a dimmed screen; a tap closes it.
        private void BuildDetail(RectTransform root)
        {
            var overlay = Child("Detail", root, Vector2.zero, Vector2.one);
            overlay.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.95f);
            overlay.gameObject.AddComponent<Button>().onClick.AddListener(() => _detail.SetActive(false));
            _detailImage = At(Child("Card", overlay, Middle, Middle), 0, 0, 860, 1200).gameObject.AddComponent<RawImage>();
            _detailImage.material = _theme.cardPlain;
            _detailImage.raycastTarget = false;
            _detail = overlay.gameObject;
            _detail.SetActive(false);
        }

        private async void ShowDetail(Card card)
        {
            if (_playing != null) { _skip = true; return; }
            if (card.ImageUrl == "") return; // tokens have no picture
            try
            {
                var texture = await ImageLoader.LoadAsync(card.ImageUrl);
                if (this == null || !isActiveAndEnabled || _playing != null) { Destroy(texture); return; } // came too late
                if (_detailImage.texture != null) Destroy(_detailImage.texture);
                _detailImage.texture = texture;
                _detail.SetActive(true);
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        private void OnDestroy()
        {
            if (_surface != null) Destroy(_surface.material);
            if (_detailImage != null && _detailImage.texture != null) Destroy(_detailImage.texture);
        }

        // 0: the table is small, the deck panels have room below. 1: it fills the screen for the fight.
        private void Arrange(float k)
        {
            float height = Mathf.Lerp(280, 430, k), band = Mathf.Lerp(136, 200, k), aiTop = 110;
            float bandTop = aiTop + height, mineTop = bandTop + band, bottom = mineTop + height;
            _table.sizeDelta = new Vector2(1050, bottom - aiTop + 24);
            _table.anchoredPosition = new Vector2(0, -(aiTop + bottom) / 2f);
            Vector2 stone = _table.sizeDelta - new Vector2(8, 8);
            _surface.material.SetFloat("_Aspect", stone.x / stone.y);
            _surface.material.SetFloat("_Radius", 40f / stone.x); // table corner radius 44 minus the border of 4
            _line.anchoredPosition = _band.anchoredPosition = new Vector2(0, -(bandTop + band / 2f));
            _band.sizeDelta = new Vector2(1000, band);
            _ai.Header.anchoredPosition = new Vector2(0, -50);
            _mine.Header.anchoredPosition = new Vector2(0, -(bottom + 58));
            foreach (var (side, y) in new[] { (_ai, aiTop + height / 2f), (_mine, mineTop + height / 2f) })
                for (int s = 0; s < side.Places.Length; s++)
                {
                    side.Places[s].sizeDelta = new Vector2(TileWidth, height);
                    side.Places[s].anchoredPosition = new Vector2((s - 1) * LaneGap, -y);
                }
        }

        // The table is only active while a battle runs, so the music follows it.
        private void OnEnable() => SfxPlayer.BattleMusic(true);
        private void OnDisable()
        {
            SfxPlayer.BattleMusic(false);
            _detail.SetActive(false);
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (_playing != null) _skip = true;
        }

        public void SetScore(string text) => _score.text = text;

        /// <summary>True when this point of the screen lies on the table; a deck dropped there is played.</summary>
        public bool IsOnTable(Vector2 screen, Camera camera) => RectTransformUtility.RectangleContainsScreenPoint(_table, screen, camera);

        /// <summary>Between rounds: the deck panels are up and the AI's next deck lies there, one card face up.
        /// <paramref name="laid"/> is the deck the player put on the table, null when there is none yet.</summary>
        public void ShowChoice(IReadOnlyList<Card> ai, int round, IReadOnlyList<Card> laid, string message, string fight)
        {
            Reset(round);
            Arrange(0);
            Tray.anchoredPosition = Vector2.zero;
            Lay(_ai, 0, ai);
            _covers[0].SetActive(false);
            SetLife(Battle.Life, Battle.Life);
            _message.text = laid == null ? message : "";
            _line.gameObject.SetActive(laid != null); // it would run through the two lines of text
            _fightLabel.text = fight;
            _fight.gameObject.SetActive(laid != null);
            if (laid == null) return;
            for (int s = 0; s < laid.Count; s++)
            {
                var tile = Lay(_mine, s, laid);
                var drag = CardDrag.Add(tile.gameObject, _board);
                drag.Allowed = () => _playing == null;
                drag.Dropped += (screen, camera) => Move(tile, screen, camera);
            }
        }

        // A card was dropped: on another own lane it changes places with the card there.
        private void Move(BattleTile tile, Vector2 screen, Camera camera)
        {
            int from = Array.IndexOf(_mine.Tiles, tile);
            int to = Array.FindIndex(_mine.Places, p => RectTransformUtility.RectangleContainsScreenPoint(p, screen, camera));
            if (from < 0 || to < 0 || from == to) return;
            var other = _mine.Tiles[to];
            _mine.Tiles[to] = tile;
            _mine.Tiles[from] = other;
            tile.GetComponent<CardDrag>().GlideInto(_mine.Places[to]);
            other.GetComponent<CardDrag>().GlideInto(_mine.Places[from]);
            SfxPlayer.Flip();
            Swapped?.Invoke(from, to);
        }

        /// <summary>A round that is over, without any movement.</summary>
        public void ShowResult(Show show, int round)
        {
            Reset(round);
            Arrange(1);
            Tray.anchoredPosition = new Vector2(0, -900);
            LayBoth(show);
            foreach (var cover in _covers) cover.SetActive(false);
            foreach (var step in show.Round.Steps) // in order: a token can take the place of a fallen creature
            {
                LayToken(step);
                ShowStats(step);
                foreach (var move in Fallen(step)) move(1f);
            }
            SetLife(show.Round.PlayerLife, show.Round.AiLife);
            ShowEnd(show);
        }

        private void ShowEnd(Show show)
        {
            _banner.text = show.Banner();
            _message.text = show.Detail();
            _message.rectTransform.anchoredPosition = new Vector2(0, -50);
            _nextLabel.text = show.Next();
            _next.gameObject.SetActive(true);
        }

        /// <summary>Plays one round from the laid cards to the result; <paramref name="done"/> follows.</summary>
        public void Play(Show show, int round, Action done)
        {
            Reset(round); // before the start: it stops all coroutines, also one that would be running it
            StartCoroutine(Run(show, done));
        }

        /// <summary>Goes on after a choice: the board stays, only the new steps are played.</summary>
        public void Resume(Show show, Action done)
        {
            ClearMarks();
            _skip = false;
            StartCoroutine(Run(show, done));
        }

        private void ClearMarks()
        {
            foreach (var mark in _marks) Destroy(mark);
            _marks.Clear();
        }

        // Stops a running round and clears everything that moves.
        private void Reset(int round)
        {
            StopAllCoroutines();
            _line.gameObject.SetActive(true);
            _playing = null;
            _skip = false;
            _dealt = false;
            _fx.Clear();
            ClearMarks();
            _played = 0;
            _me = _him = Battle.Life;
            _mine.Poison.text = _ai.Poison.text = "";
            foreach (var side in new[] { _mine, _ai })
                for (int s = 0; s < side.Tiles.Length; s++)
                {
                    if (side.Tiles[s] != null) Destroy(side.Tiles[s].gameObject);
                    side.Tiles[s] = null;
                }
            foreach (var side in new[] { _mine, _ai })
                foreach (var tile in side.Grave.GetComponentsInChildren<BattleTile>()) Destroy(tile.gameObject);
            foreach (var cover in _covers) { cover.SetActive(true); cover.transform.localScale = Vector3.one; }
            for (int i = 0; i < _aiPiles.Length; i++) _aiPiles[i].alpha = i < round ? 0.2f : 1f;
            _myName.text = Loc.Get("battle.you");
            _ai.Header.Find("Name").GetComponent<TMP_Text>().text = Loc.Get("battle.ai");
            _ai.Initial.text = Loc.Get("battle.ai").Substring(0, 1);
            _mine.Initial.text = _myName.text.Substring(0, 1);
            _message.color = UiStyle.Text;
            _banner.text = _message.text = "";
            _banner.transform.localScale = Vector3.one;
            _message.rectTransform.anchoredPosition = Vector2.zero;
            _next.gameObject.SetActive(false);
            _fight.gameObject.SetActive(false);
        }

        private BattleTile Lay(Side side, int lane, IReadOnlyList<Card> deck)
        {
            var tile = BattleTile.Create(side.Places[lane], deck[lane], deck, _theme, Notes);
            tile.transform.SetSiblingIndex(1); // above the outline, below the card back
            tile.Tapped += ShowDetail;
            return side.Tiles[lane] = tile;
        }

        private void LayBoth(Show show)
        {
            for (int s = 0; s < Battle.CardsPerDeck; s++) { Lay(_mine, s, show.Mine); Lay(_ai, s, show.Ai); }
            _dealt = true;
        }

        private void LayToken(CombatStep step)
        {
            if (step.Token is (bool, int, Card) token) LayTile(token);
            foreach (var raised in step.Raised) LayTile(raised);
        }

        private void LayTile((bool mine, int lane, Card card) at)
        {
            var (mine, lane, card) = at;
            var side = mine ? _mine : _ai;
            if (side.Tiles[lane] != null) Destroy(side.Tiles[lane].gameObject);
            foreach (var buried in side.Grave.GetComponentsInChildren<BattleTile>())
                if (buried.Card == card) { Destroy(buried.gameObject); break; } // raised: it leaves the graveyard
            var tile = BattleTile.Create(side.Places[lane], WithPicture(card, mine), new[] { card }, _theme, Notes);
            tile.transform.SetSiblingIndex(1);
            tile.Tapped += ShowDetail;
            side.Tiles[lane] = tile;
        }

        // A token made in the fight has no picture of its own: it borrows the one of the token card of its set.
        private Card WithPicture(Card card, bool mine)
        {
            if (card.ImageUrl != "" || TokenPictures == null) return card;
            var picture = Battle.PictureFor(card, TokenPictures(card.SetCode, mine));
            return picture == null ? card : new Card(card.Id, card.Name, card.SetCode, card.SetName, card.Rarity, card.TypeLine,
                picture.ImageUrl, card.Power, card.Toughness, card.Colors, card.Keywords, card.OracleText, card.ManaValue);
        }

        private IEnumerator Run(Show show, Action done)
        {
            _playing = show;
            if (!_dealt) yield return Intro(show);

            _message.rectTransform.anchoredPosition = new Vector2(0, -760); // whose turn it is, below the table: the cards fly through the middle
            while (_played < show.Round.Steps.Count)
            {
                int i = _played++;
                var step = show.Round.Steps[i];
                float pace = Mathf.Max(0.5f, 1f - 0.07f * i); // every attack a little quicker
                if (step.Effect != null) yield return Cast(step);
                else
                {
                    var before = i == 0 ? null : show.Round.Steps[i - 1];
                    if (before == null || before.Effect != null || before.PlayerAttacks != step.PlayerAttacks)
                    {
                        _message.text = Loc.Get(step.PlayerAttacks ? "battle.myTurn" : "battle.aiTurn");
                        _message.color = (step.PlayerAttacks ? _mine : _ai).Color;
                        yield return Wait(0.35f * pace);
                    }
                    ShowStats(step);
                    yield return Attack(step, pace, show.Round.Pending == null && i == show.Round.Steps.Count - 1, _me, _him);
                }
                _me = step.PlayerLife; _him = step.AiLife;
            }
            if (show.Round.Pending != null)
            {
                Ask(show);
                yield break;
            }
            yield return Outro(show, done);
        }

        private IEnumerator Intro(Show show)
        {
            SetLife(Battle.Life, Battle.Life);
            LayBoth(show);
            _covers[0].SetActive(false); // was already face up
            for (int s = 1; s < Battle.CardsPerDeck; s++) _ai.Tiles[s].transform.localScale = new Vector3(0, 1, 1);

            // the panels leave and the table grows into their room
            Sound(SfxPlayer.Away);
            yield return Tween(0.35f, k =>
            {
                Tray.anchoredPosition = new Vector2(0, -900 * k * k);
                Arrange(Mathf.SmoothStep(0, 1, k));
            });

            // the AI turns his cards one by one
            for (int s = 0; s < Battle.CardsPerDeck; s++)
            {
                var cover = _covers[s].transform;
                var card = _ai.Tiles[s].transform;
                if (cover.gameObject.activeSelf)
                {
                    Sound(SfxPlayer.Flip);
                    yield return Tween(0.11f, k => cover.localScale = new Vector3(1 - k, 1, 1));
                    cover.gameObject.SetActive(false);
                    yield return Tween(0.11f, k => card.localScale = new Vector3(k, 1, 1));
                }
                if (show.Ai[s].Rarity >= Rarity.Rare) Entrance(_ai.Places[s], show.Ai[s]);
                yield return Wait(0.25f);
            }
            for (int s = 0; s < Battle.CardsPerDeck; s++)
                if (show.Mine[s].Rarity >= Rarity.Rare) Entrance(_mine.Places[s], show.Mine[s]);
            yield return Wait(0.6f);
        }

        private IEnumerator Outro(Show show, Action done)
        {
            _message.text = "";
            _message.color = UiStyle.Text;
            if (show.Round.Steps.Count == 0)
            {
                _fx.Ring(Point(_band), Color.white, 2.5f);
                yield return Wait(0.6f);
            }

            // the banner of the round, and after the last one the end of the battle
            _banner.text = show.Banner();
            // one single sound, so it also plays after a skip
            if (show.Match.HasValue) SfxPlayer.Jingle(show.Match.Value);
            else if (show.Round.Outcome == Outcome.Loss) SfxPlayer.Away();
            else SfxPlayer.Rare();
            var banner = _banner.transform;
            yield return Tween(0.25f, k => banner.localScale = Vector3.one * Mathf.Lerp(2.2f, 1f, k * k));
            if (show.Match == Outcome.Win) _fx.Rain(90);
            else if (show.Round.Outcome == Outcome.Win) _fx.Burst(Point(_band), BattleFx.For("WU"), 18);
            yield return Wait(0.35f);

            _playing = null;
            _skip = false;
            ShowEnd(show);
            done();
        }

        private void ShowStats(CombatStep step)
        {
            _mine.Poison.text = step.PlayerPoison > 0 ? Loc.Get("battle.poison", step.PlayerPoison) : "";
            _ai.Poison.text = step.AiPoison > 0 ? Loc.Get("battle.poison", step.AiPoison) : "";
            for (int s = 0; s < Battle.CardsPerDeck; s++)
            {
                if (step.Mine[s] is (int a, int d) && _mine.Tiles[s] != null) { _mine.Tiles[s].SetStats(a, d); _mine.Tiles[s].SetLock(step.MineLocks[s]); }
                if (step.Ai[s] is (int b, int e) && _ai.Tiles[s] != null) { _ai.Tiles[s].SetStats(b, e); _ai.Tiles[s].SetLock(step.AiLocks[s]); }
            }
        }

        // Every creature the rules no longer have on the table leaves its lane: a token is gone, a card goes to the
        // graveyard. Gives the flights to run from 0 to 1.
        private List<Action<float>> Fallen(CombatStep step)
        {
            var moves = new List<Action<float>>();
            foreach (var (side, stats) in new[] { (_mine, step.Mine), (_ai, step.Ai) })
                for (int s = 0; s < Battle.CardsPerDeck; s++)
                {
                    var tile = side.Tiles[s];
                    if (tile == null || stats[s] != null || !Battle.Fights(tile.Card)) continue;
                    side.Tiles[s] = null;
                    if (tile.Card.TypeLine.StartsWith("Token")) { Destroy(tile.gameObject); continue; }
                    var rect = (RectTransform)tile.transform;
                    var size = rect.rect.size;
                    rect.anchorMin = rect.anchorMax = Middle;
                    rect.sizeDelta = size;
                    tile.SetLock(Lock.None);
                    side.Header.SetAsLastSibling(); // the card flies over the lanes
                    rect.SetParent(side.Grave, true);
                    Vector2 from = rect.anchoredPosition;
                    float small = side.Grave.sizeDelta.y / size.y;
                    moves.Add(k =>
                    {
                        if (rect == null) return;
                        rect.anchoredPosition = Vector2.Lerp(from, Vector2.zero, k);
                        rect.localScale = Vector3.one * Mathf.Lerp(1f, small, k);
                    });
                }
            return moves;
        }

        private IEnumerator Bury(CombatStep step)
        {
            var moves = Fallen(step);
            if (moves.Count > 0) yield return Tween(0.35f, k => moves.ForEach(move => move(k * k)));
        }

        private static string FxKey(NoteStep step) => step.Verb == "forbid" ? "forbid." + step.Args[0] : step.Verb;

        // What a card text does, as one line: "Last Gasp: -3/-3 until end of turn".
        private static string Sentence(Card card, NoteStep step, int amount)
        {
            string arg = step.Verb == "pt" ? step.Args[0].Replace("X", "3") : amount.ToString();
            if (step.Verb == "base" || step.Verb == "mult") arg = step.Args[0];
            if (step.Verb == "grant") arg = step.Given != null ? Loc.Get("battle.fx.ability")
                : string.Join(", ", step.Args[0].Split(',').Select(k => AbilityName(Battle.KeywordName(k))));
            if (step.Verb == "pt" && step.Each != null) // amount = how many were counted
                arg = string.Join("/", step.Args[0].Split('/').Select(v => v[0] + (int.Parse(v.Substring(1)) * amount).ToString()));
            if (step.Verb == "put")
            {
                string sign = step.Args[0] == "+1/+1" ? "+" : "-";
                arg = sign + amount + "/" + sign + amount;
            }
            string key = step.Verb == "put" && (step.Args[0] == "poison" || step.Args[0] == "oil" || step.Args[0] == "stun") ? step.Args[0] : FxKey(step);
            string text = Loc.Get("battle.fx." + key, key == "poison" || key == "oil" || key == "remove" ? amount.ToString() : arg);
            if (step.Duration == "eot") text += " " + Loc.Get("battle.fx.eot");
            return card.Name + ": " + text;
        }

        private RectTransform Spot(Target t)
        {
            var side = t.Mine ? _mine : _ai;
            return t.Lane < 0 ? side.Header : side.Places[t.Lane];
        }

        // A card text takes effect: the source flashes its ring, then every target is hit.
        private IEnumerator Cast(CombatStep step)
        {
            var effect = step.Effect;
            var owner = effect.ByPlayer ? _mine : _ai;
            var style = BattleFx.For(effect.Source.Colors);
            _message.text = Sentence(effect.Source, effect.Step, effect.Amount);
            _message.color = owner.Color;
            _fx.Ring(Point(owner.Places[effect.Lane]), style.Color, 2.4f);
            Sound(SfxPlayer.Rare);
            yield return Wait(0.8f);
            LayToken(step);
            foreach (var target in effect.Targets)
            {
                var at = Point(Spot(target));
                _fx.Burst(at, style, 20);
                if (effect.Verb == "damage" || effect.Verb == "mobilize") _fx.Float(at, "-" + effect.Amount, Color.white, 90);
            }
            ShowStats(step);
            SetLife(step.PlayerLife, step.AiLife, _me, _him);
            yield return Wait(0.3f);
            yield return Bury(step);
            yield return Wait(0.7f);
        }

        // The round waits: the source lights up, every legal target gets a golden frame that takes the tap.
        private void Ask(Show show)
        {
            var choice = show.Round.Pending;
            _playing = null; // cards can be read while the player thinks
            _message.text = choice.Modes != null ? choice.Source.Name + "\n" + Loc.Get("battle.mode")
                : Sentence(choice.Source, choice.Step, choice.Amount) + "\n" + Loc.Get("battle.target");
            _message.color = UiStyle.Text;
            var gold = new Color(1f, 0.82f, 0.3f);

            var source = Child("Source", _mine.Places[choice.Lane], Vector2.zero, Vector2.one);
            Frame(source, Color.white, 0f);
            _marks.Add(source.gameObject);

            if (choice.Modes != null) ModeButtons(show, choice);
            else
                for (int i = 0; i < choice.Options.Count; i++)
                {
                    var mark = Child("Target", Spot(choice.Options[i]), Vector2.zero, Vector2.one);
                    Frame(mark, new Color(1f, 0.82f, 0.3f), 0.1f).raycastTarget = true;
                    int picked = i;
                    mark.gameObject.AddComponent<Button>().onClick.AddListener(() => show.Pick(picked));
                    _marks.Add(mark.gameObject);
                }
            Asked?.Invoke();
        }

        // One combat step: the attackers lunge in their lanes, everybody hits, the fallen turn pale.
        private IEnumerator Attack(CombatStep step, float pace, bool final, int me, int him)
        {
            var side = step.PlayerAttacks ? _mine : _ai;
            var lanes = step.Hits.Select(h => h.Lane).Distinct().ToList();
            void Move(float distance)
            {
                foreach (int lane in lanes) ((RectTransform)side.Tiles[lane].transform).anchoredPosition = new Vector2(0, side.Toward * distance);
            }
            foreach (int lane in lanes) side.Places[lane].SetAsLastSibling(); // the attacker flies over its blocker
            yield return Tween(0.14f * pace, k => Move(-34f * k));
            yield return Tween(0.11f * pace, k => Move(Mathf.Lerp(-34f, 190f, k * k)));

            int total = 0;
            foreach (var hit in step.Hits)
            {
                var from = hit.ByPlayer ? _mine : _ai;
                var to = hit.ByPlayer ? _ai : _mine;
                var style = BattleFx.For(from.Tiles[hit.Lane].Card.Colors);
                if (hit.ToCreature > 0)
                {
                    var at = Point(to.Places[hit.Lane]);
                    _fx.Burst(at, style, Mathf.Min(8 + hit.ToCreature * 3, 26));
                    _fx.Float(at, "-" + hit.ToCreature, Color.white, 80);
                    if (!GameSettings.ReduceFlashing) StartCoroutine(Flash(to.Tiles[hit.Lane]));
                }
                if (hit.ToLife > 0)
                {
                    var at = Point(to.Life.rectTransform);
                    _fx.Burst(at, style, Mathf.Min(10 + hit.ToLife * 4, 34));
                    _fx.Ring(at, style.Color, final ? 3f : 1.8f);
                    _fx.Float(at, "-" + hit.ToLife, new Color(1f, 0.5f, 0.45f), 110);
                }
                total += hit.ToCreature + hit.ToLife;
            }
            _fx.Shake(0.35f + Mathf.Min(total, 10) * 0.05f + (final ? 0.25f : 0f));
            bool heavy = final || total >= 5;
            Sound(() => SfxPlayer.Hit(heavy));
            SetLife(step.PlayerLife, step.AiLife, me, him);

            yield return Wait(final ? 0.14f : 0.07f); // hit-stop
            yield return Tween(0.22f * pace, k => Move(190f * (1 - k)));
            yield return Bury(step);
            yield return Wait(0.28f * pace);
        }

        // The struck card lights up white for a moment.
        private IEnumerator Flash(BattleTile tile)
        {
            var veil = Child("Flash", tile.transform, Vector2.zero, Vector2.one).gameObject.AddComponent<Image>();
            veil.raycastTarget = false;
            yield return Tween(0.18f, k => { if (veil != null) veil.color = new Color(1, 1, 1, 0.75f * (1 - k)); });
            if (veil != null) Destroy(veil.gameObject);
        }

        // A rare or mythic arrives with a ring and sparks of its colour.
        private void Entrance(RectTransform slot, Card card)
        {
            var at = Point(slot);
            _fx.Ring(at, UiStyle.RarityColor(card.Rarity), card.Rarity == Rarity.Mythic ? 2.8f : 2f);
            _fx.Burst(at, BattleFx.For(card.Colors), card.Rarity == Rarity.Mythic ? 30 : 16);
            if (card.Rarity == Rarity.Mythic) _fx.Shake(0.5f);
            Sound(card.Rarity == Rarity.Mythic ? (Action)SfxPlayer.Mythic : SfxPlayer.Rare);
        }

        private void SetLife(int mine, int ai) => SetLife(mine, ai, mine, ai);

        // Lights the stones; a lost one bursts, a healed one shows a ring. The number also covers life above the start.
        private void SetLife(int mine, int ai, int mineBefore, int aiBefore)
        {
            Stones(_mine, mine, mineBefore);
            Stones(_ai, ai, aiBefore);
            if (mine < mineBefore || ai < aiBefore) Sound(SfxPlayer.StoneBreak);
        }

        private void Stones(Side side, int life, int before)
        {
            side.Life.text = life.ToString();
            for (int i = 0; i < side.Stones.Length; i++)
            {
                var stone = side.Stones[i];
                stone.color = i < life ? side.Color : new Color(1f, 1f, 1f, 0.12f);
                if (i < before && i >= life) _fx.Burst(Point(stone.rectTransform), new BattleFx.Style(side.Color, 1400f, 600f, 500f, 45f), 7);
                if (i >= before && i < life) _fx.Ring(Point(stone.rectTransform), new Color(0.5f, 1f, 0.6f), 0.8f);
            }
        }

        private void Sound(Action play)
        {
            if (!_skip) play(); // skipping would fire every sound at once
        }

        private IEnumerator Wait(float seconds) => Tween(seconds, _ => { });

        // Runs step from 0 to 1 over the time (shorter at 2x); a skip jumps to the end.
        private IEnumerator Tween(float seconds, Action<float> step)
        {
            for (float t = 0; t < seconds && !_skip; t += Time.deltaTime * Speed)
            {
                step(t / seconds);
                yield return null;
            }
            step(1f);
        }

        private Vector2 Point(RectTransform target) => _fx.transform.InverseTransformPoint(target.TransformPoint(target.rect.center));

        /// <summary>What the card does in a fight, readable without reading the card (deck builder).</summary>
        public static void AddValue(Transform cell, Card card, Func<Card, IReadOnlyList<Ability>> notes)
        {
            var words = Battle.Fights(card) ? Battle.Abilities.Where(card.Has).ToList() : new List<string>();

            var chip = Child("Value", cell, new Vector2(0.5f, 1), new Vector2(0.5f, 1));
            chip.sizeDelta = new Vector2(150, 44 + 30 * words.Count);
            chip.anchoredPosition = new Vector2(0, -44 - chip.sizeDelta.y / 2f); // over the art, the name stays readable
            var back = chip.gameObject.AddComponent<Image>();
            back.color = new Color(0f, 0f, 0.05f, 0.9f);
            back.raycastTarget = false;
            var value = MainMenu.AddText("Text", chip, 32, UiStyle.Text, new Vector2(0.5f, 0.5f), chip.sizeDelta);
            value.raycastTarget = false;
            bool works = Battle.Works(card, notes);
            string Numbers() => Battle.Fights(card) ? (card.Power ?? 0) + "/" + Battle.Defense(card)
                : works ? Loc.Get("battle.effect") : card.IsLand ? "–" : "+1";
            LocalizedText.Bind(value, () => words.Count == 0 ? Numbers() : Numbers() + "\n<size=60%>" + string.Join("\n", words.Select(AbilityName)) + "</size>");
        }

        public static string AbilityName(string ability) => Loc.Get("battle.kw." + ability.Replace(" ", ""));

        private static TMP_Text Label(RectTransform parent, string name, int size, float y, float width, Vector2? anchor = null)
        {
            var text = MainMenu.AddText(name, parent, size, UiStyle.Text, anchor ?? new Vector2(0.5f, 1), new Vector2(width, size * 2.6f));
            text.rectTransform.anchoredPosition = new Vector2(0, y);
            text.raycastTarget = false;
            return text;
        }

        private static readonly Vector2 Top = new Vector2(0.5f, 1), Middle = new Vector2(0.5f, 0.5f);

        // One button per mode, over the middle of the table. It shows the card's own bullet line, so that the player
        // learns the real text.
        private void ModeButtons(Show show, Choice choice)
        {
            var printed = (choice.Source.OracleText ?? "").Split('\n').Where(l => l.StartsWith("•")).ToList();
            for (int i = 0; i < choice.Modes.Count; i++)
            {
                int number = choice.ModeNumbers[i], picked = i;
                var button = MainMenu.AddButton("Mode", (RectTransform)Tray.parent, _theme, new Vector2(960, 170), Middle);
                ((RectTransform)button.transform).anchoredPosition = new Vector2(0, 90 - i * 190);
                var text = MainMenu.AddText("Label", (RectTransform)button.transform, UiStyle.Body, UiStyle.AccentText, Middle, new Vector2(900, 150));
                text.enableAutoSizing = true;
                text.fontSizeMin = 24;
                text.fontSizeMax = UiStyle.Body;
                text.raycastTarget = false;
                text.text = number < printed.Count ? printed[number].TrimStart('•', ' ')
                    : string.Join(", ", choice.Modes[i].Steps.Where(s => s.Args.Length > 0).Select(s => Loc.Get("battle.fx." + FxKey(s), s.Args[0])));
                button.onClick.AddListener(() => show.Pick(picked));
                _marks.Add(button.gameObject);
            }
        }

        // Four solid strips and a faint fill. Not a SmoothPanel: its border fades with its fill.
        private static Image Frame(RectTransform rect, Color color, float fill)
        {
            const float thickness = 8f;
            var back = rect.gameObject.AddComponent<Image>();
            back.color = new Color(color.r, color.g, color.b, fill);
            back.raycastTarget = false;
            foreach (var (min, max) in new[] { (new Vector2(0, 0), new Vector2(1, 0)), (new Vector2(0, 1), Vector2.one),
                                               (new Vector2(0, 0), new Vector2(0, 1)), (new Vector2(1, 0), Vector2.one) })
            {
                var strip = Child("Edge", rect, min, max);
                strip.sizeDelta = new Vector2(min.x == max.x ? thickness : 0, min.y == max.y ? thickness : 0);
                var image = strip.gameObject.AddComponent<Image>();
                image.color = color;
                image.raycastTarget = false;
            }
            return back;
        }

        private SmoothPanel Panel(RectTransform rect, Color top, Color bottom, Color border, float radius, float borderPx)
        {
            var panel = rect.gameObject.AddComponent<SmoothPanel>();
            panel.material = _theme.smoothPanel;
            panel.Style(top, bottom, border, radius, borderPx, 20f, 0.5f);
            panel.raycastTarget = false;
            return panel;
        }

        private void CardBack(RectTransform rect, float radius) =>
            Panel(rect, new Color(0.45f, 0.16f, 0.38f), new Color(0.16f, 0.07f, 0.22f), new Color(1f, 0.6f, 0.75f, 0.7f), radius, radius > 10f ? 4f : 2f);

        private static RectTransform At(RectTransform rect, float x, float y, float width, float height)
        {
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(x, y);
            return rect;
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
    }
}
