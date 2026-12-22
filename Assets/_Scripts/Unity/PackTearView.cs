using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MtgPaiGow.Client
{
    // Tearing a pack open, after Pokémon TCG Pocket: the pack zooms to the middle, the player swipes along its
    // top edge, a glowing rim follows the finger along a ragged tear, the torn strip peels up and curls behind it,
    // and past the half the strip rips off in a flash and a spray of sparks.
    // A plain tap tears it open on its own (the quick way).
    // How it is built: the pack is drawn once into a texture (PackSnapshot). Two meshes show that picture, the body and the
    // strip (PackPieceGraphic); they share one ragged cut line, and the strip bends. That replaces the old trick of showing
    // the pack twice behind masks, which could only cut in straight lines.
    public class PackTearView : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IPointerClickHandler
    {
        private const float TearY = 0.925f;                          // tear line, as a fraction of the pack height (below the crimp)
        private const float CompleteAt = 0.5f;                       // swiped this far = it tears the rest by itself
        private static readonly Vector2 PackSize = new Vector2(700, 1250);
        private const float DimAlpha = 0.6f;                         // how dark the surroundings get while tearing

        [SerializeField] private UiTheme theme;

        private class Spark
        {
            public RectTransform rect;
            public Image image;
            public Vector2 velocity;
            public float spin, life, age, size;
        }

        private RectTransform _root, _top, _body;
        private CanvasGroup _topGroup, _bodyGroup;
        private PackPieceGraphic _bodyPiece, _stripPiece;
        private RenderTexture _picture;    // the whole pack, drawn once
        private Material _pieceMaterial;   // an own copy, so the rim colour can change per tear
        private Vector2 _stripRest;        // where the strip's pivot (on the tear line) sits while the pack is closed
        private RectTransform _seam;       // soft halo of light along the tear, built from a gradient
        private Image _flash, _tip, _spot, _dim;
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

            // first the picture of the pack (a frame or two), then everything else
            yield return PackSnapshot.Render(spawn, new Vector2Int((int)PackSize.x, (int)PackSize.y), t => _picture = t);
            Build();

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
            Destroy(_pieceMaterial);
            _picture.Release();
            Destroy(_picture);
        }

        private void Build()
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

            _pieceMaterial = new Material(theme.packPiece);
            int seed = UnityEngine.Random.Range(0, 100000);
            _body = Piece("Body", PackPieceGraphic.Part.Body, seed, out _bodyPiece, out _bodyGroup);
            var pink = new Color(1f, 0.62f, 0.85f, 0.38f);
            var clear = new Color(pink.r, pink.g, pink.b, 0f);
            _seam = Bar("TearGlow", _root, pink, clear, true); // light spilling out of the gap, between the body and the strip
            _top = Piece("Strip", PackPieceGraphic.Part.Strip, seed, out _stripPiece, out _topGroup);
            // the strip turns around its middle on the tear line when it flies off
            _top.pivot = new Vector2(0.5f, TearY);
            _stripRest = new Vector2(0f, (TearY - 0.5f) * PackSize.y);
            _top.anchoredPosition = _stripRest;

            // the bright tip at the end of the tear, under the finger
            _tip = Sprite("Tip", _root, theme.sparkles[3], new Vector2(200, 200), new Vector2(0f, TearY), Vector2.zero);
            _tip.color = new Color(1f, 0.95f, 0.75f, 0f);

            // the flash when it rips open: a soft glow at the tear line
            _flash = Sprite("Flash", _root, theme.softGlow, new Vector2(900, 500), new Vector2(0.5f, TearY), Vector2.zero);
            _flash.color = Color.clear;

            ApplyProgress();
        }

        // One mesh half of the pack: full pack size, centred; the mesh itself decides which part it draws.
        private RectTransform Piece(string name, PackPieceGraphic.Part part, int seed, out PackPieceGraphic graphic, out CanvasGroup group)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup), typeof(PackPieceGraphic));
            go.layer = gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(_root, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = PackSize;
            group = go.GetComponent<CanvasGroup>();
            graphic = go.GetComponent<PackPieceGraphic>();
            graphic.raycastTarget = false;
            graphic.material = _pieceMaterial;
            graphic.Setup(part, _picture, TearY, seed);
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

        // The tear grows from left to right: the strip peels behind the tip, the halo and the tip follow along.
        // With Reduce Motion the strip stays flat (it still gets the glowing edge) and only fades in the burst.
        private void ApplyProgress()
        {
            float curl = GameSettings.ReduceMotion ? 0f : 1f;
            _bodyPiece.SetTear(_progress, curl);
            _stripPiece.SetTear(_progress, curl);

            bool torn = _progress > 0.01f;
            _seam.gameObject.SetActive(torn);
            _seam.anchorMin = new Vector2(0f, TearY);
            _seam.anchorMax = new Vector2(_progress, TearY);
            _seam.offsetMin = new Vector2(0f, -32f);
            _seam.offsetMax = new Vector2(0f, 32f);

            // bright tip at the end of the tear, pulsing
            _tip.rectTransform.anchorMin = _tip.rectTransform.anchorMax = new Vector2(_progress, TearY);
            _tip.rectTransform.anchoredPosition = Vector2.zero;
            _tip.color = new Color(1f, 0.95f, 0.75f, torn ? 0.7f + 0.3f * Mathf.Sin(Time.time * 18f) : 0f);
        }

        // Strip flies off, flash and a spray of sparks, the rest of the pack swells and fades while the cards come out.
        private IEnumerator Burst()
        {
            const float flyAway = 0.7f, total = 0.95f;
            bool calm = GameSettings.ReduceMotion;
            _seam.gameObject.SetActive(false);
            _tip.color = Color.clear;
            SpawnSparks(calm ? 10 : 36);

            for (float t = 0f; t < total; t += Time.deltaTime)
            {
                float k = Mathf.Clamp01(t / flyAway);
                float ease = calm ? 0f : k * k; // starts slowly, then speeds up; with Reduce Motion the strip just fades where it is

                _top.anchoredPosition = _stripRest + new Vector2(0f, ease * 1100f);
                _top.localRotation = Quaternion.Euler(0f, 0f, -ease * 30f);
                _topGroup.alpha = 1f - Mathf.Clamp01((k - 0.3f) / 0.7f);

                float flash = Mathf.Sin(Mathf.Clamp01(k / 0.6f) * Mathf.PI); // up and down once
                _flash.color = new Color(1f, 0.93f, 0.7f, GameSettings.ReduceFlashing ? flash * 0.25f : flash);
                _flash.rectTransform.localScale = Vector3.one * (1f + k);

                float body = 1f + (calm ? 0f : 0.08f) * Mathf.Clamp01(k / 0.4f);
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
