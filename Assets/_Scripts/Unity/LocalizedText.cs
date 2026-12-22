using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MtgPaiGow.Client
{
    /// <summary>
    /// Keeps a <see cref="Text"/> in step with the current language: it re-reads the text through its source
    /// whenever <see cref="Loc.LanguageChanged"/> fires. Usage: <c>LocalizedText.Bind(label, () => Loc.Get("badge.new"));</c>
    /// </summary>
    public class LocalizedText : MonoBehaviour
    {
        private TMP_Text _text;
        private Func<string> _source;

        /// <summary>Sets the text now and again after every language change.</summary>
        public static void Bind(TMP_Text text, Func<string> source)
        {
            var bound = text.GetComponent<LocalizedText>();
            if (bound == null) bound = text.gameObject.AddComponent<LocalizedText>();
            bound._text = text;
            bound._source = source;
            bound.Refresh();
        }

        private void OnEnable()
        {
            Loc.LanguageChanged += Refresh;
            Refresh(); // a label that was inactive while the language changed catches up here
        }

        private void OnDisable() => Loc.LanguageChanged -= Refresh;

        private void Refresh()
        {
            if (_text != null && _source != null) _text.text = _source();
        }
    }
}
