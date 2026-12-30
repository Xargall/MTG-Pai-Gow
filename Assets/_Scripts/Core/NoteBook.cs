using System.Collections.Generic;

namespace MtgPaiGow.Core
{
    /// <summary>
    /// The abilities of any card. In this order: the hand-written entry of its set, the hand-written entry of another
    /// printing with the same name and text, the automatic translation of its printed text.
    /// Usage: <c>var notes = new NoteBook(words, files); Battle.Fight(player, ai, true, notes.For);</c>
    /// </summary>
    public class NoteBook
    {
        private readonly CardNotes _words;
        private readonly Dictionary<string, List<Ability>> _bySet = new Dictionary<string, List<Ability>>();
        private readonly Dictionary<string, List<Ability>> _byText = new Dictionary<string, List<Ability>>(); // "name|hash"

        public NoteBook(CardNotes words, IEnumerable<string> files)
        {
            _words = words;
            foreach (var file in files)
                foreach (var pair in words.Parse(file, _byText))
                    _bySet[pair.Key] = pair.Value;
        }

        public IReadOnlyList<Ability> For(Card card)
        {
            var key = card.SetCode + "|" + card.Name;
            if (_bySet.TryGetValue(key, out var found) || string.IsNullOrEmpty(card.OracleText)) return found;
            if (!_byText.TryGetValue(card.Name + "|" + CardNotes.Hash(card.OracleText), out found))
                found = _words.Parse(AutoNotes.File(card))[key];
            return _bySet[key] = found; // translated once
        }
    }
}
