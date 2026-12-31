using System;
using System.Collections.Generic;
using System.Linq;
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

        private readonly bool _special;

        /// <param name="special">Load the set's special cards (every printing) instead of the set itself.</param>
        public ScryfallCardSource(bool special = false) => _special = special;

        public async Task<IReadOnlyList<Card>> GetSetCardsAsync(string setCode)
        {
            var cards = new List<Card>();
            string query = "e:" + setCode;
            if (_special)
            {
                var sets = JsonUtility.FromJson<ScryfallSetListDto>(await GetAsync("https://api.scryfall.com/sets"));
                query = SpecialSets.Query(setCode, sets.data);
                if (query == null) return cards;
                await Task.Delay(100);
            }
            string url = "https://api.scryfall.com/cards/search?q=" + UnityWebRequest.EscapeURL(query)
                         + (_special ? "&unique=prints" : "&unique=cards") + "&order=set";

            while (url != null)
            {
                var json = await GetAsync(url);
                if (json == null) break; // Scryfall answers 404 for a search without results
                var page = JsonUtility.FromJson<ScryfallPageDto>(json);
                foreach (var dto in page.data)
                    if (ScryfallMapper.TryToCard(dto, out var card, _special))
                        cards.Add(card);

                url = page.has_more ? page.next_page : null;
                if (url != null) await Task.Delay(100); // Scryfall asks for 50-100 ms between requests
            }
            return cards;
        }

        internal static async Task<string> GetAsync(string url, string body = null)
        {
            using var request = body == null ? UnityWebRequest.Get(url) : UnityWebRequest.Post(url, body, "application/json");
            request.SetRequestHeader("User-Agent", UserAgent);
            request.SetRequestHeader("Accept", "application/json");
            request.timeout = 15; // seconds; without it a dead connection would hang the loading screen

            await request.SendWebRequest();

            if (request.responseCode == 404 && url.Contains("/cards/search")) return null;
            if (request.result != UnityWebRequest.Result.Success)
                throw new Exception($"Scryfall request failed ({request.responseCode}): {request.error}");

            return request.downloadHandler.text;
        }
    }

    // The token cards a set's cards create, asked for by the ids on those cards: a token can come from any token set.
    public class ScryfallTokenSource : ICardSource
    {
        private const int PerRequest = 75; // Scryfall's limit for /cards/collection
        private readonly ICardSource _cards;

        public ScryfallTokenSource(ICardSource cards) => _cards = cards;

        public async Task<IReadOnlyList<Card>> GetSetCardsAsync(string setCode)
        {
            var ids = (await _cards.GetSetCardsAsync(setCode))
                .SelectMany(c => c.TokenIds.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)).Distinct().ToList();
            var tokens = new List<Card>();
            for (int at = 0; at < ids.Count; at += PerRequest)
            {
                if (at > 0) await Task.Delay(500); // Scryfall allows two of these per second
                var body = "{\"identifiers\":[" + string.Join(",", ids.Skip(at).Take(PerRequest).Select(id => "{\"id\":\"" + id + "\"}")) + "]}";
                var page = JsonUtility.FromJson<ScryfallPageDto>(await ScryfallCardSource.GetAsync("https://api.scryfall.com/cards/collection", body));
                foreach (var dto in page.data)
                    // emblems and helper cards hang on cards the same way, but are no tokens
                    if (ScryfallMapper.TryToCard(dto, out var card) && !card.TypeLine.StartsWith("Emblem") && !card.TypeLine.StartsWith("Card"))
                        tokens.Add(card);
            }
            return tokens;
        }
    }
}
