using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;
using MtgPaiGow.Core;

namespace MtgPaiGow.Client
{
    // Wraps another ICardSource and keeps the last result per set as a JSON file.
    // A fresh file is used as is; an expired or missing one goes back to the inner source
    // (Scryfall). If that fails (offline), an expired file is better than nothing.
    // shortcut: images are not cached here, and a half-written file is only detected, not prevented
    // (it fails to parse and is refetched).
    public class CachedCardSource : ICardSource
    {
        private const int CacheVersion = 5; // 5 knows the tokens a card creates
        private readonly ICardSource _inner;
        private readonly string _directory;
        private readonly TimeSpan _maxAge;

        public CachedCardSource(ICardSource inner, string directory, TimeSpan maxAge)
        {
            _inner = inner;
            _directory = directory;
            _maxAge = maxAge;
        }

        public async Task<IReadOnlyList<Card>> GetSetCardsAsync(string setCode)
        {
            // The set code ends up in a file name, so only plain codes are allowed (no "../").
            if (!Regex.IsMatch(setCode ?? "", "^[a-z0-9]+$"))
                throw new ArgumentException($"Invalid set code '{setCode}'.", nameof(setCode));

            var path = Path.Combine(_directory, $"cards_{setCode}.json");
            var cached = TryRead(path);

            if (cached != null && cached.version == CacheVersion && DateTime.UtcNow - new DateTime(cached.savedUtcTicks, DateTimeKind.Utc) < _maxAge)
                return ToCards(cached);

            try
            {
                var fresh = await _inner.GetSetCardsAsync(setCode);
                Write(path, fresh);
                return fresh;
            }
            catch (Exception e) when (cached != null)
            {
                Debug.LogWarning($"Could not refresh set '{setCode}' ({e.Message}); using the cached copy.");
                return ToCards(cached);
            }
        }

        private static CacheFile TryRead(string path)
        {
            if (!File.Exists(path)) return null;
            try
            {
                var file = JsonUtility.FromJson<CacheFile>(File.ReadAllText(path));
                return file?.cards != null ? file : null;
            }
            catch (Exception)
            {
                return null; // unreadable or half-written: treat as no cache
            }
        }

        private void Write(string path, IReadOnlyList<Card> cards)
        {
            Directory.CreateDirectory(_directory);
            var file = new CacheFile
            {
                savedUtcTicks = DateTime.UtcNow.Ticks,
                version = CacheVersion,
                cards = cards.Select(c => new CardRecord
                {
                    id = c.Id, name = c.Name, setCode = c.SetCode, setName = c.SetName,
                    rarity = c.Rarity.ToString(), typeLine = c.TypeLine, imageUrl = c.ImageUrl,
                    // JsonUtility has no nullable numbers: "" stands for "no value".
                    power = c.Power?.ToString() ?? "", toughness = c.Toughness?.ToString() ?? "",
                    colors = c.Colors, keywords = c.Keywords,
                    text = c.OracleText ?? "", manaValue = c.ManaValue, outsideBoosters = c.OutsideBoosters, tokenIds = c.TokenIds
                }).ToArray()
            };
            File.WriteAllText(path, JsonUtility.ToJson(file));
        }

        private static IReadOnlyList<Card> ToCards(CacheFile file) =>
            file.cards.Select(r => new Card(
                r.id, r.name, r.setCode, r.setName, (Rarity)Enum.Parse(typeof(Rarity), r.rarity),
                r.typeLine, r.imageUrl, ParseStat(r.power), ParseStat(r.toughness), r.colors, r.keywords,
                file.version >= 3 ? r.text : null, r.manaValue, r.outsideBoosters, r.tokenIds)).ToList(); // version 3 brought the text

        private static int? ParseStat(string value) => int.TryParse(value, out var n) ? n : (int?)null;

        [Serializable]
        private class CardRecord
        {
            public string id, name, setCode, setName, rarity, typeLine, imageUrl, power, toughness, colors, keywords, text, tokenIds;
            public int manaValue;
            public bool outsideBoosters;
        }

        [Serializable]
        private class CacheFile
        {
            public long savedUtcTicks;
            public int version; // older files lack fields: fetched again, but still used when offline
            public CardRecord[] cards;
        }
    }
}
