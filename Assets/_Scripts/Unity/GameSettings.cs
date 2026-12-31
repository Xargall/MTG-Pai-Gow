using UnityEngine;

namespace MtgPaiGow.Client
{
    // Comfort options, saved with PlayerPrefs. Effects read them each time they start, so a change applies at once.
    // The settings screen (SettingsOverlay) switches them.
    public static class GameSettings
    {
        private const string ReduceMotionKey = "reduceMotion", ReduceFlashingKey = "reduceFlashing";
        private const string MusicKey = "music", SoundsKey = "sounds";

        public static bool Music
        {
            get => PlayerPrefs.GetInt(MusicKey, 1) == 1;
            set { PlayerPrefs.SetInt(MusicKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        /// <summary>The codes of the sets the player has chosen so far; they are loaded at the start.</summary>
        public static string[] Sets
        {
            get => PlayerPrefs.GetString("sets", "fra,fin").Split(',');
            set { PlayerPrefs.SetString("sets", string.Join(",", value)); PlayerPrefs.Save(); }
        }

        /// <summary>Set codes in the order they were last opened, newest first: Home shows the first three.</summary>
        public static string[] Recent
        {
            get => PlayerPrefs.GetString("recent", "").Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries);
            set { PlayerPrefs.SetString("recent", string.Join(",", value)); PlayerPrefs.Save(); }
        }

        /// <summary>Sets the player only has special cards of, from promo packs: no booster of theirs is offered.</summary>
        public static string[] PromoSets
        {
            get => PlayerPrefs.GetString("promoSets", "").Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries);
            set { PlayerPrefs.SetString("promoSets", string.Join(",", value)); PlayerPrefs.Save(); }
        }

        /// <summary>Ids of the token pictures the player wants to see in battle (design/tokens.md).</summary>
        public static string[] TokenPictures
        {
            get => PlayerPrefs.GetString("tokenPictures", "").Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries);
            set { PlayerPrefs.SetString("tokenPictures", string.Join(",", value)); PlayerPrefs.Save(); }
        }

        // Every sound that is not music.
        public static bool Sounds
        {
            get => PlayerPrefs.GetInt(SoundsKey, 1) == 1;
            set { PlayerPrefs.SetInt(SoundsKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        // No screen shake. (More motion effects can follow this switch later.)
        public static bool ReduceMotion
        {
            get => PlayerPrefs.GetInt(ReduceMotionKey, 0) == 1;
            set { PlayerPrefs.SetInt(ReduceMotionKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        // No full-screen flash; the glow at the tear line is only a faint tint.
        public static bool ReduceFlashing
        {
            get => PlayerPrefs.GetInt(ReduceFlashingKey, 0) == 1;
            set { PlayerPrefs.SetInt(ReduceFlashingKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }
    }
}
