using System;
using UnityEngine;
using MtgPaiGow.Core;

namespace MtgPaiGow.Client
{
    /// <summary>
    /// Static access to the UI texts: <c>Loc.Get("reveal.cardOf", 3, 14)</c>. Call <see cref="Init"/> once at start
    /// (the language files hang on the <see cref="UiTheme"/>); before that, or with missing files, every call returns the key.
    /// Main thread only.
    /// </summary>
    public static class Loc
    {
        private const string PrefKey = "language";

        // shortcut: a static holder instead of an injected service, fine for one scene; inject it when a second consumer needs a fake.
        private static Localizer _localizer = new Localizer(null, null);

        /// <summary>Raised after <see cref="SetLanguage"/> changed the language. Subscribe in OnEnable, unsubscribe in OnDisable.</summary>
        public static event Action LanguageChanged;

        /// <summary>The active language.</summary>
        public static Language Current => _localizer.Current;

        /// <summary>Loads the two files from the theme and picks the language: saved choice, else the system language.</summary>
        public static void Init(UiTheme theme)
        {
            _localizer = new Localizer(theme != null && theme.textDe != null ? theme.textDe.text : null,
                                       theme != null && theme.textEn != null ? theme.textEn.text : null);
            _localizer.LanguageChanged += () => LanguageChanged?.Invoke();
            var saved = PlayerPrefs.GetString(PrefKey, "");
            _localizer.SetLanguage(saved == "de" ? Language.German
                : saved == "en" ? Language.English
                : Application.systemLanguage == SystemLanguage.German ? Language.German : Language.English);
        }

        /// <summary>Switches the language, saves it and raises <see cref="LanguageChanged"/>. Usage: <c>Loc.SetLanguage(Language.German);</c></summary>
        public static void SetLanguage(Language language)
        {
            PlayerPrefs.SetString(PrefKey, language == Language.German ? "de" : "en");
            PlayerPrefs.Save();
            _localizer.SetLanguage(language);
        }

        /// <summary>The text for the key (English, then the key itself, if missing).</summary>
        public static string Get(string key) => _localizer.Get(key);

        /// <summary>The text for the key with <c>{0}</c>, <c>{1}</c> filled from the arguments.</summary>
        public static string Get(string key, params object[] args) => _localizer.Get(key, args);

        /// <summary>The translated name of a rarity (key <c>rarity.common</c> ... <c>rarity.mythic</c>).</summary>
        public static string RarityName(Rarity rarity) => _localizer.Get("rarity." + rarity.ToString().ToLowerInvariant());
    }
}
