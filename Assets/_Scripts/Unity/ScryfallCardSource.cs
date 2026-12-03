using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using MtgPaiGow.Core;
using MtgPaiGow.Core.Scryfall;

namespace MtgPaiGow.Client
{
    // Loads all cards of a set from Scryfall's search API (one card per card, not per printing).
    public class ScryfallCardSource : ICardSource
    {
        // Scryfall requires a User-Agent and an Accept header. Generic on purpose: no personal data.
        private const string UserAgent = "MtgPaiGowLearning/0.1";

        public async Task<IReadOnlyList<Card>> GetSetCardsAsync(string setCode)
        {
            var cards = new List<Card>();
            string url = "https://api.scryfall.com/cards/search?q=" + UnityWebRequest.EscapeURL("e:" + setCode)
                         + "&unique=cards&order=set";

            while (url != null)
            {
                var page = await GetPageAsync(url);
                foreach (var dto in page.data)
                    if (ScryfallMapper.TryToCard(dto, out var card))
                        cards.Add(card);

                url = page.has_more ? page.next_page : null;
                if (url != null) await Task.Delay(100); // Scryfall asks for 50-100 ms between requests
            }
            return cards;
        }

        private static async Task<ScryfallPageDto> GetPageAsync(string url)
        {
            using var request = UnityWebRequest.Get(url);
            request.SetRequestHeader("User-Agent", UserAgent);
            request.SetRequestHeader("Accept", "application/json");
            request.timeout = 15; // seconds; without it a dead connection would hang the loading screen

            await request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
                throw new Exception($"Scryfall request failed ({request.responseCode}): {request.error}");

            return JsonUtility.FromJson<ScryfallPageDto>(request.downloadHandler.text);
        }
    }
}
