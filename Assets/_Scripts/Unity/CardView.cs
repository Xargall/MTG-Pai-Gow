using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using MtgPaiGow.Core;

namespace MtgPaiGow.Client
{
    // One card on screen. Starts face-down (the "Back" child covers the front), can flip and fly away.
    // Shows the card's name while the image loads (and keeps it if loading fails).
    // Rare and mythic cards get a pop and a pulsing glow behind them once revealed.
    public class CardView : MonoBehaviour
    {
        private const float FlipHalfSeconds = 0.15f; // time to shrink to a thin line, and the same to grow again
        private const float DismissSeconds = 0.3f;
        private const float PopSeconds = 0.25f;

        private static readonly Color RareGlow = new Color(1f, 0.82f, 0.3f);
        private static readonly Color MythicGlowA = new Color(1f, 0.45f, 0.1f);
        private static readonly Color MythicGlowB = new Color(0.9f, 0.2f, 0.8f);

        // Created once and shared by all cards.
        private static Sprite _glowSprite;

        [SerializeField] private RawImage image;
        [SerializeField] private TMP_Text nameLabel;
        [SerializeField] private GameObject back;
        [SerializeField] private Image glow; // sits behind the card and is larger than it

        private const float NewBadgeScale = 1.15f;  // for a card as big as in the reveal stack
        private const float GridBadgeScale = 0.6f;
        public const float RarityMarkScale = 0.8f; // the rarity shape at the bottom centre of a grid card
        private const float GridFramePx = 5f;

        private RectTransform _newBadge, _rarityMark;
        private Texture2D _texture;
        private Card _card;
        private float _glowTime = -1f; // < 0 means "glow off"

        public Card Card => _card;

        // The NEU pill. Only added after the flip: the card back is drawn over every child, so an earlier pill would show through it.
        public void MarkNew(UiTheme theme, float scale = NewBadgeScale) => _newBadge = Badge.New(transform, theme, scale);

        // Changes the size of the NEU pill (e.g. when the card around it is scaled); no pill, no effect.
        public void SetNewBadgeScale(float scale)
        {
            if (_newBadge != null) Badge.Rescale(_newBadge, scale);
        }

        // Holographic foil over the card picture (null = plain).
        public void SetFoil(Material material) => image.material = material;

        // Optional local card back: if Assets/Resources/Local/CardBack exists it replaces the built-in design.
        // That folder is not in git (see .gitignore), so a fresh clone simply shows the built-in back.
        // shortcut: loaded per card; Resources.Load caches the sprite, so it is cheap.
        private void Awake()
        {
            glow.sprite = GlowSprite();
            glow.gameObject.SetActive(false);

            var custom = Resources.Load<Sprite>("Local/CardBack");
            if (custom == null) return;

            var frame = back.GetComponent<Image>();
            frame.sprite = custom;
            frame.color = Color.white;
            foreach (Transform child in back.transform) child.gameObject.SetActive(false); // hide the built-in design
        }

        // async void again: called from the controller like an event, so failures are caught here.
        public async void Show(Card card)
        {
            _card = card;
            nameLabel.text = card.Name;
            image.enabled = false; // an empty RawImage would draw a white rectangle
            try
            {
                var texture = await ImageLoader.LoadAsync(card.ImageUrl);

                if (this == null)
                {
                    Destroy(texture); // the card was removed while loading: nobody will use the texture
                    return;
                }
                _texture = texture;
                image.texture = texture;
                image.enabled = true;
                nameLabel.gameObject.SetActive(false);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        // Coroutines (IEnumerator + yield) spread an animation over many frames: each "yield return null"
        // pauses here and continues next frame. The caller can wait for the whole thing with "yield return Flip()".
        public IEnumerator Flip()
        {
            yield return ScaleX(1f, 0f);
            back.SetActive(false); // while the card is edge-on, swap back for front
            if (_newBadge != null) _newBadge.gameObject.SetActive(true);

            bool special = _card != null && _card.Rarity >= Rarity.Rare;
            if (special) StartGlow();

            yield return ScaleX(0f, 1f);
            if (special) yield return Pop();
        }

        // Turns a face-up card back over (the Wonder Pick shuffles its cards face-down). The NEU pill is hidden,
        // because it is a later child than the back and would otherwise be drawn over it.
        public IEnumerator FlipBack()
        {
            yield return ScaleX(1f, 0f);
            back.SetActive(true);
            if (_newBadge != null) _newBadge.gameObject.SetActive(false);
            StopGlow();
            yield return ScaleX(0f, 1f);
        }

        // Face up at once, without the turn: for the cards of a pack that was opened from its front.
        public void ShowFace() => back.SetActive(false);

        // The glow of rare cards, started when the card comes to the top (a flip does this by itself).
        public void BeginSpecial()
        {
            if (_card != null && _card.Rarity >= Rarity.Rare) StartGlow();
        }

        public IEnumerator Dismiss()
        {
            StopGlow();
            var rect = (RectTransform)transform;
            var start = rect.anchoredPosition;
            var end = start + new Vector2(0, 1500);
            for (float t = 0; t < DismissSeconds; t += Time.deltaTime)
            {
                rect.anchoredPosition = Vector2.Lerp(start, end, Mathf.SmoothStep(0, 1, t / DismissSeconds));
                yield return null;
            }
            gameObject.SetActive(false);
        }

        // Puts a card that went through flip/dismiss into a neutral, face-up state (for the overview grid).
        // In the grid every card gets a frame in its rarity colour (the Bg shows around the slightly inset picture).
        public void ResetForGrid(UiTheme theme)
        {
            var bg = transform.Find("Bg").GetComponent<Image>();
            bg.color = UiStyle.RarityColor(_card.Rarity);
            image.rectTransform.offsetMin = new Vector2(GridFramePx, GridFramePx);
            image.rectTransform.offsetMax = new Vector2(-GridFramePx, -GridFramePx);
            if (_newBadge != null) Badge.Rescale(_newBadge, GridBadgeScale);
            if (_rarityMark == null) _rarityMark = Badge.RarityMark(transform, theme, _card.Rarity, RarityMarkScale);

            StopGlow();
            transform.localScale = Vector3.one;
            transform.localRotation = Quaternion.identity;
            back.SetActive(false);
            gameObject.SetActive(true);
        }

        // The glow is animated in Update so it keeps pulsing for as long as the card is shown.
        private void Update()
        {
            if (_glowTime < 0f) return;
            _glowTime += Time.deltaTime;

            float fadeIn = Mathf.Clamp01(_glowTime / 0.3f);
            float pulse = 0.75f + 0.25f * Mathf.Sin(_glowTime * 4f);

            Color color = RareGlow;
            if (_card.Rarity == Rarity.Mythic)
                color = Color.Lerp(MythicGlowA, MythicGlowB, 0.5f + 0.5f * Mathf.Sin(_glowTime * 2f));
            color.a = fadeIn * pulse;
            glow.color = color;
        }

        private void StartGlow()
        {
            _glowTime = 0f;
            glow.color = new Color(1, 1, 1, 0);
            glow.rectTransform.localScale = _card.Rarity == Rarity.Mythic ? new Vector3(1.1f, 1.1f, 1f) : Vector3.one;
            glow.gameObject.SetActive(true);
        }

        private void StopGlow()
        {
            _glowTime = -1f;
            glow.gameObject.SetActive(false);
        }

        // A short "bounce": grows by 8 % and settles back to the size the card had (it may be scaled, e.g. in Wonder Pick).
        private IEnumerator Pop()
        {
            float baseScale = transform.localScale.y;
            for (float t = 0; t < PopSeconds; t += Time.deltaTime)
            {
                float s = baseScale * (1f + 0.08f * Mathf.Sin(Mathf.PI * t / PopSeconds));
                transform.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            transform.localScale = new Vector3(baseScale, baseScale, 1f);
        }

        private IEnumerator ScaleX(float from, float to)
        {
            for (float t = 0; t < FlipHalfSeconds; t += Time.deltaTime)
            {
                SetScaleX(Mathf.Lerp(from, to, Mathf.SmoothStep(0, 1, t / FlipHalfSeconds)));
                yield return null;
            }
            SetScaleX(to);
        }

        // x is relative to the card's own size (the height scale), so a flip also works on a card scaled up.
        private void SetScaleX(float x)
        {
            var scale = transform.localScale;
            scale.x = x * scale.y;
            transform.localScale = scale;
        }

        // A soft rounded-square gradient: opaque in the middle (hidden behind the card), fading to
        // transparent at the edge, so only a halo shows around the card. Drawn once in code, no image file.
        public static Sprite GlowSprite() // also used by the pack-opening flash
        {
            if (_glowSprite != null) return _glowSprite;

            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f, ny = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Pow(Mathf.Pow(Mathf.Abs(nx), 4) + Mathf.Pow(Mathf.Abs(ny), 4), 0.25f); // rounded square
                    float a = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.7f, 1f, d));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();

            _glowSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            _glowSprite.hideFlags = HideFlags.HideAndDontSave;
            return _glowSprite;
        }

        private void OnDestroy()
        {
            if (_texture != null) Destroy(_texture);
        }
    }
}
