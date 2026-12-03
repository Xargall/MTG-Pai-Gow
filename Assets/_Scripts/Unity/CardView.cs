using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using MtgPaiGow.Core;

namespace MtgPaiGow.Client
{
    // One card on screen. Starts face-down (the "Back" child covers the front), can flip and fly away.
    // Shows the card's name while the image loads (and keeps it if loading fails).
    public class CardView : MonoBehaviour
    {
        private const float FlipHalfSeconds = 0.15f; // time to shrink to a thin line, and the same to grow again
        private const float DismissSeconds = 0.3f;

        [SerializeField] private RawImage image;
        [SerializeField] private Text nameLabel;
        [SerializeField] private GameObject back;

        private Texture2D _texture;

        // Optional local card back: if Assets/Resources/Local/CardBack exists it replaces the built-in design.
        // That folder is not in git (see .gitignore), so a fresh clone simply shows the built-in back.
        // shortcut: loaded per card; Resources.Load caches the sprite, so it is cheap.
        private void Awake()
        {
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
            yield return ScaleX(0f, 1f);
        }

        public IEnumerator Dismiss()
        {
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
        public void ResetForGrid()
        {
            transform.localScale = Vector3.one;
            transform.localRotation = Quaternion.identity;
            back.SetActive(false);
            gameObject.SetActive(true);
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

        private void SetScaleX(float x)
        {
            var scale = transform.localScale;
            scale.x = x;
            transform.localScale = scale;
        }

        private void OnDestroy()
        {
            if (_texture != null) Destroy(_texture);
        }
    }
}
