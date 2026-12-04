using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using MtgPaiGow.Core;

namespace MtgPaiGow.Client
{
    // The "wow" when a rare or mythic card turns over: a spray of sparks, expanding rings of light and, for a mythic,
    // a screen flash and a short shake of the card stack. Everything is made from the theme's sprites and animated in Update.
    // This object is a full-canvas, centred rect, so positions below are canvas pixels from the middle of the screen.
    public class RevealFx : MonoBehaviour
    {
        [SerializeField] private UiTheme theme;
        [SerializeField] private RectTransform shakeTarget; // the card stack: shaken on a mythic

        private class Spark
        {
            public RectTransform rect;
            public Image image;
            public Vector2 velocity;
            public float age, life, spin;
        }

        private class Ring
        {
            public RectTransform rect;
            public Image image;
            public float age, life, startScale, endScale;
        }

        private readonly List<Spark> _sparks = new List<Spark>();
        private readonly List<Ring> _rings = new List<Ring>();
        private Image _flash;
        private float _flashAge = 99f;
        private float _trauma, _shakeTime;   // trauma model: events add to it, it decays; the shake is trauma squared
        private Vector2 _shakeHome;
        private bool _shaking;

        private const float TraumaDecay = 1.6f;                   // trauma lost per second
        private static readonly Vector2 MaxShake = new Vector2(26f, 18f); // canvas pixels at full trauma
        private const float MaxRollDegrees = 1.5f;

        private static readonly Color Gold = new Color(1f, 0.85f, 0.4f);
        private static readonly Color Orange = new Color(1f, 0.5f, 0.15f);
        private static readonly Color Magenta = new Color(0.95f, 0.3f, 0.85f);

        // The material for a card picture: holographic foil for rare/mythic, plain rounded corners otherwise.
        public UiTheme Theme => theme;

        public Material FoilFor(Rarity rarity) => rarity == Rarity.Mythic ? theme.holoMythic : rarity == Rarity.Rare ? theme.holoRare : theme.cardPlain;

        public void Play(RectTransform card, Rarity rarity)
        {
            if (rarity < Rarity.Rare) return;
            bool mythic = rarity == Rarity.Mythic;
            if (mythic) SfxPlayer.Mythic(); else SfxPlayer.Rare();
            var center = (Vector2)transform.InverseTransformPoint(card.position);

            AddRing(center, mythic ? Orange : Gold, 0.9f, 0.35f, 2.6f);
            if (mythic) AddRing(center, Magenta, 1.2f, 0.2f, 3.4f);

            int count = mythic ? 46 : 22;
            for (int i = 0; i < count; i++)
            {
                var sprite = theme.sparkles[Random.Range(0, theme.sparkles.Length)];
                var image = NewImage("Spark", sprite);
                float size = Random.Range(55f, mythic ? 170f : 130f);
                image.rectTransform.sizeDelta = new Vector2(size, size);
                image.rectTransform.anchoredPosition = center;
                image.color = mythic ? Color.Lerp(Orange, Magenta, Random.value) : Color.Lerp(Gold, Color.white, Random.value);

                float angle = Random.value * Mathf.PI * 2f, speed = Random.Range(300f, mythic ? 1100f : 800f);
                _sparks.Add(new Spark
                {
                    rect = image.rectTransform,
                    image = image,
                    velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed,
                    life = Random.Range(0.6f, 1.1f),
                    spin = Random.Range(-240f, 240f)
                });
            }

            if (mythic)
            {
                if (!GameSettings.ReduceFlashing && _flash == null)
                {
                    _flash = NewImage("Flash", null);
                    var r = _flash.rectTransform;
                    r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; // whole screen
                }
                _flashAge = 0f;
                if (!GameSettings.ReduceMotion)
                {
                    if (!_shaking) _shakeHome = shakeTarget.anchoredPosition; // remember where the stack rests, only when no shake is running
                    _shaking = true;
                    _trauma = Mathf.Clamp01(_trauma + 0.8f); // hits add up instead of restarting
                }
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            for (int i = _sparks.Count - 1; i >= 0; i--)
            {
                var s = _sparks[i];
                s.age += dt;
                if (s.age >= s.life) { Destroy(s.rect.gameObject); _sparks.RemoveAt(i); continue; }
                s.velocity *= Mathf.Exp(-2.2f * dt);       // air drag: fast at first, then slowing
                s.velocity.y -= 350f * dt;                 // a little gravity
                s.rect.anchoredPosition += s.velocity * dt;
                s.rect.localRotation = Quaternion.Euler(0f, 0f, s.age * s.spin);
                var c = s.image.color; c.a = 1f - s.age / s.life; s.image.color = c;
            }

            for (int i = _rings.Count - 1; i >= 0; i--)
            {
                var r = _rings[i];
                r.age += dt;
                if (r.age >= r.life) { Destroy(r.rect.gameObject); _rings.RemoveAt(i); continue; }
                float k = r.age / r.life;
                r.rect.localScale = Vector3.one * Mathf.Lerp(r.startScale, r.endScale, 1f - (1f - k) * (1f - k)); // fast, then easing out
                var c = r.image.color; c.a = 1f * (1f - k); r.image.color = c;
            }

            if (_flash != null && !GameSettings.ReduceFlashing)
            {
                _flashAge += dt;
                _flash.color = new Color(1f, 0.95f, 0.85f, Mathf.Clamp01(1f - _flashAge / 0.45f) * 0.16f);
            }

            if (_shaking)
            {
                float real = Time.unscaledDeltaTime;            // real time: unaffected by any slow-motion
                _trauma = Mathf.Max(_trauma - TraumaDecay * real, 0f);
                _shakeTime += real * 30f;
                float shake = _trauma * _trauma;
                // Summed sines at unrelated rates: smooth movement, never a per-frame random buzz.
                float x = 0.6f * Mathf.Sin(_shakeTime * 1.1f) + 0.4f * Mathf.Sin(_shakeTime * 2.3f + 1.7f);
                float y = 0.6f * Mathf.Sin(_shakeTime * 1.3f + 4.1f) + 0.4f * Mathf.Sin(_shakeTime * 2.9f);
                float roll = Mathf.Sin(_shakeTime * 0.9f + 2.2f);
                shakeTarget.anchoredPosition = _shakeHome + new Vector2(MaxShake.x * x, MaxShake.y * y) * shake;
                shakeTarget.localRotation = Quaternion.Euler(0f, 0f, MaxRollDegrees * roll * shake);
                if (_trauma <= 0f)
                {
                    _shaking = false;                           // snap back to exactly the rest pose
                    shakeTarget.anchoredPosition = _shakeHome;
                    shakeTarget.localRotation = Quaternion.identity;
                }
            }
        }

        private void AddRing(Vector2 center, Color color, float life, float startScale, float endScale)
        {
            var image = NewImage("Ring", theme.lightRing);
            image.rectTransform.sizeDelta = new Vector2(400, 400);
            image.rectTransform.anchoredPosition = center;
            image.color = color;
            _rings.Add(new Ring { rect = image.rectTransform, image = image, life = life, startScale = startScale, endScale = endScale });
        }

        private Image NewImage(string name, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.layer = gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(transform, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }
    }
}
