using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MtgPaiGow.Client
{
    // Tearing a pack open, after Pokémon TCG Pocket: the pack zooms to the middle, the player swipes along its
    // top edge, a line of light with a bright tip follows the finger and leaves a ragged foil edge behind, and past
    // the half the top strip rips off in a flash and a spray of sparks.
    // A plain tap tears it open on its own (the quick way).
    // The trick: the pack exists TWICE, each copy shown through a RectMask2D that cuts it at the tear line.
    // One copy shows only the top strip, the other the rest, so the strip can move on its own.
    public class PackTearView : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        private const float TearY = 0.925f;                          // tear line, as a fraction of the pack height (below the crimp)
        private const float CompleteAt = 0.5f;                       // swiped this far = it tears the rest by itself
        private const float EdgeHeight = 34f;                        // height of the ragged foil edge in pixels
        private static readonly Vector2 PackSize = new Vector2(700, 1250);
        private const float DimAlpha = 0.6f;                         // how dark the surroundings get while tearing
        private static readonly Color Silver = new Color(0.86f, 0.88f, 0.97f);

        [SerializeField] private UiTheme theme;

        private class Spark
        {
            public RectTransform rect;
            public Image image;
            public Vector2 velocity;
            public float spin, life, age, size;
        }

        private RectTransform _root, _top, _body, _edgeTop, _edgeBody;
        private CanvasGroup _topGroup, _bodyGroup;
        private RectTransform _seam, _stripGlow; // soft bars of light along the tear, built from gradients
        private Image _line, _flash, _tip, _spot, _dim;
        private readonly List<Spark> _sparks = new List<Spark>();
        private Canvas _canvas;
        private float _progress;           // 0 = closed, 1 = torn along the whole top edge
        private bool _dragging, _finish;

        // Runs the whole opening and ends when the pack is gone. spawn creates one full-size copy of the pack in a parent.
        public IEnumerator Run(Func<Transform, PackView> spawn)
        {
            _canvas = GetComponentInParent<Canvas>();
            _progress = 0f;
            _dragging = _finish = false;
            _sparks.Clear();
            Build(spawn);

            // zoom in from the size it had in the carousel, while the light fades in behind it
            for (float t = 0f; t < 0.3f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 0.3f);
                _root.localScale = Vector3.one * Mathf.Lerp(0.8f, 1f, k);
                _spot.color = WithAlpha(UiStyle.Glow, 0.55f * k);
                _dim.color = new Color(0f, 0f, 0.05f, DimAlpha * k);
                yield return null;
            }
            _root.localScale = Vector3.one;
            _spot.color = WithAlpha(UiStyle.Glow, 0.55f);
            _dim.color = new Color(0f, 0f, 0.05f, DimAlpha);

            // wait for the swipe: the progress falls back when the finger lets go too early
            while (!_finish)
            {
                if (!_dragging) _progress = Mathf.MoveTowards(_progress, 0f, 2f * Time.deltaTime);
                ApplyProgress();
                yield return null;
            }

            for (float p = _progress; p < 1f; p += Time.deltaTime * 4f) // let it tear along the rest of the edge
            {
                _progress = p;
                ApplyProgress();
                yield return null;
            }
            _progress = 1f;
            ApplyProgress();

            SfxPlayer.Tear();
            yield return Burst();
            Destroy(_root.gameObject);
        }

        private void Build(Func<Transform, PackView> spawn)
        {
            var go = new GameObject("Pack", typeof(RectTransform));
            go.layer = gameObject.layer;
            _root = (RectTransform)go.transform;
            _root.SetParent(transform, false);
            _root.anchorMin = _root.anchorMax = new Vector2(0.5f, 0.5f);
            _root.sizeDelta = PackSize;

            // the surroundings go dark while the pack is torn, so the seam of light stands out
            var dim = new GameObject("Dim", typeof(RectTransform), typeof(Image));
            dim.layer = gameObject.layer;
            dim.transform.SetParent(_root, false);
            ((RectTransform)dim.transform).sizeDelta = new Vector2(4000, 4000);
            _dim = dim.GetComponent<Image>();
            _dim.color = Color.clear;
            _dim.raycastTarget = false;

            // light behind the pack, bigger than the pack itself
            _spot = Sprite("Spotlight", _root, theme.softGlow, new Vector2(1400, 1700), new Vector2(0.5f, 0.5f), Vector2.zero);

            _body = Cut("Body", 0f, TearY, spawn, 0f, 1f / TearY, out _bodyGroup);
            _top = Cut("Top", TearY, 1f, spawn, -TearY / (1f - TearY), 1f, out _topGroup);

            // ragged silver foil edge on both halves; it grows from the left with the tear
            _edgeBody = Edge("Edge", _body, false);
            _edgeTop = Edge("Edge", _top, true);

            // the line of light along the tear, and its bright tip under the finger
            var line = new GameObject("TearLine", typeof(RectTransform), typeof(Image));
            line.transform.SetParent(_root, false);
            _line = line.GetComponent<Image>();
            _line.color = new Color(1f, 0.97f, 0.9f); // white-hot core
            _line.raycastTarget = false;
            var pink = new Color(1f, 0.45f, 0.9f, 0.55f);
            var clear = new Color(pink.r, pink.g, pink.b, 0f);
            _seam = Bar("TearGlow", _root, pink, clear, true); // pink halo above and below the core
            _seam.SetSiblingIndex(line.transform.GetSiblingIndex()); // behind the core
            _stripGlow = Bar("StripGlow", _top, pink, clear, false); // under the strip: the light flies off with it
            _tip = Sprite("Tip", _root, theme.sparkles[3], new Vector2(200, 200), new Vector2(0f, TearY), Vector2.zero);
            _tip.color = new Color(1f, 0.95f, 0.75f, 0f);

            // the flash when it rips open: a soft glow at the tear line
            _flash = Sprite("Flash", _root, theme.softGlow, new Vector2(900, 500), new Vector2(0.5f, TearY), Vector2.zero);
            _flash.color = Color.clear;

            ApplyProgress();
        }

        // A masked window onto the part of the pack between yMin and yMax (fractions of the pack height).
        // The pack copy inside is stretched so that it still covers the WHOLE pack, only the window decides what shows.
        private RectTransform Cut(string name, float yMin, float yMax, Func<Transform, PackView> spawn, float copyYMin, float copyYMax, out CanvasGroup group)
        {
            var window = new GameObject(name, typeof(RectTransform), typeof(RectMask2D), typeof(CanvasGroup));
            window.layer = gameObject.layer;
            var rect = (RectTransform)window.transform;
            rect.SetParent(_root, false);
            rect.anchorMin = new Vector2(0f, yMin);
            rect.anchorMax = new Vector2(1f, yMax);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            group = window.GetComponent<CanvasGroup>();

            var copy = (RectTransform)spawn(rect).transform;
            copy.anchorMin = new Vector2(0f, copyYMin);
            copy.anchorMax = new Vector2(1f, copyYMax);
            copy.offsetMin = copy.offsetMax = Vector2.zero;
            return rect;
        }

        // The ragged edge sits on the cut: at the top of the body (teeth hang down) or at the bottom of the strip (teeth point up).
        private RectTransform Edge(string name, RectTransform window, bool onStrip)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(JaggedEdgeGraphic));
            go.layer = gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(window, false);
            var graphic = go.GetComponent<JaggedEdgeGraphic>();
            graphic.color = Silver;
            graphic.raycastTarget = false;
            graphic.pointsDown = !onStrip;
            return rect;
        }

        // A soft bar of light: fades from colour at the middle to clear at both sides (symmetric), or from the bottom up (not symmetric).
        private RectTransform Bar(string name, Transform parent, Color core, Color clear, bool symmetric)
        {
            var bar = new GameObject(name, typeof(RectTransform));
            bar.layer = gameObject.layer;
            var rect = (RectTransform)bar.transform;
            rect.SetParent(parent, false);
            for (int half = 0; half < (symmetric ? 2 : 1); half++)
            {
                var go = new GameObject("Half", typeof(RectTransform), typeof(GradientGraphic));
                go.layer = gameObject.layer;
                var r = (RectTransform)go.transform;
                r.SetParent(rect, false);
                r.anchorMin = new Vector2(0f, symmetric && half == 0 ? 0.5f : 0f);
                r.anchorMax = new Vector2(1f, symmetric && half == 1 ? 0.5f : 1f);
                r.offsetMin = r.offsetMax = Vector2.zero;
                var g = go.GetComponent<GradientGraphic>();
                g.raycastTarget = false;
                // upper half: core at the bottom, clear at the top; lower half the other way round
                if (symmetric && half == 1) g.SetColors(core, clear); else g.SetColors(clear, core);
            }
            return rect;
        }

        private Image Sprite(string name, Transform parent, Sprite sprite, Vector2 size, Vector2 anchor, Vector2 position)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.layer = gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = anchor;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        // The strip lifts and tilts a little the further the tear goes; the light line and the ragged edge grow from left to right.
        private void ApplyProgress()
        {
            var rect = _line.rectTransform;
            rect.anchorMin = new Vector2(0f, TearY);
            rect.anchorMax = new Vector2(_progress, TearY);
            rect.offsetMin = new Vector2(0f, -4f);
            rect.offsetMax = new Vector2(0f, 4f);
            bool torn = _progress > 0.01f;
            _line.enabled = torn;
            _seam.gameObject.SetActive(torn);
            _stripGlow.gameObject.SetActive(torn);

            _seam.anchorMin = new Vector2(0f, TearY);
            _seam.anchorMax = new Vector2(_progress, TearY);
            _seam.offsetMin = new Vector2(0f, -45f);
            _seam.offsetMax = new Vector2(0f, 45f);
            _stripGlow.anchorMin = Vector2.zero;
            _stripGlow.anchorMax = new Vector2(_progress, 0f);
            _stripGlow.offsetMin = Vector2.zero;
            _stripGlow.offsetMax = new Vector2(0f, 40f);

            // edge of the body: anchored to the top of its window, hanging down; edge of the strip: at its bottom, pointing up
            _edgeBody.anchorMin = new Vector2(0f, 1f);
            _edgeBody.anchorMax = new Vector2(_progress, 1f);
            _edgeBody.offsetMin = new Vector2(0f, -EdgeHeight);
            _edgeBody.offsetMax = Vector2.zero;
            _edgeTop.anchorMin = new Vector2(0f, 0f);
            _edgeTop.anchorMax = new Vector2(_progress, 0f);
            _edgeTop.offsetMin = Vector2.zero;
            _edgeTop.offsetMax = new Vector2(0f, EdgeHeight);

            // bright tip at the end of the line, pulsing
            _tip.rectTransform.anchorMin = _tip.rectTransform.anchorMax = new Vector2(_progress, TearY);
            _tip.rectTransform.anchoredPosition = Vector2.zero;
            _tip.color = new Color(1f, 0.95f, 0.75f, _progress > 0.01f ? 0.7f + 0.3f * Mathf.Sin(Time.time * 18f) : 0f);

            _top.anchoredPosition = new Vector2(0f, _progress * 16f);
            _top.localRotation = Quaternion.Euler(0f, 0f, -_progress * 4f);
        }

        // Strip flies off, flash and a spray of sparks, the rest of the pack swells and fades while the cards come out.
        private IEnumerator Burst()
        {
            const float flyAway = 0.7f, total = 0.95f;
            _line.enabled = false;
            _seam.gameObject.SetActive(false);
            _tip.color = Color.clear;
            SpawnSparks(36);

            for (float t = 0f; t < total; t += Time.deltaTime)
            {
                float k = Mathf.Clamp01(t / flyAway);
                float ease = k * k; // starts slowly, then speeds up

                _top.anchoredPosition = new Vector2(0f, 16f + ease * 1100f);
                _top.localRotation = Quaternion.Euler(0f, 0f, -4f - ease * 30f);
                _topGroup.alpha = 1f - Mathf.Clamp01((k - 0.3f) / 0.7f);

                float flash = Mathf.Sin(Mathf.Clamp01(k / 0.6f) * Mathf.PI); // up and down once
                _flash.color = new Color(1f, 0.93f, 0.7f, GameSettings.ReduceFlashing ? flash * 0.25f : flash);
                _flash.rectTransform.localScale = Vector3.one * (1f + k);

                float body = 1f + 0.08f * Mathf.Clamp01(k / 0.4f);
                _body.localScale = new Vector3(body, body, 1f);
                _bodyGroup.alpha = 1f - Mathf.Clamp01((k - 0.35f) / 0.65f);
                _spot.color = WithAlpha(UiStyle.Glow, 0.55f * _bodyGroup.alpha);
                _dim.color = new Color(0f, 0f, 0.05f, DimAlpha * (1f - t / total)); // light comes back with the cards

                UpdateSparks(Time.deltaTime);
                yield return null;
            }
        }

        // Sparks fly up and outwards from the tear line, fall under gravity, spin and fade.
        private void SpawnSparks(int count)
        {
            for (int i = 0; i < count; i++)
            {
                var image = Sprite("Spark", _root, theme.sparkles[UnityEngine.Random.Range(0, theme.sparkles.Length)],
                    Vector2.one, new Vector2(0f, TearY), Vector2.zero);
                float size = UnityEngine.Random.Range(30f, 110f);
                image.rectTransform.sizeDelta = new Vector2(size, size);
                image.rectTransform.anchoredPosition = new Vector2(UnityEngine.Random.value * PackSize.x, 0f);
                image.color = Color.Lerp(new Color(1f, 0.85f, 0.4f), Color.white, UnityEngine.Random.value);
                _sparks.Add(new Spark
                {
                    rect = image.rectTransform,
                    image = image,
                    velocity = new Vector2(UnityEngine.Random.Range(-350f, 350f), UnityEngine.Random.Range(250f, 1000f)),
                    spin = UnityEngine.Random.Range(-200f, 200f),
                    life = UnityEngine.Random.Range(0.5f, 0.95f),
                    size = size
                });
            }
        }

        private void UpdateSparks(float dt)
        {
            foreach (var s in _sparks)
            {
                s.age += dt;
                s.velocity.y -= 1100f * dt; // gravity
                s.rect.anchoredPosition += s.velocity * dt;
                s.rect.localRotation = Quaternion.Euler(0f, 0f, s.age * s.spin);
                var c = s.image.color;
                c.a = Mathf.Clamp01(1f - s.age / s.life);
                s.image.color = c;
            }
        }

        private static Color WithAlpha(Color c, float a) { c.a = a; return c; }

        public void OnBeginDrag(PointerEventData e) => _dragging = true;

        public void OnDrag(PointerEventData e)
        {
            float scaleFactor = _canvas != null ? _canvas.scaleFactor : 1f; // screen pixels -> canvas pixels
            _progress = Mathf.Clamp01(_progress + e.delta.x / scaleFactor / PackSize.x); // only the sideways part counts
        }

        public void OnEndDrag(PointerEventData e)
        {
            _dragging = false;
            if (_progress >= CompleteAt) _finish = true;
        }

        // A click without dragging tears it open straight away.
        public void OnPointerClick(PointerEventData e) => _finish = true;
    }
}
