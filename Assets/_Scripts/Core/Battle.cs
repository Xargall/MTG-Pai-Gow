using System;
using System.Collections.Generic;
using System.Linq;

namespace MtgPaiGow.Core
{
    public enum Outcome { Win, Draw, Loss } // always seen from the player

    /// <summary>One fought round: the outcome and the life each side has left.</summary>
    public readonly struct Round
    {
        public readonly Outcome Outcome;
        public readonly int PlayerLife, KaiLife;
        public Round(Outcome outcome, int playerLife, int kaiLife) { Outcome = outcome; PlayerLife = playerLife; KaiLife = kaiLife; }
    }

    // The rules of the Pai Gow battle (story 002). Pure functions: the screen keeps the state and asks here.
    public static class Battle
    {
        public const int Decks = 4, CardsPerDeck = 3, Life = 5, MaxBlows = 10;

        /// <summary>Attack and defense of a mini-deck.</summary>
        // shortcut: every spell is a flat +1 attack; read common effects from the card text once the battle is playable.
        public static (int attack, int defense) Strength(IEnumerable<Card> deck)
        {
            int attack = 0, defense = 0;
            foreach (var card in deck)
            {
                // anything with printed values fights (creatures, vehicles); a creature with "*" has none and counts as 0/0
                if (Fights(card))
                {
                    attack += card.Power ?? 0;
                    defense += card.Toughness ?? 0;
                }
                else if (!card.IsLand) attack += 1;
            }
            return (attack, defense);
        }

        /// <summary>The abilities that count in a fight. Only cards that fight bring theirs.</summary>
        public static readonly IReadOnlyList<string> Abilities = new[] { "Flying", "Reach", "First strike", "Lifelink", "Deathtouch" };

        public static bool Fights(Card card) => card.Power != null || card.TypeLine.Contains("Creature");

        public static bool Has(IEnumerable<Card> deck, string ability) =>
            deck.Any(c => Fights(c) && (c.Has(ability) || ability == "First strike" && c.Has("Double strike")));

        /// <summary>What one strike of the attacking deck does. Flyers go past the defense unless the other side has
        /// Flying or Reach; deathtouch always gets at least 1 through.</summary>
        public static int Damage(IReadOnlyCollection<Card> attacker, IReadOnlyCollection<Card> defender)
        {
            int attack = Strength(attacker).attack;
            bool blocked = Has(defender, "Flying") || Has(defender, "Reach");
            int flying = blocked ? 0 : attacker.Where(c => Fights(c) && c.Has("Flying")).Sum(c => c.Power ?? 0);
            int damage = Math.Max(0, attack - flying - Strength(defender).defense) + flying;
            return damage == 0 && Has(attacker, "Deathtouch") ? 1 : damage;
        }

        /// <summary>Both sides strike, again and again, until one is out of life or MaxBlows is reached (lifelink can
        /// keep two decks alive for ever). A side with first strike hits first, and a felled side does not hit back.
        /// Returns the life of both after every blow; empty when nobody gets through.</summary>
        public static List<(int playerLife, int kaiLife)> Blows(IReadOnlyCollection<Card> player, IReadOnlyCollection<Card> kai)
        {
            int toKai = Damage(player, kai), toPlayer = Damage(kai, player);
            bool playerFirst = Has(player, "First strike") && !Has(kai, "First strike");
            bool kaiFirst = Has(kai, "First strike") && !Has(player, "First strike");

            var blows = new List<(int playerLife, int kaiLife)>();
            int playerLife = Life, kaiLife = Life;
            while ((toKai > 0 || toPlayer > 0) && playerLife > 0 && kaiLife > 0 && blows.Count < MaxBlows)
            {
                bool kaiHits = !(playerFirst && kaiLife <= toKai);
                bool playerHits = !(kaiFirst && playerLife <= toPlayer);
                playerLife = Math.Max(0, playerLife - (kaiHits ? toPlayer : 0));
                kaiLife = Math.Max(0, kaiLife - (playerHits ? toKai : 0));

                // lifelink: 1 life back for a blow that hurt, never above the start and never for the fallen
                if (playerHits && toKai > 0 && playerLife > 0 && Has(player, "Lifelink")) playerLife = Math.Min(Life, playerLife + 1);
                if (kaiHits && toPlayer > 0 && kaiLife > 0 && Has(kai, "Lifelink")) kaiLife = Math.Min(Life, kaiLife + 1);
                blows.Add((playerLife, kaiLife));
            }
            return blows;
        }

        /// <summary>One round: whoever has more life left after the last blow wins it.</summary>
        public static Round Fight(IReadOnlyCollection<Card> player, IReadOnlyCollection<Card> kai)
        {
            var blows = Blows(player, kai);
            var (playerLife, kaiLife) = blows.Count > 0 ? blows[blows.Count - 1] : (Life, Life);
            var outcome = playerLife > kaiLife ? Outcome.Win : playerLife < kaiLife ? Outcome.Loss : Outcome.Draw;
            return new Round(outcome, playerLife, kaiLife);
        }

        /// <summary>More round wins take the match; with equal wins the remaining life decides.</summary>
        public static Outcome Judge(IReadOnlyCollection<Round> rounds)
        {
            int score = rounds.Count(r => r.Outcome == Outcome.Win) - rounds.Count(r => r.Outcome == Outcome.Loss);
            if (score == 0) score = rounds.Sum(r => r.PlayerLife - r.KaiLife);
            return score > 0 ? Outcome.Win : score < 0 ? Outcome.Loss : Outcome.Draw;
        }

        /// <summary>Kai's four mini-decks, random cards of his pack in random order (two or more stay unused).</summary>
        public static List<List<Card>> KaiDecks(IReadOnlyList<Card> pack, Random random)
        {
            var shuffled = pack.OrderBy(_ => random.Next()).ToList();
            return Enumerable.Range(0, Decks).Select(i => shuffled.GetRange(i * CardsPerDeck, CardsPerDeck)).ToList();
        }

        /// <summary>Four decks of three cards, every card from the pack and used only once.</summary>
        public static bool AreValid(IReadOnlyList<IReadOnlyList<Card>> decks, IReadOnlyList<Card> pack)
        {
            if (decks.Count != Decks || decks.Any(d => d.Count != CardsPerDeck)) return false;
            var used = decks.SelectMany(d => d).ToList();
            return used.Distinct().Count() == used.Count && used.All(pack.Contains);
        }

        /// <summary>The cards the player adds to the collection: both packs, the own one on a draw, nothing on a loss.</summary>
        public static IReadOnlyList<Card> Reward(Outcome outcome, IReadOnlyList<Card> own, IReadOnlyList<Card> kai) =>
            outcome == Outcome.Win ? own.Concat(kai).ToList() : outcome == Outcome.Draw ? own : new List<Card>();
    }
}
