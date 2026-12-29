using System;
using System.Collections.Generic;
using System.Linq;

namespace MtgPaiGow.Core
{
    /// <summary>A creature on the table, or a player (Lane = -1). Mine = the player's side.</summary>
    public readonly struct Target
    {
        public readonly bool Mine;
        public readonly int Lane;
        public Target(bool mine, int lane) { Mine = mine; Lane = lane; }
    }

    /// <summary>An effect waiting for a target of the player.</summary>
    public class Choice
    {
        public Card Source;
        public int Lane; // of the source
        public NoteStep Step;
        public List<Target> Options;
    }

    /// <summary>What a card text did: which card, which verb, on whom.</summary>
    public class Effect
    {
        public Card Source;
        public bool ByPlayer;
        public int Lane; // of the source
        public NoteStep Step;
        public string Verb => Step.Verb;
        public List<Target> Targets;
    }

    // Card texts in the battle (design/card-text-plan.md, stage 1): spells and "enters" effects, resolved one by one
    // before the first turn.
    // shortcut: only the verbs, targets and filters below; a step with anything else (modes, conditions, costs, counts)
    // is skipped, and its spell keeps +1. Extend together with the coverage report.
    public static partial class Battle
    {
        private const int X = 3;

        private static readonly string[] Verbs = { "damage", "destroy", "exile", "gain", "lose", "pt", "put", "grant" };
        private static readonly string[] Harmful = { "damage", "destroy", "exile", "lose" };

        private static bool Supported(NoteStep s)
        {
            if (s.Conditional || !Verbs.Contains(s.Verb) || (s.Duration != null && s.Duration != "eot")) return false;
            if (s.Verb == "put" && s.Args[0] != "+1/+1" && s.Args[0] != "-1/-1") return false;
            if (s.Verb == "grant" && !s.Args[0].Split(',').All(k => Grantable.Contains(KeywordName(k)))) return false;
            if (s.Verb != "grant" && s.Verb != "pt" && s.Args.Length > 1 && !IsNumber(s.Args[s.Verb == "put" ? 1 : 0])) return false;
            return SelectorSupported(s.Args[s.Args.Length - 1]);
        }

        private static bool IsNumber(string amount) => amount == "X" || int.TryParse(amount, out _);
        private static int Number(string amount) => amount == "X" ? X : int.Parse(amount);

        private static bool SelectorSupported(string selector)
        {
            var parts = selector.Split('#');
            if (parts.Length > 1 && parts[1] != "all") return false;
            var words = parts[0].Substring(1).Split('.');
            var nouns = words[0].Split('+');
            if (!nouns.Any(n => n == "any" || n == "you" || n == "opp" || n == "player" || n == "self" || n == "it" || n == "creature")) return false;
            return words.Skip(1).All(f => f == "you" || f == "opp" || f == "other" || f.StartsWith("has=")
                                          || f.StartsWith("power>=") || f.StartsWith("power<=")
                                          || f.StartsWith("toughness>=") || f.StartsWith("toughness<="));
        }

        private static IEnumerable<Ability> Opening(Card card, Func<Card, IReadOnlyList<Ability>> notes) =>
            (notes?.Invoke(card) ?? new Ability[0]).Where(a => (a.Head == "spell" || a.Head == "etb") && a.Steps.Any(Supported));

        /// <summary>True when something of the card's text happens in a fight.</summary>
        public static bool Works(Card card, Func<Card, IReadOnlyList<Ability>> notes) => Opening(card, notes).Any();

        private static IEnumerable<string> Grantable => Abilities.Concat(new[] { "Hexproof", "Indestructible" });

        // "first-strike" -> "First strike", as Scryfall writes it
        public static string KeywordName(string word) => char.ToUpperInvariant(word[0]) + word.Substring(1).Replace('-', ' ');

        private partial class Table
        {
            public Func<Choice, Target?> Choose;
            private readonly List<(Card card, bool mine, int lane, Ability ability)> _waiting = new List<(Card, bool, int, Ability)>();

            private bool Over => Round.Pending != null || Round.PlayerLife == 0 || Round.AiLife == 0;

            /// <summary>The starting side's lanes first, then the other side's. True = the round stops here.</summary>
            public bool Open(IReadOnlyList<Card> player, IReadOnlyList<Card> ai, bool playerStarts, Func<Card, IReadOnlyList<Ability>> notes)
            {
                foreach (bool mine in new[] { playerStarts, !playerStarts })
                {
                    var deck = mine ? player : ai;
                    for (int lane = 0; lane < deck.Count; lane++)
                        foreach (var ability in Opening(deck[lane], notes))
                        {
                            if (Fights(deck[lane]) && Side(mine)[lane] == null) continue; // already dead
                            Resolve(deck[lane], mine, lane, ability);
                            if (Over) return true;
                        }
                }
                return false;
            }

            /// <summary>Spells that had no target try again at the start of their owner's turn.</summary>
            public bool Retry(bool mine)
            {
                foreach (var w in _waiting.Where(w => w.mine == mine).ToList())
                {
                    _waiting.Remove(w);
                    Resolve(w.card, w.mine, w.lane, w.ability);
                    if (Over) return true;
                }
                return false;
            }

            public void EndOpening() // "until end of turn" has lasted through both first turns
            {
                foreach (var c in Mine.Concat(His))
                    if (c != null) { c.TempAttack = c.TempDefense = 0; c.TempGranted.Clear(); }
                Bury(Mine, true, new CombatStep());
                Bury(His, false, new CombatStep());
            }

            private void Resolve(Card card, bool mine, int lane, Ability ability)
            {
                var it = new List<Target>();
                bool first = true;
                foreach (var step in ability.Steps.Where(Supported))
                {
                    var selector = step.Args[step.Args.Length - 1];
                    var targets = Find(selector, mine, lane, it, out bool pick);
                    if (targets.Count == 0)
                    {
                        if (first && pick && ability.Head == "spell") _waiting.Add((card, mine, lane, ability));
                        if (first && pick) return;
                        continue;
                    }
                    var choice = new Choice { Source = card, Lane = lane, Step = step, Options = targets };
                    if (pick)
                    {
                        Target? picked = mine && Choose != null
                            ? Choose(choice)
                            : AiPick(step, mine, lane, targets);
                        if (picked == null) { Round.Pending = choice; return; }
                        if (!targets.Contains(picked.Value)) throw new ArgumentException("not a legal target");
                        targets = new List<Target> { picked.Value };
                    }
                    first = false;
                    it = targets;
                    var record = new CombatStep
                    {
                        PlayerAttacks = mine,
                        Effect = new Effect { Source = card, ByPlayer = mine, Lane = lane, Step = step, Targets = targets }
                    };
                    Apply(step, targets, record);
                    if (Settle(record)) return;
                }
            }

            private Creature At(Target t) => Side(t.Mine)[t.Lane];

            // pick = the owner of the effect chooses one of the returned targets
            private List<Target> Find(string selector, bool mine, int lane, List<Target> it, out bool pick)
            {
                var parts = selector.Split('#');
                var words = parts[0].Substring(1).Split('.');
                var nouns = words[0].Split('+');
                pick = false;
                if (nouns[0] == "you") return new List<Target> { new Target(mine, -1) };
                if (nouns[0] == "opp") return new List<Target> { new Target(!mine, -1) };
                if (nouns[0] == "it") return it.Where(t => t.Lane < 0 || At(t) != null).ToList();
                if (nouns[0] == "self")
                    return lane < Side(mine).Length && Side(mine)[lane] != null ? new List<Target> { new Target(mine, lane) } : new List<Target>();

                var found = new List<Target>();
                foreach (bool side in new[] { !mine, mine })
                {
                    if (nouns.Contains("creature") || nouns.Contains("any"))
                        for (int i = 0; i < Side(side).Length; i++)
                        {
                            var c = Side(side)[i];
                            if (c != null && words.Skip(1).All(f => Passes(c, f, side, mine, i == lane))
                                && !(side != mine && parts.Length == 1 && c.Has("Hexproof")))
                                found.Add(new Target(side, i));
                        }
                    if (nouns.Contains("any") || nouns.Contains("player")) found.Add(new Target(side, -1));
                }
                pick = parts.Length == 1;
                return found;
            }

            private static bool Passes(Creature c, string filter, bool side, bool mine, bool sameLane)
            {
                if (filter == "you") return side == mine;
                if (filter == "opp") return side != mine;
                if (filter == "other") return !(side == mine && sameLane);
                if (filter.StartsWith("has=")) return c.Has(KeywordName(filter.Substring(4)));
                int value = filter.StartsWith("power") ? c.Attack : c.Defense;
                int limit = Number(filter.Substring(filter.IndexOf('=') + 1));
                return filter.Contains(">=") ? value >= limit : value <= limit;
            }

            private void Apply(NoteStep step, List<Target> targets, CombatStep record)
            {
                foreach (var t in targets)
                {
                    bool temp = step.Duration == "eot";
                    if (t.Lane < 0)
                    {
                        int amount = step.Verb == "gain" ? Number(step.Args[0])
                            : step.Verb == "lose" || step.Verb == "damage" ? -Number(step.Args[0]) : 0;
                        if (t.Mine) Round.PlayerLife += amount; else Round.AiLife += amount;
                        continue;
                    }
                    var c = At(t);
                    if (step.Verb == "damage") c.Damage += Number(step.Args[0]);
                    else if (step.Verb == "exile" || step.Verb == "destroy" && !c.Has("Indestructible"))
                    {
                        Side(t.Mine)[t.Lane] = null;
                        record.Fallen.Add((t.Mine, t.Lane));
                    }
                    else if (step.Verb == "pt")
                    {
                        var bonus = step.Args[0].Split('/').Select(v => (v[0] == '-' ? -1 : 1) * Number(v.Substring(1))).ToArray();
                        if (temp) { c.TempAttack += bonus[0]; c.TempDefense += bonus[1]; }
                        else { c.BaseAttack += bonus[0]; c.BaseDefense += bonus[1]; }
                    }
                    else if (step.Verb == "put")
                    {
                        int n = (step.Args[0] == "+1/+1" ? 1 : -1) * Number(step.Args[1]);
                        c.BaseAttack += n;
                        c.BaseDefense += n;
                    }
                    else if (step.Verb == "grant")
                        foreach (var k in step.Args[0].Split(',')) (temp ? c.TempGranted : c.Granted).Add(KeywordName(k));
                }
            }

            // Plan section 3: value = attack + defense left + 2 x keywords; ties: same lane, then left.
            private int Value(Creature c) => c.Attack + c.Defense - c.Damage + 2 * Valued.Count(c.Has);

            private static readonly string[] Valued =
                { "Flying", "Menace", "Trample", "First strike", "Double strike", "Deathtouch", "Lifelink", "Indestructible" };

            private Target AiPick(NoteStep step, bool mine, int lane, List<Target> options)
            {
                bool harm = Harmful.Contains(step.Verb) || step.Args[0].StartsWith("-");
                var creatures = options.Where(t => t.Lane >= 0 && t.Mine == (harm ? !mine : mine))
                    .OrderByDescending(t => harm || (!At(t).Has("Defender") && At(t).Attack > 0))
                    .ThenByDescending(t => Value(At(t))).ThenBy(t => t.Lane == lane ? -1 : t.Lane).ToList();
                var players = options.Where(t => t.Lane < 0 && t.Mine == (harm ? !mine : mine)).ToList();
                if (step.Verb == "damage")
                {
                    int damage = Number(step.Args[0]), life = mine ? Round.AiLife : Round.PlayerLife;
                    if (players.Count > 0 && damage >= life) return players[0];
                    var felled = creatures.Where(t => !At(t).Has("Indestructible") && At(t).Defense - At(t).Damage <= damage).ToList();
                    if (felled.Count > 0) return felled[0];
                    if (players.Count > 0) return players[0];
                }
                return creatures.Count > 0 ? creatures[0] : players.Count > 0 ? players[0] : options[0];
            }
        }
    }
}
