using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace MtgPaiGow.Core
{
    /// <summary>One step of an ability, e.g. "damage 3 @any".</summary>
    public class NoteStep
    {
        public string Verb, Duration;
        public string[] Args;
        public string Condition;  // inside if(...), null = none
        public bool Instead;      // replaces the step before
        public bool Then;         // follows ">": only if the step before happened
        public bool May;          // the text says "may"
        public string Each;       // "each(S)": the bonus of "pt" once for every S
        public Ability Given;     // "token ... { ability }": the text the token comes with
    }

    /// <summary>One line of a card: when it happens ("spell", "etb", ...) and what it does. Also "cost" and "kw" lines
    /// (Cost holds their text) and the "mode" lines under a "choose".</summary>
    public class Ability
    {
        public string Head;
        public string Cost;
        public string Event, Watched; // "on attacks @creature.you": the event and whom it watches
        public bool Once;             // at most once a turn
        public bool Each;             // on every player's turn, not only the owner's
        public bool Back;             // a line of the back face
        public readonly List<NoteStep> Steps = new List<NoteStep>();
        public readonly List<Ability> Modes = new List<Ability>();
    }

    /// <summary>Checks card note files against the word list (grammar: design/card-notation.md).
    /// It finds unknown words and wrong arguments, not wrong meanings.</summary>
    // shortcut: the stages in the word list are not turned into built / not built markers yet, add with the coverage report.
    public class CardNotes
    {
        private readonly Dictionary<string, string> _words = new Dictionary<string, string>(); // "kind word" -> args

        public CardNotes(string wordList)
        {
            foreach (var line in wordList.Split('\n').Select(l => l.Trim()))
            {
                if (line == "" || line.StartsWith("#")) continue;
                var p = line.Split(' ');
                _words.Add(p[0] + " " + p[1], p[2]);
            }
        }

        /// <summary>FNV-1a 32 bit over the UTF-8 bytes, 8 hex digits.</summary>
        public static string Hash(string oracleText)
        {
            uint hash = 2166136261;
            foreach (var b in Encoding.UTF8.GetBytes(oracleText)) hash = unchecked((hash ^ b) * 16777619);
            return hash.ToString("x8");
        }

        /// <summary>One message per bad line, "line N: ..."; empty when the file is fine.</summary>
        public List<string> Check(string file) => Check(file, null);

        /// <summary>The abilities of every card, by "set|name"; those of the back face are marked. Bad lines are left out.</summary>
        public Dictionary<string, List<Ability>> Parse(string file)
        {
            var cards = new Dictionary<string, List<Ability>>();
            Check(file, cards);
            return cards;
        }

        /// <summary>Like Parse; also files every card under "name|hash", to find the same text in another set.</summary>
        public Dictionary<string, List<Ability>> Parse(string file, Dictionary<string, List<Ability>> byText)
        {
            var cards = new Dictionary<string, List<Ability>>();
            Check(file, cards, byText);
            return cards;
        }

        private List<string> Check(string file, Dictionary<string, List<Ability>> cards,
                                   Dictionary<string, List<Ability>> byText = null)
        {
            string name = null;
            List<Ability> card = null;
            bool back = false; // below the "//" of a card
            var errors = new List<string>();
            var lines = file.Split('\n');
            Ability choosing = null; // the last ability with "choose", the mode lines belong to it
            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i].Trim();
                try
                {
                    if (line == "//") { back = true; choosing = null; }
                    if (line == "" || line.StartsWith("#") || line == "//" || line == "vanilla") continue;
                    if (line.StartsWith("["))
                    {
                        var title = Regex.Match(line, @"^\[(\w+)\] (\S.*)$");
                        Require(title.Success, "title");
                        choosing = null;
                        back = false;
                        card = new List<Ability>();
                        name = title.Groups[2].Value;
                        if (cards != null) cards[title.Groups[1].Value + "|" + title.Groups[2].Value] = card;
                    }
                    else if (line.StartsWith("hash: "))
                    {
                        Require(Regex.IsMatch(line.Substring(6), @"^([0-9a-f]{8}|\?)$"), "hash");
                        if (byText != null && card != null && line != "hash: ?") byText[name + "|" + line.Substring(6)] = card;
                    }
                    else if (line.StartsWith("kw: "))
                    {
                        foreach (var k in line.Substring(4).Split(new[] { ", " }, StringSplitOptions.None)) Keyword(k);
                        if (!back) card?.Add(new Ability { Head = "kw", Cost = line.Substring(4) });
                    }
                    else if (line.StartsWith("cost: "))
                    {
                        Costs(line.Substring(6), '|');
                        if (!back) card?.Add(new Ability { Head = "cost", Cost = line.Substring(6) });
                    }
                    else
                    {
                        bool mode = line.StartsWith("mode");
                        if (mode) Require(choosing != null, "mode without choose");
                        var ability = Ability(line);
                        ability.Back = back;
                        if (mode) choosing.Modes.Add(ability);
                        else { choosing = ability.Steps.Any(s => s.Verb == "choose") ? ability : null; card?.Add(ability); }
                    }
                }
                catch (FormatException e) { errors.Add($"line {i + 1}: {e.Message}"); }
            }
            return errors;
        }

        private static void Require(bool ok, string what)
        {
            if (!ok) throw new FormatException(what);
        }

        private string Word(string kind, string word)
        {
            Require(_words.TryGetValue(kind + " " + word, out var args), $"unknown {kind} '{word}'");
            return args;
        }

        // Splits at spaces, keeping "..." and { ... } together.
        private static List<string> Tokens(string text)
        {
            var tokens = new List<string>();
            var current = new StringBuilder();
            int depth = 0;
            bool quoted = false;
            foreach (var c in text)
            {
                if (c == '"') quoted = !quoted;
                else if (!quoted && c == '{') depth++;
                else if (!quoted && c == '}') depth--;
                if (c == ' ' && !quoted && depth == 0) { tokens.Add(current.ToString()); current.Clear(); }
                else current.Append(c);
            }
            tokens.Add(current.ToString());
            Require(!quoted && depth == 0, "unclosed \" or {");
            return tokens;
        }

        // "head modifiers: step ; step"
        private Ability Ability(string text)
        {
            var tokens = Tokens(text);
            int colon = tokens.FindIndex(t => t.EndsWith(":"));
            Require(colon >= 0, "no ':' after the head");
            var head = tokens.Take(colon + 1).ToList();
            head[colon] = head[colon].TrimEnd(':');
            Head(head);

            var (headName, inner) = Call(head[0]);
            var ability = new Ability { Head = headName, Cost = headName == "chapter" ? head[1] : inner }; // chapters: "1,2"
            if (headName == "on") { ability.Event = head[1]; ability.Watched = head[2]; }
            ability.Once = head.Contains("once");
            ability.Each = head.Contains("each");
            var step = new List<string>();
            bool dependent = false;
            foreach (var t in tokens.Skip(colon + 1).Append(";"))
            {
                if (t != ";" && t != ">") { step.Add(t); continue; }
                var parsed = Step(step);
                parsed.Then = dependent;
                dependent |= t == ">";
                ability.Steps.Add(parsed);
                step.Clear();
            }
            return ability;
        }

        private void Head(List<string> t)
        {
            var (name, inner) = Call(t[0]);
            Require(name != "kw" && name != "cost", "bad head");
            Word("head", name);
            int next = 1;
            if (name == "act") Costs(Arg(inner, name), ',');
            else if (name == "mode") { if (inner != null) Costs(inner, ','); }
            else Require(inner == null, $"'{name}' takes no ( )");
            if (name == "loyalty") Require(next < t.Count && Regex.IsMatch(t[next++], @"^[+-](\d+|X)$"), "loyalty number");
            if (name == "chapter") Require(next < t.Count && Regex.IsMatch(t[next++], @"^\d+(,\d+)*$"), "chapter number");
            if (name == "on")
            {
                Require(t.Count >= 3, "on needs event and selector");
                Word("event", t[next++]);
                Selector(t[next++]);
            }
            for (; next < t.Count; next++) Word("mod", t[next]);
        }

        private NoteStep Step(List<string> t)
        {
            int i = 0;
            string condition = null;
            if (t.Count > 0 && t[0].StartsWith("if(")) Condition(condition = Arg(Call(t[i++]).inner, "if"));
            bool instead = i < t.Count && t[i] == "instead";
            if (instead) i++;
            bool may = i < t.Count && t[i] == "may";
            if (may) i++;
            Require(i < t.Count, "step without verb");
            var verb = t[i++];
            var signature = Word("verb", verb);
            int first = i;

            foreach (var arg in signature == "-" ? new string[0] : signature.Split(','))
            {
                bool more = i < t.Count;
                if (arg == "UNLESS?")
                {
                    if (more && t[i].StartsWith("unless(")) Costs(Arg(Call(t[i++]).inner, "unless"), ',');
                    continue;
                }
                Require(more, $"'{verb}' needs more arguments");
                if (arg == "TOKEN") i = Token(t, i);
                else Argument(arg, t[i++]);
            }
            var result = new NoteStep { Verb = verb, Args = t.GetRange(first, i - first).ToArray(), Condition = condition, Instead = instead, May = may };
            var last = result.Args.LastOrDefault();
            if (verb == "token" && last.StartsWith("{")) result.Given = Ability(last.Substring(1, last.Length - 2));
            if (verb == "grant" && result.Args[0].StartsWith("{")) result.Given = Ability(result.Args[0].Substring(1, result.Args[0].Length - 2));
            if (i < t.Count && _words.ContainsKey("duration " + t[i])) result.Duration = t[i];
            for (; i < t.Count; i++)
                if (t[i].StartsWith("each(") && verb == "pt")
                {
                    result.Each = Arg(Call(t[i]).inner, "each");
                    if (result.Each.StartsWith("counters(")) Amount(result.Each); else Selector(result.Each);
                }
                else Require(_words.ContainsKey("duration " + t[i]) || _words.ContainsKey("extra " + t[i]), $"unexpected '{t[i]}'");
            return result;
        }

        private void Argument(string type, string value)
        {
            bool quoted = value.Length > 1 && value.StartsWith("\"") && value.EndsWith("\"");
            bool braced = value.StartsWith("{") && value.EndsWith("}");
            switch (type)
            {
                case "S": Selector(value); break;
                case "N": Amount(value); break;
                case "K": Word("counter", value); break;
                case "C": Require(Regex.IsMatch(value, @"^\d+\+?$"), "choose number"); break;
                case "PT": Require(Regex.IsMatch(value, @"^[+-](\d+|X)/[+-](\d+|X)$"), "power/toughness bonus"); break;
                case "BASE": Require(Regex.IsMatch(value, @"^\d+/\d+$"), "base power/toughness"); break;
                case "STAT": Require(value == "power" || value == "pt", "power or pt"); break;
                case "TYPE": Require(Regex.IsMatch(value, "^[A-Z][a-z-]+$"), "creature type"); break;
                case "F": Word("forbid", value); break;
                case "DMG": Require(value == "damage", "prevent damage"); break;
                case "MANA": Require(Regex.IsMatch(value, @"^([WUBRGC]+|any)(\|[WUBRGC]+)*$"), "mana"); break;
                case "Q": Require(quoted, "text in quotes expected"); break;
                case "A": Require(braced, "{ability} expected"); Inner(value); break;
                case "G":
                    if (braced) Inner(value);
                    else foreach (var k in value.Split(',')) Keyword(k);
                    break;
                default: throw new FormatException($"word list: unknown argument type '{type}'");
            }
        }

        private void Inner(string braced)
        {
            var text = braced.Substring(1, braced.Length - 2);
            Require(!text.Contains("{"), "nested { }");
            Ability(text);
        }

        // token N P/T COLOR Types ["Name"] [with=kw] [{ability}]  or  token N Treasure
        private int Token(List<string> t, int i)
        {
            Amount(t[i++]);
            Require(i < t.Count, "token kind");
            if (t[i] == "Treasure" || t[i] == "Food" || t[i] == "Heartwood") return i + 1;
            Require(i + 2 < t.Count && Regex.IsMatch(t[i], @"^(\d+|X)/(\d+|X)$")
                    && Regex.IsMatch(t[i + 1], "^([WUBRG]+|colorless)$")
                    && Regex.IsMatch(t[i + 2], "^[A-Z][A-Za-z,-]*$"), "token P/T COLOR Types");
            i += 3;
            if (i < t.Count && t[i].StartsWith("\"")) Argument("Q", t[i++]);
            if (i < t.Count && t[i].StartsWith("with=")) foreach (var k in t[i++].Substring(5).Split(',')) Keyword(k);
            if (i < t.Count && t[i].StartsWith("{")) Argument("A", t[i++]);
            return i;
        }

        private static (string name, string inner) Call(string text)
        {
            int open = text.IndexOf('(');
            if (open < 0) return (text, null);
            Require(text.EndsWith(")"), $"missing ) in '{text}'");
            return (text.Substring(0, open), text.Substring(open + 1, text.Length - open - 2));
        }

        private static string Arg(string inner, string name)
        {
            Require(!string.IsNullOrEmpty(inner), $"'{name}' needs ( )");
            return inner;
        }

        private void Selector(string s)
        {
            var m = Regex.Match(s, @"^@([a-z+]+)((\.[^.#]+)*)(#(all|upto\d+|\d+(-\d+)?))?$");
            Require(m.Success, $"bad selector '{s}'");
            foreach (var noun in m.Groups[1].Value.Split('+')) Word("noun", noun);
            foreach (var filter in m.Groups[2].Value.Split(new[] { '.' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var f = Regex.Match(filter, @"^!?([a-z-]+)((>=|<=|=)(.+))?$");
                Require(f.Success, $"bad filter '{filter}'");
                var type = Word("filter", f.Groups[1].Value);
                var value = f.Groups[4].Value;
                Require((type == "-") == (value == ""), $"filter '{filter}'");
                if (type == "N") Amount(value);
                else if (type == "KW") Keyword(value);
                else if (type == "WORD") Require(Regex.IsMatch(value, "^[A-Z][a-z-]+$"), "type name");
                else if (type == "COLOR") Require(Regex.IsMatch(value, @"^[WUBRG](\|[WUBRG])*$"), "color");
            }
        }

        private void Amount(string a)
        {
            if (Regex.IsMatch(a, @"^\d+$")) return;
            var (name, inner) = Call(a);
            var type = Word("amount", name);
            if (type == "-") Require(inner == null, $"'{name}' takes no ( )");
            else if (type == "S") Selector(Arg(inner, name));
            else
            {
                var p = Arg(inner, name).Split(new[] { ',' }, 2); // K,S
                Require(p.Length == 2, name);
                Word("counter", p[0]);
                Selector(p[1]);
            }
        }

        private void Condition(string c)
        {
            if (c.StartsWith("!")) c = c.Substring(1);
            var m = Regex.Match(c, @"^(.+?)(>=|<=|=)([^<>=]+)$");
            // A filter like power>=4 inside count( ) is not a comparison: split outside ( ) only.
            if (c.Contains("(")) m = Regex.Match(c, @"^(.+\))(>=|<=|=)([^<>=]+)$");
            if (!m.Success) { Word("cond", c); return; }
            Amount(m.Groups[1].Value);
            Amount(m.Groups[3].Value);
        }

        private void Costs(string costs, char separator)
        {
            foreach (var cost in Regex.Split(costs, Regex.Escape(separator.ToString()) + @"(?![^()]*\))")) // not inside "remove(oil,1)"
            {
                var (name, inner) = Call(cost);
                var type = Word("cost", name);
                if (inner == null) { Require(type.EndsWith("?"), $"'{name}' needs ( )"); continue; }
                if (name == "mana") Require(inner == "X", "mana(X)");
                else if (type == "K,N")
                {
                    var p = inner.Split(',');
                    Require(p.Length == 2, name);
                    Word("counter", p[0]);
                    Amount(p[1]);
                }
                else Argument(type.TrimEnd('?'), inner);
            }
        }

        private void Keyword(string keyword)
        {
            var (name, inner) = Call(keyword);
            var type = Word("kw", name);
            Require((type == "-") == (inner == null), $"keyword '{keyword}'");
            if (type == "N") Amount(inner);
            else if (type == "COST") Costs(inner, ',');
            else if (type == "WHAT,COST")
            {
                var p = inner.Split(new[] { ',' }, 2);
                Require(p.Length == 2, name);
                Costs(p[1], ',');
            }
        }
    }
}
