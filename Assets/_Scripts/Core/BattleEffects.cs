using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace MtgPaiGow.Core
{
    /// <summary>A creature on the table, or a player (Lane = -1). Mine = the player's side.</summary>
    public readonly struct Target
    {
        public readonly bool Mine;
        public readonly int Lane;
        public Target(bool mine, int lane) { Mine = mine; Lane = lane; }
    }

    /// <summary>A question to the player: which mode of a card, or which target.</summary>
    public class Choice
    {
        public Card Source;
        public int Lane; // of the source
        public NoteStep Step;                // targets: the step that wants one
        public int Amount;                   // its damage, life or counters
        public List<Target> Options;         // the legal targets, or null when a mode is asked
        public List<Ability> Modes;          // the playable modes, or null when a target is asked
        public List<int> ModeNumbers;        // their places among the card's modes, from 0
    }

    /// <summary>What a card text did: which card, which verb, on whom.</summary>
    public class Effect
    {
        public Card Source;
        public bool ByPlayer;
        public int Lane; // of the source
        public NoteStep Step;
        public int Amount;
        public string Verb => Step.Verb;
        public List<Target> Targets;
    }

    // Card texts in the battle (design/card-text-plan.md): spells and "enters" effects resolve one by one before the
    // first turn (every card but a land is cast then), "attacks" and "dies" triggers during the fight.
    // shortcut: only the verbs, amounts, filters and conditions below; a step with anything else is skipped, and a spell
    // without a playable step keeps +1. "choose 1+" is not built. Extend together with the coverage report.
    public static partial class Battle
    {
        private const int X = 3, LifeToKeep = 3;
        private const string NoAttack = "Cannot attack", NoBlock = "Cannot block"; // from "forbid" and "tap", like a keyword
        private const string Unblockable = "Cannot be blocked", Tapped = "Tapped";
        private const string NotByWeak = "Unblockable by weak", NotByStrong = "Unblockable by strong",
                             NotByFlyers = "Unblockable by flyers", NotByTokens = "Unblockable by tokens";

        private static readonly string[] Verbs =
            { "damage", "destroy", "exile", "gain", "lose", "pt", "put", "grant", "fight", "attach", "tap", "bounce", "sacrifice", "forbid", "raise", "remove", "blink", "base", "mult", "copy" };
        private static readonly string[] Harmful = { "damage", "destroy", "exile", "lose", "tap", "bounce", "sacrifice" };
        private static readonly string[] Forbidden =
            { "attack", "block", "be-blocked", "blocked-by-weak", "blocked-by-strong", "blocked-by-flyers", "blocked-by-tokens" };

        private static bool Supported(NoteStep s)
        {
            if (s.Condition != null && !ConditionSupported(s.Condition)) return false;
            if (s.Verb == "recruit") return true;
            if (s.Verb == "amass") return AmountSupported(s.Args[1]);
            if (s.Verb == "prepare") return s.Args[0] == "@self";
            if (s.Verb == "proliferate") return true;
            if (s.Verb == "mobilize") return AmountSupported(s.Args[0]);
            // shortcut: "tapped" tokens come in untapped, build with tapping.
            if (IsFood(s)) return AmountSupported(s.Args[0]);
            if (s.Verb == "token") // not Treasure or Heartwood: "1 Treasure" has no power and toughness
                return s.Args.Length >= 4 && AmountSupported(s.Args[0])
                       && s.Args.Where(a => a.StartsWith("with=")).All(a => a.Substring(5).Split(',').All(k => CanGrant(k) || Idle(k)));
            // shortcut: "exile until this leaves" is for good, build when removal of the source matters.
            if (!Verbs.Contains(s.Verb) || s.Duration != null && s.Duration != "eot" && !(s.Verb == "exile" && s.Duration == "while-source")) return false;
            if (s.Verb == "fight") return SelectorSupported(s.Args[0]) && SelectorSupported(s.Args[1]);
            if (s.Verb == "put" && s.Args[0] != "+1/+1" && s.Args[0] != "-1/-1" && s.Args[0] != "poison" && s.Args[0] != "oil" && s.Args[0] != "stun") return false;
            if (s.Verb == "remove" && (s.Args[0] != "oil" || s.Args[2] != "@self")) return false;
            if (s.Verb == "attach") return s.Args[0] == "@self" && s.Args[1] == "@it";
            if (s.Each != null && !CountSupported(s.Each)) return false;
            if (s.Verb == "forbid" && !Forbidden.Contains(s.Args[0])) return false;
            if (s.Verb == "raise") return s.Args[0] == "@self" || s.Args[0] == "@it" || FromGraveyard(s.Args[0]);
            // artifacts, enchantments and other permanents can only be removed
            if ((s.Verb == "destroy" || s.Verb == "exile") && RemovesPermanent(s.Args[0])) return s.Duration == null;
            // a sacrifice hits the opponent's side or the card itself; giving up an own creature for a bonus is left out
            if (s.Verb == "sacrifice" && !(s.Args[0] == "@self" ? !s.May : s.Args[0].Contains(".opp"))) return false;
            if (s.Verb == "grant" && !(s.Given != null ? Gives(s.Given) : Grants(s.Args[0]))) return false;
            if (s.Verb == "mult" && s.Args[1] != "power" && s.Args[1] != "pt") return false;
            var amount = AmountOf(s);
            if (amount != null && !AmountSupported(amount)) return false;
            return SelectorSupported(s.Args[s.Args.Length - 1]);
        }

        private const int FoodLife = 3; // eaten as soon as it is made, there is no mana (design/tokens.md)
        private static bool IsFood(NoteStep s) => s.Verb == "token" && s.Args.Length == 2 && s.Args[1] == "Food";

        private static string AmountOf(NoteStep s) =>
            s.Verb == "damage" || s.Verb == "gain" || s.Verb == "lose" ? s.Args[0] : s.Verb == "put" || s.Verb == "remove" ? s.Args[1] : null;

        private static bool SelectorSupported(string selector)
        {
            var parts = selector.Split('#');
            if (parts.Length > 1 && !Regex.IsMatch(parts[1], @"^(all|upto\d+|\d+(-\d+)?)$")) return false;
            var words = parts[0].Substring(1).Split('.');
            var nouns = words[0].Split('+');
            if (!nouns.Any(n => n == "any" || n == "you" || n == "opp" || n == "player" || n == "self" || n == "it" || n == "creature" || n == "permanent" || n == "attached")) return false;
            return words.Skip(1).All(f => FilterSupported.IsMatch(f));
        }

        private static string[] Nouns(string selector) => selector.Split('#')[0].Substring(1).Split('.')[0].Split('+');

        // "@card.creature.you.gy": the only graveyard cards that exist are creatures destroyed this round.
        private static bool FromGraveyard(string selector)
        {
            var words = selector.Split('#')[0].Substring(1).Split('.');
            return words.Contains("gy") && Nouns(selector).Any(n => n == "card" || n == "creature" || n == "permanent")
                   && words.Skip(1).All(w => w == "gy" || FilterSupported.IsMatch(w));
        }

        // what "each(...)" can count: permanents on the table, and destroyed creatures in the graveyard
        private static bool CountSupported(string selector)
        {
            if (selector.StartsWith("counters(")) return AmountSupported(selector);
            var words = selector.Split('#')[0].Substring(1).Split('.');
            return Nouns(selector).All(n => n == "creature" || n == "artifact" || n == "enchantment" || n == "land" || n == "permanent" || n == "card"
                                         || n == "planeswalker")
                   && words.Skip(1).All(w => w == "gy" || FilterSupported.IsMatch(w));
        }

        private static bool RemovesPermanent(string selector)
        {
            var words = selector.Split('#')[0].Substring(1).Split('.');
            return Nouns(selector).Any(n => n == "artifact" || n == "enchantment" || n == "permanent")
                   && words.Skip(1).All(w => FilterSupported.IsMatch(w));
        }

        private static readonly Regex FilterSupported = new Regex(
            @"^!?(you|opp|other|toxic|token|legendary|artifact|enchantment|creature|land|attacking|tapped|damaged|countered|has=.+|type=.+|color=.+|(power|toughness|mv)(>=|<=).+)$");

        // Numbers, X, and what can be counted on a table of creatures.
        private static bool AmountSupported(string amount)
        {
            if (amount == "X" || amount == "half-start" || amount == "spent" || amount == "life-gained" || int.TryParse(amount, out _)) return true;
            if (amount.StartsWith("counters(+1/+1,") || amount.StartsWith("counters(oil,")) return amount.EndsWith("@self)") || amount.EndsWith("@it)");
            var m = Regex.Match(amount, @"^(count|power|toughness|life)\((@.+)\)$");
            if (!m.Success) return false;
            var selector = m.Groups[2].Value;
            if (m.Groups[1].Value == "life") return selector == "@you" || selector == "@opp";
            if (m.Groups[1].Value != "count") return selector == "@self" || selector == "@it";
            return CountSupported(selector);
        }

        private static readonly Regex Comparison = new Regex(@"^(.+?\)|[^()<>=]+)(>=|<=|=)([^<>=]+)$");

        private static bool ConditionSupported(string condition)
        {
            var c = condition.TrimStart('!');
            if (c == "kicked" || c == "was-cast" || c == "your-turn" || c == "story" || c == "increment" || c == "corrupted" || c == "died") return true;
            var m = Comparison.Match(c);
            return m.Success && AmountSupported(m.Groups[1].Value) && AmountSupported(m.Groups[3].Value);
        }

        // Plan section 3: life only if 3 or more remain, mana is free; nothing to sacrifice or discard.
        // shortcut: sacrificing the card itself counts as unpayable too, build with tokens.
        private static bool Payable(string cost, int life, out int paid)
        {
            foreach (var option in cost.Split('|'))
            {
                paid = 0;
                bool ok = true;
                foreach (var part in option.Split(','))
                {
                    var m = Regex.Match(part, @"^life\((\d+)\)$");
                    if (m.Success) paid += int.Parse(m.Groups[1].Value);
                    else ok &= part.StartsWith("mana");
                }
                if (ok && (paid == 0 || life - paid >= LifeToKeep)) return true;
            }
            paid = 0;
            return false;
        }

        private const int TooExpensive = 5; // activated abilities of this much mana or more are not played (author, 2026-12-30)

        // Activated abilities are free (author, 2026-12-30) except for life. Nothing can be discarded or sacrificed; only a
        // card that is no creature may spend itself. Gives what can be used, with the life it costs.
        private static IEnumerable<(Ability ability, int life)> Activated(Card card, Func<Card, IReadOnlyList<Ability>> notes, int life)
        {
            var printed = ManaCosts(card);
            int withMana = 0;
            foreach (var ability in Read(card, notes).Where(a => a.Head == "act"))
            {
                var parts = Regex.Split(ability.Cost, @",(?![^()]*\))"); // not the comma in "remove(oil,1)"
                // the notation only says "mana", how much is on the card: the n-th ability with mana is its n-th such line
                if (parts.Any(p => p.StartsWith("mana")) && withMana < printed.Count && printed[withMana++] >= TooExpensive) continue;
                int paid = 0;
                bool payable = parts.All(p =>
                {
                    var m = Regex.Match(p, @"^life\((\d+)\)$");
                    if (m.Success) paid += int.Parse(m.Groups[1].Value);
                    return m.Success || p == "tap" || p.StartsWith("mana") || p == "sac(@self)" && !Fights(card) || OilCost(p) > 0 && Fights(card);
                });
                if (payable && (paid == 0 || life - paid >= LifeToKeep) && Usable(ability)) yield return (ability, paid);
            }
        }

        private static int OilCost(string cost)
        {
            var m = Regex.Match(cost, @"remove\(oil,(\d+)\)");
            return m.Success ? int.Parse(m.Groups[1].Value) : 0;
        }

        // The mana value of every cost with mana in it, in the order of the printed text: "{2}{R}, {T}: ..." is 3.
        private static List<int> ManaCosts(Card card)
        {
            var costs = new List<int>();
            foreach (var line in (card.OracleText ?? "").Split(new[] { "\n//\n" }, StringSplitOptions.None)[0].Split('\n'))
            {
                int colon = line.IndexOf(':');
                if (colon < 0 || line.IndexOf('"') >= 0 && line.IndexOf('"') < colon) continue;
                var symbols = Regex.Matches(line.Substring(0, colon), @"\{([^}]+)\}").Cast<Match>()
                    .Select(m => m.Groups[1].Value).Where(v => v != "T" && v != "Q" && v != "E").ToList();
                if (symbols.Count == 0) continue;
                costs.Add(symbols.Sum(v => v == "X" ? X : int.TryParse(v.Split('/')[0], out var n) ? n : 1));
            }
            return costs;
        }

        // The front face; the back only matters when a card is "prepared".
        private static IReadOnlyList<Ability> Read(Card card, Func<Card, IReadOnlyList<Ability>> notes) =>
            notes?.Invoke(card)?.Where(a => !a.Back).ToList() ?? (IReadOnlyList<Ability>)new Ability[0];

        private static bool Playable(Ability mode) =>
            (mode.Cost == null || mode.Cost.Split(',').All(c => c.StartsWith("mana"))) && mode.Steps.Any(Standalone);

        // "it" is what an earlier step was about; a step that only means "it" cannot start a card.
        private static bool Standalone(NoteStep s) => Supported(s) && !OnIt(s);

        private static bool Makes(NoteStep s) => s.Verb == "recruit" || s.Verb == "amass" || s.Verb == "token";

        // Steps without a target to look for.
        private static bool Aimless(NoteStep s) => Makes(s) || s.Verb == "prepare" || s.Verb == "proliferate" || s.Verb == "mobilize" || s.Verb == "attach";

        private static bool OnIt(NoteStep s) => s.Args.Length > 0 && s.Args[s.Args.Length - 1].StartsWith("@it");

        // "exile it, then return it": returning does nothing here, so the exile alone would lose the card.
        private static bool Usable(Ability a) =>
            // "draw a card, lose 1 life": drawing does nothing here, so the price alone would only hurt
            (!a.Steps.Any(s => s.Verb == "draw") || a.Steps.Any(s => Standalone(s) && !(s.Verb == "lose" && s.Args[1] == "@you")))
            // after "on ...", "it" is what set the trigger off, so a step may start with it
            && (a.Steps.Any(Standalone) || a.Head == "on" && a.Steps.Any(Supported) || a.Modes.Any(Playable) && a.Steps.Any(s => s.Verb == "choose" && !s.Args[0].EndsWith("+")));

        private static bool OnEnter(Ability a) => a.Head == "spell" || a.Head == "etb" || a.Head == "etb+dies";
        private static bool OnDeath(Ability a) => a.Head == "dies" || a.Head == "etb+dies";
        private static bool Timed(Ability a) => a.Head == "upkeep" || a.Head == "combat" || a.Head == "endstep";

        // Permanent bonuses without a condition: on itself, on what it is attached to, or on everything a selector means.
        private static bool IsLasting(Ability a, NoteStep s) =>
            a.Head == "static" && s.Condition == null && IsBonus(s)
            && (s.Args[1] == "@self" || s.Args[1] == "@attached" || s.Args[1].EndsWith("#all") && SelectorSupported(s.Args[1]));

        private static bool OnAnyAttack(Ability a) => a.Head == "on" && a.Event == "attacks" && a.Watched == "@creature.you";

        private static bool OnCast(Ability a) => a.Head == "on" && a.Event == "cast" && WatchSupported(a.Watched);

        // "Whenever something enters / dies / attacks what it is on / somebody gains life".
        private static bool OnEvent(Ability a) =>
            a.Head == "on" && (a.Event == "enters" || a.Event == "dies" ? SubjectSupported(a.Watched)
                               : a.Event == "attacks" ? a.Watched == "@attached"
                               : a.Event == "gain" && (a.Watched == "@you" || a.Watched == "@opp"));

        private static readonly string[] SubjectNouns = { "creature", "artifact", "enchantment", "land", "permanent", "planeswalker", "attached" };

        // "@creature.you.other.!token.power>=4": who has to enter or die.
        private static bool SubjectSupported(string watched)
        {
            var words = watched.Split('#')[0].Substring(1).Split('.');
            return words[0].Split('+').All(SubjectNouns.Contains)
                   && words.Skip(1).Select(f => f.TrimStart('!')).All(f => f == "you" || f == "opp" || f == "other" || f == "token"
                       || f == "legendary" || f == "land" || f == "creature" || f.StartsWith("type=") || f.StartsWith("has=")
                       || Regex.IsMatch(f, @"^(power|toughness)(>=|<=)\d+$"));
        }

        private static readonly string[] SpellTypes = { "creature", "artifact", "legendary" };
        private static readonly string[] SpellKinds = { "instant-or-sorcery", "at-creature", "second" };

        // "@spell.you.!creature": whose spell and of which kind.
        private static bool WatchSupported(string watched)
        {
            var words = watched.Substring(1).Split('.');
            return words[0] == "spell" && words.Skip(1).All(f => f == "you" || f == "opp" || f.StartsWith("mv<=")
                                                                 || SpellKinds.Contains(f)
                                                                 || SpellTypes.Contains(f.TrimStart('!')));
        }

        private static bool Watches(string watched, Card spell, bool ownSpell, int number) =>
            watched.Substring(1).Split('.').Skip(1).All(f =>
                f == "you" ? ownSpell : f == "opp" ? !ownSpell
                : f.StartsWith("mv<=") ? spell.ManaValue <= int.Parse(f.Substring(4))
                : f == "instant-or-sorcery" ? !Stays(spell)
                : f == "at-creature" ? AimsAtCreatures(spell)
                : f == "second" ? number == 2 // flurry: the caster's second card
                : spell.FrontType.IndexOf(f.TrimStart('!'), StringComparison.OrdinalIgnoreCase) >= 0 != f.StartsWith("!"));

        // Repartee, house rule: the spell's printed text can target a creature (author, 2026-12-30).
        private static bool AimsAtCreatures(Card spell) =>
            Regex.IsMatch(spell.OracleText?.Split(new[] { "\n//\n" }, StringSplitOptions.None)[0] ?? "",
                          @"target [^.]*creature|any target|up to \w+ targets?\b", RegexOptions.IgnoreCase);

        // Instants and sorceries are never on the table, so their text cannot watch for anything.
        private static bool Stays(Card card) => !card.FrontType.Contains("Instant") && !card.FrontType.Contains("Sorcery");

        private static IEnumerable<Ability> TextOf(Card card, Func<Card, IReadOnlyList<Ability>> notes, Func<Ability, bool> when)
        {
            var all = Read(card, notes);
            if (all.Any(a => a.Head == "cost" && !Payable(a.Cost, Life, out _))) return new Ability[0];
            return all.Where(a => when(a) && Usable(a));
        }

        /// <summary>True when something of the card's text happens in a fight.</summary>
        public static bool Works(Card card, Func<Card, IReadOnlyList<Ability>> notes) =>
            TextOf(card, notes, a => OnEnter(a) && (a.Head != "etb+dies" || Fights(card)) || OnAnyAttack(a) || (OnCast(a) || OnEvent(a)) && Stays(card)
                                         || (Timed(a) || a.Head == "chapter") && Stays(card)
                                         || Fights(card) && (OnDeath(a) || a.Head == "attacks" || a.Head == "hits")).Any()
            || Stays(card) && Activated(card, notes, Life).Any()
            || Stays(card) && !Fights(card) && !IsEquipment(card) && !IsAura(card)
               && Read(card, notes).Any(a => a.Steps.Any(s => IsLasting(a, s) && s.Args[1].EndsWith("#all")))
            || (IsEquipment(card) || IsAura(card)) && Read(card, notes).Any(a => a.Head == "static" && a.Steps.Any(s => IsBonus(s) && s.Args[1] == "@attached"));

        private static string Flag(string forbidden) =>
            forbidden == "attack" ? NoAttack : forbidden == "block" ? NoBlock : forbidden == "blocked-by-weak" ? NotByWeak
            : forbidden == "blocked-by-strong" ? NotByStrong : forbidden == "blocked-by-flyers" ? NotByFlyers
            : forbidden == "blocked-by-tokens" ? NotByTokens : Unblockable;

        private static bool IsEquipment(Card card) => card.FrontType.Contains("Equipment");

        private static bool IsBonus(NoteStep s) => (s.Condition == null || ConditionSupported(s.Condition)) &&
           (s.Verb == "pt" && (s.Each == null || CountSupported(s.Each)) || s.Verb == "grant" && (s.Given != null ? Gives(s.Given) : Grants(s.Args[0]))
                           || s.Verb == "forbid" && Forbidden.Contains(s.Args[0]));

        private static bool IsAura(Card card) => card.FrontType.Contains("Aura");

        // Good auras go on the own side, harmful ones on the opponent's (author, 2026-12-30).
        private static bool Harms(Card aura, Func<Card, IReadOnlyList<Ability>> notes) =>
            !Regex.IsMatch(aura.OracleText ?? "", "Enchant creature you control")
            && (Regex.IsMatch(aura.OracleText ?? "", "Enchant creature (an opponent|you don't)")
                || Read(aura, notes).SelectMany(a => a.Steps).Any(s => s.Verb == "forbid" || s.Verb == "tap" || s.Verb == "damage"
                    || s.Verb == "destroy" || s.Verb == "lose-abilities" || s.Verb == "base"
                    || s.Verb == "pt" && s.Args[0].StartsWith("-")));

        // Storied, house rule for three lanes: two artifacts, legendaries or Sagas in the deck are enough (author, 2026-12-30).
        private static bool HasStory(IReadOnlyList<Card> deck) =>
            deck.Count(c => c.FrontType.Contains("Legendary") || c.FrontType.Contains("Artifact") || c.FrontType.Contains("Saga")) >= 2;

        // "enters with counters": part of the creature from the start, so a 0/0 survives until it has them.
        private static bool IsEntering(Ability ability, NoteStep s) =>
            ability.Head == "etb" && s.Verb == "put" && (s.Args[0] == "+1/+1" || s.Args[0] == "oil") && s.Args[2] == "@self" && s.Condition == null
            && !s.Then && (s.Args[1] == "X" || int.TryParse(s.Args[1], out _));

        private static int EntersWith(Card card, Func<Card, IReadOnlyList<Ability>> notes, string kind = "+1/+1") =>
            Read(card, notes).Sum(a => a.Steps.Where(s => IsEntering(a, s) && s.Args[0] == kind).Sum(s => s.Args[1] == "X" ? X : int.Parse(s.Args[1])));

        private static IEnumerable<string> Grantable => Abilities.Concat(new[] { "Hexproof", "Indestructible", "Prowess" });

        private static bool CanGrant(string word) => Grantable.Contains(KeywordName(word)) || ToxicOf(KeywordName(word)) > 0;

        // haste, vigilance and ward change nothing here; they must not take a useful keyword down with them
        private static bool Idle(string word) => word == "haste" || word == "vigilance" || word.StartsWith("ward");

        private static bool Grants(string keywords)
        {
            var words = keywords.Split(',');
            return words.All(k => CanGrant(k) || Idle(k)) && words.Any(CanGrant);
        }

        // a given ability works when it is one of the moments a creature is asked at
        private static bool Gives(Ability a) => (a.Head == "dies" || a.Head == "hits" || a.Head == "attacks") && Usable(a);

        private static int ToxicOf(string keyword)
        {
            var m = Regex.Match(keyword, @"^Toxic\((\d+)\)$");
            return m.Success ? int.Parse(m.Groups[1].Value) : 0;
        }

        // "first-strike" -> "First strike", as Scryfall writes it
        public static string KeywordName(string word) => char.ToUpperInvariant(word[0]) + word.Substring(1).Replace('-', ' ');

        private partial class Table
        {
            public Func<Choice, int?> Choose;
            public bool PlayerStarts;
            private readonly List<Cast> _waiting = new List<Cast>();

            // One ability of one card on its way.
            private class Cast
            {
                public Card Card;
                public bool Mine;
                public int Lane;
                public Creature Dead; // a "dies" trigger remembers what it was
                public Card Spell;    // a cast trigger: what was cast
                public Target? About; // "on enters / dies / attacks": who set it off, "it" in the text
                public int Price;     // life an activated ability costs
                public Ability Ability;
                public List<Ability> All;
            }

            private readonly IReadOnlyList<Card> _mineDeck, _hisDeck;
            private readonly Func<Card, IReadOnlyList<Ability>> _notes;
            private readonly Queue<Cast> _triggers = new Queue<Cast>();
            private const int MostPerTurn = 3; // plan section 3: ends any loop of triggers
            private readonly Dictionary<(bool, int, Ability), int> _fired = new Dictionary<(bool, int, Ability), int>(); // this turn
            private readonly Dictionary<Card, Ability[]> _tokenTexts = new Dictionary<Card, Ability[]>(); // every token made
            private readonly Card[] _lastToken = new Card[2];
            private readonly HashSet<(bool, int)> _prepared = new HashSet<(bool, int)>(); // once per card
            private readonly int[] _gained = new int[2]; // life gained since the round began
            private readonly int[] _casts = new int[2];  // cards cast so far
            private readonly Dictionary<(bool, int), Creature> _attached = new Dictionary<(bool, int), Creature>(); // by the equipment

            private bool Corrupted(bool mine) => (mine ? Round.AiPoison : Round.PlayerPoison) > 0; // house rule: 1 poison (author)

            private void Poison(bool mine, int poison)
            {
                if (mine) Round.PlayerPoison += poison; else Round.AiPoison += poison;
            }

            private bool Over => Round.Pending != null || Round.PlayerLost || Round.AiLost;

            private IReadOnlyList<Card> Deck(bool mine) => mine ? _mineDeck : _hisDeck;

            /// <summary>The creature of this card, if it still stands in its lane.</summary>
            private Creature Own(bool mine, int lane, Card card) =>
                lane < Side(mine).Length && Side(mine)[lane]?.Card == card ? Side(mine)[lane] : null;

            private void Queue(Card card, bool mine, int lane, Ability ability, Creature dead = null, Card spell = null,
                               Target? about = null) =>
                _triggers.Enqueue(new Cast { Card = card, Mine = mine, Lane = lane, Ability = ability, Dead = dead, Spell = spell,
                                             About = about, All = Read(card, _notes).ToList() });

            private readonly HashSet<(bool, int)> _fallen = new HashSet<(bool, int)>(); // deck creatures in the graveyard
            private readonly HashSet<(bool, int)> _raised = new HashSet<(bool, int)>(); // once a round, so no loop of dying
            private readonly HashSet<(bool, int)> _blinked = new HashSet<(bool, int)>(); // once a round, or two would loop
            private readonly HashSet<(bool, int)> _gone = new HashSet<(bool, int)>();   // destroyed non-creature permanents

            private bool Removed(bool mine, int lane) => _gone.Contains((mine, lane));

            // Own destroyed creatures that can come back: each to its own lane, so that has to be free.
            private List<Target> Graveyard(string selector, Cast cast, List<Target> it)
            {
                var deck = Deck(cast.Mine);
                var lanes = selector == "@self" ? new[] { cast.Lane }.Where(i => deck[i] == cast.Card)
                    : selector == "@it" ? it.Where(t => t.Mine == cast.Mine && t.Lane >= 0).Select(t => t.Lane)
                    : Enumerable.Range(0, deck.Count).Where(i =>
                    {
                        var dead = new Creature { Card = deck[i], BaseAttack = deck[i].Power ?? 0, BaseDefense = Defense(deck[i]) };
                        return selector.Split('#')[0].Split('.').Skip(1).Where(f => f != "gy")
                            .All(f => Passes(dead, f, cast.Mine, cast.Mine, deck[i] == cast.Card));
                    });
                return lanes.Where(i => _fallen.Contains((cast.Mine, i)) && !_raised.Contains((cast.Mine, i)) && Side(cast.Mine)[i] == null)
                    .Select(i => new Target(cast.Mine, i)).ToList();
            }

            // As many as the text allows, the strongest first; nobody is asked.
            private List<Target> Raise(string selector, Cast cast, List<Target> it)
            {
                var found = Graveyard(selector, cast, it).OrderByDescending(t => (Deck(t.Mine)[t.Lane].Power ?? 0) + Defense(Deck(t.Mine)[t.Lane]));
                return found.Take(Most(selector)).ToList();
            }

            private static int Most(string selector)
            {
                var count = selector.Split('#');
                if (count.Length == 1) return 1;
                return count[1] == "all" ? int.MaxValue : int.Parse(Regex.Matches(count[1], @"\d+").Cast<Match>().Last().Value);
            }

            // "Destroy target artifact": the opponent's permanents whose text does something here, then creatures of that
            // kind, the strongest first; nobody is asked. Destroying anything else would change nothing.
            private List<Target> Removal(string selector, Cast cast)
            {
                bool side = !cast.Mine;
                var nouns = Nouns(selector);
                var found = new List<(Target target, int worth)>();
                var deck = Deck(side);
                for (int lane = 0; lane < Math.Max(deck.Count, Side(side).Length); lane++)
                {
                    var creature = Side(side)[lane];
                    var card = creature?.Card;
                    if (card == null)
                    {
                        if (lane >= deck.Count || Fights(deck[lane]) || !Stays(deck[lane]) || Removed(side, lane) || !Works(deck[lane], _notes)) continue;
                        card = deck[lane];
                    }
                    var thing = creature ?? new Creature { Card = card };
                    bool kind = nouns.Any(n => n == "permanent" || card.FrontType.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0);
                    if (!kind || !selector.Split('#')[0].Split('.').Skip(1).All(f => Passes(thing, f, side, cast.Mine, card == cast.Card))) continue;
                    if (creature != null && creature.Has("Hexproof")) continue;
                    found.Add((new Target(side, lane), creature == null ? int.MaxValue : Worth(creature)));
                }
                return found.OrderByDescending(f => f.worth).Take(Most(selector)).Select(f => f.target).ToList();
            }

            private int Count(string selector, bool mine, Card source)
            {
                if (selector.StartsWith("counters(oil,")) // only ever "each oil counter on it"
                    return Mine.Concat(His).FirstOrDefault(c => c != null && c.Card == source)?.Oil ?? 0;
                var words = selector.Split('#')[0].Substring(1).Split('.');
                var nouns = Nouns(selector);
                bool graveyard = words.Contains("gy");
                int count = 0;
                foreach (bool side in new[] { true, false })
                {
                    var deck = Deck(side);
                    for (int lane = 0; lane < Math.Max(deck.Count, Side(side).Length); lane++)
                    {
                        Creature thing;
                        if (graveyard) thing = _fallen.Contains((side, lane)) ? new Creature { Card = deck[lane] } : null;
                        else thing = lane < Side(side).Length && Side(side)[lane] != null ? Side(side)[lane]
                            : lane < deck.Count && !Fights(deck[lane]) && Stays(deck[lane]) && !Removed(side, lane) ? new Creature { Card = deck[lane] }
                            : null;
                        if (thing == null) continue;
                        bool kind = nouns.Any(n => n == "card" || n == "permanent" || thing.Card.FrontType.IndexOf(n, StringComparison.OrdinalIgnoreCase) >= 0);
                        if (kind && words.Skip(1).Where(f => f != "gy").All(f => Passes(thing, f, side, mine, thing.Card == source))) count++;
                    }
                }
                return count;
            }

            private readonly HashSet<Creature> _attackers = new HashSet<Creature>();
            private readonly HashSet<(bool, int, Card)> _used = new HashSet<(bool, int, Card)>(); // activated, this round

            private readonly Dictionary<(bool, int), int> _chapter = new Dictionary<(bool, int), int>(); // sagas: the last one read

            // The next chapter of a saga; after its last one the saga is sacrificed. True = the round stops here.
            private bool Chapter(Card saga, bool mine, int lane)
            {
                var chapters = Read(saga, _notes).Where(a => a.Head == "chapter").ToList();
                if (chapters.Count == 0 || !Works(saga, _notes)) return false; // nothing to read here: it stays as printed
                _chapter.TryGetValue((mine, lane), out int read);
                int last = chapters.Max(a => a.Cost.Split(',').Max(int.Parse));
                if (read >= last) return false;
                _chapter[(mine, lane)] = ++read;
                foreach (var ability in TextOf(saga, _notes, a => a.Head == "chapter" && a.Cost.Split(',').Contains(read.ToString())))
                    Queue(saga, mine, lane, ability);
                if (Drain()) return true;
                if (read < last || Own(mine, lane, saga) == null) return false;
                var step = new CombatStep
                {
                    PlayerAttacks = mine,
                    Effect = new Effect
                    {
                        Source = saga, ByPlayer = mine, Lane = lane, Targets = new List<Target> { new Target(mine, lane) },
                        Step = new NoteStep { Verb = "sacrifice", Args = new[] { "@self" } }
                    }
                };
                Die(mine, lane, step);
                return Settle(step) || Drain();
            }

            // At the start of its owner's turn every saga on the table moves on.
            public bool Chapters(bool mine)
            {
                for (int lane = 0; lane < Deck(mine).Count; lane++)
                {
                    var card = Deck(mine)[lane];
                    if (!card.FrontType.Contains("Saga") || Removed(mine, lane) || Fights(card) && Own(mine, lane, card) == null) continue;
                    if (Chapter(card, mine, lane)) return true;
                }
                return false;
            }

            // Every card on the table uses one activated ability a round, on its owner's turn before the attack. One that
            // finds nothing to do is tried again next turn. True = the round stops here.
            // shortcut: of several abilities the first that does something is taken, ask the player once it matters.
            public bool Activate(bool mine)
            {
                foreach (var (lane, card) in Permanents(mine).ToList())
                {
                    if (_used.Contains((mine, lane, card))) continue;
                    if (Fights(card) && Side(mine)[lane]?.Card != card) continue; // fell to an ability before it
                    foreach (var (ability, price) in Activated(card, _notes, mine ? Round.PlayerLife : Round.AiLife))
                    {
                        int before = Round.Steps.Count, oil = OilCost(ability.Cost);
                        var payer = oil > 0 ? Side(mine)[lane] : null;
                        if (oil > 0 && (payer == null || payer.Oil < oil)) continue;
                        if (payer != null) payer.Oil -= oil;
                        Resolve(new Cast { Card = card, Mine = mine, Lane = lane, Ability = ability, Price = price, All = Read(card, _notes).ToList() });
                        if (Drain()) return true;
                        if (Round.Steps.Count == before) { if (payer != null) payer.Oil += oil; continue; }
                        _used.Add((mine, lane, card));
                        break;
                    }
                }
                return false;
            }

            // "once each turn", and never more than a few times a turn
            private bool Fire(bool mine, int lane, Ability ability)
            {
                _fired.TryGetValue((mine, lane, ability), out int times);
                if (times >= (ability.Once ? 1 : MostPerTurn)) return false;
                _fired[(mine, lane, ability)] = times + 1;
                return true;
            }

            public void NewTurn() => _fired.Clear();

            private bool _turn; // whose turn it is, for "during your turn"
            private bool _died; // a creature, this turn

            public void TurnOf(bool mine)
            {
                _turn = mine;
                _died = false;
                Refresh();
                Bury(Mine, true, new CombatStep()); // a bonus that ended may have been holding a creature up
                Bury(His, false, new CombatStep());
            }

            // Queues every "on <event>" of the table that the test accepts.
            private void Watch(string happening, Func<Ability, bool, int, Card, bool> accepts, Target? about)
            {
                foreach (bool mine in new[] { PlayerStarts, !PlayerStarts })
                    foreach (var (lane, card) in Permanents(mine))
                        foreach (var ability in TextOf(card, _notes, a => OnEvent(a) && a.Event == happening))
                            if (accepts(ability, mine, lane, card) && Fire(mine, lane, ability))
                                Queue(card, mine, lane, ability, about: about);
            }

            // Whether the card that entered or died is the one the watcher waits for.
            private bool IsSubject(string watched, Card subject, bool side, Creature creature, bool mine, int lane, Card watcher)
            {
                var words = watched.Split('#')[0].Substring(1).Split('.');
                bool Is(string type) => subject.FrontType.IndexOf(type, StringComparison.OrdinalIgnoreCase) >= 0;
                bool noun = words[0].Split('+').Any(n => n == "permanent"
                    || (n == "attached" ? creature != null && _attached.TryGetValue((mine, lane), out var host) && host == creature : Is(n)));
                return noun && words.Skip(1).All(word =>
                {
                    bool not = word.StartsWith("!");
                    var f = word.TrimStart('!');
                    var size = Regex.Match(f, @"^(power|toughness)(>=|<=)(\d+)$");
                    bool holds = f == "you" ? side == mine : f == "opp" ? side != mine : f == "other" ? subject != watcher
                        : f == "token" ? _tokenTexts.ContainsKey(subject)
                        : f.StartsWith("type=") ? Is(f.Substring(5))
                        : f.StartsWith("has=") ? creature?.Has(KeywordName(f.Substring(4))) ?? subject.Has(KeywordName(f.Substring(4)))
                        : size.Success ? creature != null
                            && (size.Groups[2].Value == ">=") == ((size.Groups[1].Value == "power" ? creature.Attack : creature.Defense)
                                                                  >= int.Parse(size.Groups[3].Value) + (size.Groups[2].Value == ">=" ? 0 : 1))
                        : Is(f); // legendary, land, creature
                    return holds != not;
                });
            }

            // A card or token came onto the table.
            private void Entered(Card subject, bool side, int lane)
            {
                var creature = lane < Side(side).Length && Side(side)[lane]?.Card == subject ? Side(side)[lane] : null;
                Watch("enters", (a, mine, at, watcher) => IsSubject(a.Watched, subject, side, creature, mine, at, watcher),
                      creature == null ? (Target?)null : new Target(side, lane));
            }

            private void GainLife(bool mine, int life)
            {
                if (mine) Round.PlayerLife += life; else Round.AiLife += life;
                if (life <= 0) return;
                _gained[mine ? 0 : 1] += life;
                Watch("gain", (a, watching, lane, card) => (a.Watched == "@you") == (watching == mine), null);
            }

            // "Prepared": the spell on the back face resolves, once per card.
            private void Prepare(Cast cast)
            {
                if (!_prepared.Add((cast.Mine, cast.Lane))) return;
                foreach (var spell in (_notes(cast.Card) ?? new Ability[0]).Where(a => a.Back && a.Head == "spell" && Usable(a)))
                    Queue(cast.Card, cast.Mine, cast.Lane, spell);
            }

            /// <summary>Resolves the waiting triggers one by one. True = the round stops here.</summary>
            public bool Drain()
            {
                while (!Over && _triggers.Count > 0) Resolve(_triggers.Dequeue());
                return Over;
            }

            // Destroyed or lethally hurt, not exiled.
            private void Die(bool mine, int lane, CombatStep step)
            {
                var creature = Side(mine)[lane];
                Side(mine)[lane] = null;
                step.Fallen.Add((mine, lane));
                _died = true;
                if (Deck(mine)[lane] == creature.Card) _fallen.Add((mine, lane));
                foreach (var ability in TextOf(creature.Card, _notes, OnDeath).Concat(creature.AllGiven.Where(OnDeath))) Queue(creature.Card, mine, lane, ability, creature);
                Watch("dies", (a, watching, at, watcher) => IsSubject(a.Watched, creature.Card, mine, creature, watching, at, watcher), null);
            }

            private void Bury(Creature[] side, bool mine, CombatStep step)
            {
                for (int i = 0; i < side.Length; i++)
                    if (side[i] != null && side[i].Falls) Die(mine, i, step);
            }

            // Every permanent watches, except the card being cast. True = the round stops here.
            private bool CastTriggers(Card spell, bool caster)
            {
                int number = ++_casts[caster ? 0 : 1];
                Prowess(spell, caster);
                foreach (bool mine in new[] { PlayerStarts, !PlayerStarts })
                    foreach (var (lane, card) in Permanents(mine))
                    {
                        if (card == spell) continue;
                        foreach (var ability in TextOf(card, _notes, OnCast))
                            if (Watches(ability.Watched, spell, mine == caster, number) && Fire(mine, lane, ability))
                                Queue(card, mine, lane, ability, spell: spell);
                    }
                return Drain();
            }

            // The aura goes on the best creature of the side it is meant for. True = the round stops here.
            private bool Enchant(Card aura, bool mine, int lane)
            {
                bool side = Harms(aura, _notes) ? !mine : mine;
                int at = Enumerable.Range(0, Side(side).Length)
                    .Where(i => Side(side)[i] != null && !(side != mine && Side(side)[i].Has("Hexproof")))
                    .OrderByDescending(i => Worth(Side(side)[i])).DefaultIfEmpty(-1).First();
                if (at < 0) return false;
                _attached[(mine, lane)] = Side(side)[at];
                var step = new CombatStep
                {
                    PlayerAttacks = mine,
                    Effect = new Effect
                    {
                        Source = aura, ByPlayer = mine, Lane = lane, Targets = new List<Target> { new Target(side, at) },
                        Step = new NoteStep { Verb = "attach", Args = new[] { "@self", "@it" } }
                    }
                };
                return Settle(step);
            }

            // Prowess: every noncreature spell of its side gives +1/+1 until end of turn.
            private void Prowess(Card spell, bool caster)
            {
                if (spell.FrontType.Contains("Creature")) return;
                foreach (var c in Side(caster))
                    if (c != null && c.Card != spell && c.Has("Prowess")) { c.TempAttack++; c.TempDefense++; }
            }

            private bool AttackTriggers(bool mine, List<int> attacking)
            {
                foreach (var (lane, card) in Permanents(mine))
                {
                    bool attacks = attacking.Contains(lane) && Own(mine, lane, card) != null;
                    foreach (var ability in TextOf(card, _notes, a => OnAnyAttack(a) || a.Head == "attacks" && attacks))
                        Queue(card, mine, lane, ability);
                    if (!_attached.TryGetValue((mine, lane), out var host)) continue;
                    int at = Array.IndexOf(Side(mine), host);
                    if (at < 0 || !attacking.Contains(at)) continue;
                    foreach (var ability in TextOf(card, _notes, a => OnEvent(a) && a.Event == "attacks"))
                        if (Fire(mine, lane, ability)) Queue(card, mine, lane, ability, about: new Target(mine, at));
                }
                foreach (int lane in attacking) // what was given to the attacker itself
                    foreach (var ability in Side(mine)[lane].AllGiven.Where(a => a.Head == "attacks").ToList())
                        Queue(Side(mine)[lane].Card, mine, lane, ability);
                return Drain();
            }

            // "At the beginning of your upkeep / combat / end step"; "each" also on the other side's turn. True = the round
            // stops here.
            public bool At(string moment, bool turnOfPlayer)
            {
                foreach (bool mine in new[] { turnOfPlayer, !turnOfPlayer })
                    foreach (var (lane, card) in Permanents(mine))
                        foreach (var ability in TextOf(card, _notes, a => a.Head == moment && (mine == turnOfPlayer || a.Each)))
                            Queue(card, mine, lane, ability);
                return Drain();
            }

            /// <summary>What can still decide a round: life, poison and what the creatures are for good.</summary>
            public (int, int, int, int, int) Standing() =>
                (Round.PlayerLife, Round.AiLife, Round.PlayerPoison, Round.AiPoison,
                 string.Join(",", Mine.Concat(His).Select(c => c == null ? "" : c.BaseAttack + "/" + c.BaseDefense)).GetHashCode());

            // Bonuses that last while their source does: permanent ones, enduring story, corrupted and equipment.
            private void Refresh()
            {
                foreach (var c in Mine.Concat(His))
                    if (c != null) { c.StaticAttack = c.StaticDefense = 0; c.StaticGranted = new HashSet<string>(); c.StaticGiven = new List<Ability>(); }
                foreach (bool mine in new[] { true, false })
                {
                    var deck = Deck(mine);
                    for (int lane = 0; lane < deck.Count; lane++)
                    {
                        var self = Own(mine, lane, deck[lane]);
                        if (Fights(deck[lane]) && self == null || Removed(mine, lane)) continue;
                        // equipment moves on, an aura stays with the creature it was cast on
                        var host = IsEquipment(deck[lane]) ? Host(mine, lane)
                            : _attached.TryGetValue((mine, lane), out var held) && (Mine.Contains(held) || His.Contains(held)) ? held : null;
                        foreach (var step in Read(deck[lane], _notes).Where(a => a.Head == "static").SelectMany(a => a.Steps))
                        {
                            if (!IsBonus(step)) continue;
                            if (!Holds(step.Condition, new Cast { Card = deck[lane], Mine = mine, Lane = lane }, new List<Target>())) continue;
                            var targets = step.Args[1] == "@self" ? new[] { self } : step.Args[1] == "@attached" ? new[] { host }
                                : step.Args[1].EndsWith("#all") && SelectorSupported(step.Args[1])
                                    ? Find(step.Args[1], new Cast { Card = deck[lane], Mine = mine, Lane = lane }, new List<Target>(), out _)
                                        .Where(t => t.Lane >= 0).Select(At).ToArray()
                                    : new Creature[0];
                            foreach (var c in targets)
                            {
                                if (c == null) continue;
                                if (step.Verb == "forbid") c.StaticGranted.Add(Flag(step.Args[0]));
                                else if (step.Given != null) c.StaticGiven.Add(step.Given);
                                else if (step.Verb == "grant") foreach (var k in step.Args[0].Split(',')) c.StaticGranted.Add(KeywordName(k));
                                else
                                {
                                    var bonus = Bonus(step.Args[0]);
                                    int times = step.Each == null ? 1 : Count(step.Each, mine, deck[lane]);
                                    c.StaticAttack += times * bonus[0];
                                    c.StaticDefense += times * bonus[1];
                                }
                            }
                        }
                    }
                }
            }

            // Equipment sits on the best own creature and moves on when that one falls (plan section 3).
            private Creature Host(bool mine, int lane)
            {
                if (_attached.TryGetValue((mine, lane), out var host) && Side(mine).Contains(host)) return host;
                host = Side(mine).Where(c => c != null).OrderByDescending(Worth).FirstOrDefault();
                if (host != null) _attached[(mine, lane)] = host;
                return host;
            }

            private static int[] Bonus(string text) =>
                text.Split('/').Select(v => (v[0] == '-' ? -1 : 1) * (v.Substring(1) == "X" ? X : int.Parse(v.Substring(1)))).ToArray();

            // Recruit, amass and token. A token takes the first lane without an own creature; with no lane free it becomes
            // a +1/+1 counter on the last token made, otherwise on the best own creature (plan section 3).
            private Target Put(Card token, Ability text, bool mine, int counters, CombatStep record)
            {
                var side = Side(mine);
                int free = Array.IndexOf(side, null);
                if (free < 0) return Grow(mine, counters, side.Select(c => c.Card).ToList().IndexOf(_lastToken[mine ? 0 : 1]));
                _tokenTexts[token] = text == null ? new Ability[0] : new[] { text };
                _lastToken[mine ? 0 : 1] = token;
                side[free] = new Creature { Card = token, BaseAttack = token.Power ?? 0, BaseDefense = token.Toughness ?? 0 };
                record.Token = (mine, free, token);
                Entered(token, mine, free);
                return new Target(mine, free);
            }

            private Target Grow(bool mine, int counters, int lane)
            {
                var side = Side(mine);
                if (lane < 0) lane = Enumerable.Range(0, side.Length).OrderByDescending(i => Worth(side[i])).First();
                AddCounters(side[lane], counters);
                return new Target(mine, lane);
            }

            private static void AddCounters(Creature c, int n)
            {
                c.BaseAttack += n;
                c.BaseDefense += n;
                c.Counters += n;
            }

            private Card Token(Card source, string name, string typeLine, int power, int toughness, string colors = "", string keywords = "") =>
                new Card("token-" + (_tokenTexts.Count + 1), name, source.SetCode, source.SetName, Rarity.Common, typeLine, "",
                         power, toughness, colors, keywords);

            private Target Reinforce(Cast cast, NoteStep step, int amount, CombatStep record)
            {
                if (step.Verb == "recruit")
                    return Put(Token(cast.Card, "Human Soldier", "Token Creature — Human Soldier", 1, 1), null, cast.Mine, 1, record);
                if (step.Verb == "amass")
                {
                    int army = Array.FindIndex(Side(cast.Mine), c => c != null && c.Card.TypeLine.Contains("Army"));
                    if (army >= 0) return Grow(cast.Mine, amount, army);
                    // the Army comes with its counters, so it is made with them as its size
                    var kind = step.Args[0].TrimEnd('s'); // "Zombies" -> "Zombie Army"
                    var target = Put(Token(cast.Card, kind + " Army", "Token Creature — " + kind + " Army", amount, amount), null, cast.Mine, amount, record);
                    if (record.Token != null) At(target).Counters = amount;
                    return target;
                }

                // token N P/T COLOR Types ["Name"] [with=kw,kw] [{ability}]
                var size = step.Args[1].Split('/').Select(v => v == "X" ? X : int.Parse(v)).ToArray();
                var types = step.Args[3].Split(',');
                bool IsCardType(string t) => t == "Legendary" || t == "Artifact" || t == "Land";
                var subtypes = string.Join(" ", types.Where(t => !IsCardType(t)));
                var quoted = step.Args.FirstOrDefault(a => a.StartsWith("\""));
                var with = step.Args.FirstOrDefault(a => a.StartsWith("with="));
                var made = Token(cast.Card, quoted?.Trim('"') ?? subtypes,
                    "Token " + string.Join("", types.Where(IsCardType).Select(t => t + " ")) + "Creature — " + subtypes,
                    size[0], size[1], step.Args[2] == "colorless" ? "" : step.Args[2],
                    with == null ? "" : string.Join(",", with.Substring(5).Split(',').Select(KeywordName)));
                return Put(made, step.Given, cast.Mine, 1, record);
            }

            // Deck cards that stay on the table (with creatures only while they stand), and the tokens.
            private IEnumerable<(int lane, Card card)> Permanents(bool mine)
            {
                var deck = Deck(mine);
                for (int lane = 0; lane < deck.Count; lane++)
                {
                    if (Stays(deck[lane]) && !Removed(mine, lane) && (!Fights(deck[lane]) || Own(mine, lane, deck[lane]) != null)) yield return (lane, deck[lane]);
                    var there = Side(mine)[lane]?.Card;
                    if (there != null && _tokenTexts.ContainsKey(there)) yield return (lane, there);
                }
            }

            /// <summary>The starting side's lanes first, then the other side's. True = the round stops here.</summary>
            public bool Open(IReadOnlyList<Card> player, IReadOnlyList<Card> ai, bool playerStarts, Func<Card, IReadOnlyList<Ability>> notes)
            {
                foreach (bool mine in new[] { playerStarts, !playerStarts })
                {
                    var deck = mine ? player : ai;
                    for (int lane = 0; lane < deck.Count; lane++)
                    {
                        var all = Read(deck[lane], notes).ToList();
                        bool dead = Fights(deck[lane]) && Own(mine, lane, deck[lane]) == null;
                        if (!dead && !deck[lane].IsLand && CastTriggers(deck[lane], mine)) return true;
                        if (IsAura(deck[lane]) && Works(deck[lane], notes) && Enchant(deck[lane], mine, lane)) return true;
                        if (Stays(deck[lane]) && !dead)
                        {
                            Entered(deck[lane], mine, lane); // lands too: they enter at their lane's turn
                            if (Drain()) return true;
                        }
                        if (deck[lane].FrontType.Contains("Saga") && !dead && Chapter(deck[lane], mine, lane)) return true;
                        foreach (var ability in TextOf(deck[lane], notes, a => OnEnter(a) && (a.Head != "etb+dies" || Fights(deck[lane]))))
                        {
                            if (Fights(deck[lane]) && Own(mine, lane, deck[lane]) == null) continue; // already dead
                            var cast = new Cast { Card = deck[lane], Mine = mine, Lane = lane, Ability = ability, All = all };
                            Resolve(cast);
                            // Flashback: once more at the start of the owner's first turn (author, 2026-12-30).
                            if (ability.Head == "spell" && deck[lane].Has("Flashback")) _waiting.Add(cast);
                            if (Drain()) return true;
                        }
                    }
                }
                // a 0/0 that got nothing leaves quietly, as it did before card texts
                Bury(Mine, true, new CombatStep());
                Bury(His, false, new CombatStep());
                return Drain();
            }

            /// <summary>Spells that had no target try again at the start of their owner's turn.</summary>
            public bool Retry(bool mine)
            {
                foreach (var cast in _waiting.Where(c => c.Mine == mine).ToList())
                {
                    _waiting.Remove(cast);
                    Resolve(cast);
                    if (Drain()) return true;
                }
                return false;
            }

            // From the second turn on: "until end of turn" from the opening has then lasted through both first turns.
            // shortcut: what a trigger of the very first turn gives also lasts through the second one.
            public bool EndOfTurn()
            {
                foreach (var c in Mine.Concat(His))
                    if (c != null) { c.TempAttack = c.TempDefense = 0; c.TempGranted.Clear(); c.TempGiven.Clear(); }
                Bury(Mine, true, new CombatStep());
                Bury(His, false, new CombatStep());
                return Drain();
            }

            // False = stop: the player has to answer first.
            private bool Ask(Cast cast, Choice choice, out int answer)
            {
                var given = cast.Mine && Choose != null ? Choose(choice) : null;
                answer = given ?? 0;
                if (cast.Mine && Choose != null && given == null) { Round.Pending = choice; return false; }
                return true;
            }

            // The steps of the ability, with the chosen modes in place of "choose". Null = stop or wait.
            private List<NoteStep> Steps(Cast cast)
            {
                var steps = new List<NoteStep>();
                foreach (var step in cast.Ability.Steps)
                {
                    if (step.Verb != "choose") { steps.Add(step); continue; }
                    var open = Enumerable.Range(0, cast.Ability.Modes.Count)
                        .Where(i => Playable(cast.Ability.Modes[i]) && HasTarget(cast, cast.Ability.Modes[i])).ToList();
                    if (open.Count == 0 && cast.Ability.Head == "spell") { _waiting.Add(cast); return null; }
                    // Tiered: always the highest tier (author, 2026-12-29).
                    bool tiered = cast.All.Any(a => a.Head == "kw" && a.Cost.Contains("tiered"));
                    if (tiered && open.Count > 0) open = new List<int> { open[open.Count - 1] };
                    var chosen = new List<int>();
                    for (int n = 0; n < int.Parse(step.Args[0].TrimEnd('+')) && open.Count > 0; n++)
                    {
                        int pick = 0;
                        var choice = new Choice
                        {
                            Source = cast.Card, Lane = cast.Lane, Step = step, ModeNumbers = open.ToList(),
                            Modes = open.Select(i => cast.Ability.Modes[i]).ToList()
                        };
                        // shortcut: the AI takes the first playable mode, rank them when it plays badly.
                        if (!tiered && !Ask(cast, choice, out pick)) return null;
                        chosen.Add(open[pick]);
                        open.RemoveAt(pick);
                    }
                    foreach (var i in chosen.OrderBy(i => i)) steps.AddRange(cast.Ability.Modes[i].Steps);
                }
                return steps;
            }

            private bool HasTarget(Cast cast, Ability mode)
            {
                var step = mode.Steps.First(Standalone);
                if (Aimless(step)) return true;
                var selector = step.Args[step.Verb == "fight" ? 0 : step.Args.Length - 1];
                if (step.Verb == "raise") return Raise(selector, cast, new List<Target>()).Count > 0;
                if ((step.Verb == "destroy" || step.Verb == "exile") && RemovesPermanent(selector)) return Removal(selector, cast).Count > 0;
                return Find(selector, cast, new List<Target>(), out bool pick).Count > 0 || !pick;
            }

            private void Resolve(Cast cast)
            {
                var steps = Steps(cast);
                if (steps == null) return;
                var cost = cast.All.FirstOrDefault(a => a.Head == "cost");
                int paid = 0;
                if (cost != null && !Payable(cost.Cost, cast.Mine ? Round.PlayerLife : Round.AiLife, out paid)) return;
                paid += cast.Price;

                var it = new List<Target>();
                if (cast.About is Target about) it.Add(about);
                bool first = true, happened = false;
                for (int i = 0; i < steps.Count; i++)
                {
                    var step = steps[i];
                    bool before = happened;
                    happened = false;
                    if (!Supported(step) || IsEntering(cast.Ability, step) || step.Then && !before) continue;
                    if (!Holds(step.Condition, cast, it)) { happened = before && step.Instead; continue; }
                    var next = i + 1 < steps.Count ? steps[i + 1] : null;
                    if (next != null && next.Instead && Supported(next) && Holds(next.Condition, cast, it)) { happened = before; continue; }

                    if (step.Verb == "prepare")
                    {
                        Prepare(cast);
                        continue;
                    }
                    // Mobilize, house rule: the warriors have no lane to attack in, so they hit the opponent directly (author,
                    // 2026-12-30). shortcut: a creature that stays at home for lack of a good attack does not mobilize.
                    if (step.Verb == "mobilize")
                    {
                        int warriors = Value(step.Args[0], cast, it);
                        if (warriors <= 0) continue;
                        first = false;
                        happened = true;
                        it = new List<Target> { new Target(!cast.Mine, -1) };
                        if (cast.Mine) Round.AiLife -= warriors; else Round.PlayerLife -= warriors;
                        var rush = new CombatStep
                        {
                            PlayerAttacks = cast.Mine,
                            Effect = new Effect { Source = cast.Card, ByPlayer = cast.Mine, Lane = cast.Lane, Step = step, Amount = warriors, Targets = it }
                        };
                        if (Settle(rush)) return;
                        continue;
                    }
                    if (step.Verb == "attach") // For Mirrodin!: onto the token just made
                    {
                        if (it.Count > 0 && it[0].Lane >= 0 && At(it[0]) != null) _attached[(cast.Mine, cast.Lane)] = At(it[0]);
                        happened = true;
                        var put = new CombatStep
                        {
                            PlayerAttacks = cast.Mine,
                            Effect = new Effect { Source = cast.Card, ByPlayer = cast.Mine, Lane = cast.Lane, Step = step, Targets = it }
                        };
                        if (Settle(put)) return;
                        continue;
                    }
                    if (step.Verb == "proliferate")
                    {
                        // one more counter wherever its owner would want one (the only sensible choice, so nobody is asked)
                        var chosen = new[] { cast.Mine, !cast.Mine }
                            .SelectMany(side => Enumerable.Range(0, Side(side).Length).Select(i => new Target(side, i)))
                            .Where(t => At(t) != null && (t.Mine == cast.Mine ? At(t).Counters > 0 : At(t).Counters < 0)).ToList();
                        if ((cast.Mine ? Round.AiPoison : Round.PlayerPoison) > 0) chosen.Add(new Target(!cast.Mine, -1));
                        if (chosen.Count == 0) continue;
                        if (first && paid > 0) { if (cast.Mine) Round.PlayerLife -= paid; else Round.AiLife -= paid; }
                        first = false;
                        happened = true;
                        it = chosen;
                        foreach (var t in chosen)
                            if (t.Lane < 0) Poison(t.Mine, 1); else AddCounters(At(t), Math.Sign(At(t).Counters));
                        var spread = new CombatStep
                        {
                            PlayerAttacks = cast.Mine,
                            Effect = new Effect { Source = cast.Card, ByPlayer = cast.Mine, Lane = cast.Lane, Step = step, Amount = 1, Targets = chosen }
                        };
                        if (Settle(spread)) return;
                        continue;
                    }
                    if (IsFood(step))
                    {
                        int life = FoodLife * Value(step.Args[0], cast, it);
                        if (life <= 0) continue;
                        if (first && paid > 0) { if (cast.Mine) Round.PlayerLife -= paid; else Round.AiLife -= paid; }
                        first = false;
                        happened = true;
                        GainLife(cast.Mine, life);
                        var eaten = new CombatStep { PlayerAttacks = cast.Mine };
                        eaten.Effect = new Effect { Source = cast.Card, ByPlayer = cast.Mine, Lane = cast.Lane, Amount = life,
                                                    Step = new NoteStep { Verb = "gain", Args = new[] { life.ToString(), "@you" } },
                                                    Targets = new List<Target> { new Target(cast.Mine, -1) } };
                        if (Settle(eaten)) return;
                        continue;
                    }
                    if (Makes(step))
                    {
                        // recruit: one soldier; amass N: one Army of size N; token N: N tokens, one after the other
                        int size = step.Verb == "recruit" ? 1 : Value(step.Args[step.Verb == "amass" ? 1 : 0], cast, it);
                        if (size <= 0) continue;
                        if (first && paid > 0) { if (cast.Mine) Round.PlayerLife -= paid; else Round.AiLife -= paid; }
                        first = false;
                        happened = true;
                        var into = new List<Target>();
                        for (int n = step.Verb == "token" ? size : 1; n > 0; n--)
                        {
                            var made = new CombatStep { PlayerAttacks = cast.Mine };
                            var target = Reinforce(cast, step, size, made);
                            into.Add(target);
                            made.Effect = new Effect { Source = cast.Card, ByPlayer = cast.Mine, Lane = cast.Lane, Step = step,
                                                       Amount = step.Verb == "amass" ? size : 1, Targets = new List<Target> { target } };
                            if (Settle(made)) return;
                        }
                        it = into.Distinct().ToList();
                        continue;
                    }

                    int amount = step.Each != null ? Count(step.Each, cast.Mine, cast.Card)
                        : AmountOf(step) == null ? 0 : Value(AmountOf(step), cast, it);
                    bool fight = step.Verb == "fight";
                    bool harm = Harmful.Contains(step.Verb) || step.Args[0].StartsWith("-")
                                || step.Verb == "put" && step.Args[0] == "stun" || step.Verb == "base" && step.Args[0].Split('/').Sum(int.Parse) <= 2
                                || step.Verb == "forbid" && (step.Args[0] == "attack" || step.Args[0] == "block");
                    var selector = step.Args[fight ? 0 : step.Args.Length - 1];
                    var targets = step.Verb == "raise" ? Raise(selector, cast, it)
                        : (step.Verb == "destroy" || step.Verb == "exile") && RemovesPermanent(selector) ? Removal(selector, cast)
                        : Pick(cast, step, selector, it, amount, harm);
                    if (targets != null && targets.Count > 0 && fight)
                    {
                        var other = Pick(cast, step, step.Args[1], targets, amount, true);
                        targets = other == null ? null : other.Count == 0 ? other : new List<Target> { targets[0], other[0] };
                    }
                    if (targets == null) return; // the player has to choose
                    if (fight && targets.Any(t => t.Lane < 0)) continue; // only creatures can fight
                    if (targets.Count == 0)
                    {
                        if (OnIt(step)) continue; // its step was not played
                        // nothing to aim at: a spell waits for its owner's next turn, anything else fizzles
                        if (first && !step.Args[step.Args.Length - 1].Contains("#"))
                        {
                            if (cast.Ability.Head == "spell") _waiting.Add(cast);
                            return;
                        }
                        continue;
                    }
                    if (first && paid > 0) { if (cast.Mine) Round.PlayerLife -= paid; else Round.AiLife -= paid; }
                    first = false;
                    happened = true;
                    // "you gain 3 life, it fights": a player as a target does not become "it" in place of a creature
                    if (targets.Any(t => t.Lane >= 0) || it.All(t => t.Lane < 0)) it = targets;
                    var record = new CombatStep
                    {
                        PlayerAttacks = cast.Mine,
                        Effect = new Effect { Source = cast.Card, ByPlayer = cast.Mine, Lane = cast.Lane, Step = step, Amount = amount, Targets = targets }
                    };
                    Apply(step, amount, targets, record);
                    if (Settle(record)) return;
                }
            }

            // The targets of one selector, after asking where one has to be picked. Null = stop.
            private List<Target> Pick(Cast cast, NoteStep step, string selector, List<Target> it, int amount, bool harm)
            {
                var targets = Find(selector, cast, it, out bool pick);
                // bouncing an own creature would only lose it, there is no hand to cast it from again
                if (step.Verb == "bounce") targets.RemoveAll(t => t.Mine == cast.Mine);
                if (!pick || targets.Count == 0) return targets;
                var count = selector.Split('#');
                int most = count.Length == 1 ? 1 : int.Parse(Regex.Matches(count[1], @"\d+").Cast<Match>().Last().Value);
                // a sacrifice is the victim's choice: the weakest go
                if (step.Verb == "sacrifice") return targets.OrderBy(t => Worth(At(t))).Take(most).ToList();
                // several targets: only the side the text is meant for, nobody has to hit their own
                if (count.Length > 1) targets = targets.Where(t => t.Mine == (harm ? !cast.Mine : cast.Mine)).ToList();

                var chosen = new List<Target>();
                while (chosen.Count < most && targets.Count > 0)
                {
                    int answer = 0;
                    var choice = new Choice { Source = cast.Card, Lane = cast.Lane, Step = step, Amount = amount, Options = targets.ToList() };
                    if (cast.Mine && Choose != null) { if (!Ask(cast, choice, out answer)) return null; }
                    else answer = targets.IndexOf(AiPick(step.Verb, amount, cast.Mine, cast.Lane, targets, harm));
                    chosen.Add(targets[answer]);
                    targets.RemoveAt(answer);
                }
                return chosen;
            }

            private bool Holds(string condition, Cast cast, List<Target> it)
            {
                if (condition == null) return true;
                bool not = condition.StartsWith("!");
                var c = condition.TrimStart('!');
                if (c == "kicked" || c == "was-cast") return !not; // costs are paid, cards are cast
                if (c == "your-turn") return (cast.Mine == _turn) != not;
                if (c == "story") return HasStory(Deck(cast.Mine)) != not;
                if (c == "corrupted") return Corrupted(cast.Mine) != not;
                if (c == "died") return _died != not; // a creature died this turn
                if (c == "increment")
                {
                    var self = Own(cast.Mine, cast.Lane, cast.Card);
                    int spent = cast.Spell?.ManaValue ?? 0;
                    return (self != null && (spent > self.Attack || spent > self.Defense)) != not;
                }
                var m = Comparison.Match(c);
                int left = Value(m.Groups[1].Value, cast, it), right = Value(m.Groups[3].Value, cast, it);
                bool holds = m.Groups[2].Value == ">=" ? left >= right : m.Groups[2].Value == "<=" ? left <= right : left == right;
                return holds != not;
            }

            private int Value(string amount, Cast cast, List<Target> it)
            {
                if (amount == "X") return X;
                if (amount == "half-start") return Life / 2;
                if (amount == "spent") return cast.Spell?.ManaValue ?? 0; // house rule: the mana value (author, 2026-12-30)
                if (amount == "life-gained") return _gained[cast.Mine ? 0 : 1];
                if (int.TryParse(amount, out int number)) return number;
                int open = amount.IndexOf('(');
                string name = amount.Substring(0, open), selector = amount.Substring(open + 1, amount.Length - open - 2);
                if (name == "count") return Count(selector, cast.Mine, cast.Card);
                if (name == "counters")
                {
                    var on = Find(selector.Substring(selector.IndexOf(',') + 1), cast, it, out _).Where(t => t.Lane >= 0).ToList();
                    return on.Count == 0 ? 0 : selector.StartsWith("oil,") ? At(on[0]).Oil : Math.Max(0, At(on[0]).Counters);
                }
                if (name == "life") return (selector == "@you") == cast.Mine ? Round.PlayerLife : Round.AiLife;
                if (selector == "@self" && cast.Dead != null) return name == "power" ? cast.Dead.Attack : cast.Dead.Defense;
                var found = Find(selector, cast, it, out _).Where(t => t.Lane >= 0).ToList();
                if (found.Count == 0) return 0;
                return name == "power" ? At(found[0]).Attack : At(found[0]).Defense;
            }

            private Creature At(Target t) => Side(t.Mine)[t.Lane];

            // pick = the owner of the effect chooses one of the returned targets
            private List<Target> Find(string selector, Cast cast, List<Target> it, out bool pick)
            {
                bool mine = cast.Mine;
                int lane = cast.Lane;
                var parts = selector.Split('#');
                var words = parts[0].Substring(1).Split('.');
                var nouns = words[0].Split('+');
                pick = false;
                if (nouns[0] == "you") return new List<Target> { new Target(mine, -1) };
                if (nouns[0] == "opp") return new List<Target> { new Target(!mine, -1) };
                if (nouns[0] == "it") return it.Where(t => t.Lane < 0 || At(t) != null).ToList();
                if (nouns[0] == "attached")
                {
                    if (!_attached.TryGetValue((mine, lane), out var held)) return new List<Target>();
                    foreach (bool side in new[] { true, false })
                        if (Array.IndexOf(Side(side), held) >= 0) return new List<Target> { new Target(side, Array.IndexOf(Side(side), held)) };
                    return new List<Target>();
                }
                if (nouns[0] == "self")
                    return Own(mine, lane, cast.Card) != null ? new List<Target> { new Target(mine, lane) } : new List<Target>();

                var found = new List<Target>();
                foreach (bool side in new[] { !mine, mine })
                {
                    if (nouns.Contains("creature") || nouns.Contains("permanent") || nouns.Contains("any"))
                        for (int i = 0; i < Side(side).Length; i++)
                        {
                            var c = Side(side)[i];
                            if (c != null && words.Skip(1).All(f => Passes(c, f, side, mine, c.Card == cast.Card))
                                && !(side != mine && (parts.Length == 1 || parts[1] != "all") && c.Has("Hexproof")))
                                found.Add(new Target(side, i));
                        }
                    if (nouns.Contains("any") || nouns.Contains("player")) found.Add(new Target(side, -1));
                }
                pick = parts.Length == 1 || parts[1] != "all";
                return found;
            }

            private bool Passes(Creature c, string filter, bool side, bool mine, bool isSource)
            {
                if (filter.StartsWith("!")) return !Passes(c, filter.Substring(1), side, mine, isSource);
                var card = c.Card;
                if (filter == "you") return side == mine;
                if (filter == "opp") return side != mine;
                if (filter == "other") return !isSource;
                if (filter == "toxic") return c.Toxic > 0;
                if (filter == "token") return _tokenTexts.ContainsKey(card);
                if (filter == "legendary" || filter == "artifact" || filter == "enchantment" || filter == "creature" || filter == "land") return card.FrontType.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
                if (filter == "attacking") return _attackers.Contains(c);
                if (filter == "tapped") return c.Has(Tapped);
                if (filter == "damaged") return c.Damage > 0;
                if (filter == "countered") return c.Counters > 0; // at least one +1/+1 counter
                var rest = filter.Substring(filter.IndexOf('=') + 1);
                if (filter.StartsWith("has=")) return c.Has(KeywordName(rest));
                if (filter.StartsWith("type=")) return card.FrontType.IndexOf(rest, StringComparison.OrdinalIgnoreCase) >= 0;
                if (filter.StartsWith("color=")) return rest.Split('|').Any(card.Colors.Contains);
                int value = filter.StartsWith("power") ? c.Attack : filter.StartsWith("mv") ? card.ManaValue : c.Defense;
                int limit = rest == "X" ? X : int.TryParse(rest, out var n) ? n : 0;
                return filter.Contains(">=") ? value >= limit : value <= limit;
            }

            private void Apply(NoteStep step, int amount, List<Target> targets, CombatStep record)
            {
                if (step.Verb == "fight")
                {
                    Creature one = At(targets[0]), two = At(targets[1]);
                    one.Damage += two.Attack; one.Poisoned |= two.Has("Deathtouch") && two.Attack > 0;
                    two.Damage += one.Attack; two.Poisoned |= one.Has("Deathtouch") && one.Attack > 0;
                    return;
                }
                if (step.Verb == "copy") // a token with what is printed on the creature, on the caster's side
                {
                    foreach (var t in targets)
                    {
                        var card = t.Lane < 0 ? null : Side(t.Mine)[t.Lane]?.Card;
                        if (card == null) continue;
                        Put(Token(card, card.Name, "Token " + card.TypeLine, card.Power ?? 0, Defense(card), card.Colors, string.Join(",", card.Keywords)),
                            null, record.PlayerAttacks, 1, record);
                    }
                    return;
                }
                if (step.Verb == "blink") // out and straight back: fresh, and it "enters" again
                {
                    foreach (var t in targets)
                    {
                        var card = t.Lane < 0 ? null : Side(t.Mine)[t.Lane]?.Card;
                        if (card == null || !_blinked.Add((t.Mine, t.Lane))) continue;
                        Side(t.Mine)[t.Lane] = null;
                        if (_tokenTexts.ContainsKey(card)) { record.Fallen.Add((t.Mine, t.Lane)); continue; } // a token is gone
                        Side(t.Mine)[t.Lane] = Enter(card, Deck(t.Mine), _notes);
                        record.Raised.Add((t.Mine, t.Lane, card));
                        Entered(card, t.Mine, t.Lane);
                        foreach (var ability in TextOf(card, _notes, a => a.Head == "etb" || a.Head == "etb+dies"))
                            Queue(card, t.Mine, t.Lane, ability);
                    }
                    return;
                }
                if (step.Verb == "raise")
                {
                    foreach (var t in targets)
                    {
                        _raised.Add((t.Mine, t.Lane));
                        _fallen.Remove((t.Mine, t.Lane));
                        var card = Deck(t.Mine)[t.Lane];
                        Side(t.Mine)[t.Lane] = Enter(card, Deck(t.Mine), _notes);
                        record.Raised.Add((t.Mine, t.Lane, card));
                        Entered(card, t.Mine, t.Lane);
                    }
                    return;
                }
                foreach (var t in targets)
                {
                    bool temp = step.Duration == "eot";
                    if (t.Lane < 0)
                    {
                        if (step.Verb == "put") { if (step.Args[0] == "poison") Poison(t.Mine, amount); continue; }
                        int life = step.Verb == "gain" ? amount : step.Verb == "lose" || step.Verb == "damage" ? -amount : 0;
                        GainLife(t.Mine, life);
                        continue;
                    }
                    var c = At(t);
                    if (c == null) // a non-creature permanent, only destroyed or exiled
                    {
                        _gone.Add((t.Mine, t.Lane));
                        record.Fallen.Add((t.Mine, t.Lane));
                        continue;
                    }
                    if (step.Verb == "put" && step.Args[0] == "poison") continue;
                    if (step.Verb == "damage") c.Damage += amount;
                    else if (step.Verb == "destroy" && !c.Has("Indestructible")) Die(t.Mine, t.Lane, record);
                    else if (step.Verb == "sacrifice") Die(t.Mine, t.Lane, record);
                    else if (step.Verb == "tap") foreach (var flag in new[] { Tapped, NoAttack, NoBlock }) c.TempGranted.Add(flag);
                    else if (step.Verb == "forbid") (temp ? c.TempGranted : c.Granted).Add(Flag(step.Args[0]));
                    else if (step.Verb == "exile" || step.Verb == "bounce") // without a hand a returned creature is gone too
                    {
                        Side(t.Mine)[t.Lane] = null;
                        record.Fallen.Add((t.Mine, t.Lane));
                    }
                    else if (step.Verb == "pt")
                    {
                        var bonus = Bonus(step.Args[0]);
                        if (step.Each != null) bonus = new[] { bonus[0] * amount, bonus[1] * amount };
                        if (temp) { c.TempAttack += bonus[0]; c.TempDefense += bonus[1]; }
                        else { c.BaseAttack += bonus[0]; c.BaseDefense += bonus[1]; }
                    }
                    else if (step.Verb == "put" && step.Args[0] == "stun") // like tapped: out until the turn ends
                        foreach (var flag in new[] { Tapped, NoAttack, NoBlock }) c.TempGranted.Add(flag);
                    else if (step.Verb == "base")
                    {
                        var size = step.Args[0].Split('/').Select(int.Parse).ToArray();
                        int attack = size[0] - c.BaseAttack, defense = size[1] - c.BaseDefense;
                        if (temp) { c.TempAttack += attack; c.TempDefense += defense; }
                        else { c.BaseAttack += attack; c.BaseDefense += defense; }
                    }
                    else if (step.Verb == "mult")
                    {
                        int times = int.Parse(step.Args[0]) - 1, attack = times * c.Attack, defense = step.Args[1] == "pt" ? times * c.Defense : 0;
                        if (temp) { c.TempAttack += attack; c.TempDefense += defense; }
                        else { c.BaseAttack += attack; c.BaseDefense += defense; }
                    }
                    else if (step.Verb == "remove") c.Oil = Math.Max(0, c.Oil - amount);
                    else if (step.Verb == "put" && step.Args[0] == "oil") c.Oil += amount;
                    else if (step.Verb == "put")
                    {
                        AddCounters(c, step.Args[0] == "+1/+1" ? amount : -amount);
                    }
                    else if (step.Given != null && step.Verb == "grant") (temp ? c.TempGiven : c.Given).Add(step.Given);
                    else if (step.Verb == "grant")
                        foreach (var k in step.Args[0].Split(',')) (temp ? c.TempGranted : c.Granted).Add(KeywordName(k));
                }
            }

            // Plan section 3: value = attack + defense left + 2 x keywords; ties: same lane, then left.
            private int Worth(Creature c) => c.Attack + c.Defense - c.Damage + 2 * Valued.Count(c.Has);

            private static readonly string[] Valued =
                { "Flying", "Menace", "Trample", "First strike", "Double strike", "Deathtouch", "Lifelink", "Indestructible" };

            private Target AiPick(string verb, int amount, bool mine, int lane, List<Target> options, bool harm)
            {
                var creatures = options.Where(t => t.Lane >= 0 && t.Mine == (harm ? !mine : mine))
                    .OrderByDescending(t => harm || (!At(t).Has("Defender") && At(t).Attack > 0))
                    .ThenByDescending(t => Worth(At(t))).ThenBy(t => t.Lane == lane ? -1 : t.Lane).ToList();
                var players = options.Where(t => t.Lane < 0 && t.Mine == (harm ? !mine : mine)).ToList();
                if (verb == "damage")
                {
                    int life = mine ? Round.AiLife : Round.PlayerLife;
                    if (players.Count > 0 && amount >= life) return players[0];
                    var felled = creatures.Where(t => !At(t).Has("Indestructible") && At(t).Defense - At(t).Damage <= amount).ToList();
                    if (felled.Count > 0) return felled[0];
                    if (players.Count > 0) return players[0];
                }
                return creatures.Count > 0 ? creatures[0] : players.Count > 0 ? players[0] : options[0];
            }
        }
    }
}
