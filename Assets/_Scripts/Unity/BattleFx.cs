using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MtgPaiGow.Client
{
    // The particles, rings, floating numbers and shake of the battle, drawn as UI images: a ParticleSystem would not
    // show on the overlay canvas. Lives on a full-size layer above the board; positions are local to that layer.
    // shortcut: every particle is created and destroyed; pool them if a phone stutters.
    public class BattleFx : MonoBehaviour
    {
        /// <summary>How one colour of Magic sparkles: tint, how it falls (negative rises), speed, turning and size.</summary>
        public readonly struct Style
        {
            public readonly Color Color;
            public readonly float Gravity, Speed, Spin, Size;
            public readonly bool Soft; // round smoke instead of stars
            public Style(Color color, float gravity, float speed, float spin, float size, bool soft = false)
            {
                Color = color; Gravity = gravity; Speed = speed; Spin = spin; Size = size; Soft = soft;
            }
        }

        /// <summary>The look for a colour string from Scryfall: "" colourless, one letter, or several (gold).</summary>
        public static Style For(string colors)
        {
            if (colors.Length > 1) return new Style(new Color(1f, 0.82f, 0.35f), 300f, 700f, 180f, 80f);
            switch (colors)
            {
                case "W": return new Style(new Color(1f, 0.96f, 0.75f), -250f, 420f, 30f, 85f);   // light rising
                case "U": return new Style(new Color(0.35f, 0.75f, 1f), 650f, 600f, 0f, 65f, true); // drops
                case "B": return new Style(new Color(0.55f, 0.25f, 0.7f), -90f, 260f, 60f, 170f, true); // smoke
                case "R": return new Style(new Color(1f, 0.42f, 0.12f), -420f, 750f, 260f, 75f);  // embers
                case "G": return new Style(new Color(0.4f, 0.95f, 0.4f), 220f, 520f, 520f, 80f);  // whirling leaves
                default: return new Style(new Color(0.8f, 0.85f, 0.9f), 500f, 800f, 400f, 60f);   // silver splinters
            }
        }

        private class Bit
        {
            public RectTransform rect;
            public Graphic graphic;
            public Vector2 velocity;
            public float age, life, gravity, spin, from, to, alpha;
        }

        private readonly List<Bit> _bits = new List<Bit>();
        private UiTheme _theme;
        private RectTransform _shaken;
        private float _trauma, _time;

        public void Init(UiTheme theme, RectTransform shaken)
        {
            _theme = theme;
            _shaken = shaken;
        }

        public void Burst(Vector2 at, Style style, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var sprite = style.Soft ? _theme.softGlow : _theme.sparkles[Random.Range(0, _theme.sparkles.Length)];
                float angle = Random.value * Mathf.PI * 2f, speed = style.Speed * Random.Range(0.35f, 1f);
                var bit = Add(NewImage(sprite), at, style.Size * Random.Range(0.6f, 1.3f) * Vector2.one, Random.Range(0.5f, 1f));
                bit.graphic.color = Color.Lerp(style.Color, Color.white, Random.value * 0.35f);
                bit.velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed;
                bit.gravity = style.Gravity;
                bit.spin = Random.Range(-style.Spin, style.Spin);
            }
        }

        /// <summary>Gold from the top of the layer, for a won battle.</summary>
        public void Rain(int count)
        {
            var area = ((RectTransform)transform).rect;
            for (int i = 0; i < count; i++)
            {
                var at = new Vector2(Random.Range(area.xMin, area.xMax), area.yMax + Random.Range(0f, 700f));
                var bit = Add(NewImage(_theme.sparkles[Random.Range(0, _theme.sparkles.Length)]), at, Random.Range(45f, 100f) * Vector2.one, 2.6f);
                bit.graphic.color = Color.Lerp(UiStyle.Accent, Color.white, Random.value * 0.5f);
                bit.velocity = new Vector2(Random.Range(-60f, 60f), -Random.Range(300f, 700f));
                bit.spin = Random.Range(-200f, 200f);
            }
        }

        public void Ring(Vector2 at, Color color, float endScale = 2f)
        {
            var bit = Add(NewImage(_theme.lightRing), at, new Vector2(300, 300), 0.45f);
            bit.graphic.color = color;
            bit.from = 0.3f; bit.to = endScale;
        }

        /// <summary>A number or word that rises and fades.</summary>
        public void Float(Vector2 at, string content, Color color, float size)
        {
            var text = MainMenu.AddText("Float", (RectTransform)transform, (int)size, color, new Vector2(0.5f, 0.5f), new Vector2(600, size * 1.5f), _theme.titleFont);
            text.raycastTarget = false;
            text.fontStyle = FontStyles.Bold;
            text.text = content;
            var bit = Add(text, at, text.rectTransform.sizeDelta, 0.8f);
            bit.velocity = new Vector2(0, 190f);
            bit.from = 1.5f;
        }

        public void Shake(float trauma)
        {
            if (!GameSettings.ReduceMotion) _trauma = Mathf.Clamp01(_trauma + trauma);
        }

        /// <summary>Removes everything at once (the round is over or was left).</summary>
        public void Clear()
        {
            foreach (var bit in _bits) Destroy(bit.rect.gameObject);
            _bits.Clear();
            _trauma = 0f;
            if (_shaken != null) _shaken.anchoredPosition = Vector2.zero;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = _bits.Count - 1; i >= 0; i--)
            {
                var b = _bits[i];
                b.age += dt;
                if (b.age >= b.life) { Destroy(b.rect.gameObject); _bits.RemoveAt(i); continue; }
                float k = b.age / b.life;
                b.velocity.y -= b.gravity * dt;
                b.rect.anchoredPosition += b.velocity * dt;
                b.rect.localRotation = Quaternion.Euler(0, 0, b.age * b.spin);
                b.rect.localScale = Vector3.one * Mathf.Lerp(b.from, b.to, 1f - (1f - k) * (1f - k));
                var c = b.graphic.color; c.a = 1f - k * k; b.graphic.color = c;
            }

            if (_trauma > 0f)
            {
                _trauma = Mathf.Max(0f, _trauma - 2.5f * dt);
                _time += dt * 40f;
                _shaken.anchoredPosition = new Vector2(Mathf.Sin(_time * 1.3f), Mathf.Sin(_time * 1.7f + 2f)) * (34f * _trauma * _trauma);
            }
        }

        private Image NewImage(Sprite sprite)
        {
            var go = new GameObject("Bit", typeof(RectTransform), typeof(Image));
            go.layer = gameObject.layer;
            go.transform.SetParent(transform, false);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        private Bit Add(Graphic graphic, Vector2 at, Vector2 size, float life)
        {
            var rect = graphic.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = at;
            var bit = new Bit { rect = rect, graphic = graphic, life = life, from = 1f, to = 1f };
            _bits.Add(bit);
            return bit;
        }
    }
}
