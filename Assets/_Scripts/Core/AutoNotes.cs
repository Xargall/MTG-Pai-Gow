using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace MtgPaiGow.Core
{
    /// <summary>
    /// Turns the common sentences of a card's printed text into our notation, for sets nobody has translated by hand.
    /// A paragraph is taken only when every sentence of it is understood: half a text would often make a card too strong.
    /// Usage: <c>var abilities = parser.Parse(AutoNotes.File(card))[card.SetCode + "|" + card.Name];</c>
    /// </summary>
    public static class AutoNotes
    {
        /// <summary>The card as one entry of a card-notes file; lines it cannot translate are left out.</summary>
        public static string File(Card card) => $"[{card.SetCode}] {card.Name}\n{string.Join("\n", Lines(card))}\n";

        public static IEnumerable<string> Lines(Card card)
        {
            var text = (card.OracleText ?? "").Split(new[] { "\n//\n" }, StringSplitOptions.None)[0];
            if (text == "") yield break;
            var name = card.Name.Split(new[] { " // " }, StringSplitOptions.None)[0];
            text = Regex.Replace(text, @" ?\([^)]*\)", "").Replace(name, "~");
            if (name.Contains(",")) text = text.Replace(name.Substring(0, name.IndexOf(',')), "~");
            text = Regex.Replace(text, @"\b[Tt]his (creature|artifact|enchantment|land|Equipment|Aura|Vehicle|permanent|spell)\b", "~");

            if (Regex.IsMatch(text, @"additional cost to cast ~, (sacrifice|exile|return|tap|pay)")) yield break; // never for free

            bool spell = card.FrontType.Contains("Instant") || card.FrontType.Contains("Sorcery");
            var paragraphs = text.Split('\n').Select(p => p.Trim()).Where(p => p != "").ToList();
            for (int i = 0; i < paragraphs.Count; i++)
            {
                var p = paragraphs[i];
                var choose = Regex.Match(p, @"^(?:(When ~ enters), c|C)hoose (one|two)( or both| or more)? —$");
                if (choose.Success && (spell || choose.Groups[1].Success))
                {
                    var modes = new List<string>();
                    while (i + 1 < paragraphs.Count && paragraphs[i + 1].StartsWith("•"))
                        modes.Add(Steps(paragraphs[++i].TrimStart('•', ' ')));
                    if (modes.All(m => m == null)) continue;
                    yield return $"{(choose.Groups[1].Success ? "etb" : "spell")}: choose {(choose.Groups[2].Value == "one" ? 1 : 2)}";
                    foreach (var mode in modes) yield return "mode: " + (mode ?? "none \"not translated\""); // keeps the numbering
                    continue;
                }
                // ability words like "Landfall — " only name what follows
                p = Regex.Replace(p, @"^[A-Z][a-z]+(?: [a-z]+)? — ", "");
                var both = Regex.Match(p, @"^When(?:ever)? ~ enters(?: the battlefield)? or attacks, (.+)$");
                if (both.Success)
                {
                    var steps = Steps(both.Groups[1].Value);
                    if (steps != null) { yield return "etb: " + steps; yield return "attacks: " + steps; }
                    continue;
                }
                var counters = Regex.Match(p, @"^~ enters(?: the battlefield)? with " + N + @" \+1/\+1 counters? on it\.$");
                if (counters.Success) { yield return $"etb: put +1/+1 {Number(counters.Groups[1].Value)} @self"; continue; }
                var keywords = p.Split(new[] { ", " }, StringSplitOptions.None).Select(Mechanic).ToList();
                if (keywords.Any(k => k != null))
                {
                    foreach (var k in keywords.Where(k => k != null)) yield return k;
                    continue;
                }
                var line = Paragraph(p, spell);
                if (line != null) yield return line;
            }
        }

        // Keyword mechanics of many sets, spelled out in our words.
        private static string Mechanic(string word)
        {
            var m = Regex.Match(word, @"^([A-Z][a-z]+(?: [a-z]+)?)(?: (\d+))?$");
            if (!m.Success) return null;
            var n = m.Groups[2].Value;
            switch (m.Groups[1].Value)
            {
                case "Fabricate": case "Graft": case "Modular": return n == "" ? null : $"etb: put +1/+1 {n} @self";
                case "Support": return n == "" ? null : $"etb: put +1/+1 1 @creature.you.other#upto{n}";
                case "Afterlife": return n == "" ? null : $"dies: token {n} 1/1 WB Spirit with=flying";
                case "Annihilator": return n == "" ? null : $"attacks: sacrifice @creature.opp#{n}";
                case "Riot": return "etb: put +1/+1 1 @self";
                case "Persist": return "dies: raise @self ; put -1/-1 1 @it";
                case "Undying": return "dies: raise @self ; put +1/+1 1 @it";
                case "Living weapon": return "etb: token 1 0/0 B Phyrexian,Germ ; attach @self @it";
                case "Battle cry": return "attacks: pt +1/+0 @creature.you.other.attacking#all eot";
                case "Exalted":
                    return "on attacks @creature.you: if(count(@creature.you.attacking)=1) pt +1/+1 @creature.you.attacking#all eot";
                case "Shroud": return "static: grant hexproof @self";
                default: return null;
            }
        }

        private static string Paragraph(string p, bool spell)
        {
            var toxic = Regex.Match(p, @"^Toxic (\d+)$");
            if (toxic.Success) return $"kw: toxic({toxic.Groups[1].Value})";

            foreach (var (pattern, head) in Triggers)
            {
                var m = Regex.Match(p, pattern);
                if (!m.Success) continue;
                var steps = Steps(p.Substring(m.Length));
                return steps == null ? null : head + ": " + steps;
            }

            var act = Regex.Match(p, @"^([^:""]*\{[^}]+\}[^:""]*): (.+)$");
            if (act.Success) return Activated(act.Groups[1].Value, act.Groups[2].Value);

            if (spell) { var steps = Steps(p); return steps == null ? null : "spell: " + steps; }
            var bonus = Static(p);
            return bonus == null ? null : "static: " + bonus;
        }

        private static readonly (string pattern, string head)[] Triggers =
        {
            (@"^When ~ enters( the battlefield)?, ", "etb"),
            (@"^When ~ dies, ", "dies"),
            (@"^Whenever ~ attacks, ", "attacks"),
            (@"^Whenever ~ deals combat damage to a player, ", "hits"),
            (@"^At the beginning of your upkeep, ", "upkeep"),
            (@"^At the beginning of combat on your turn, ", "combat"),
            (@"^At the beginning of your end step, ", "endstep"),
            (@"^At the beginning of each upkeep, ", "upkeep each"),
            (@"^At the beginning of each end step, ", "endstep each"),
            (@"^Whenever another creature you control enters(?: the battlefield)?, ", "on enters @creature.you.other"),
            (@"^Whenever a creature you control enters(?: the battlefield)?, ", "on enters @creature.you"),
            (@"^Whenever another creature you control dies, ", "on dies @creature.you.other"),
            (@"^Whenever a creature you control dies, ", "on dies @creature.you"),
            (@"^Whenever a land you control enters(?: the battlefield)?, ", "on enters @land.you"),
            (@"^Whenever you cast an instant or sorcery spell, ", "on cast @spell.you.instant-or-sorcery"),
            (@"^Whenever you cast a noncreature spell, ", "on cast @spell.you.!creature"),
            (@"^Whenever you gain life, ", "on gain @you"),
        };

        // "{1}{R}, {T}, Sacrifice ~: ..."; an unreadable one still holds its place among the mana costs.
        private static string Activated(string cost, string effect)
        {
            var parts = new List<string>();
            foreach (var part in cost.Split(new[] { ", " }, StringSplitOptions.None))
            {
                var life = Regex.Match(part, @"^Pay (\d+) life$");
                if (Regex.IsMatch(part, @"^(\{[^}TQ]+\})+$")) parts.Add("mana");
                else if (part == "{T}") parts.Add("tap");
                else if (part == "Sacrifice ~") parts.Add("sac(@self)");
                else if (life.Success) parts.Add($"life({life.Groups[1].Value})");
                else return cost.Contains("{") ? "act(mana): none \"not translated\"" : null;
            }
            var steps = Steps(Regex.Replace(effect, @" Activate (only as a sorcery|only once each turn)\.$", "")) ?? "none \"not translated\"";
            return $"act({string.Join(",", parts)}): {steps}";
        }

        private const string Keyword = "flying|reach|first strike|double strike|trample|deathtouch|lifelink|defender|menace|indestructible|hexproof|haste|vigilance";
        private const string Keywords = "(?:" + Keyword + ")(?:(?:, | and |, and )(?:" + Keyword + "))*";

        private static string Granted(string words) =>
            string.Join(",", Regex.Matches(words, Keyword).Cast<Match>().Select(m => m.Value.Replace(' ', '-')));

        // "Enchanted creature gets +2/+2 and has flying.", "Other Goblins you control get +1/+1."
        private static string Static(string p)
        {
            var condition = "";
            var turn = Regex.Match(p, "^During your turn, ");
            if (turn.Success) { condition = "if(your-turn) "; p = p.Substring(turn.Length); }

            var m = Regex.Match(p, @"^(.+?)(?: gets? ([+-]\d+/[+-]\d+))?(?:(?: and)? (?:has|have) (" + Keywords + @"))?\.$");
            var on = m.Success && (m.Groups[2].Success || m.Groups[3].Success) ? Subject(m.Groups[1].Value) : null;
            if (on != null)
            {
                var steps = new List<string>();
                if (m.Groups[2].Success) steps.Add($"{condition}pt {m.Groups[2].Value} {on}");
                if (m.Groups[3].Success) steps.Add($"{condition}grant {Granted(m.Groups[3].Value)} {on}");
                return string.Join(" ; ", steps);
            }
            var each = Regex.Match(p, @"^~ gets ([+-]\d+/[+-]\d+) for each (other )?(creature|artifact|land|enchantment) you control\.$");
            if (each.Success)
                return $"{condition}pt {each.Groups[1].Value} @self each(@{each.Groups[3].Value}.you{(each.Groups[2].Success ? ".other" : "")})";
            var equal = Regex.Match(p, @"^~'s (power|power and toughness are each|toughness) ?(?:is |are )?equal to the number of (creature|land|artifact|enchantment)s you control\.$");
            if (equal.Success && equal.Groups[1].Value != "toughness")
                return $"pt +1/+{(equal.Groups[1].Value == "power" ? 0 : 1)} @self each(@{equal.Groups[2].Value}.you)";
            var evade = Regex.Match(p, @"^~ can't be blocked by creatures with (power 2 or less|flying)\.$");
            if (evade.Success) return $"forbid blocked-by-{(evade.Groups[1].Value == "flying" ? "flyers" : "weak")} @self";
            var forbid = Regex.Match(p, @"^(~|Enchanted creature) can't (block|be blocked|attack|attack or block)\.$");
            if (!forbid.Success) return null;
            var who = forbid.Groups[1].Value == "~" ? "@self" : "@attached";
            return string.Join(" ; ", forbid.Groups[2].Value.Replace("be blocked", "be-blocked").Split(new[] { " or " }, StringSplitOptions.None)
                .Select(verb => $"{condition}forbid {verb} {who}"));
        }

        private static string Subject(string who)
        {
            if (who == "~") return "@self";
            if (who == "Equipped creature" || who == "Enchanted creature") return "@attached";
            if (who == "Creature tokens you control") return "@creature.you.token#all";
            var type_ = Regex.Match(who, @"^All ([A-Z][a-z]+) creatures$");
            if (type_.Success) return $"@creature.type={type_.Groups[1].Value}#all";
            var all = Regex.Match(who, @"^(Other )?([Cc]reatures|[A-Z][a-z]+s|Elves|Dwarves)( creatures)? (you control|your opponents control)( with flying)?$");
            if (!all.Success) return null;
            var kind = all.Groups[2].Value;
            var filter = all.Groups[4].Value == "you control" ? ".you" : ".opp";
            if (all.Groups[1].Success) filter += ".other";
            if (all.Groups[5].Success) filter += ".has=flying";
            if (!kind.Equals("creatures", StringComparison.OrdinalIgnoreCase))
            {
                var type = kind == "Elves" ? "Elf" : kind == "Dwarves" ? "Dwarf" : all.Groups[3].Success ? kind : kind.TrimEnd('s');
                if (new[] { "White", "Blue", "Black", "Red", "Green", "Token", "Artifact", "Attacking", "Land", "Legendary" }.Contains(type)) return null;
                filter += ".type=" + type;
            }
            return $"@creature{filter}#all";
        }

        // Every sentence of an effect as steps, or null when one of them is unknown.
        private static string Steps(string text)
        {
            text = Regex.Replace(text, @" (It|They) can't be regenerated\.", "");
            var steps = new List<string>();
            foreach (var sentence in Regex.Split(text.Trim().TrimEnd('.'), @"\. |, then "))
            {
                var step = Step(sentence) ?? Both(sentence);
                if (step == null) return null;
                if (sentence.StartsWith("it ", StringComparison.OrdinalIgnoreCase) && steps.Any(x => x.Contains("@creature")))
                    step = step.Replace("@self", "@it");
                steps.Add(step);
            }
            return string.Join(" ; ", steps);
        }

        // "... deals 3 damage to any target and you gain 3 life"
        private static string Both(string sentence)
        {
            for (int at = sentence.IndexOf(" and ", StringComparison.Ordinal); at >= 0; at = sentence.IndexOf(" and ", at + 1, StringComparison.Ordinal))
            {
                var first = Step(sentence.Substring(0, at));
                var second = first == null ? null : Step(sentence.Substring(at + 5));
                if (second != null) return first + " ; " + second;
            }
            return null;
        }

        private static readonly string[] Numbers = { "a", "one", "two", "three", "four", "five", "six" };

        private static string Number(string word) =>
            int.TryParse(word, out var n) ? n.ToString() : Math.Max(1, Array.IndexOf(Numbers, word.ToLowerInvariant())).ToString();

        private const string N = @"(\d+|a|an|one|two|three|four|five|six)";
        private const string Whose = @"( an opponent controls| you don't control| you control)?";

        private static string Side(string whose) => whose == "" ? "" : whose == " you control" ? ".you" : ".opp";

        // sentences that change nothing in this battle: they must not take the rest of a paragraph with them
        private static readonly Regex Idle = new Regex(
            @"^(add \{.*|you get (\{E\})+|investigate( twice)?|create (a|an|one|two) (tapped )?(Treasure|Clue|Blood|Map) tokens?" +
            @"|counter target .*spell|search your library for (a|up to two) basic land cards?.*|(then )?shuffle|reveal (it|that card)" +
            @"|put (it|that card|them) into your hand|return target .*card from your graveyard to your hand|you become the monarch|you take the initiative)$", RegexOptions.IgnoreCase);

        private static readonly (Regex pattern, Func<GroupCollection, string> step)[] Rules = new (string, Func<GroupCollection, string>)[]
        {
            (@"^create " + N + @" (?:tapped )?Food tokens?$", g => $"token {Number(g[1].Value)} Food"),
            (@"^(destroy|exile) target creature with (flying|reach|trample)$", g => $"{g[1].Value.ToLowerInvariant()} @creature.has={g[2]}"),
            (@"^(destroy|exile) target creature with power (\d+) or (greater|less)$",
                g => $"{g[1].Value.ToLowerInvariant()} @creature.power{(g[3].Value == "greater" ? ">=" : "<=")}{g[2]}"),
            (@"^(destroy|exile) target (?:tapped|attacking|blocking|attacking or blocking) creature$", g => $"{g[1].Value.ToLowerInvariant()} @creature"),
            (@"^(destroy|exile) up to one target creature" + Whose + "$", g => $"{g[1].Value.ToLowerInvariant()} @creature{Side(g[2].Value)}#upto1"),
            (@"^(?:~|it) deals (\d+) damage to target (?:tapped|attacking|blocking|attacking or blocking) creature$", g => $"damage {g[1]} @creature"),
            (@"^all creatures get ([+-]\d+/[+-]\d+) until end of turn$", g => $"pt {g[1]} @creature#all eot"),
            (@"^creatures your opponents control get ([+-]\d+/[+-]\d+) until end of turn$", g => $"pt {g[1]} @creature.opp#all eot"),
            (@"^creatures you control get ([+-]\d+/[+-]\d+) and gain (" + Keywords + ") until end of turn$",
                g => $"pt {g[1]} @creature.you#all eot ; grant {Granted(g[2].Value)} @creature.you#all eot"),
            (@"^(?:~|it) gets ([+-]\d+/[+-]\d+) and gains (" + Keywords + ") until end of turn$",
                g => $"pt {g[1]} @self eot ; grant {Granted(g[2].Value)} @self eot"),
            (@"^target creature can't (block|be blocked) this turn$", g => $"forbid {g[1].Value.Replace("be blocked", "be-blocked")} @creature eot"),
            (@"^up to (one|two) target creatures?" + Whose + @" gets? ([+-]\d+/[+-]\d+) until end of turn$",
                g => $"pt {g[3]} @creature{Side(g[2].Value)}#upto{Number(g[1].Value)} eot"),
            (@"^put " + N + @" \+1/\+1 counters? on (?:each of )?up to (one|two) (?:other )?target creatures?" + Whose + "$",
                g => $"put +1/+1 {Number(g[1].Value)} @creature{Side(g[3].Value)}#upto{Number(g[2].Value)}"),
            (@"^proliferate$", g => "proliferate"),
            (@"^(?:~|it) deals X damage to any target$", g => "damage X @any"),
            (@"^tap enchanted creature$", g => "tap @attached"),
            (@"^support (\d+)$", g => $"put +1/+1 1 @creature.you.other#upto{g[1]}"),
            (@"^(destroy|exile) target nonland permanent" + Whose + "$", g => $"{g[1].Value.ToLowerInvariant()} @permanent.!land{Side(g[2].Value)}"),
            (@"^return target creature card from your graveyard to the battlefield$", g => "raise @card.creature.you.gy"),
            (@"^amass ([A-Z][a-z]+) (\d+)$", g => $"amass {g[1]} {g[2]}"),
            (@"^(?:~|it) deals (\d+) damage to any target$", g => $"damage {g[1]} @any"),
            (@"^(?:~|it) deals (\d+) damage to target creature" + Whose + "$", g => $"damage {g[1]} @creature{Side(g[2].Value)}"),
            (@"^(?:~|it) deals (\d+) damage to target creature or planeswalker" + Whose + "$", g => $"damage {g[1]} @creature+planeswalker{Side(g[2].Value)}"),
            (@"^(?:~|it) deals (\d+) damage to (?:each opponent|target opponent|target player|target player or planeswalker|target opponent or planeswalker)$", g => $"damage {g[1]} @opp"),
            (@"^(?:~|it) deals (\d+) damage to each creature$", g => $"damage {g[1]} @creature#all"),
            (@"^(?:~|it) deals (\d+) damage to each creature (?:you don't control|your opponents control)$", g => $"damage {g[1]} @creature.opp#all"),
            (@"^(destroy|exile) target creature" + Whose + "$", g => $"{g[1].Value.ToLowerInvariant()} @creature{Side(g[2].Value)}"),
            (@"^(destroy|exile) target (artifact|enchantment|artifact or enchantment)$", g => $"{g[1].Value.ToLowerInvariant()} @{g[2].Value.Replace(" or ", "+")}"),
            (@"^destroy all creatures$", g => "destroy @creature#all"),
            (@"^return target creature" + Whose + " to its owner's hand$", g => $"bounce @creature{Side(g[1].Value)}"),
            (@"^tap target creature" + Whose + "$", g => $"tap @creature{Side(g[1].Value)}"),
            (@"^target creature" + Whose + @" gets ([+-]\d+/[+-]\d+) until end of turn$", g => $"pt {g[2]} @creature{Side(g[1].Value)} eot"),
            (@"^target creature" + Whose + @" gets ([+-]\d+/[+-]\d+) and gains (" + Keywords + ") until end of turn$",
                g => $"pt {g[2]} @creature{Side(g[1].Value)} eot ; grant {Granted(g[3].Value)} @it eot"),
            (@"^target creature" + Whose + " gains (" + Keywords + ") until end of turn$", g => $"grant {Granted(g[2].Value)} @creature{Side(g[1].Value)} eot"),
            (@"^(?:~|it) gets ([+-]\d+/[+-]\d+) until end of turn$", g => $"pt {g[1]} @self eot"),
            (@"^(?:~|it) gains (" + Keywords + ") until end of turn$", g => $"grant {Granted(g[1].Value)} @self eot"),
            (@"^creatures you control get ([+-]\d+/[+-]\d+) until end of turn$", g => $"pt {g[1]} @creature.you#all eot"),
            (@"^creatures you control gain (" + Keywords + ") until end of turn$", g => $"grant {Granted(g[1].Value)} @creature.you#all eot"),
            (@"^put " + N + @" \+1/\+1 counters? on (?:~|it)$", g => $"put +1/+1 {Number(g[1].Value)} @self"),
            (@"^put " + N + @" \+1/\+1 counters? on target creature" + Whose + "$", g => $"put +1/+1 {Number(g[1].Value)} @creature{Side(g[2].Value)}"),
            (@"^put " + N + @" \+1/\+1 counters? on each creature you control$", g => $"put +1/+1 {Number(g[1].Value)} @creature.you#all"),
            (@"^you gain (\d+) life$", g => $"gain {g[1]} @you"),
            (@"^you lose (\d+) life$", g => $"lose {g[1]} @you"),
            (@"^(?:each opponent|target opponent|target player) loses (\d+) life$", g => $"lose {g[1]} @opp"),
            (@"^target creature you control fights target creature (?:you don't control|an opponent controls)$", g => "fight @creature.you @creature.opp"),
            (@"^(?:you )?draw " + N + " cards?$", g => $"draw {Number(g[1].Value)} @you"),
            (@"^scry (\d+)$", g => $"scry {g[1]}"),
            (@"^surveil (\d+)$", g => $"surveil {g[1]}"),
            (@"^create " + N + @" (\d+/\d+) ((?:white|blue|black|red|green|colorless)(?: and (?:white|blue|black|red|green))?) ((?:[A-Z][a-z]+ )+)creature tokens?(?: with (" + Keywords + "))?$", Token),
        }.Select(r => (new Regex(r.Item1, RegexOptions.IgnoreCase), r.Item2)).ToArray();

        private static string Token(GroupCollection g)
        {
            var colors = g[3].Value == "colorless" ? "colorless" : string.Concat(g[3].Value.Split(new[] { " and " }, StringSplitOptions.None)
                .Select(c => c == "white" ? "W" : c == "blue" ? "U" : c == "black" ? "B" : c == "red" ? "R" : "G"));
            var types = string.Join(",", g[4].Value.Trim().Split(' ').Select(t => char.ToUpperInvariant(t[0]) + t.Substring(1)));
            var with = g[5].Success ? " with=" + Granted(g[5].Value) : "";
            return $"token {Number(g[1].Value)} {g[2]} {colors} {types}{with}";
        }

        private static string Step(string sentence)
        {
            if (Idle.IsMatch(sentence)) return "none \"no effect here\"";
            var may = Regex.Match(sentence, "^you may ", RegexOptions.IgnoreCase);
            if (may.Success) sentence = sentence.Substring(may.Length);
            foreach (var (pattern, step) in Rules)
            {
                var m = pattern.Match(sentence);
                if (m.Success) return (may.Success ? "may " : "") + step(m.Groups);
            }
            return null;
        }
    }
}
