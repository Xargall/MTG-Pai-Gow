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
    /// The board of the rounds: Kai on top, the player below, life stones, the clash in between. It only shows what the
    /// rules already decided. A tap on the board skips the animation; the deck panels live in <see cref="Tray"/>.
    /// </summary>
    public class BattleStage : MonoBehaviour, IPointerClickHandler
    {
        /// <summary>Everything about one fought round that the board needs.</summary>
        public class Show
        {
            public IReadOnlyList<Card> Mine, Kai;
            public IReadOnlyList<(int playerLife, int kaiLife)> Blows;
            public int ToKai, ToMe;
            public Outcome Round;
            public Outcome? Match;          // set after the last round
            public Func<string> Banner, Detail, MineStats, KaiStats, Next;
        }

        private const float CardWidth = 200f, CardHeight = 279f, CardGap = 218f, KaiY = -290f, MineY = -890f, ClashY = -590f;
        private const string FastKey = "battleFast";
        private static readonly Color MineColor = new Color(0.35f, 0.7f, 1f), KaiColor = new Color(1f, 0.4f, 0.55f);

        private UiTheme _theme;
        private RectTransform _board, _mineSide, _kaiRow, _mineRow;
        private readonly RectTransform[] _kaiSlots = new RectTransform[Battle.CardsPerDeck], _mineSlots = new RectTransform[Battle.CardsPerDeck];
        private readonly GameObject[] _covers = new GameObject[Battle.CardsPerDeck];
        private readonly List<GameObject> _cards = new List<GameObject>();
        private readonly Image[] _kaiStones = new Image[Battle.Life], _mineStones = new Image[Battle.Life];
        private TMP_Text _score, _kaiStats, _mineStats, _message, _banner, _speedLabel, _nextLabel;
        private Button _next;
        private BattleFx _fx;
        private bool _skip;
        private Show _playing;

        /// <summary>The place for the deck panels, at the bottom; it slides away while a round is played.</summary>
        public RectTransform Tray { get; private set; }

        /// <summary>The button under a finished round (next round or new battle) was tapped.</summary>
        public event Action Next;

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
            var catcher = root.gameObject.AddComponent<Image>(); // a tap anywhere on the board skips
            catcher.color = Color.clear;

            _board = Child("Board", root, Vector2.zero, Vector2.one);
            var kaiSide = Child("KaiSide", _board, Vector2.zero, Vector2.one);
            _mineSide = Child("MineSide", _board, Vector2.zero, Vector2.one);
            BuildSide(kaiSide, KaiY, KaiColor, _kaiSlots, out _kaiRow, _kaiStones, -100f);
            BuildSide(_mineSide, MineY, MineColor, _mineSlots, out _mineRow, _mineStones, -1085f);
            _kaiStats = Label(kaiSide, "KaiStats", 34, -485f, 900);
            _mineStats = Label(_mineSide, "MineStats", 34, -695f, 900);

            for (int s = 0; s < Battle.CardsPerDeck; s++)
            {
                var cover = Child("Cover", _kaiSlots[s], Vector2.zero, Vector2.one);
                var back = cover.gameObject.AddComponent<SmoothPanel>();
                back.material = _theme.smoothPanel;
                back.Style(new Color(0.45f, 0.16f, 0.38f), new Color(0.16f, 0.07f, 0.22f), new Color(1f, 0.6f, 0.75f, 0.7f), 16f, 4f, 16f, 0.5f);
                back.raycastTarget = false;
                Label(cover, "Mark", 90, 0, CardWidth, new Vector2(0.5f, 0.5f)).text = "?";
                _covers[s] = cover.gameObject;
            }

            Tray = Child("Tray", root, Vector2.zero, Vector2.one);

            var fx = Child("Fx", root, Vector2.zero, Vector2.one);
            _fx = fx.gameObject.AddComponent<BattleFx>();
            _fx.Init(_theme, _board);

            _score = Label(root, "Score", UiStyle.H2, -28f, 620);
            _message = Label(root, "Message", 38, ClashY - 35f, 1000);
            _banner = Label(root, "Banner", UiStyle.Display, ClashY + 40f, 1040);
            _banner.font = _theme.titleFont;
            _banner.textWrappingMode = TextWrappingModes.NoWrap; // one line: longer texts shrink
            _banner.enableAutoSizing = true;
            _banner.fontSizeMax = UiStyle.Display;
            _banner.fontSizeMin = 36;

            var speed = MainMenu.AddButton("Speed", root, _theme, new Vector2(130, 90), new Vector2(1, 1));
            ((RectTransform)speed.transform).anchoredPosition = new Vector2(-90, -40);
            _speedLabel = Label((RectTransform)speed.transform, "Label", UiStyle.Caption, 0, 120, new Vector2(0.5f, 0.5f));
            _speedLabel.color = UiStyle.AccentText;
            speed.onClick.AddListener(() =>
            {
                PlayerPrefs.SetInt(FastKey, Speed > 1f ? 0 : 1);
                _speedLabel.text = Speed > 1f ? "2x" : "1x";
            });
            _speedLabel.text = Speed > 1f ? "2x" : "1x";

            _next = MainMenu.AddButton("Next", root, _theme, new Vector2(560, UiStyle.MinTouch), new Vector2(0.5f, 0));
            ((RectTransform)_next.transform).anchoredPosition = new Vector2(0, 150);
            _nextLabel = MainMenu.AddText("Label", (RectTransform)_next.transform, UiStyle.H1, UiStyle.AccentText, new Vector2(0.5f, 0.5f), new Vector2(520, 100), _theme.titleFont);
            _next.onClick.AddListener(() => Next?.Invoke());
        }

        // A platform with three card places and the five life stones of its owner.
        private void BuildSide(RectTransform side, float y, Color color, RectTransform[] slots, out RectTransform row, Image[] stones, float stonesY)
        {
            var platform = At(Child("Platform", side, new Vector2(0.5f, 1), new Vector2(0.5f, 1)), 0, y, 780, CardHeight + 40);
            var panel = platform.gameObject.AddComponent<SmoothPanel>();
            panel.material = _theme.smoothPanel;
            var faint = new Color(color.r, color.g, color.b, 0.16f);
            panel.Style(faint, new Color(color.r * 0.3f, color.g * 0.3f, color.b * 0.3f, 0.55f), new Color(color.r, color.g, color.b, 0.75f), 40f, 3f, 40f, 0.6f);
            panel.raycastTarget = false;

            row = Child("Row", side, Vector2.zero, Vector2.one);
            for (int s = 0; s < slots.Length; s++)
                slots[s] = At(Child("Slot", row, new Vector2(0.5f, 1), new Vector2(0.5f, 1)), (s - 1) * CardGap, y, CardWidth, CardHeight);

            for (int i = 0; i < stones.Length; i++)
            {
                var stone = At(Child("Stone", side, new Vector2(0.5f, 1), new Vector2(0.5f, 1)), (i - 2) * 82f, stonesY, 66, 66);
                stones[i] = stone.gameObject.AddComponent<Image>();
                stones[i].sprite = _theme.iconRarity[1]; // the diamond
                stones[i].raycastTarget = false;
            }
        }

        // The board is only active while a battle runs, so the music follows it.
        private void OnEnable() => SfxPlayer.BattleMusic(true);
        private void OnDisable() => SfxPlayer.BattleMusic(false);

        public void OnPointerClick(PointerEventData e)
        {
            if (_playing != null) _skip = true;
        }

        public void SetScore(string text) => _score.text = text;

        /// <summary>Between rounds: the deck panels are up and Kai's next deck lies there, one card face up.</summary>
        public void ShowChoice(Card peek, string message, string kaiName)
        {
            Reset();
            Tray.anchoredPosition = Vector2.zero;
            _mineSide.gameObject.SetActive(false);
            Place(_kaiSlots[0], peek);
            _covers[0].SetActive(false);
            _kaiStats.text = kaiName;
            _message.text = message;
            SetLife(Battle.Life, Battle.Life);
        }

        /// <summary>A round that is over, without any movement.</summary>
        public void ShowResult(Show show)
        {
            Reset();
            Tray.anchoredPosition = new Vector2(0, -900);
            for (int s = 0; s < Battle.CardsPerDeck; s++)
            {
                Place(_kaiSlots[s], show.Kai[s]);
                Place(_mineSlots[s], show.Mine[s]);
                _covers[s].SetActive(false);
            }
            var last = show.Blows.Count > 0 ? show.Blows[show.Blows.Count - 1] : (Battle.Life, Battle.Life);
            SetLife(last.Item1, last.Item2);
            _kaiStats.text = show.KaiStats();
            _mineStats.text = show.MineStats();
            _banner.text = show.Banner();
            _message.text = show.Detail();
            _nextLabel.text = show.Next();
            _next.gameObject.SetActive(true);
        }

        /// <summary>Plays one round from the empty board to the result; <paramref name="done"/> follows.</summary>
        public void Play(Show show, Action done)
        {
            Reset(); // before the start: it stops all coroutines, also one that would be running it
            StartCoroutine(Run(show, done));
        }

        // Stops a running round and clears everything that moves.
        private void Reset()
        {
            StopAllCoroutines();
            _playing = null;
            _skip = false;
            _fx.Clear();
            foreach (var card in _cards) Destroy(card);
            _cards.Clear();
            _mineSide.gameObject.SetActive(true);
            _kaiRow.anchoredPosition = _mineRow.anchoredPosition = Vector2.zero;
            foreach (var cover in _covers) { cover.SetActive(true); cover.transform.localScale = Vector3.one; }
            foreach (var stone in _kaiStones.Concat(_mineStones)) stone.transform.localScale = Vector3.one;
            _banner.text = _message.text = _mineStats.text = "";
            _banner.transform.localScale = Vector3.one;
            _next.gameObject.SetActive(false);
        }

        private IEnumerator Run(Show show, Action done)
        {
            _playing = show;
            SetLife(Battle.Life, Battle.Life);
            _kaiStats.text = "Kai";

            // the panels leave, the cards come in: own cards fly up, Kai's drop face down
            var mine = new List<Transform>();
            var kai = new List<Transform>();
            for (int s = 0; s < Battle.CardsPerDeck; s++)
            {
                mine.Add(Place(_mineSlots[s], show.Mine[s]));
                kai.Add(Place(_kaiSlots[s], show.Kai[s]));
                mine[s].localScale = new Vector3(0, 1, 1);
                kai[s].localScale = new Vector3(0, 1, 1);
            }
            Sound(SfxPlayer.Away);
            yield return Tween(0.3f, k => Tray.anchoredPosition = new Vector2(0, -900 * k * k));
            for (int s = 0; s < Battle.CardsPerDeck; s++)
            {
                var card = mine[s];
                card.localScale = Vector3.one;
                Sound(SfxPlayer.Flip);
                yield return Tween(0.16f, k => ((RectTransform)card).anchoredPosition = new Vector2(0, -500 * (1 - k) * (1 - k)));
            }
            _mineStats.text = show.MineStats();
            yield return Wait(0.35f);

            // Kai turns his cards one by one
            for (int s = 0; s < Battle.CardsPerDeck; s++)
            {
                var cover = _covers[s].transform;
                if (_covers[s].activeSelf) // the card that was already face up stays
                {
                    Sound(SfxPlayer.Flip);
                    yield return Tween(0.11f, k => cover.localScale = new Vector3(1 - k, 1, 1));
                    cover.gameObject.SetActive(false);
                }
                var card = kai[s];
                yield return Tween(0.11f, k => card.localScale = new Vector3(k, 1, 1));
                if (show.Kai[s].Rarity >= Rarity.Rare) Entrance(_kaiSlots[s], show.Kai[s]);
                yield return Wait(0.2f);
            }
            for (int s = 0; s < Battle.CardsPerDeck; s++)
                if (show.Mine[s].Rarity >= Rarity.Rare) Entrance(_mineSlots[s], show.Mine[s]);

            _kaiStats.text = show.KaiStats();
            _message.text = show.Detail();
            yield return Wait(0.7f);

            var myStyle = BattleFx.For(Colour(show.Mine));
            var kaiStyle = BattleFx.For(Colour(show.Kai));
            bool myFirst = Battle.Has(show.Mine, "First strike") && !Battle.Has(show.Kai, "First strike");
            bool kaiFirst = Battle.Has(show.Kai, "First strike") && !Battle.Has(show.Mine, "First strike");
            _message.text = _mineStats.text = _kaiStats.text = ""; // the lunging cards need the room
            int me = Battle.Life, him = Battle.Life;
            for (int i = 0; i < show.Blows.Count; i++)
            {
                var (nextMe, nextHim) = show.Blows[i];
                float pace = Mathf.Max(0.6f, 1f - 0.08f * i); // every exchange a little quicker
                bool final = i == show.Blows.Count - 1;

                if (myFirst || kaiFirst)
                {
                    // first strike: one after the other, and a felled side does not strike back
                    bool secondStrikes = myFirst ? nextHim > 0 : nextMe > 0;
                    yield return Strike(myFirst, pace, final && !secondStrikes, myFirst ? myStyle : kaiStyle, myFirst ? show.ToKai : show.ToMe);
                    int meBetween = myFirst ? me : nextMe, himBetween = myFirst ? nextHim : him;
                    SetLife(meBetween, himBetween, me, him);
                    if (secondStrikes)
                        yield return Strike(!myFirst, pace, final, myFirst ? kaiStyle : myStyle, myFirst ? show.ToMe : show.ToKai);
                    SetLife(nextMe, nextHim, meBetween, himBetween);
                }
                else
                {
                    yield return Lunge(true, true, pace);
                    if (show.ToKai > 0) Hit(_kaiRow, myStyle, show.ToKai, final);
                    if (show.ToMe > 0) Hit(_mineRow, kaiStyle, show.ToMe, final);
                    SetLife(nextMe, nextHim, me, him);
                    yield return Recoil(pace, final);
                }
                me = nextMe; him = nextHim;
            }
            if (show.Blows.Count == 0)
            {
                _fx.Ring(Point(_message.rectTransform), Color.white, 2.5f);
                _fx.Float(Point(_banner.rectTransform), "0", UiStyle.TextDim, 120);
                yield return Wait(0.6f);
            }

            // the banner of the round, and after the last one the end of the battle
            _banner.text = show.Banner();
            // one single sound, so it also plays after a skip
            if (show.Match.HasValue) SfxPlayer.Jingle(show.Match.Value);
            else if (show.Round == Outcome.Loss) SfxPlayer.Away();
            else SfxPlayer.Rare();
            var banner = _banner.transform;
            yield return Tween(0.25f, k => banner.localScale = Vector3.one * Mathf.Lerp(2.2f, 1f, k * k));
            if (show.Match == Outcome.Win) _fx.Rain(90);
            else if (show.Round == Outcome.Win) _fx.Burst(Point(_banner.rectTransform), BattleFx.For("WU"), 18);
            yield return Wait(0.35f);

            _playing = null;
            _skip = false;
            _mineStats.text = show.MineStats();
            _kaiStats.text = show.KaiStats();
            _message.text = show.Detail();
            _nextLabel.text = show.Next();
            _next.gameObject.SetActive(true);
            done();
        }

        // One side strikes alone (first strike): lunge, hit, back.
        private IEnumerator Strike(bool mineStrikes, float pace, bool final, BattleFx.Style style, int damage)
        {
            yield return Lunge(mineStrikes, !mineStrikes, pace);
            if (damage > 0) Hit(mineStrikes ? _kaiRow : _mineRow, style, damage, final);
            yield return Recoil(pace, final);
        }

        private IEnumerator Lunge(bool mine, bool kai, float pace)
        {
            yield return Tween(0.12f * pace, k => Move(mine, kai, -30f * k));
            yield return Tween(0.1f * pace, k => Move(mine, kai, Mathf.Lerp(-30f, 110f, k * k)));
        }

        // Hit-stop (a short freeze), then back to the places.
        private IEnumerator Recoil(float pace, bool final)
        {
            float fromMine = _mineRow.anchoredPosition.y, fromKai = -_kaiRow.anchoredPosition.y;
            yield return Wait(final ? 0.14f : 0.06f);
            yield return Tween(0.2f * pace, k =>
            {
                _mineRow.anchoredPosition = new Vector2(0, fromMine * (1 - k));
                _kaiRow.anchoredPosition = new Vector2(0, -fromKai * (1 - k));
            });
            yield return Wait(0.18f * pace);
        }

        // Positive distance is towards the other side.
        private void Move(bool mine, bool kai, float distance)
        {
            if (mine) _mineRow.anchoredPosition = new Vector2(0, distance);
            if (kai) _kaiRow.anchoredPosition = new Vector2(0, -distance);
        }

        private void Hit(RectTransform row, BattleFx.Style style, int damage, bool final)
        {
            var slot = (RectTransform)row.GetChild(1);
            var at = Point(slot) + new Vector2(0, row == _kaiRow ? -90 : 90);
            _fx.Burst(at, style, Mathf.Min(10 + damage * 4, 40));
            _fx.Ring(at, style.Color, final ? 3f : 1.8f);
            _fx.Float(at, "-" + damage, row == _kaiRow ? Color.white : new Color(1f, 0.5f, 0.45f), 90 + Mathf.Min(damage, 8) * 8);
            _fx.Shake(0.45f + damage * 0.06f + (final ? 0.3f : 0f));
            if (!GameSettings.ReduceFlashing) StartCoroutine(Flash(row));
            bool heavy = final || damage >= 3;
            Sound(() => SfxPlayer.Hit(heavy));
        }

        // The struck cards light up white for a moment.
        private IEnumerator Flash(RectTransform row)
        {
            var veils = new List<Image>();
            foreach (RectTransform slot in row)
            {
                var veil = Child("Flash", slot, Vector2.zero, Vector2.one).gameObject.AddComponent<Image>();
                veil.raycastTarget = false;
                veils.Add(veil);
                _cards.Add(veil.gameObject);
            }
            yield return Tween(0.18f, k => { foreach (var v in veils) if (v != null) v.color = new Color(1, 1, 1, 0.75f * (1 - k)); });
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

        private void SetLife(int mine, int kai) => SetLife(mine, kai, mine, kai);

        // Lights the stones; a lost one bursts, a healed one shows a ring.
        private void SetLife(int mine, int kai, int mineBefore, int kaiBefore)
        {
            Stones(_mineStones, mine, mineBefore, MineColor);
            Stones(_kaiStones, kai, kaiBefore, KaiColor);
            if (mine < mineBefore || kai < kaiBefore) Sound(SfxPlayer.StoneBreak);
        }

        private void Stones(Image[] stones, int life, int before, Color color)
        {
            for (int i = 0; i < stones.Length; i++)
            {
                stones[i].color = i < life ? color : new Color(1f, 1f, 1f, 0.12f);
                if (i < before && i >= life) _fx.Burst(Point(stones[i].rectTransform), new BattleFx.Style(color, 1400f, 600f, 500f, 45f), 7);
                if (i >= before && i < life) _fx.Ring(Point(stones[i].rectTransform), new Color(0.5f, 1f, 0.6f), 0.8f);
            }
        }

        // The colour most of the deck's cards share; several colours give gold.
        private static string Colour(IReadOnlyList<Card> deck)
        {
            var letters = deck.SelectMany(c => c.Colors).GroupBy(c => c).OrderByDescending(g => g.Count()).ToList();
            if (letters.Count == 0) return "";
            return letters.Count > 1 && letters[0].Count() == letters[1].Count() ? "WU" : letters[0].Key.ToString();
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

        private Transform Place(RectTransform slot, Card card)
        {
            var cell = CollectionCell.Create(slot, card, 1, _theme, false);
            var rect = (RectTransform)cell.transform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            AddValue(cell.transform, card);
            cell.GetComponent<Image>().raycastTarget = false; // a tap on a card skips too
            _cards.Add(cell.gameObject);
            return rect;
        }

        /// <summary>What the card does in a fight, readable without reading the card.</summary>
        public static void AddValue(Transform cell, Card card)
        {
            var (attack, defense) = Battle.Strength(new[] { card });
            var words = Battle.Fights(card) ? Battle.Abilities.Where(a => Battle.Has(new[] { card }, a)).Select(AbilityName).ToList() : new List<string>();

            var chip = Child("Value", cell, new Vector2(0.5f, 1), new Vector2(0.5f, 1));
            chip.sizeDelta = new Vector2(150, 44 + 30 * words.Count);
            chip.anchoredPosition = new Vector2(0, -44 - chip.sizeDelta.y / 2f); // over the art, the name stays readable
            var back = chip.gameObject.AddComponent<Image>();
            back.color = new Color(0f, 0f, 0.05f, 0.9f);
            back.raycastTarget = false;
            var value = MainMenu.AddText("Text", chip, 32, UiStyle.Text, new Vector2(0.5f, 0.5f), chip.sizeDelta);
            value.raycastTarget = false;
            string numbers = Battle.Fights(card) ? attack + "/" + defense : card.IsLand ? "–" : "+" + attack;
            value.text = words.Count == 0 ? numbers : numbers + "\n<size=60%>" + string.Join("\n", words) + "</size>";
        }

        public static string AbilityName(string ability) => Loc.Get("battle.kw." + ability.Replace(" ", ""));

        private static TMP_Text Label(RectTransform parent, string name, int size, float y, float width, Vector2? anchor = null)
        {
            var text = MainMenu.AddText(name, parent, size, UiStyle.Text, anchor ?? new Vector2(0.5f, 1), new Vector2(width, size * 2.6f));
            text.rectTransform.anchoredPosition = new Vector2(0, y);
            text.raycastTarget = false;
            return text;
        }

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
