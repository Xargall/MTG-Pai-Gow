using System;
using System.Collections.Generic;
using System.Linq;

namespace MtgPaiGow.Core
{
    // Builds a 14-card pack after the official Play Booster layout (Wizards, Oct 2023):
    // 7 commons, 3 uncommons, 1 rare/mythic (mythic 1 in 7), 1 land, 2 wildcards.
    // shortcut: no foils, The List, Special Guests or non-playable 15th card.
    public class PackGenerator
    {
        // shortcut: Wizards publishes no wildcard odds; these percentages (Common..Mythic, sum 100)
        // are an estimate. Tune them after playtesting.
        private static readonly int[] WildcardWeights = { 60, 28, 10, 2 };

        // The pack layout, also shown to the player as the drop rates.
        public const int CommonSlots = 7, UncommonSlots = 3, WildcardSlots = 2, MythicOneIn = 7;

        /// <summary>Chance in percent that a wildcard has this rarity.</summary>
        public static int WildcardPercent(Rarity rarity) => WildcardWeights[(int)rarity];

        /// <summary>Chance (0..1) that a pack holds at least one mythic, from the rare slot or a wildcard.</summary>
        public static double MythicChance() =>
            1.0 - (1.0 - 1.0 / MythicOneIn) * Math.Pow(1.0 - WildcardPercent(Rarity.Mythic) / 100.0, WildcardSlots);

        private readonly string _setCode;
        private readonly List<Card> _commons;
        private readonly List<Card> _uncommons;
        private readonly List<Card> _rares;
        private readonly List<Card> _mythics;
        private readonly List<Card> _lands;
        private readonly List<Card> _all;
        private readonly Random _random;
        private readonly Dictionary<string, Card> _tokens; // by id: every token the set's cards create

        /// <summary>False for sets from before 2008: rares take the place of the mythics.</summary>
        public bool HasMythics => _mythics.Count > 0;

        // The Random is passed in so tests can use a fixed seed and get the same pack every time.
        public PackGenerator(string setCode, IEnumerable<Card> setCards, Random random, IEnumerable<Card> tokens = null)
        {
            _tokens = (tokens ?? new Card[0]).GroupBy(t => t.Id).ToDictionary(g => g.Key, g => g.First());
            _setCode = setCode;
            var set = setCards.ToList();
            var inBoosters = set.Where(c => !c.OutsideBoosters).ToList();
            // A set that was never sold in boosters (or too little of it) still gives packs, out of everything.
            bool enough = inBoosters.Count(c => !c.IsLand && c.Rarity == Rarity.Common) >= CommonSlots
                          && inBoosters.Count(c => !c.IsLand && c.Rarity == Rarity.Uncommon) >= UncommonSlots
                          && inBoosters.Any(c => !c.IsLand && c.Rarity == Rarity.Rare);
            _all = enough ? inBoosters : set;
            _random = random;

            // Spell pools exclude lands; lands only come from the land slot or a wildcard.
            _commons = _all.Where(c => !c.IsLand && c.Rarity == Rarity.Common).ToList();
            _uncommons = _all.Where(c => !c.IsLand && c.Rarity == Rarity.Uncommon).ToList();
            _rares = _all.Where(c => !c.IsLand && c.Rarity == Rarity.Rare).ToList();
            _mythics = _all.Where(c => !c.IsLand && c.Rarity == Rarity.Mythic).ToList();
            _lands = _all.Where(c => c.IsLand && c.Rarity == Rarity.Common).ToList();
        }

        /// <summary>False for cards of the set that these packs never hold.</summary>
        public bool InPacks(Card card) => _all.Contains(card);

        public Pack Open()
        {
            var cards = new List<Card>();

            Draw(_commons, cards, CommonSlots);
            Draw(_uncommons, cards, UncommonSlots);
            // older sets: no mythics before 2008, and small sets print no basic lands
            Draw(_random.Next(MythicOneIn) == 0 && HasMythics ? _mythics : _rares, cards, 1);
            Draw(_lands.Count > 0 ? _lands : _commons, cards, 1);
            for (int i = 0; i < WildcardSlots; i++) DrawWildcard(cards);

            return new Pack(_setCode, cards, tokens: TokensFor(cards));
        }

        // Every token a card of the pack creates, once; without a creator one random token of the set.
        private IReadOnlyList<Card> TokensFor(List<Card> cards)
        {
            var found = cards.SelectMany(c => c.TokenIds.Split(','))
                .Where(_tokens.ContainsKey).Select(id => _tokens[id])
                .GroupBy(SameToken).Select(g => g.ElementAt(_random.Next(g.Count()))).ToList(); // two pictures: one token, either picture
            if (found.Count == 0 && _tokens.Count > 0) found.Add(_tokens.Values.ElementAt(_random.Next(_tokens.Count)));
            return found;
        }

        /// <summary>Equal for two token cards that are one token with different pictures.</summary>
        public static string SameToken(Card t) => $"{t.Name}|{t.TypeLine}|{t.Power}|{t.Toughness}|{t.Colors}|{t.OracleText}";

        // Wonder Pick: 5 distinct cards, drawn from a normal pack so the rarity odds stay the same.
        // shortcut: the rare slot of the pack is in the 5 only 5 times in 14; give picks a guaranteed highlight if they feel dull.
        public Pack OpenWonderPick()
        {
            var cards = Open().Cards.OrderBy(_ => _random.Next()).Take(5).ToList();
            return new Pack(_setCode, cards);
        }

        // Rolls a rarity by weight first, then picks a card of that rarity (lands included).
        private void DrawWildcard(List<Card> pack)
        {
            int roll = _random.Next(100);
            int rarity = 0;
            while (rarity < WildcardWeights.Length - 1 && roll >= WildcardWeights[rarity])
            {
                roll -= WildcardWeights[rarity];
                rarity++;
            }
            if (rarity == (int)Rarity.Mythic && !HasMythics) rarity = (int)Rarity.Rare;

            var pool = _all.Where(c => (int)c.Rarity == rarity).ToList();
            // A set without that rarity (or with all of them already in the pack) falls back to any card.
            if (!pool.Any(c => !pack.Contains(c))) pool = _all;
            Draw(pool, pack, 1);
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
