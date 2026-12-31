using System;
using System.Collections.Generic;

namespace MtgPaiGow.Core
{
    /// <summary>
    /// What the app knows about a set it has not loaded: name, cover and of every card and token only id and rarity, enough for the
    /// collection's counters; of a special card also the code it was printed under. Usage: <c>var text = index.Write(); var back = SetIndex.Parse("fra", text);</c>
    /// </summary>
    public class SetIndex
    {
        public string Name { get; }
        public Card Cover { get; }
        public IReadOnlyList<Card> Booster { get; } // what the set's packs hold
        public IReadOnlyList<Card> Special { get; }
        public IReadOnlyList<Card> Tokens { get; }

        public SetIndex(string name, Card cover, IReadOnlyList<Card> booster, IReadOnlyList<Card> special, IReadOnlyList<Card> tokens = null)
        {
            Tokens = tokens ?? new Card[0];
            Name = name;
            Cover = cover;
            Booster = booster;
            Special = special;
        }

        public string Write()
        {
            var lines = new List<string> { Name, Cover.Name, Cover.ImageUrl };
            foreach (var c in Booster) lines.Add("B\t" + c.Id + "\t" + (int)c.Rarity);
            foreach (var c in Special) lines.Add("S\t" + c.Id + "\t" + (int)c.Rarity + "\t" + c.SetCode);
            foreach (var c in Tokens) lines.Add("T\t" + c.Id + "\t" + (int)c.Rarity);
            return string.Join("\n", lines);
        }

        /// <summary>Null for a file that is not an index (the set is then loaded in full).</summary>
        public static SetIndex Parse(string setCode, string text)
        {
            var lines = (text ?? "").Split('\n');
            if (lines.Length < 4) return null;
            var booster = new List<Card>();
            var special = new List<Card>();
            var tokens = new List<Card>();
            for (int i = 3; i < lines.Length; i++)
            {
                var part = lines[i].Split('\t');
                bool isBooster = part[0] == "B", isToken = part[0] == "T";
                if (part.Length != (isBooster || isToken ? 3 : 4) || !int.TryParse(part[2], out var rarity) || !Enum.IsDefined(typeof(Rarity), rarity)) return null;
                (isBooster ? booster : isToken ? tokens : special).Add(new Card(part[1], "", isBooster || isToken ? setCode : part[3], lines[0], (Rarity)rarity, "", "", null, null));
            }
            var cover = new Card("", lines[1], setCode, lines[0], Rarity.Common, "", lines[2], null, null);
            return new SetIndex(lines[0], cover, booster, special, tokens);
        }
    }
}
