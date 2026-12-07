using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using MtgPaiGow.Core;

namespace MtgPaiGow.Client
{
    // A booster pack on screen, built entirely from code (no image files), after the look of real packs:
    // foil wrapper with crimped ends, a slim header band with the set tag, key art from a card of the set filling the body,
    // the set name as outlined title and the featured card's name as a quiet line under it.
    // Everything is positioned with anchors, so the pack looks the same at any size.
    public class PackView : MonoBehaviour
    {
        private static readonly Color TitleColor = new Color(1f, 0.95f, 0.78f);
        private static readonly Color OutlineColor = new Color(0.06f, 0.03f, 0.16f);

        private PackFoilGraphic _foil;
        private Image _dim, _gloss;
        private RawImage _art;
        private Text _tagText, _titleText, _subtitleText, _brandText;
        private Texture2D _artTexture;
        private bool _ownsArt = true; // false when the texture is shared with another PackView (that one frees it)
        private float _clock;
        private bool _built;
        private readonly List<GameObject> _frontOnly = new List<GameObject>(); // lettering and the fade: only on the front
        private RectTransform _artRect;
        private GameObject _backStrip;                                         // light strip with the colour symbols: only on the back
        private bool _showsBack;

        public bool AnimateShine = true;

        // The back of the pack, as seen on the far side of the carousel: no lettering, a light strip with the colour symbols in the middle.
        public void ShowBack(bool back)
        {
            if (!_built) Build();
            if (_showsBack == back) return;
            _showsBack = back;
            foreach (var go in _frontOnly) go.SetActive(!back);
            _backStrip.SetActive(back);
            _artRect.anchorMax = new Vector2(0.988f, back ? 0.925f : 0.845f); // no header on the back: the picture goes up to the crimp
        }

        // 0 = normal, 1 = black: packs further back in the carousel are darkened to look farther away.
        public void SetDim(float amount)
        {
            if (_dim != null) _dim.color = new Color(0f, 0f, 0f, amount);
        }

        // The crinkled foil with the pointer highlight, over the art and header (the crimps keep their own mesh).
        // Added as the second last child: only the dim overlay is drawn above it.
        public void SetGloss(Material material)
        {
            if (!_built) Build();
            if (_gloss != null || material == null) return;
            _gloss = Child("Gloss", transform, 0.012f, 0.07f, 0.988f, 0.925f).gameObject.AddComponent<Image>();
            _gloss.material = material;
            _gloss.raycastTarget = false;
            _gloss.transform.SetSiblingIndex(_dim.transform.GetSiblingIndex());
        }

        // Reflections show only the picture and the foil, no lettering.
        public void HideTexts()
        {
            if (!_built) Build();
            _brandText.enabled = _tagText.enabled = _titleText.enabled = _subtitleText.enabled = false;
        }

        public void SetFoilColors(Color top, Color bottom)
        {
            if (!_built) Build();
            _foil.SetColors(top, bottom);
        }

        // artSource: reuse the already loaded art of another pack instead of loading it again (used for copies).
        public void Setup(string setCode, string setName, Card featured, PackView artSource = null)
        {
            if (!_built) Build();

            _tagText.text = setCode.ToUpperInvariant();
            _titleText.text = setName.ToUpperInvariant();
            _subtitleText.text = featured.Name.Split(new[] { " // " }, StringSplitOptions.None)[0]; // front side only
            if (artSource != null)
            {
                _ownsArt = false;
                _follow = artSource;
                TakeArtFromSource();
            }
            else LoadArt(featured);
        }

        // The source may still be loading its art: copies wait for it (see Update) instead of loading the picture a second time.
        private PackView _follow;

        private void TakeArtFromSource()
        {
            if (_follow == null || _follow._artTexture == null) return;
            _artTexture = _follow._artTexture;
            _art.texture = _artTexture;
            _art.color = Color.white;
            _art.uvRect = _follow._art.uvRect; // same crop, the window has the same proportions
            _follow = null;
        }

        // Where the highlight sits, in screen 0..1: the mouse or the finger; without either it drifts slowly, so the foil still shimmers.
        // Shared by all packs and updated once per frame; the shader reads it as the global _PackLight.
        private static Vector2 _light = new Vector2(0.5f, 0.6f);
        private static int _lightFrame = -1;
        private static float _lastMoved = -100f;

        private static void UpdateLight()
        {
            if (_lightFrame == Time.frameCount) return;
            _lightFrame = Time.frameCount;

            // The pointer drives the light while it is moving (or a finger is down); at rest it drifts, so the foil keeps shimmering.
            // A mouse that never moved still reports (0, 0), which must not count as a position.
            var touch = Touchscreen.current;
            var mouse = Mouse.current;
            bool touching = touch != null && touch.primaryTouch.press.isPressed;
            if (touching || (mouse != null && mouse.delta.ReadValue().sqrMagnitude > 0f)) _lastMoved = Time.unscaledTime;

            Vector2 target = new Vector2(0.5f + 0.25f * Mathf.Sin(Time.time * 0.5f), 0.55f + 0.2f * Mathf.Sin(Time.time * 0.37f + 1f));
            if (Time.unscaledTime - _lastMoved < 3f)
            {
                Vector2 pixels = touching ? touch.primaryTouch.position.ReadValue() : mouse.position.ReadValue();
                target = new Vector2(pixels.x / Screen.width, pixels.y / Screen.height);
            }

            _light = Vector2.Lerp(_light, target, 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
            Shader.SetGlobalVector("_PackLight", new Vector4(_light.x, _light.y, 0f, 0f));
        }

        private void Update()
        {
            UpdateLight();
            if (_follow != null) TakeArtFromSource();
            if (_foil == null) return;
            if (!AnimateShine)
            {
                _foil.Shine = 2f; // stripe parked off the pack (the setter ignores unchanged values, so this is cheap)
                return;
            }
            _clock += Time.deltaTime;
            // sweeps across in about 3 s, then rests for about 1.7 s
            _foil.Shine = Mathf.Repeat(_clock * 0.35f, 1.6f);
        }

        // async void again: called like an event, so failures are caught here.
        private async void LoadArt(Card featured)
        {
            try
            {
                // shortcut: derives the cropped-art URL from the normal image URL; Scryfall's JSON has it as
                // image_uris.art_crop, add a field to Card if this pattern ever changes.
                var texture = await ImageLoader.LoadAsync(featured.ImageUrl.Replace("/normal/", "/art_crop/"));
                if (this == null)
                {
                    Destroy(texture);
                    return;
                }
                if (_artTexture != null && _ownsArt) Destroy(_artTexture);
                _artTexture = texture;
                _art.texture = texture;
                _art.color = Color.white;
                _art.uvRect = CropToFill(texture, _art.rectTransform.rect);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        // Art crops are landscape, the window is portrait: show the middle part, like "object-fit: cover".
        private static Rect CropToFill(Texture texture, Rect window)
        {
            float textureAspect = texture.width / (float)texture.height;
            float windowAspect = window.width / window.height;
            if (textureAspect > windowAspect)
            {
                float w = windowAspect / textureAspect;
                return new Rect((1f - w) / 2f, 0f, w, 1f);
            }
            float h = textureAspect / windowAspect;
            return new Rect(0f, (1f - h) / 2f, 1f, h);
        }

        private void Build()
        {
            _built = true;
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // Foil wrapper: fills the whole pack.
            _foil = Child("Foil", transform, 0, 0, 1, 1).gameObject.AddComponent<PackFoilGraphic>();
            _foil.raycastTarget = false;

            // Embossed pattern in both crimps: the same rows of rings, drawn once at the top and once at the bottom.
            AddCrimpPattern(0.943f, 0.99f, 11);
            AddCrimpPattern(0.01f, 0.057f, 29);

            // Key art fills the whole body of the pack, edge to edge between the two crimps (no frame, no box).
            var artRect = _artRect = Child("Art", transform, 0.012f, 0.07f, 0.988f, 0.845f);
            _art = artRect.gameObject.AddComponent<RawImage>();
            _art.color = new Color(0.05f, 0.05f, 0.12f); // placeholder until the art has loaded
            _art.raycastTarget = false;

            // The lower part of the art fades to dark so the title stays readable on any picture.
            var fade = Child("Fade", transform, 0.012f, 0.07f, 0.988f, 0.5f).gameObject.AddComponent<GradientGraphic>();
            _frontOnly.Add(fade.gameObject);
            fade.SetColors(new Color(0f, 0f, 0f, 0f), new Color(0.02f, 0.01f, 0.08f, 0.85f));
            fade.raycastTarget = false;

            // Slim header band under the top crimp (the tear line, 0.925, runs just above it): brand on the left, set tag on the right (like "A1" on Pokémon TCG Pocket packs).
            var header = Child("Header", transform, 0.012f, 0.845f, 0.988f, 0.925f);
            _frontOnly.Add(header.gameObject);
            Tint(header, new Color(0f, 0f, 0f, 0.45f));
            _brandText = AddText(Child("Brand", header, 0.05f, 0.1f, 0.66f, 0.9f), font, "PACK BATTLER", 40, Color.white, TextAnchor.MiddleLeft);
            var tag = Child("Tag", header, 0.72f, 0.18f, 0.96f, 0.82f);
            Tint(tag, new Color(0f, 0f, 0f, 0.85f));
            _tagText = AddText(tag, font, "", 34, Color.white, TextAnchor.MiddleCenter);
            var seam = Child("Seam", transform, 0.012f, 0.841f, 0.988f, 0.847f);
            Tint(seam, new Color(1f, 1f, 1f, 0.6f));
            _frontOnly.Add(seam.gameObject);

            // Set name as the big title near the bottom, the featured card as a quiet line under it.
            var titleRect = Child("Title", transform, 0.06f, 0.13f, 0.94f, 0.33f);
            _frontOnly.Add(titleRect.gameObject);
            _titleText = AddText(titleRect, font, "", 96, TitleColor, TextAnchor.MiddleCenter);
            var outline = _titleText.gameObject.AddComponent<Outline>();
            outline.effectColor = OutlineColor;
            outline.effectDistance = new Vector2(4f, -4f);
            var subtitleRect = Child("Subtitle", transform, 0.1f, 0.085f, 0.9f, 0.135f);
            _frontOnly.Add(subtitleRect.gameObject);
            _subtitleText = AddText(subtitleRect, font, "", 32, new Color(1f, 0.95f, 0.78f, 0.85f), TextAnchor.MiddleCenter);

            BuildBackStrip();

            // Drawn last, so it darkens everything on the pack.
            var dim = Child("Dim", transform, 0, 0, 1, 1);
            _dim = dim.gameObject.AddComponent<Image>();
            _dim.color = Color.clear;
            _dim.raycastTarget = false;
        }

        // The back: a pale strip down the middle with the five colours of magic, colourless and multicolour as round symbols.
        private static readonly Color[] BackSymbols =
        {
            new Color(0.98f, 0.95f, 0.78f), new Color(0.25f, 0.55f, 0.95f), new Color(0.30f, 0.24f, 0.36f), new Color(0.90f, 0.30f, 0.20f),
            new Color(0.20f, 0.65f, 0.35f), new Color(0.72f, 0.74f, 0.78f), new Color(0.95f, 0.75f, 0.25f)
        };

        private void BuildBackStrip()
        {
            var strip = Child("BackStrip", transform, 0.435f, 0.07f, 0.565f, 0.925f);
            _backStrip = strip.gameObject;
            var gradient = strip.gameObject.AddComponent<GradientGraphic>();
            gradient.SetColors(new Color(0.97f, 0.97f, 1f, 0.96f), new Color(0.80f, 0.82f, 0.92f, 0.96f));
            gradient.raycastTarget = false;
            for (int i = 0; i < BackSymbols.Length; i++)
            {
                float centre = 0.92f - i * (0.84f / (BackSymbols.Length - 1)); // evenly from top to bottom of the strip
                var dot = Child("Symbol", strip, 0.1f, centre - 0.0385f, 0.9f, centre + 0.0385f);
                var image = dot.gameObject.AddComponent<Image>();
                image.sprite = SymbolSprite();
                image.color = BackSymbols[i];
                image.raycastTarget = false;
                image.preserveAspect = true;
            }
            _backStrip.SetActive(false);
        }

        private static Sprite _symbolSprite;

        // A round button: dark rim, lighter middle, tinted per symbol through Image.color.
        private static Sprite SymbolSprite()
        {
            if (_symbolSprite != null) return _symbolSprite;
            const int size = 64;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x - 31.5f) * (x - 31.5f) + (y - 31.5f) * (y - 31.5f)) / 31.5f;
                float edge = Mathf.Clamp01((1f - d) * 20f);                       // soft outer edge
                float shade = d > 0.82f ? 0.45f : Mathf.Lerp(1f, 0.8f, d / 0.82f); // dark rim, then a gentle fall-off to the middle
                byte c = (byte)(shade * 255f);
                pixels[y * size + x] = new Color32(c, c, c, (byte)(edge * 255f));
            }
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            texture.SetPixels32(pixels);
            texture.Apply();
            _symbolSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            return _symbolSprite;
        }

        // A band of faint rings scattered over a crimp. Each band is one texture, not tiled, so the rings do not repeat in a grid.
        // The texture has the proportions of the band (a pack is always about 0.56 wide for its height), so the rings stay round at any size.
        private void AddCrimpPattern(float yMin, float yMax, int seed)
        {
            var image = Child("CrimpPattern", transform, 0.02f, yMin, 0.98f, yMax).gameObject.AddComponent<RawImage>();
            image.texture = CrimpTexture(seed);
            image.raycastTarget = false;
        }

        private static readonly Dictionary<int, Texture2D> CrimpTextures = new Dictionary<int, Texture2D>();

        // Rings of different size and strength at random places (the same seed always gives the same picture).
        // Light rim plus a dark copy shifted down-right: that reads as pressed into the foil, but only just.
        private static Texture2D CrimpTexture(int seed)
        {
            if (CrimpTextures.TryGetValue(seed, out var cached)) return cached;
            const int width = 768, height = 67;
            var random = new System.Random(seed);
            var rings = new List<(float x, float y, float radius, float strength, bool dot)>();
            for (int tries = 0; tries < 60 && rings.Count < 11; tries++)
            {
                float radius = 8f + (float)random.NextDouble() * 12f;
                float x = radius + (float)random.NextDouble() * (width - 2f * radius);
                float y = radius + 3f + (float)random.NextDouble() * (height - 2f * radius - 6f);
                bool free = true;
                foreach (var other in rings)
                    if (Mathf.Abs(other.x - x) < 55f + radius) { free = false; break; } // keep them apart sideways, so none touch
                if (free) rings.Add((x, y, radius, 0.35f + (float)random.NextDouble() * 0.65f, random.NextDouble() < 0.5));
            }

            var pixels = new Color32[width * height];
            for (int py = 0; py < height; py++)
            for (int px = 0; px < width; px++)
            {
                float light = 0f, dark = 0f;
                foreach (var ring in rings)
                {
                    light = Mathf.Max(light, ring.strength * RingCoverage(px - ring.x, py - ring.y, ring));
                    dark = Mathf.Max(dark, ring.strength * RingCoverage(px - 2f - ring.x, py + 2f - ring.y, ring));
                }
                byte shade = (byte)(light > 0.02f ? 255 : 0);
                float alpha = Mathf.Max(0.2f * light, 0.16f * dark * (1f - light));
                pixels[py * width + px] = new Color32(shade, shade, shade, (byte)(alpha * 255f));
            }
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            texture.SetPixels32(pixels);
            texture.Apply();
            CrimpTextures[seed] = texture;
            return texture;
        }

        // 1 on a ring (with a dot in the middle for some), soft at the edges. dx, dy: distance from the ring's centre.
        private static float RingCoverage(float dx, float dy, (float x, float y, float radius, float strength, bool dot) ring)
        {
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            float line = Mathf.Max(2.5f, ring.radius * 0.2f);
            float coverage = Mathf.Clamp01(2f - Mathf.Abs(d - ring.radius) / (line * 0.5f));
            if (ring.dot) coverage = Mathf.Max(coverage, Mathf.Clamp01(ring.radius * 0.32f + 1f - d));
            return coverage;
        }

        // A child RectTransform placed by anchors (fractions of the parent), with no pixel offsets.
        private RectTransform Child(string name, Transform parent, float xMin, float yMin, float xMax, float yMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(xMin, yMin);
            rect.anchorMax = new Vector2(xMax, yMax);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static void Tint(RectTransform rect, Color color)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
        }

        // Text that shrinks to fit its box (best fit): long set names stay inside the pack.
        // The Text lives on its own child: a GameObject may hold only one Graphic, and the box may already have an Image.
        private Text AddText(RectTransform box, Font font, string content, int maxSize, Color color, TextAnchor anchor)
        {
            var text = Child("Label", box, 0, 0, 1, 1).gameObject.AddComponent<Text>();
            text.font = font;
            text.text = content;
            text.color = color;
            text.fontStyle = FontStyle.Bold;
            text.alignment = anchor;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 12;
            text.resizeTextMaxSize = maxSize;
            text.raycastTarget = false;
            return text;
        }

        private void OnDestroy()
        {
            if (_artTexture != null && _ownsArt) Destroy(_artTexture);
        }
    }
}
