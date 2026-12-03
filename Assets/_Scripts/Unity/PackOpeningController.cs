using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using MtgPaiGow.Core;

namespace MtgPaiGow.Client
{
    // Connects the UI to the game logic: loads the set once, then opens a pack per button click.
    // The 14 cards lie face-down in a stack; tapping flips the top card, tapping again sends it away.
    // After the last card the overview grid shows the whole pack.
    public class PackOpeningController : MonoBehaviour
    {
        // Private fields marked [SerializeField] show up in the Inspector, where we drag the UI objects in.
        [SerializeField] private Button openPackButton;
        [SerializeField] private Text statusText;
        [SerializeField] private CardView cardPrefab;
        [SerializeField] private Transform cardGrid;
        [SerializeField] private Button cardStack; // the tappable area the cards are stacked in
        [SerializeField] private string setCode = "fra";

        private static readonly Vector2 StackCardSize = new Vector2(600, 836); // card ratio 63:88

        private PackGenerator _generator;
        private bool _tapped;

        private void OnEnable()
        {
            openPackButton.onClick.AddListener(OnOpenPackClicked);
            cardStack.onClick.AddListener(OnStackTapped);
        }

        private void OnDisable()
        {
            openPackButton.onClick.RemoveListener(OnOpenPackClicked);
            cardStack.onClick.RemoveListener(OnStackTapped);
        }

        // async void is only acceptable for Unity's own entry points like Start: nobody can await it,
        // so every failure must be caught here, or it would vanish silently.
        private async void Start()
        {
            openPackButton.interactable = false;
            cardStack.gameObject.SetActive(false);
            cardGrid.gameObject.SetActive(false);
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
            openPackButton.interactable = false; // one pack at a time

            // Remove the previous pack first; each CardView frees its own texture in OnDestroy.
            foreach (Transform child in cardStack.transform) Destroy(child.gameObject);
            foreach (Transform child in cardGrid) Destroy(child.gameObject);
            cardGrid.gameObject.SetActive(false);
            cardStack.gameObject.SetActive(true);

            // Created from the last card to the first: a later sibling is drawn on top,
            // so the first card of the pack ends up on top of the stack.
            var views = new List<CardView>();
            for (int i = pack.Cards.Count - 1; i >= 0; i--)
            {
                var view = Instantiate(cardPrefab, cardStack.transform);
                var rect = (RectTransform)view.transform;
                rect.sizeDelta = StackCardSize;
                int depth = Mathf.Min(i, 3); // the first cards peek out below the top one, so it looks like a stack
                rect.anchoredPosition = new Vector2(depth * 6, -depth * 6);
                view.Show(pack.Cards[i]);
                views.Insert(0, view); // keep pack order: views[0] is the top card
            }

            StartCoroutine(RevealRoutine(views));
        }

        // One coroutine runs the whole reveal as a simple script: wait for a tap, flip, wait, send away, repeat.
        private IEnumerator RevealRoutine(List<CardView> views)
        {
            for (int i = 0; i < views.Count; i++)
            {
                SetStatus($"Karte {i + 1}/{views.Count}: tippen zum Aufdecken");
                yield return WaitForTap();
                yield return views[i].Flip();

                // Kept short for rare cards so the line fits on one row.
                var rarity = views[i].Card.Rarity;
                SetStatus(rarity >= Rarity.Rare
                    ? $"Karte {i + 1}/{views.Count} ({rarity}!): tippen"
                    : $"Karte {i + 1}/{views.Count}: tippen für die nächste");
                yield return WaitForTap();
                yield return views[i].Dismiss();
            }
            ShowOverview(views);
        }

        // Taps during an animation are dropped, because _tapped is cleared before we start waiting.
        private IEnumerator WaitForTap()
        {
            _tapped = false;
            while (!_tapped) yield return null;
        }

        private void OnStackTapped() => _tapped = true;

        // Reuses the same card objects (and their loaded textures) in the grid.
        private void ShowOverview(List<CardView> views)
        {
            foreach (var view in views)
            {
                view.transform.SetParent(cardGrid, false);
                view.ResetForGrid();
            }
            cardStack.gameObject.SetActive(false);
            cardGrid.gameObject.SetActive(true);
            SetStatus($"Fertig: {views.Count} Karten");
            openPackButton.interactable = true;
        }

        private void SetStatus(string text) => statusText.text = text;
    }
}
