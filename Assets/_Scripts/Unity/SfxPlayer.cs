using UnityEngine;

namespace MtgPaiGow.Client
{
    // Plays the game's five sounds. One instance sits in the scene; others call SfxPlayer.Tear() etc.
    // They do nothing if there is no instance (for example in a test scene), so sound is never required.
    [RequireComponent(typeof(AudioSource))]
    public class SfxPlayer : MonoBehaviour
    {
        [SerializeField] private AudioClip tear, flip, away, rare, mythic;

        private static SfxPlayer _instance;
        private AudioSource _source;

        private void Awake()
        {
            _instance = this;
            _source = GetComponent<AudioSource>();
        }

        private void OnDestroy() { if (_instance == this) _instance = null; }

        public static void Tear() => Play(_instance?.tear);
        public static void Flip() => Play(_instance?.flip);
        public static void Away() => Play(_instance?.away);
        public static void Rare() => Play(_instance?.rare);
        public static void Mythic() => Play(_instance?.mythic);

        // PlayOneShot lets sounds overlap instead of cutting each other off.
        private static void Play(AudioClip clip)
        {
            if (_instance != null && clip != null) _instance._source.PlayOneShot(clip);
        }
    }
}
