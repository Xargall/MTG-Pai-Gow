using System;
using System.Collections.Generic;

namespace MtgPaiGow.Core
{
    // What the player owns: how many copies of each card (by card id). Pure logic, no Unity, no files.
    public class Collection
    {
        private readonly Dictionary<string, int> _counts = new Dictionary<string, int>();

        private readonly Dictionary<string, int> _spent = new Dictionary<string, int>(); // shop points per set

        public int UniqueCount => _counts.Count;

        public int SpentOn(string setCode) => _spent.TryGetValue(setCode, out var points) ? points : 0;

        public void Spend(string setCode, int points) => _spent[setCode] = SpentOn(setCode) + points;

        public int TotalCount
        {
            get
            {
                int total = 0;
                foreach (var count in _counts.Values) total += count;
                return total;
            }
        }

        public int CountOf(string cardId) => _counts.TryGetValue(cardId, out var count) ? count : 0;

        /// <summary>Different cards owned and in existence per rarity (index = (int)Rarity); copies of a card count once.</summary>
        public (int[] owned, int[] total) CountByRarity(IEnumerable<Card> cards)
        {
            int rarities = Enum.GetValues(typeof(Rarity)).Length;
            var owned = new int[rarities];
            var total = new int[rarities];
            foreach (var card in cards)
            {
                total[(int)card.Rarity]++;
                if (CountOf(card.Id) > 0) owned[(int)card.Rarity]++;
            }
            return (owned, total);
        }

        public void Add(IEnumerable<Card> cards)
        {
            foreach (var card in cards) _counts[card.Id] = CountOf(card.Id) + 1;
        }

        public CollectionSnapshot ToSnapshot()
        {
            var snapshot = new CollectionSnapshot();
            foreach (var pair in _counts) snapshot.entries.Add(new CollectionEntry { cardId = pair.Key, count = pair.Value });
            foreach (var pair in _spent) snapshot.spent.Add(new CollectionEntry { cardId = pair.Key, count = pair.Value });
            return snapshot;
        }

        // Tolerant on purpose: a damaged save file should lose a few entries, not crash the game.
        public static Collection FromSnapshot(CollectionSnapshot snapshot)
        {
            var collection = new Collection();
            foreach (var entry in snapshot?.spent ?? new List<CollectionEntry>())
                if (entry != null && !string.IsNullOrEmpty(entry.cardId) && entry.count > 0) collection.Spend(entry.cardId, entry.count);
            if (snapshot?.entries == null) return collection;
            foreach (var entry in snapshot.entries)
            {
                if (entry == null || string.IsNullOrEmpty(entry.cardId) || entry.count <= 0) continue;
                collection._counts[entry.cardId] = collection.CountOf(entry.cardId) + entry.count;
            }
            return collection;
        }
    }

    // The save format. Public fields because Unity's JsonUtility only reads those.
    [Serializable]
    public class CollectionEntry
    {
        public string cardId = "";
        public int count;
    }

    [Serializable]
    public class CollectionSnapshot
    {
        public List<CollectionEntry> entries = new List<CollectionEntry>();
        public List<CollectionEntry> spent = new List<CollectionEntry>(); // here cardId holds a set code
    }
}
