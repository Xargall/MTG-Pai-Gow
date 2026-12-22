using System;
using System.Collections;
using System.Collections.Generic;
using MtgPaiGow.Core;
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
        private static readonly Color DimTint = new Color(0.07f, 0.02f, 0.16f); // violet, not grey: keeps the colours of the pack and the rays
        private const float DimAlpha = 0.4f;                         // how dark the surroundings get while tearing

        [SerializeField] private UiTheme theme;

        private class Spark
        {
            public RectTransform rect;
            public Image image;
            public Vector2 velocity;
            public float spin, life, age, size;
            public bool streak; // a streak points the way it flies; a star spins
        }

        // How big the burst is, by the best card in the pack. The number and length of the rays and the size of the zoom
        // grow with it too, so the rarity is not carried by the colour alone.
        private struct BurstLook
        {
            public Color main, edge;
            public int rays, sparks;
            public float zoom, flashSeconds, shake;
        }

        private static BurstLook LookFor(Rarity best)
        {
            switch (best)
            {
                case Rarity.Mythic: return new BurstLook { main = new Color(0.86f, 0.45f, 1f), edge = new Color(1f, 0.82f, 0.35f), rays = 12, sparks = 64, zoom = 0.10f, flashSeconds = 0.12f, shake = 4f };
                case Rarity.Rare: return new BurstLook { main = new Color(1f, 0.82f, 0.32f), edge = new Color(1f, 0.95f, 0.65f), rays = 10, sparks = 52, zoom = 0.07f, flashSeconds = 0.08f, shake = 3f };
                default: return new BurstLook { main = new Color(1f, 0.95f, 0.78f), edge = new Color(1f, 0.88f, 0.55f), rays = 6, sparks = 28, zoom = 0.04f, flashSeconds = 0.08f, shake = 0f };
            }
        }

        private class Ray
        {
            public RectTransform rect;
            public Image image;
            public float baseAlpha, length;
        }

        // Texts that sit under the curling strip (the title and its hint); they go quiet while the pack is torn.
        [NonSerialized] public Graphic[] dimWhileTearing;

        private RectTransform _root, _top, _body, _cardLayer, _topShadow;
        private CanvasGroup _topShadowGroup;
        private Material _stripMaterial;   // the strip is darker and shinier-less than the pack, so it looks like pack material and not like foil
        private readonly List<RectTransform> _cards = new List<RectTransform>();
        private readonly List<Vector2> _cardRest = new List<Vector2>(); // where each card ends up, in the card layer's space
        private readonly List<float> _cardTilt = new List<float>();     // the little turn each card starts with, degrees
        private CanvasGroup _topGroup, _bodyGroup;
        private PackPieceGraphic _bodyPiece, _stripPiece, _stripShadowPiece;
        private RenderTexture _picture;    // the whole pack, drawn once
        private Material _pieceMaterial;   // an own copy, so the rim colour can change per tear
        private Vector2 _stripRest;        // where the strip's pivot (on the tear line) sits while the pack is closed
        private RectTransform _seam;       // soft halo of light along the tear, built from a gradient
        private Image _flash, _tip, _spot, _dim, _shadow, _underGlow;
        private readonly List<Spark> _sparks = new List<Spark>();
        private readonly List<Ray> _rays = new List<Ray>();
        private BurstLook _look;
        private Image _screenFlash; // covers the whole screen for a moment
        private Canvas _canvas;
        private float _progress;           // 0 = closed, 1 = torn along the whole top edge
        private bool _dragging, _finish;

        // Runs the whole opening and ends when the pack is gone. spawn creates one full-size copy of the pack in a parent.
        // spawnCards (optional) builds the cards of the pack inside the given parent and returns them, top card first; they sit where
        // they rest in restSpace. They rise out of the pack in the burst and are handed over to restSpace when it ends.
        public IEnumerator Run(Func<Transform, PackView> spawn, Rarity best = Rarity.Common,
            Func<Transform, IList<RectTransform>> spawnCards = null, Transform restSpace = null)
        {
            _look = LookFor(best);
            _canvas = GetComponentInParent<Canvas>();
            _progress = 0f;
            _dragging = _finish = false;
            _sparks.Clear();
            _rays.Clear();

            // first the picture of the pack (a frame or two), then everything else
            yield return PackSnapshot.Render(spawn, new Vector2Int((int)PackSize.x, (int)PackSize.y), t => _picture = t);
            Build();
            SetUpCards(spawnCards, restSpace);

            // zoom in from the size it had in the carousel, while the light fades in behind it
            for (float t = 0f; t < 0.3f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / 0.3f);
                _root.localScale = Vector3.one * Mathf.Lerp(0.8f, 1f, k);
                _spot.color = WithAlpha(UiStyle.Glow, 0.55f * k);
                _dim.color = WithAlpha(DimTint, DimAlpha * k);
                yield return null;
            }
            _root.localScale = Vector3.one;
            _spot.color = WithAlpha(UiStyle.Glow, 0.55f);
            _dim.color = WithAlpha(DimTint, DimAlpha);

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
            HandOverCards(restSpace);
            Cleanup();
        }

        // Frees everything one tear made. Safe to call twice; also runs when the screen is switched off in the middle of a tear
        // (a coroutine stops silently then, and the picture, the material and the pack would stay behind).
        private void Cleanup()
        {
            SetTitleAlpha(1f);
            if (_root != null) Destroy(_root.gameObject);
            if (_stripMaterial != null) Destroy(_stripMaterial);
            if (_pieceMaterial != null) Destroy(_pieceMaterial);
            if (_picture != null)
            {
                _picture.Release();
                Destroy(_picture);
            }
            _root = null; _pieceMaterial = null; _picture = null;
        }

        private void SetTitleAlpha(float alpha)
        {
            if (dimWhileTearing == null) return;
            foreach (var g in dimWhileTearing) if (g != null) g.canvasRenderer.SetAlpha(alpha);
        }

        private void OnDisable() => Cleanup();

        private static readonly int SpecPos = Shader.PropertyToID("_SpecPos");
        private static readonly Vector2 ShadowOffset = new Vector2(8f, -8f);
        private const float CardRise = 0.55f, CardStart = 0.15f, CardStagger = 0.06f, CardDrop = 100f, CardPop = 400f; // the drop keeps a card inside the pack (pack 1250 tall, card 836)

        private void SetUpCards(Func<Transform, IList<RectTransform>> spawnCards, Transform restSpace)
        {
            _cards.Clear(); _cardRest.Clear(); _cardTilt.Clear();
            if (spawnCards == null || restSpace == null) return;
            foreach (var card in spawnCards(_cardLayer))
            {
                // the rest position as the card sits in restSpace, seen from the card layer (both live on the same canvas)
                var world = restSpace.TransformPoint(card.anchoredPosition);
                var rest = (Vector2)_cardLayer.InverseTransformPoint(world);
                _cards.Add(card);
                _cardRest.Add(rest);
                _cardTilt.Add(UnityEngine.Random.Range(-3f, 3f));
                card.anchoredPosition = rest + Vector2.down * CardDrop; // hidden behind the pack
            }
        }

        // The first four cards rise one after the other (the rest lie exactly under the fourth, so they share its timing):
        // they shoot up out of the opening, a bit past where they finally rest, and settle.
        private void MoveCards(float t, bool calm)
        {
            for (int i = 0; i < _cards.Count; i++)
            {
                float u = calm ? 1f : Mathf.Clamp01((t - CardStart - CardStagger * Mathf.Min(i, 3)) / CardRise);
                float ease = 1f - Mathf.Pow(1f - u, 3f);
                float offset = Mathf.Lerp(-CardDrop, 0f, ease) + CardPop * Mathf.Sin(u * Mathf.PI);
                _cards[i].anchoredPosition = _cardRest[i] + Vector2.up * offset;
                _cards[i].localRotation = Quaternion.Euler(0f, 0f, _cardTilt[i] * (1f - ease));
            }
        }

        // The last step of the burst: the cards move over to restSpace at the very spot they rest in, in the same frame the pack goes.
        private void HandOverCards(Transform restSpace)
        {
            for (int i = _cards.Count - 1; i >= 0; i--) // last card first: a later sibling is drawn on top, and the first card must end up on top
            {
                var rest = _cards[i];
                var world = _cardLayer.TransformPoint(_cardRest[i]);
                rest.SetParent(restSpace, false);
                rest.anchoredPosition = restSpace.InverseTransformPoint(world);
                rest.localRotation = Quaternion.identity;
                rest.localScale = Vector3.one;
            }
            _cards.Clear();
        }

        private void Build()
        {
            var go = new GameObject("Pack", typeof(RectTransform));
            go.layer = gameObject.layer;
            _root = (RectTransform)go.transform;
            _root.SetParent(transform, false);
            _root.anchorMin = _root.anchorMax = new Vector2(0.5f, 0.5f);
            _root.sizeDelta = PackSize;

            // an own canvas: while the strip bends, its mesh is rebuilt every frame, and that must not rebuild the whole screen's canvas
            var ownCanvas = go.AddComponent<Canvas>();
            ownCanvas.additionalShaderChannels = _canvas.additionalShaderChannels; // the pack shader reads TexCoord1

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

            // a soft shadow under the pack, so it does not float on the dark background
            // dark on dark does not carry, so a faint violet glow sits under it as well
            _underGlow = Sprite("UnderGlow", _root, theme.softGlow, new Vector2(PackSize.x * 1.3f, 260f), new Vector2(0.5f, 0.5f), new Vector2(0f, -PackSize.y / 2f));
            _underGlow.color = WithAlpha(new Color(0.55f, 0.35f, 1f), 0.25f);
            _shadow = Sprite("Shadow", _root, theme.softGlow, new Vector2(PackSize.x, 80f), new Vector2(0.5f, 0.5f), new Vector2(0f, -PackSize.y / 2f - 10f));
            _shadow.color = WithAlpha(new Color(0.02f, 0f, 0.06f), 0.9f);

            // the cards wait behind the pack; they rise out of it in the burst
            var layer = new GameObject("Cards", typeof(RectTransform));
            layer.layer = gameObject.layer;
            _cardLayer = (RectTransform)layer.transform;
            _cardLayer.SetParent(_root, false);
            _cardLayer.anchorMin = _cardLayer.anchorMax = new Vector2(0.5f, 0.5f);

            _pieceMaterial = new Material(theme.packPiece);
            int seed = UnityEngine.Random.Range(0, 100000);
            _body = Piece("Body", PackPieceGraphic.Part.Body, seed, out _bodyPiece, out _bodyGroup);
            var pink = new Color(0.72f, 0.42f, 1f, 0.38f); // violet like the pack, not pink-white
            var clear = new Color(pink.r, pink.g, pink.b, 0f);
            _seam = Bar("TearGlow", _root, pink, clear, true); // light spilling out of the gap, between the body and the strip
            _stripMaterial = new Material(_pieceMaterial);
            _stripMaterial.SetFloat("_Spec", 0.15f);
            _stripMaterial.SetColor("_Silver", new Color(0.35f, 0.25f, 0.55f));
            // a dark copy of the strip behind it, a little down and right: its shadow (hard-edged, no blur)
            _topShadow = Piece("StripShadow", PackPieceGraphic.Part.Strip, seed, out _stripShadowPiece, out _topShadowGroup);
            _stripShadowPiece.color = new Color(0.02f, 0f, 0.08f, 0.5f);
            _stripShadowPiece.material = _pieceMaterial;
            _top = Piece("Strip", PackPieceGraphic.Part.Strip, seed, out _stripPiece, out _topGroup);
            _stripPiece.material = _stripMaterial;
            // the strip turns around its middle on the tear line when it flies off
            _top.pivot = _topShadow.pivot = new Vector2(0.5f, TearY);
            _stripRest = new Vector2(0f, (TearY - 0.5f) * PackSize.y);
            _top.anchoredPosition = _stripRest;
            _topShadow.anchoredPosition = _stripRest + ShadowOffset;

            // the bright tip at the end of the tear, under the finger
            _tip = Sprite("Tip", _root, theme.sparkles[3], new Vector2(200, 200), new Vector2(0f, TearY), Vector2.zero);
            _tip.color = new Color(1f, 0.95f, 0.75f, 0f);

            // a flash over the whole screen when it rips open (kept short and dim; softer with Reduce Flashing)
            var screenFlash = new GameObject("ScreenFlash", typeof(RectTransform), typeof(Image));
            screenFlash.layer = gameObject.layer;
            screenFlash.transform.SetParent(_root, false);
            ((RectTransform)screenFlash.transform).sizeDelta = new Vector2(4000, 4000);
            _screenFlash = screenFlash.GetComponent<Image>();
            _screenFlash.color = Color.clear;
            _screenFlash.raycastTarget = false;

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
            _stripShadowPiece.SetTear(_progress, curl);
            SetTitleAlpha(Mathf.Lerp(1f, 0.3f, Mathf.Clamp01(_progress * 3f)));
            _pieceMaterial.SetFloat(SpecPos, Mathf.Lerp(0.1f, 0.9f, _progress)); // the streak of light follows the swipe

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
            const float flyAway = 0.7f, total = 1.1f;
            bool calm = GameSettings.ReduceMotion, soft = GameSettings.ReduceFlashing;
            var look = _look;
            _seam.gameObject.SetActive(false);
            _tip.color = Color.clear;
            SpawnSparks(calm ? 10 : look.sparks);
            SpawnRays(look, soft);
            var flashColor = Color.Lerp(Color.white, look.main, 0.15f); // nearly white: a coloured wash looks muddy
            var glowColor = Color.Lerp(new Color(1f, 0.93f, 0.7f), look.main, 0.5f);

            for (float t = 0f; t < total; t += Time.deltaTime)
            {
                float k = Mathf.Clamp01(t / flyAway);
                float ease = calm ? 0f : k * k; // starts slowly, then speeds up; with Reduce Motion the strip just fades where it is

                _top.anchoredPosition = _stripRest + new Vector2(0f, ease * 1100f);
                _top.localRotation = Quaternion.Euler(0f, 0f, -ease * 30f);
                _topGroup.alpha = 1f - Mathf.Clamp01((k - 0.3f) / 0.7f);
                _topShadow.anchoredPosition = _top.anchoredPosition + ShadowOffset;
                _topShadow.localRotation = _top.localRotation;
                _topShadowGroup.alpha = _topGroup.alpha;

                // flash over the whole screen: a quick spike, or a slow swell with Reduce Flashing (and then only a quarter as bright)
                float rise = soft ? 0.3f : 0.04f, fall = look.flashSeconds + (soft ? 0.3f : 0f);
                float spike = t < rise ? t / rise : Mathf.Clamp01(1f - (t - rise) / fall);
                _screenFlash.color = WithAlpha(flashColor, spike * (soft ? 0.25f : 0.4f));

                float flash = Mathf.Sin(Mathf.Clamp01(k / 0.6f) * Mathf.PI); // the glow at the tear line: up and down once
                _flash.color = WithAlpha(glowColor, soft ? flash * 0.25f : flash);
                _flash.rectTransform.localScale = Vector3.one * (1f + k);

                // a little push toward the player, and for rare packs a short shake
                if (!calm)
                {
                    float rising = Mathf.Clamp01(t / 0.15f), falling = Mathf.Clamp01((t - 0.15f) / 0.4f);
                    _root.localScale = Vector3.one * (1f + look.zoom * Mathf.SmoothStep(0f, 1f, rising) * (1f - Mathf.SmoothStep(0f, 1f, falling)));
                    float shake = look.shake * Mathf.Clamp01(1f - t / 0.2f);
                    _root.anchoredPosition = new Vector2(UnityEngine.Random.Range(-shake, shake), UnityEngine.Random.Range(-shake, shake));
                }

                // the empty pack sinks a little and fades while the cards come out of it
                float sink = Mathf.Clamp01((t - 0.65f) / 0.35f); // the pack stays whole until the cards are out, then sinks and fades
                _body.anchoredPosition = calm ? Vector2.zero : new Vector2(0f, -150f * (1f - (1f - sink) * (1f - sink)));
                _bodyGroup.alpha = 1f - sink;
                _shadow.color = WithAlpha(new Color(0.02f, 0f, 0.06f), 0.9f * _bodyGroup.alpha);
                _underGlow.color = WithAlpha(new Color(0.55f, 0.35f, 1f), 0.25f * _bodyGroup.alpha);
                _shadow.rectTransform.anchoredPosition = new Vector2(0f, -PackSize.y / 2f - 10f + _body.anchoredPosition.y);
                _underGlow.rectTransform.anchoredPosition = new Vector2(0f, -PackSize.y / 2f + _body.anchoredPosition.y);
                MoveCards(t, calm);
                _spot.color = WithAlpha(UiStyle.Glow, 0.55f * _bodyGroup.alpha);
                _dim.color = WithAlpha(DimTint, DimAlpha * Mathf.Clamp01(1f - t / total)); // light comes back with the cards

                UpdateRays(t);
                UpdateSparks(Time.deltaTime);
                yield return null;
            }
            _root.anchoredPosition = Vector2.zero;
        }

        // A fan of soft beams out of the opening, pointing up. More and longer for better packs; dimmer with Reduce Flashing.
        private void SpawnRays(BurstLook look, bool soft)
        {
            for (int i = 0; i < look.rays; i++)
            {
                float spread = look.rays == 1 ? 0f : Mathf.Lerp(-86f, 86f, (float)i / (look.rays - 1));
                var image = Sprite("Ray", _root, theme.softGlow, new Vector2(UnityEngine.Random.Range(60f, 110f), 1400f), new Vector2(0.5f, TearY), Vector2.zero);
                image.rectTransform.pivot = new Vector2(0.5f, 0f); // grows out of the tear line
                image.rectTransform.localRotation = Quaternion.Euler(0f, 0f, spread + UnityEngine.Random.Range(-4f, 4f));
                float length = UnityEngine.Random.Range(0.75f, 1f) * (0.8f + 0.04f * look.rays); // more rays, longer beams
                float alpha = soft ? 0.3f : 0.75f;
                image.color = WithAlpha(i % 2 == 0 ? look.main : look.edge, 0f);
                _rays.Add(new Ray { rect = image.rectTransform, image = image, baseAlpha = alpha, length = length });
            }
        }

        // The beams shoot out fast (ease-out over 0.3 s) and fade away by about 0.65 s.
        private void UpdateRays(float t)
        {
            float grow = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.3f), 3f);
            float fade = 1f - Mathf.Clamp01((t - 0.15f) / 0.5f);
            foreach (var r in _rays)
            {
                r.rect.localScale = new Vector3(1f, grow * r.length, 1f);
                var c = r.image.color;
                c.a = r.baseAlpha * fade * Mathf.Clamp01(t / 0.04f);
                r.image.color = c;
            }
        }

        // Sparks fly up and outwards from the tear line and fall under gravity. Half are stars that spin and half are streaks
        // that point the way they fly; their colours come from the burst.
        private void SpawnSparks(int count)
        {
            for (int i = 0; i < count; i++)
            {
                bool streak = i < count / 2; // all streaks first, then all stars: neighbours with the same sprite batch together
                var image = Sprite("Spark", _root, streak ? theme.softGlow : theme.sparkles[UnityEngine.Random.Range(0, theme.sparkles.Length)],
                    Vector2.one, new Vector2(0f, TearY), Vector2.zero);
                float size = i % 9 == 8 ? UnityEngine.Random.Range(150f, 210f) : UnityEngine.Random.Range(20f, 100f); // now and then a big glint
                image.rectTransform.sizeDelta = streak ? new Vector2(size * 0.22f, size * 1.1f) : new Vector2(size, size);
                image.rectTransform.anchoredPosition = new Vector2(UnityEngine.Random.value * PackSize.x, 0f);
                image.color = Color.Lerp(Color.Lerp(_look.main, _look.edge, UnityEngine.Random.value), Color.white, UnityEngine.Random.Range(0f, 0.5f));
                _sparks.Add(new Spark
                {
                    rect = image.rectTransform,
                    image = image,
                    velocity = new Vector2(UnityEngine.Random.Range(-350f, 350f), UnityEngine.Random.Range(250f, 1000f)),
                    spin = UnityEngine.Random.Range(-200f, 200f),
                    life = UnityEngine.Random.Range(0.5f, 0.95f),
                    size = size,
                    streak = streak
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
                float angle = s.streak ? Mathf.Atan2(s.velocity.y, s.velocity.x) * Mathf.Rad2Deg - 90f : s.age * s.spin;
                s.rect.localRotation = Quaternion.Euler(0f, 0f, angle);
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
