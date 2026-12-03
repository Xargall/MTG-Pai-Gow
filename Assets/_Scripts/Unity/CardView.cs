using System;
using UnityEngine;
using UnityEngine.UI;
using MtgPaiGow.Core;

namespace MtgPaiGow.Client
{
    // One card on screen. Shows the card's name while the image loads (and keeps it if loading fails).
    public class CardView : MonoBehaviour
    {
        [SerializeField] private RawImage image;
        [SerializeField] private Text nameLabel;

        private Texture2D _texture;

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

        private void OnDestroy()
        {
            if (_texture != null) Destroy(_texture);
        }
    }
}
