using UnityEngine;
using MtgPaiGow.Core;

namespace MtgPaiGow.Client
{
    // Plays the game's sounds and the battle music. One instance sits in the scene; others call SfxPlayer.Tear() etc.
    // They do nothing if there is no instance (for example in a test scene), so sound is never required.
    [RequireComponent(typeof(AudioSource))]
    public class SfxPlayer : MonoBehaviour
    {
        [SerializeField] private AudioClip tear, flip, away, rare, mythic;
        [SerializeField] private AudioClip hit, hitHeavy, stoneBreak, win, loss, draw, battleMusic;
        [SerializeField, Range(0f, 1f)] private float musicVolume = 0.35f;

        private static SfxPlayer _instance;
        private AudioSource _source, _music;

        private void Awake()
        {
            _instance = this;
            _source = GetComponent<AudioSource>();
            _music = gameObject.AddComponent<AudioSource>(); // its own source: PlayOneShot cannot loop
            _music.playOnAwake = false;
            _music.loop = true;
        }

        private void OnDestroy() { if (_instance == this) _instance = null; }

        public static void Tear() => Play(_instance?.tear);
        public static void Flip() => Play(_instance?.flip);
        public static void Away() => Play(_instance?.away);
        public static void Rare() => Play(_instance?.rare);
        public static void Mythic() => Play(_instance?.mythic);

        public static void Hit(bool heavy) => Play(heavy ? _instance?.hitHeavy : _instance?.hit);
        public static void StoneBreak() => Play(_instance?.stoneBreak);
        public static void Jingle(Outcome match) =>
            Play(match == Outcome.Win ? _instance?.win : match == Outcome.Loss ? _instance?.loss : _instance?.draw);

        /// <summary>Starts the looping battle music from the beginning, or stops it.</summary>
        public static void BattleMusic(bool on)
        {
            if (_instance == null || _instance.battleMusic == null || _instance._music == null) return;
            _instance._music.clip = _instance.battleMusic;
            _instance._music.volume = _instance.musicVolume;
            _instance._music.mute = !GameSettings.Music; // muted, not stopped: switching it on again is heard at once
            if (on) _instance._music.Play(); else _instance._music.Stop();
        }

        /// <summary>Call after the music setting changed.</summary>
        public static void ApplySettings()
        {
            if (_instance != null && _instance._music != null) _instance._music.mute = !GameSettings.Music;
        }

        // PlayOneShot lets sounds overlap instead of cutting each other off.
        private static void Play(AudioClip clip)
        {
            if (_instance != null && clip != null && GameSettings.Sounds) _instance._source.PlayOneShot(clip);
        }
    }
}
