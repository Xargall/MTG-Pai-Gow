using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using MtgPaiGow.Core;

namespace MtgPaiGow.Client
{
    /// <summary>A card on the battle table: only its art, name, keywords and attack/defense, so that it reads at a
    /// glance. A tap reports the card, the board then shows the whole picture.</summary>
    public class BattleTile : MonoBehaviour, IPointerClickHandler
    {
        private Texture2D _art;
        private RawImage _image;
        private TMP_Text _attack, _defense;
        private Lock _lock;
        private GameObject _lockLabel;

        public Card Card { get; private set; }
        public event Action<Card> Tapped;

        /// <summary>Scryfall keeps the art of a card next to the whole picture, under the same name.</summary>
        public static string ArtUrl(Card card) => card.ImageUrl.Replace("/normal/", "/art_crop/");

        /// <param name="deck">The mini-deck the card fights in; its spells raise the attack.</param>
        public static BattleTile Create(RectTransform place, Card card, IReadOnlyList<Card> deck, UiTheme theme,
                                        Func<Card, IReadOnlyList<Ability>> notes)
        {
            var rect = Child("Tile " + card.Name, place, Vector2.zero, Vector2.one);
            rect.SetAsFirstSibling(); // under the card back
            var tile = rect.gameObject.AddComponent<BattleTile>();
            tile.Card = card;
            tile.Build(rect, deck, theme, notes);
            return tile;
        }

        private void Build(RectTransform root, IReadOnlyList<Card> deck, UiTheme theme, Func<Card, IReadOnlyList<Ability>> notes)
        {
            var frame = Panel(root, theme, UiStyle.RarityColor(Card.Rarity), 22f);
            frame.raycastTarget = true;

            var window = Child("Window", root, Vector2.zero, Vector2.one);
            window.offsetMin = new Vector2(8, 8);
            window.offsetMax = new Vector2(-8, -8);
            var back = window.gameObject.AddComponent<Image>();
            back.color = UiStyle.BackgroundBottom;
            back.raycastTarget = false;
            window.gameObject.AddComponent<Mask>(); // not RectMask2D: that one stays upright when the tile tilts
            _image = Child("Art", window, Vector2.zero, Vector2.one).gameObject.AddComponent<RawImage>();
            _image.raycastTarget = false;
            _image.enabled = false; // an empty RawImage would draw a white rectangle

            var name = Child("Name", window, new Vector2(0, 1), Vector2.one);
            name.sizeDelta = new Vector2(0, 46);
            name.anchoredPosition = new Vector2(0, -23);
            Shade(name);
            Text(name, Card.Name, 26, 16).textWrappingMode = TextWrappingModes.NoWrap;

            if (!Battle.Fights(Card))
            {
                string mark = Battle.Works(Card, notes) ? Loc.Get("battle.effect") : Card.IsLand ? "–" : "+1";
                Badge(root, theme, new Vector2(0.5f, 0), mark, new Color(0.45f, 0.3f, 0.75f));
                return;
            }
            _attack = Badge(root, theme, Vector2.zero, Battle.Attack(Card, deck, notes).ToString(), new Color(0.78f, 0.36f, 0.12f));
            _defense = Badge(root, theme, new Vector2(1, 0), Battle.Defense(Card).ToString(), new Color(0.18f, 0.42f, 0.72f));

            var words = Battle.Abilities.Where(Card.Has).Select(BattleStage.AbilityName).ToList();
            if (words.Count == 0) return;
            var strip = Child("Keywords", window, Vector2.zero, new Vector2(1, 0));
            strip.sizeDelta = new Vector2(-150, 32 * words.Count + 4); // between the two badges
            strip.anchoredPosition = new Vector2(0, strip.sizeDelta.y / 2f);
            Shade(strip);
            Text(strip, string.Join("\n", words), 25, 14);
        }

        // Starts here and not in Build: the picture may only be loaded once the tile is known to stay.
        private async void Start()
        {
            if (Card.ImageUrl == "") return; // tokens have no picture
            try
            {
                var art = await ImageLoader.LoadAsync(ArtUrl(Card));
                if (this == null) { Destroy(art); return; }
                _art = art;
                _image.texture = art;
                _image.enabled = true;
                var fit = _image.gameObject.AddComponent<AspectRatioFitter>(); // fills the window, the sides are cut
                fit.aspectRatio = (float)art.width / art.height;
                fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        private void OnDestroy()
        {
            if (_art != null) Destroy(_art);
        }

        public void SetStats(int attack, int defense)
        {
            if (_attack == null) return;
            _attack.text = attack.ToString();
            _defense.text = defense.ToString();
        }

        /// <summary>A creature that is tapped or may not attack or block lies askew and says why.</summary>
        public void SetLock(Lock state)
        {
            if (state == _lock) return;
            _lock = state;
            if (_lockLabel != null) Destroy(_lockLabel);
            transform.localRotation = Quaternion.Euler(0, 0, state == Lock.None ? 0f : -10f);
            if (state == Lock.None) return;

            string key = (state & Lock.Tapped) != 0 ? "tapped"
                : state == (Lock.NoAttack | Lock.NoBlock) ? "both"
                : state == Lock.NoAttack ? "noAttack" : "noBlock";
            var label = Child("Lock", transform, new Vector2(0, 0.5f), new Vector2(1, 0.5f));
            label.sizeDelta = new Vector2(-20, 90);
            Shade(label);
            Text(label, Loc.Get("battle.lock." + key), 34, 18);
            _lockLabel = label.gameObject;
        }

        public void OnPointerClick(PointerEventData e) => Tapped?.Invoke(Card);

        private static TMP_Text Badge(RectTransform root, UiTheme theme, Vector2 corner, string value, Color color)
        {
            var badge = Child("Badge", root, corner, corner);
            badge.sizeDelta = new Vector2(76, 76);
            badge.anchoredPosition = new Vector2(corner.x == 0 ? 36 : corner.x == 1 ? -36 : 0, 34);
            Panel(badge, theme, color, 38f);
            var text = Text(badge, value, 46, 16);
            text.fontStyle = FontStyles.Bold;
            return text;
        }

        private static SmoothPanel Panel(RectTransform rect, UiTheme theme, Color color, float radius)
        {
            var panel = rect.gameObject.AddComponent<SmoothPanel>();
            panel.material = theme.smoothPanel;
            panel.Style(color, color * 0.6f + new Color(0, 0, 0, 0.4f), new Color(1, 1, 1, 0.6f), radius, 3f, 14f, 0.6f);
            panel.raycastTarget = false;
            return panel;
        }

        private static void Shade(RectTransform rect)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = new Color(0f, 0f, 0.05f, 0.88f);
            image.raycastTarget = false;
        }

        private static TMP_Text Text(RectTransform parent, string content, float size, float minSize)
        {
            var rect = Child("Text", parent, Vector2.zero, Vector2.one);
            rect.offsetMin = new Vector2(6, 0);
            rect.offsetMax = new Vector2(-6, 0);
            var text = UiStyle.StyleText(rect.gameObject.AddComponent<TextMeshProUGUI>(), null, size, UiStyle.Text, minSize: minSize);
            text.text = content;
            return text;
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
