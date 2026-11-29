using UnityEngine;

namespace BocaDelValle
{
    public enum Sfx { Gulp, Coin, Pickup, Throw, Buy, WallBreak, VacuumPop, Shoot, Sleep, Defeat, Victory, Error, Spit, Night, Morning, Click, Jump }

    /// <summary>Música ambiental (día / noche con fundido) y efectos de sonido 2D.</summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager I { get; private set; }

        public AudioClip dayMusic;
        public AudioClip nightMusic;
        [Tooltip("Un clip por cada valor del enum Sfx, en el mismo orden.")]
        public AudioClip[] sfxClips = new AudioClip[17];
        [Range(0, 1)] public float musicVolume = 0.45f;
        [Range(0, 1)] public float sfxVolume = 0.9f;

        AudioSource musicA, musicB;
        AudioSource[] pool;
        int next;
        float fade = 1f; // 1 = suena A, 0 = suena B

        void Awake()
        {
            I = this;
            musicA = CreateSource(true);
            musicB = CreateSource(true);
            pool = new AudioSource[8];
            for (int i = 0; i < pool.Length; i++) pool[i] = CreateSource(false);
            musicA.clip = dayMusic;
            musicB.clip = nightMusic;
            musicA.Play();
            musicB.Play();
        }

        void Start()
        {
            if (GameManager.I != null) GameManager.I.PhaseChanged += OnPhase;
        }

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        AudioSource CreateSource(bool loop)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = loop;
            s.spatialBlend = 0f;
            return s;
        }

        void OnPhase(GamePhase p) { }

        float doomSilence = 1f;

        void Update()
        {
            var gm = GameManager.I;
            bool night = gm != null && (gm.Phase == GamePhase.Night ||
                         (gm.Phase == GamePhase.Summary && gm.DayElapsed >= gm.DayDuration));
            fade = Mathf.MoveTowards(fade, night ? 0f : 1f, Time.unscaledDeltaTime / 2.5f);
            bool silent = gm != null && (gm.NightDoomActive || gm.Phase == GamePhase.GameOver);
            doomSilence = Mathf.MoveTowards(doomSilence, silent ? 0f : 1f, Time.unscaledDeltaTime / 2.5f);
            // Volumen y encendido de la música según los Ajustes
            float m = musicVolume * GameSettings.MusicMultiplier * doomSilence;
            musicA.volume = m * fade;
            musicB.volume = m * (1f - fade) * 0.9f;
        }

        public static void Play(Sfx s, float pitch = 1f, float volume = 1f)
        {
            if (I == null) return;
            float mul = GameSettings.SfxMultiplier; // efectos apagados o con volumen bajo en los Ajustes
            if (mul <= 0.001f) return;
            int idx = (int)s;
            if (I.sfxClips == null || idx >= I.sfxClips.Length || I.sfxClips[idx] == null) return;
            var src = I.pool[I.next];
            I.next = (I.next + 1) % I.pool.Length;
            src.pitch = pitch;
            src.PlayOneShot(I.sfxClips[idx], volume * I.sfxVolume * mul);
        }
    }
}
