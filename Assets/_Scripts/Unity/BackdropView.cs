using UnityEngine;
using UnityEngine.UI;

namespace MtgPaiGow.Client
{
    // The living background: colour gradient, a soft glow in the middle, a faint rune circle turning slowly,
    // and little stars that drift upwards and twinkle. Everything is built from the theme's sprites, so it costs nothing to ship.
    public class BackdropView : MonoBehaviour
    {
        private const int SparkleCount = 26;

        [SerializeField] private UiTheme theme;

        private RectTransform _ring;
        private Image _glow;
        private float _clock;

        private struct Sparkle
        {
            public RectTransform rect;
            public Image image;
            public float speed, phase, baseAlpha;
        }
        private Sparkle[] _sparkles;

        private void Awake()
        {
            // Gradient: a Graphic of its own on a child (this object may carry an Image from the scene).
            var gradient = Child("Gradient", 0f).gameObject.AddComponent<GradientGraphic>();
            gradient.SetColors(UiStyle.BackgroundTop, UiStyle.BackgroundBottom);
            gradient.raycastTarget = false;

            _glow = Sprite("Glow", theme.softGlow, new Vector2(1500, 1500), new Vector2(0, 150), UiStyle.Glow, 0.35f);
            _ring = Sprite("Ring", theme.ring, new Vector2(1250, 1250), new Vector2(0, 150), UiStyle.Text, 0.18f).rectTransform;

            _sparkles = new Sparkle[SparkleCount];
            for (int i = 0; i < SparkleCount; i++)
            {
                var sprite = theme.sparkles[Random.Range(0, theme.sparkles.Length)];
                float size = Random.Range(24f, 90f);
                var image = Sprite("Sparkle", sprite, new Vector2(size, size), Vector2.zero, Color.white, 0f);
                var rect = image.rectTransform;
                rect.anchorMin = rect.anchorMax = Vector2.zero; // positioned from the bottom-left corner, in canvas pixels
                rect.anchoredPosition = new Vector2(Random.Range(0f, 1080f), Random.Range(0f, 1920f));
                _sparkles[i] = new Sparkle
                {
                    rect = rect,
                    image = image,
                    speed = Random.Range(12f, 40f),
                    phase = Random.Range(0f, 6.28f),
                    baseAlpha = Random.Range(0.35f, 0.85f)
                };
            }
        }

        private void Update()
        {
            if (GameSettings.ReduceMotion) return; // decorative motion only: ring, glow breathing and the drifting stars stand still
            _clock += Time.deltaTime;
            _ring.localRotation = Quaternion.Euler(0f, 0f, -_clock * 3f); // one turn in two minutes
            _glow.color = WithAlpha(UiStyle.Glow, 0.45f + 0.08f * Mathf.Sin(_clock * 0.8f)); // slow breathing

            foreach (var s in _sparkles)
            {
                var p = s.rect.anchoredPosition;
                p.y += s.speed * Time.deltaTime;
                if (p.y > 1960f) { p.y = -40f; p.x = Random.Range(0f, 1080f); }
                s.rect.anchoredPosition = p;
                s.image.color = WithAlpha(UiStyle.Text, s.baseAlpha * (0.5f + 0.5f * Mathf.Sin(_clock * 1.6f + s.phase)));
            }
        }

        private static Color WithAlpha(Color c, float a) { c.a = a; return c; }

        private RectTransform Child(string name, float _)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            return rect;
        }

        private Image Sprite(string name, Sprite sprite, Vector2 size, Vector2 offset, Color color, float alpha)
        {
            var rect = Child(name, 0f);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = offset;
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = WithAlpha(color, alpha);
            image.raycastTarget = false;
            return image;
        }
    }
}
