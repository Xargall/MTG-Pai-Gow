using System.Collections.Generic;

namespace MtgPaiGow.Core
{
    /// <summary>Reads the list of sets the player can choose (Assets/Data/sets.txt): one "code|year|name" per line, # starts a comment.</summary>
    public static class SetList
    {
        public static List<(string code, string year, string name)> Parse(string text)
        {
            var sets = new List<(string, string, string)>();
            foreach (var line in text.Split('\n'))
            {
                var parts = line.Trim().Split('|');
                if (parts.Length == 3 && !line.StartsWith("#")) sets.Add((parts[0], parts[1], parts[2]));
            }
            return sets;
        }
    }
}
