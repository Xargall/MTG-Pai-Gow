using System;
using System.Collections.Generic;
using System.Linq;

namespace MtgPaiGow.Core
{
    public enum Outcome { Win, Draw, Loss } // always seen from the player

    /// <summary>What one creature did in a combat step: damage to the creature opposite and to the opponent's life.</summary>
    public readonly struct Hit
    {
        public readonly int Lane, ToCreature, ToLife;
        public readonly bool ByPlayer;
        public Hit(int lane, bool byPlayer, int toCreature, int toLife) { Lane = lane; ByPlayer = byPlayer; ToCreature = toCreature; ToLife = toLife; }
    }

    /// <summary>One combat step of a turn: all hits at once, then who fell and the life of both.</summary>
    public class CombatStep
    {
        public bool PlayerAttacks;
        public readonly List<Hit> Hits = new List<Hit>();
        public readonly List<(bool mine, int lane)> Fallen = new List<(bool mine, int lane)>();
        public int PlayerLife, KaiLife;
    }

    /// <summary>One fought round: a small game of Magic, step by step.</summary>
    public class Round
    {
        public Outcome Outcome;
        public int PlayerLife = Battle.Life, KaiLife = Battle.Life;
        public readonly List<CombatStep> Steps = new List<CombatStep>();
    }

    // The rules of the Pai Gow battle (story 002, design/research/pai-gow-rules.md). Pure functions: the screen keeps
    // the state and asks here. A mini-deck is an ordered list: card i lies in lane i.
    // shortcut: card text is not read (only keywords and power/toughness), a creature always blocks its own lane, and
    // haste, vigilance and menace do nothing; needs a real rules engine or per-card effects.
    public static class Battle
    {
        public const int Decks = 4, CardsPerDeck = 3, Life = 5, MaxTurns = 20;

        /// <summary>The keywords that count in a fight.</summary>
        public static readonly IReadOnlyList<string> Abilities =
            new[] { "Flying", "Reach", "First strike", "Double strike", "Trample", "Deathtouch", "Lifelink", "Defender" };

        /// <summary>Creatures and everything else with printed values (vehicles).</summary>
        public static bool Fights(Card card) => card.Power != null || card.FrontType.Contains("Creature");

        /// <summary>The attack a card has in this deck: every spell beside it gives +1.</summary>
        public static int Attack(Card card, IEnumerable<Card> deck) =>
            (card.Power ?? 0) + deck.Count(c => !Fights(c) && !c.IsLand);

        // Scryfall's "*" is unknown to us and counts as 1, otherwise the creature would be dead on arrival.
        public static int Defense(Card card) => card.Toughness ?? 1;

        private class Creature
        {
            public Card Card;
            public int Attack, Defense, Damage;
            public bool Poisoned; // deathtouch: any damage is lethal
            public bool Falls => Poisoned || Damage >= Defense;
            public bool Has(string ability) => Card.Has(ability);
            public Creature Fresh() => new Creature { Card = Card, Attack = Attack, Defense = Defense };
            // first strikers hit in the first step, the others in the second, double strikers in both
            public bool Strikes(bool first) => Has("Double strike") || Has("First strike") == first;
        }

        private static Creature[] Lay(IReadOnlyList<Card> deck) =>
            deck.Select(c => Fights(c) ? new Creature { Card = c, Attack = Math.Max(0, Attack(c, deck)), Defense = Defense(c) } : null)
                .Select(c => c != null && c.Defense > 0 ? c : null).ToArray();

        // Everything a round changes. Card effects will act on this and then call Settle, like combat does.
        private class Table
        {
            public readonly Creature[] Mine, His;
            public readonly Round Round = new Round { Outcome = Outcome.Draw };

            public Table(IReadOnlyList<Card> player, IReadOnlyList<Card> kai) { Mine = Lay(player); His = Lay(kai); }

            public Creature[] Side(bool mine) => mine ? Mine : His;

            /// <summary>After something happened: the dead leave and the step is recorded. True = the round is decided.</summary>
            public bool Settle(CombatStep step)
            {
                Bury(Mine, true, step);
                Bury(His, false, step);
                step.PlayerLife = Round.PlayerLife = Math.Max(0, Round.PlayerLife);
                step.KaiLife = Round.KaiLife = Math.Max(0, Round.KaiLife);
                Round.Steps.Add(step);
                if (Round.PlayerLife > 0 && Round.KaiLife > 0) return false;
                Round.Outcome = Round.PlayerLife > 0 ? Outcome.Win : Outcome.Loss;
                return true;
            }

            public void EndTurn() // wounds heal
            {
                foreach (var creature in Mine.Concat(His)) if (creature != null) creature.Damage = 0;
            }

            /// <summary>One side's attack. False = it had nothing to attack with.</summary>
            public bool Combat(bool playerAttacks)
            {
                Creature[] attackers = Side(playerAttacks), blockers = Side(!playerAttacks);
                var lanes = Enumerable.Range(0, attackers.Length).Where(i => Attacks(attackers[i], i < blockers.Length ? blockers[i] : null)).ToList();
                var blocked = lanes.Where(i => Blocks(i < blockers.Length ? blockers[i] : null, attackers[i])).ToList();
                foreach (bool first in new[] { true, false })
                {
                    var step = new CombatStep { PlayerAttacks = playerAttacks };
                    foreach (int i in lanes)
                        Clash(attackers[i], blocked.Contains(i), blocked.Contains(i) ? blockers[i] : null, first, i, playerAttacks, step.Hits);
                    if (step.Hits.Count == 0) continue;

                    foreach (var hit in step.Hits)
                    {
                        int healed = Side(hit.ByPlayer)[hit.Lane].Has("Lifelink") ? hit.ToCreature + hit.ToLife : 0;
                        Round.PlayerLife += hit.ByPlayer ? healed : -hit.ToLife;
                        Round.KaiLife += hit.ByPlayer ? -hit.ToLife : healed;
                    }
                    if (Settle(step)) break;
                }
                return lanes.Count > 0;
            }
        }

        /// <summary>Plays one round. The sides take turns; on its turn every creature that achieves something attacks,
        /// and the creature opposite blocks. Whoever drives the other to 0 life wins; when nobody can achieve anything
        /// any more (or after MaxTurns) it is a draw.</summary>
        public static Round Fight(IReadOnlyList<Card> player, IReadOnlyList<Card> kai, bool playerStarts)
        {
            var table = new Table(player, kai);
            for (int turn = 0, idle = 0; turn < MaxTurns && idle < 2; turn++)
            {
                idle = table.Combat(turn % 2 == 0 == playerStarts) ? 0 : idle + 1;
                if (table.Round.PlayerLife == 0 || table.Round.KaiLife == 0) break;
                table.EndTurn();
            }
            return table.Round;
        }

        private static bool Blocks(Creature blocker, Creature attacker) =>
            blocker != null && (!attacker.Has("Flying") || blocker.Has("Flying") || blocker.Has("Reach"));

        // A creature attacks when it hurts the opponent or fells its blocker; otherwise it stays back and guards its lane.
        private static bool Attacks(Creature attacker, Creature opposite)
        {
            if (attacker == null || attacker.Has("Defender")) return false;
            if (!Blocks(opposite, attacker)) return attacker.Attack > 0;
            Creature a = attacker.Fresh(), b = opposite.Fresh();
            var hits = new List<Hit>();
            foreach (bool first in new[] { true, false })
            {
                Clash(a, true, b, first, 0, true, hits);
                if (b.Falls || hits.Any(h => h.ToLife > 0)) return true;
                if (a.Falls) return false;
            }
            return false;
        }

        // One lane in one combat step; both sides hit at the same time.
        private static void Clash(Creature attacker, bool blocked, Creature blocker, bool first, int lane, bool playerAttacks, List<Hit> hits)
        {
            if (attacker == null) return; // fell in the first step
            int damage = attacker.Strikes(first) ? attacker.Attack : 0;
            int back = blocker != null && blocker.Strikes(first) ? blocker.Attack : 0;
            int toCreature = 0, toLife = 0;
            if (!blocked) toLife = damage;
            else
            {
                // trample: only what is needed to fell the blocker stays with it (1 with deathtouch), the rest goes through
                int lethal = blocker == null ? 0 : Math.Max(0, blocker.Defense - blocker.Damage);
                if (attacker.Has("Deathtouch")) lethal = Math.Min(1, lethal);
                if (attacker.Has("Trample")) toCreature = Math.Min(damage, lethal);
                else if (blocker != null) toCreature = damage; // stays blocked even if the blocker is already gone
                if (attacker.Has("Trample")) toLife = damage - toCreature;
            }
            if (toCreature + toLife > 0) hits.Add(new Hit(lane, playerAttacks, toCreature, toLife));
            if (back > 0) hits.Add(new Hit(lane, !playerAttacks, back, 0));
            if (toCreature > 0) { blocker.Damage += toCreature; blocker.Poisoned |= attacker.Has("Deathtouch"); }
            if (back > 0) { attacker.Damage += back; attacker.Poisoned |= blocker.Has("Deathtouch"); }
        }

        private static void Bury(Creature[] side, bool mine, CombatStep step)
        {
            for (int i = 0; i < side.Length; i++)
                if (side[i] != null && side[i].Falls) { side[i] = null; step.Fallen.Add((mine, i)); }
        }

        /// <summary>More round wins take the match, equal wins are a draw.</summary>
        public static Outcome Judge(IReadOnlyCollection<Round> rounds)
        {
            int score = rounds.Count(r => r.Outcome == Outcome.Win) - rounds.Count(r => r.Outcome == Outcome.Loss);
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
