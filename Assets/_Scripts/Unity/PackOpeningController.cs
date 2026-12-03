using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using MtgPaiGow.Core;

namespace MtgPaiGow.Client
{
    // Connects the UI to the game logic: loads the set once, then opens a pack per button click.
    // For now the cards only appear in the console; showing them on screen is step 3c.
    public class PackOpeningController : MonoBehaviour
    {
        // Private fields marked [SerializeField] show up in the Inspector, where we drag the UI objects in.
        [SerializeField] private Button openPackButton;
        [SerializeField] private Text statusText;
        [SerializeField] private string setCode = "fra";

        private PackGenerator _generator;

        private void OnEnable() => openPackButton.onClick.AddListener(OnOpenPackClicked);
        private void OnDisable() => openPackButton.onClick.RemoveListener(OnOpenPackClicked);

        // async void is only acceptable for Unity's own entry points like Start: nobody can await it,
        // so every failure must be caught here, or it would vanish silently.
        private async void Start()
        {
            openPackButton.interactable = false;
            SetStatus($"Lade Set {setCode} ...");
            try
            {
                var source = new CachedCardSource(new ScryfallCardSource(), Application.persistentDataPath, TimeSpan.FromDays(7));
                var cards = await source.GetSetCardsAsync(setCode);

                if (this == null) return; // the scene was closed while we were loading
                _generator = new PackGenerator(setCode, cards, new System.Random());
                SetStatus($"{cards.Count} Karten bereit");
                openPackButton.interactable = true;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (this != null) SetStatus("Karten konnten nicht geladen werden");
            }
        }

        private void OnOpenPackClicked()
        {
            var pack = _generator.Open();
            SetStatus($"Pack geöffnet: {pack.Cards.Count} Karten");
            Debug.Log("Pack:\n" + string.Join("\n", pack.Cards.Select(c => $"{c.Rarity,-9} {c.Name}")));
        }

        private void SetStatus(string text) => statusText.text = text;
    }
}
