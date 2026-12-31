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

    /// <summary>What a creature may not do right now.</summary>
    [Flags]
    public enum Lock { None = 0, Tapped = 1, NoAttack = 2, NoBlock = 4 }

    /// <summary>One combat step of a turn: all hits at once, then who fell and the life of both.</summary>
    public class CombatStep
    {
        public bool PlayerAttacks;
        public readonly List<Hit> Hits = new List<Hit>();
        public readonly List<(bool mine, int lane)> Fallen = new List<(bool mine, int lane)>();
        public int PlayerLife, AiLife, PlayerPoison, AiPoison;
        // attack and defense per lane after this step; null = no creature there
        public (int attack, int defense)?[] Mine, Ai;
        public Lock[] MineLocks, AiLocks; // per lane, after this step
        public (bool mine, int lane, Card card)? Token; // a creature this step put into a lane
        public readonly List<(bool mine, int lane, Card card)> Raised = new List<(bool, int, Card)>(); // back from the graveyard
        public Effect Effect; // set when this step is a card text instead of combat
    }

    /// <summary>One fought round: a small game of Magic, step by step.</summary>
    public class Round
    {
        public Outcome Outcome;
        public int PlayerLife = Battle.Life, AiLife = Battle.Life;
        public int PlayerPoison, AiPoison; // Battle.DeadlyPoison loses the round
        public bool PlayerLost => PlayerLife <= 0 || PlayerPoison >= Battle.DeadlyPoison;
        public bool AiLost => AiLife <= 0 || AiPoison >= Battle.DeadlyPoison;
        public readonly List<CombatStep> Steps = new List<CombatStep>();
        public Choice Pending; // the player has to pick a target; the round stops here
    }

    // The rules of the Pai Gow battle (story 002, design/research/pai-gow-rules.md). Pure functions: the screen keeps
    // the state and asks here. A mini-deck is an ordered list: card i lies in lane i.
    // shortcut: card text is not read (only keywords and power/toughness), a creature only ever blocks its own lane, and
    // haste and vigilance do nothing; needs a real rules engine or per-card effects.
    public static partial class Battle
    {
        public const int Decks = 4, CardsPerDeck = 3, Life = 5, MaxTurns = 20, DeadlyPoison = 3;

        /// <summary>The keywords that count in a fight.</summary>
        public static readonly IReadOnlyList<string> Abilities =
            new[] { "Flying", "Reach", "First strike", "Double strike", "Trample", "Deathtouch", "Lifelink", "Defender", "Menace" };

        /// <summary>Creatures and everything else with printed values (vehicles).</summary>
        public static bool Fights(Card card) => card.Power != null || card.FrontType.Contains("Creature");

        /// <summary>The attack a card has in this deck: every spell beside it gives +1, unless its text works here.</summary>
        public static int Attack(Card card, IEnumerable<Card> deck, Func<Card, IReadOnlyList<Ability>> notes = null) =>
            (card.Power ?? 0) + deck.Count(c => !Fights(c) && !c.IsLand && !Works(c, notes));

        // Scryfall's "*" is unknown to us and counts as 1, otherwise the creature would be dead on arrival.
        public static int Defense(Card card) => card.Toughness ?? 1;

        private class Creature
        {
            public Card Card;
            public int BaseAttack, BaseDefense, Damage;
            public int TempAttack, TempDefense; // until end of turn
            public readonly HashSet<string> Granted = new HashSet<string>(), TempGranted = new HashSet<string>();
            public HashSet<string> StaticGranted = new HashSet<string>(); // as long as their source stays
            public int PrintedToxic;
            public int StaticAttack, StaticDefense; // as long as their source stays
            public int Attack => Math.Max(0, BaseAttack + TempAttack + StaticAttack);
            public int Defense => BaseDefense + TempDefense + StaticDefense;
            public int Counters;  // +1/+1 counters, negative for -1/-1; already part of the base values
            public int Oil;       // oil counters (only kept on creatures)
            // abilities a card text gave it: for good, until end of turn, as long as their source stays
            public readonly List<Ability> Given = new List<Ability>(), TempGiven = new List<Ability>();
            public List<Ability> StaticGiven = new List<Ability>();
            public IEnumerable<Ability> AllGiven => Given.Concat(TempGiven).Concat(StaticGiven);
            public bool Poisoned; // deathtouch: any damage is lethal
            public bool Falls => Defense <= 0 || (!Has("Indestructible") && (Poisoned || Damage >= Defense));
            public bool Has(string ability) => Card.Has(ability) || Granted.Contains(ability) || TempGranted.Contains(ability)
                                               || StaticGranted.Contains(ability);
            // "Toxic(2)": poison dealt along with combat damage to a player; several add up
            public int Toxic => PrintedToxic + Granted.Concat(TempGranted).Concat(StaticGranted).Sum(ToxicOf);
            public Creature Copy() => (Creature)MemberwiseClone();
            // first strikers hit in the first step, the others in the second, double strikers in both
            public bool Strikes(bool first) => Has("Double strike") || Has("First strike") == first;
        }

        private static Creature[] Lay(IReadOnlyList<Card> deck, Func<Card, IReadOnlyList<Ability>> notes) =>
            deck.Select(c => Fights(c) ? Enter(c, deck, notes) : null).Select(c => c != null && c.Defense > 0 ? c : null).ToArray();

        // A deck card as it comes onto the table.
        private static Creature Enter(Card c, IReadOnlyList<Card> deck, Func<Card, IReadOnlyList<Ability>> notes) => new Creature
        {
            Card = c,
            BaseAttack = Math.Max(0, Attack(c, deck, notes)) + EntersWith(c, notes),
            BaseDefense = Defense(c) + EntersWith(c, notes),
            Counters = EntersWith(c, notes),
            Oil = EntersWith(c, notes, "oil"),
            PrintedToxic = Read(c, notes).Where(a => a.Head == "kw").SelectMany(a => a.Cost.Split(new[] { ", " }, StringSplitOptions.None))
                .Sum(k => ToxicOf(KeywordName(k)))
        };

        // Everything a round changes. Card effects will act on this and then call Settle, like combat does.
        private partial class Table
        {
            public readonly Creature[] Mine, His;
            public readonly Round Round = new Round { Outcome = Outcome.Draw };

            public Table(IReadOnlyList<Card> player, IReadOnlyList<Card> ai, Func<Card, IReadOnlyList<Ability>> notes)
            {
                Mine = Lay(player, notes);
                His = Lay(ai, notes);
                _mineDeck = player;
                _hisDeck = ai;
                _notes = card => _tokenTexts.TryGetValue(card, out var text) ? text : notes?.Invoke(card);
                Refresh();
            }

            public Creature[] Side(bool mine) => mine ? Mine : His;

            /// <summary>After something happened: the dead leave and the step is recorded. True = the round is decided.</summary>
            public bool Settle(CombatStep step)
            {
                int fallen;
                do // a fallen source takes its bonus with it, which can fell more
                {
                    fallen = step.Fallen.Count;
                    Refresh();
                    Bury(Mine, true, step);
                    Bury(His, false, step);
                } while (step.Fallen.Count > fallen);
                step.Mine = Stats(Mine);
                step.Ai = Stats(His);
                step.MineLocks = Locks(Mine);
                step.AiLocks = Locks(His);
                step.PlayerPoison = Round.PlayerPoison;
                step.AiPoison = Round.AiPoison;
                step.PlayerLife = Round.PlayerLife = Math.Max(0, Round.PlayerLife);
                step.AiLife = Round.AiLife = Math.Max(0, Round.AiLife);
                Round.Steps.Add(step);
                if (!Round.PlayerLost && !Round.AiLost) return false;
                Round.Outcome = !Round.PlayerLost ? Outcome.Win : Outcome.Loss;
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
                var lanes = Enumerable.Range(0, attackers.Length).Where(i => Attacks(attackers[i], i < blockers.Length ? blockers[i] : null, blockers)).ToList();
                if (lanes.Count == 0) return false;
                var declared = (Creature[])attackers.Clone();
                _attackers.Clear();
                foreach (int i in lanes) _attackers.Add(attackers[i]);
                if (AttackTriggers(playerAttacks, lanes)) return true;
                lanes.RemoveAll(i => attackers[i] != declared[i]); // fell to a trigger, maybe replaced by a token
                var blocked = lanes.Where(i => Blocks(i < blockers.Length ? blockers[i] : null, attackers[i], blockers)).ToList();
                foreach (bool first in new[] { true, false })
                {
                    var step = new CombatStep { PlayerAttacks = playerAttacks };
                    foreach (int i in lanes)
                        Clash(attackers[i], blocked.Contains(i), blocked.Contains(i) ? blockers[i] : null, first, i, playerAttacks, step.Hits);
                    if (step.Hits.Count == 0) continue;

                    foreach (var hit in step.Hits)
                    {
                        int healed = Side(hit.ByPlayer)[hit.Lane].Has("Lifelink") ? hit.ToCreature + hit.ToLife : 0;
                        GainLife(hit.ByPlayer, healed);
                        if (hit.ToLife > 0) Poison(!hit.ByPlayer, Side(hit.ByPlayer)[hit.Lane].Toxic);
                        if (hit.ByPlayer) Round.AiLife -= hit.ToLife; else Round.PlayerLife -= hit.ToLife;
                        if (hit.ToLife > 0)
                        {
                            var source = Side(hit.ByPlayer)[hit.Lane].Card;
                            var given = Side(hit.ByPlayer)[hit.Lane].AllGiven;
                            foreach (var ability in TextOf(source, _notes, a => a.Head == "hits").Concat(given.Where(a => a.Head == "hits")))
                                Queue(source, hit.ByPlayer, hit.Lane, ability);
                        }
                    }
                    if (Settle(step)) break;
                }
                _attackers.Clear();
                return true;
            }
        }

        /// <summary>Plays one round. The sides take turns; on its turn every creature that achieves something attacks,
        /// and the creature opposite blocks. Whoever drives the other to 0 life wins; when nobody can achieve anything
        /// any more (or after MaxTurns) it is a draw.</summary>
        /// <param name="notes">The abilities of a card; null = card texts do not count.</param>
        /// <param name="choose">Asked for every mode and target of the player's effects, answered with an index into
        /// them; null stops the round with Round.Pending, so call again once the answer is known. Without it the AI's rule
        /// picks for both.</param>
        public static Round Fight(IReadOnlyList<Card> player, IReadOnlyList<Card> ai, bool playerStarts,
                                  Func<Card, IReadOnlyList<Ability>> notes = null, Func<Choice, int?> choose = null)
        {
            var table = new Table(player, ai, notes) { Choose = choose, PlayerStarts = playerStarts };
            if (notes != null && table.Open(player, ai, playerStarts, notes)) return table.Round;
            for (int turn = 0, idle = 0; turn < MaxTurns && idle < 2; turn++)
            {
                bool playerTurn = turn % 2 == 0 == playerStarts;
                table.TurnOf(playerTurn);
                if (turn > 0) table.NewTurn(); // the first turn shares its trigger limit with the opening
                var before = table.Standing();
                if (table.At("upkeep", playerTurn) || table.Chapters(playerTurn) || table.Retry(playerTurn) || table.At("combat", playerTurn)
                    || table.Activate(playerTurn)) break;
                bool attacked = table.Combat(playerTurn);
                if (table.Drain() || table.At("endstep", playerTurn)) break;
                // a turn without an attack still counts if a text moved the round on
                idle = attacked || !before.Equals(table.Standing()) ? 0 : idle + 1;
                table.EndTurn();
                if (turn >= 1 && table.EndOfTurn()) break;
            }
            return table.Round;
        }

        private static bool CanBlock(Creature blocker, Creature attacker) =>
            blocker != null && !blocker.Has(NoBlock) && !attacker.Has(Unblockable) && !Evades(attacker, blocker) && (!attacker.Has("Flying") || blocker.Has("Flying") || blocker.Has("Reach"));

        // "can't be blocked by ...": power 2 or less, power 4 or more, flyers, tokens
        private static bool Evades(Creature attacker, Creature blocker) =>
            attacker.Has(NotByWeak) && blocker.Attack <= 2 || attacker.Has(NotByStrong) && blocker.Attack >= 4
            || attacker.Has(NotByFlyers) && blocker.Has("Flying")
            || attacker.Has(NotByTokens) && blocker.Card.TypeLine.StartsWith("Token");

        // Menace, house rule for three lanes: the creature opposite needs a second one on its side that could block too.
        private static bool Blocks(Creature blocker, Creature attacker, Creature[] defenders) =>
            CanBlock(blocker, attacker) && (!attacker.Has("Menace") || defenders.Count(d => CanBlock(d, attacker)) >= 2);

        // A creature attacks when it hurts the opponent or fells its blocker; otherwise it stays back and guards its lane.
        private static bool Attacks(Creature attacker, Creature opposite, Creature[] defenders)
        {
            if (attacker == null || attacker.Has("Defender") || attacker.Has(NoAttack)) return false;
            if (!Blocks(opposite, attacker, defenders)) return attacker.Attack > 0;
            Creature a = attacker.Copy(), b = opposite.Copy();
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

        private static (int, int)?[] Stats(Creature[] side) =>
            side.Select(c => c == null ? ((int, int)?)null : (c.Attack, c.Defense)).ToArray();

        private static Lock[] Locks(Creature[] side) => side.Select(c => c == null ? Lock.None
            : (c.Has(Tapped) ? Lock.Tapped : 0) | (c.Has(NoAttack) ? Lock.NoAttack : 0) | (c.Has(NoBlock) ? Lock.NoBlock : 0)).ToArray();

        /// <summary>The token card that shows a token made in a fight: the same name, best with the same size and
        /// colours. Null when there is none.</summary>
        public static Card PictureFor(Card made, IEnumerable<Card> pictures) =>
            pictures.Where(p => string.Equals(p.Name, made.Name, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(p => p.Power == made.Power && p.Toughness == made.Toughness)
                .ThenByDescending(p => p.Colors.OrderBy(c => c).SequenceEqual(made.Colors.OrderBy(c => c)))
                .FirstOrDefault();

        /// <summary>The chosen token pictures (card ids) after the player picked one: it replaces the choice made
        /// before among the other pictures of that token.</summary>
        public static string[] ChoosePicture(IEnumerable<string> chosen, Card picked, IEnumerable<Card> pictures)
        {
            var others = pictures.Where(p => PackGenerator.SameToken(p) == PackGenerator.SameToken(picked)).Select(p => p.Id);
            return chosen.Except(others).Append(picked.Id).ToArray();
        }

        /// <summary>More round wins take the match, equal wins are a draw.</summary>
        public static Outcome Judge(IReadOnlyCollection<Round> rounds)
        {
            int score = rounds.Count(r => r.Outcome == Outcome.Win) - rounds.Count(r => r.Outcome == Outcome.Loss);
            return score > 0 ? Outcome.Win : score < 0 ? Outcome.Loss : Outcome.Draw;
        }

        /// <summary>the AI's four mini-decks, random cards of his pack in random order (two or more stay unused).</summary>
        public static List<List<Card>> AiDecks(IReadOnlyList<Card> pack, Random random)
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
        public static IReadOnlyList<Card> Reward(Outcome outcome, IReadOnlyList<Card> own, IReadOnlyList<Card> ai) =>
            outcome == Outcome.Win ? own.Concat(ai).ToList() : outcome == Outcome.Draw ? own : new List<Card>();
    }
}
