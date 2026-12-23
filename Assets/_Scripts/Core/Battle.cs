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
        public const int Decks = 4, CardsPerDeck = 3, Life = 5;

        /// <summary>Attack and defense of a mini-deck.</summary>
        // shortcut: every spell is a flat +1 attack; read common effects from the card text once the battle is playable.
        public static (int attack, int defense) Strength(IEnumerable<Card> deck)
        {
            int attack = 0, defense = 0;
            foreach (var card in deck)
            {
                // anything with printed values fights (creatures, vehicles); a creature with "*" has none and counts as 0/0
                if (card.Power != null || card.TypeLine.Contains("Creature"))
                {
                    attack += card.Power ?? 0;
                    defense += card.Toughness ?? 0;
                }
                else if (!card.IsLand) attack += 1;
            }
            return (attack, defense);
        }

        /// <summary>Both sides strike at once, again and again, until one of them is out of life.</summary>
        public static Round Fight(IEnumerable<Card> player, IEnumerable<Card> kai)
        {
            var mine = Strength(player);
            var his = Strength(kai);
            int toKai = Math.Max(0, mine.attack - his.defense);
            int toPlayer = Math.Max(0, his.attack - mine.defense);
            if (toKai == 0 && toPlayer == 0) return new Round(Outcome.Draw, Life, Life);

            int playerLife = Life, kaiLife = Life;
            while (playerLife > 0 && kaiLife > 0)
            {
                playerLife -= toPlayer;
                kaiLife -= toKai;
            }
            playerLife = Math.Max(0, playerLife);
            kaiLife = Math.Max(0, kaiLife);
            var outcome = playerLife > 0 ? Outcome.Win : kaiLife > 0 ? Outcome.Loss : Outcome.Draw;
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
