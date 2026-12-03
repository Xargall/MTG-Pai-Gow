using System;
using System.Collections.Generic;
using System.Linq;

namespace MtgPaiGow.Core
{
    // Builds a 14-card pack after the official Play Booster layout (Wizards, Oct 2023):
    // 7 commons, 3 uncommons, 1 rare/mythic (mythic 1 in 7), 1 land, 2 wildcards.
    // shortcut: no foils, The List, Special Guests or non-playable 15th card;
    // wildcards are drawn uniformly from the whole set (Wizards gives no rarity odds for them).
    public class PackGenerator
    {
        private readonly string _setCode;
        private readonly List<Card> _commons;
        private readonly List<Card> _uncommons;
        private readonly List<Card> _rares;
        private readonly List<Card> _mythics;
        private readonly List<Card> _lands;
        private readonly List<Card> _all;
        private readonly Random _random;

        // The Random is passed in so tests can use a fixed seed and get the same pack every time.
        public PackGenerator(string setCode, IEnumerable<Card> setCards, Random random)
        {
            _setCode = setCode;
            _all = setCards.ToList();
            _random = random;

            // Spell pools exclude lands; lands only come from the land slot or a wildcard.
            _commons = _all.Where(c => !c.IsLand && c.Rarity == Rarity.Common).ToList();
            _uncommons = _all.Where(c => !c.IsLand && c.Rarity == Rarity.Uncommon).ToList();
            _rares = _all.Where(c => !c.IsLand && c.Rarity == Rarity.Rare).ToList();
            _mythics = _all.Where(c => !c.IsLand && c.Rarity == Rarity.Mythic).ToList();
            _lands = _all.Where(c => c.IsLand && c.Rarity == Rarity.Common).ToList();
        }

        public Pack Open()
        {
            var cards = new List<Card>();

            Draw(_commons, cards, 7);
            Draw(_uncommons, cards, 3);
            Draw(_random.Next(7) == 0 ? _mythics : _rares, cards, 1);
            Draw(_lands, cards, 1);
            Draw(_all, cards, 2); // wildcards

            return new Pack(_setCode, cards);
        }

        // Picks `count` cards from the pool, never one that is already in the pack.
        private void Draw(List<Card> pool, List<Card> pack, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var candidates = pool.Where(c => !pack.Contains(c)).ToList();
                if (candidates.Count == 0)
                    throw new InvalidOperationException($"Set {_setCode} has too few cards to fill this pack slot.");
                pack.Add(candidates[_random.Next(candidates.Count)]);
            }
        }
    }
}
