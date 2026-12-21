using System;
using System.Collections.Generic;
using System.Globalization;

namespace MtgPaiGow.Core
{
    /// <summary>The UI languages the game ships with.</summary>
    public enum Language
    {
        German,
        English
    }

    /// <summary>
    /// Key-based text lookup for two languages. Lookup order: current language, then English, then the key itself
    /// (a missing text is visible but never crashes). Pure logic, no Unity references.
    /// Usage: <c>var loc = new Localizer(deText, enText); loc.Get("reveal.cardOf", 3, 14);</c>
    /// Not thread-safe; use it from the main thread.
    /// </summary>
    public class Localizer
    {
        private readonly Dictionary<string, string> _german;
        private readonly Dictionary<string, string> _english;

        /// <summary>Raised after <see cref="Current"/> changed, so the UI can refresh its texts.</summary>
        public event Action LanguageChanged;

        /// <summary>The language used first by <see cref="Get(string)"/>.</summary>
        public Language Current { get; private set; } = Language.English;

        /// <summary>Builds the tables from the text of the two language files (see <see cref="Parse"/>); null counts as empty.</summary>
        public Localizer(string germanSource, string englishSource)
        {
            _german = Parse(germanSource);
            _english = Parse(englishSource);
        }

        /// <summary>Switches the language; does nothing (and raises no event) if it is already current.</summary>
        public void SetLanguage(Language language)
        {
            if (language == Current) return;
            Current = language;
            LanguageChanged?.Invoke();
        }

        /// <summary>The text for the key; falls back to English, then to the key itself.</summary>
        public string Get(string key)
        {
            if (Table(Current).TryGetValue(key, out var text)) return text;
            if (_english.TryGetValue(key, out text)) return text;
            return key;
        }

        /// <summary>Like <see cref="Get(string)"/>, with <c>{0}</c>, <c>{1}</c> ... filled from <paramref name="args"/>.</summary>
        public string Get(string key, params object[] args)
        {
            var text = Get(key);
            try { return string.Format(CultureInfo.InvariantCulture, text, args); }
            catch (FormatException) { return text; } // a broken placeholder in a language file must not crash the screen
        }

        private Dictionary<string, string> Table(Language language) => language == Language.German ? _german : _english;

        /// <summary>
        /// Parses a language file: one <c>key = value</c> per line, split at the first '=', both sides trimmed;
        /// lines starting with '#' and blank lines are ignored. A later duplicate key wins.
        /// </summary>
        public static Dictionary<string, string> Parse(string source)
        {
            var table = new Dictionary<string, string>();
            if (string.IsNullOrEmpty(source)) return table;
            foreach (var raw in source.Split('\n'))
            {
                var line = raw.Trim().TrimStart('\uFEFF'); // Trim() also removes a trailing '\r'; the BOM can only sit at the start of the file
                if (line.Length == 0 || line[0] == '#') continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue; // no '=' or an empty key: skipped
                table[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
            }
            return table;
        }
    }
}
