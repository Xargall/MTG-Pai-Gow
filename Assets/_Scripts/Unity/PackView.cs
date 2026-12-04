using System;
using UnityEngine;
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
        private Image _dim;
        private RawImage _art;
        private Text _tagText, _titleText, _subtitleText;
        private Texture2D _artTexture;
        private bool _ownsArt = true; // false when the texture is shared with another PackView (that one frees it)
        private float _clock;
        private bool _built;

        public bool AnimateShine = true;

        // 0 = normal, 1 = black: packs further back in the carousel are darkened to look farther away.
        public void SetDim(float amount)
        {
            if (_dim != null) _dim.color = new Color(0f, 0f, 0f, amount);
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
            if (artSource != null && artSource._artTexture != null)
            {
                _ownsArt = false;
                _artTexture = artSource._artTexture;
                _art.texture = _artTexture;
                _art.color = Color.white;
                _art.uvRect = artSource._art.uvRect; // same crop, the window has the same proportions
            }
            else LoadArt(featured);
        }

        private void Update()
        {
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

            // Key art fills the whole body of the pack, edge to edge between the two crimps (no frame, no box).
            var artRect = Child("Art", transform, 0.012f, 0.07f, 0.988f, 0.845f);
            _art = artRect.gameObject.AddComponent<RawImage>();
            _art.color = new Color(0.05f, 0.05f, 0.12f); // placeholder until the art has loaded
            _art.raycastTarget = false;

            // The lower part of the art fades to dark so the title stays readable on any picture.
            var fade = Child("Fade", transform, 0.012f, 0.07f, 0.988f, 0.5f).gameObject.AddComponent<GradientGraphic>();
            fade.SetColors(new Color(0f, 0f, 0f, 0f), new Color(0.02f, 0.01f, 0.08f, 0.85f));
            fade.raycastTarget = false;

            // Slim header band under the top crimp (the tear line, 0.925, runs just above it): brand on the left, set tag on the right (like "A1" on Pokémon TCG Pocket packs).
            var header = Child("Header", transform, 0.012f, 0.845f, 0.988f, 0.925f);
            Tint(header, new Color(0f, 0f, 0f, 0.45f));
            AddText(Child("Brand", header, 0.05f, 0.1f, 0.66f, 0.9f), font, "PACK BATTLER", 40, Color.white, TextAnchor.MiddleLeft);
            var tag = Child("Tag", header, 0.72f, 0.18f, 0.96f, 0.82f);
            Tint(tag, new Color(0f, 0f, 0f, 0.85f));
            _tagText = AddText(tag, font, "", 34, Color.white, TextAnchor.MiddleCenter);
            Tint(Child("Seam", transform, 0.012f, 0.841f, 0.988f, 0.847f), new Color(1f, 1f, 1f, 0.6f));

            // Set name as the big title near the bottom, the featured card as a quiet line under it.
            _titleText = AddText(Child("Title", transform, 0.06f, 0.13f, 0.94f, 0.33f), font, "", 96, TitleColor, TextAnchor.MiddleCenter);
            var outline = _titleText.gameObject.AddComponent<Outline>();
            outline.effectColor = OutlineColor;
            outline.effectDistance = new Vector2(4f, -4f);
            _subtitleText = AddText(Child("Subtitle", transform, 0.1f, 0.085f, 0.9f, 0.135f), font, "", 32, new Color(1f, 0.95f, 0.78f, 0.85f), TextAnchor.MiddleCenter);

            // Drawn last, so it darkens everything on the pack.
            var dim = Child("Dim", transform, 0, 0, 1, 1);
            _dim = dim.gameObject.AddComponent<Image>();
            _dim.color = Color.clear;
            _dim.raycastTarget = false;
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
