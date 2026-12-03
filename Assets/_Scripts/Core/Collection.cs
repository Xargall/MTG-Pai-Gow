using System;
using System.Collections.Generic;

namespace MtgPaiGow.Core
{
    // What the player owns: how many copies of each card (by card id). Pure logic, no Unity, no files.
    public class Collection
    {
        private readonly Dictionary<string, int> _counts = new Dictionary<string, int>();

        public int UniqueCount => _counts.Count;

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

        public void Add(IEnumerable<Card> cards)
        {
            foreach (var card in cards) _counts[card.Id] = CountOf(card.Id) + 1;
        }

        public CollectionSnapshot ToSnapshot()
        {
            var snapshot = new CollectionSnapshot();
            foreach (var pair in _counts) snapshot.entries.Add(new CollectionEntry { cardId = pair.Key, count = pair.Value });
            return snapshot;
        }

        // Tolerant on purpose: a damaged save file should lose a few entries, not crash the game.
        public static Collection FromSnapshot(CollectionSnapshot snapshot)
        {
            var collection = new Collection();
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
    }
}
