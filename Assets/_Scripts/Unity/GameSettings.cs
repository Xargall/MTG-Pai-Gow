using UnityEngine;

namespace MtgPaiGow.Client
{
    // Comfort options, saved with PlayerPrefs. Effects read them each time they start, so a change applies at once.
    // There is no settings screen yet: until then they can be set in code or in the editor.
    public static class GameSettings
    {
        private const string ReduceMotionKey = "reduceMotion", ReduceFlashingKey = "reduceFlashing";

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
