using System;
using UnityEngine;

namespace BocaDelValle
{
    /// <summary>
    /// Ajustes del jugador, guardados en PlayerPrefs (se mantienen entre partidas y al reiniciar).
    /// </summary>
    public static class GameSettings
    {
        const string VacuumKey = "ajuste_aspiradora_solo_frutas";
        const string HandsKey = "ajuste_mano_solo_frutas";

        public static event Action Changed;

        // Se leen de PlayerPrefs una sola vez (la aspiradora los consulta en cada paso de física)
        static bool loaded, vacuumFruitOnly, handsFruitOnly;

        static void Load()
        {
            if (loaded) return;
            loaded = true;
            vacuumFruitOnly = PlayerPrefs.GetInt(VacuumKey, 0) == 1;
            handsFruitOnly = PlayerPrefs.GetInt(HandsKey, 0) == 1;
        }

        /// <summary>La aspiradora solo atrae fruta (y monedas), no rocas, sillas, árboles...</summary>
        public static bool VacuumFruitOnly
        {
            get { Load(); return vacuumFruitOnly; }
            set { Load(); vacuumFruitOnly = value; Save(VacuumKey, value); }
        }

        /// <summary>La mano solo agarra fruta.</summary>
        public static bool HandsFruitOnly
        {
            get { Load(); return handsFruitOnly; }
            set { Load(); handsFruitOnly = value; Save(HandsKey, value); }
        }

        static void Save(string key, bool value)
        {
            PlayerPrefs.SetInt(key, value ? 1 : 0);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        // ------------------------------------------------------------------ sonido

        const string MusicOnKey = "ajuste_musica", SfxOnKey = "ajuste_efectos";
        const string MusicVolKey = "ajuste_volumen_musica", SfxVolKey = "ajuste_volumen_efectos";
        static bool soundLoaded, musicOn, sfxOn;
        static float musicVolume, sfxVolume;

        static void LoadSound()
        {
            if (soundLoaded) return;
            soundLoaded = true;
            musicOn = PlayerPrefs.GetInt(MusicOnKey, 1) == 1;
            sfxOn = PlayerPrefs.GetInt(SfxOnKey, 1) == 1;
            musicVolume = PlayerPrefs.GetFloat(MusicVolKey, 1f);
            sfxVolume = PlayerPrefs.GetFloat(SfxVolKey, 1f);
        }

        public static bool MusicOn
        {
            get { LoadSound(); return musicOn; }
            set { LoadSound(); musicOn = value; Save(MusicOnKey, value); }
        }

        public static bool SfxOn
        {
            get { LoadSound(); return sfxOn; }
            set { LoadSound(); sfxOn = value; Save(SfxOnKey, value); }
        }

        /// <summary>0..1. Mientras se arrastra el control no se escribe a disco; se guarda con Flush() al cerrar los ajustes.</summary>
        public static float MusicVolume
        {
            get { LoadSound(); return musicVolume; }
            set { LoadSound(); musicVolume = Mathf.Clamp01(value); PlayerPrefs.SetFloat(MusicVolKey, musicVolume); Changed?.Invoke(); }
        }

        public static float SfxVolume
        {
            get { LoadSound(); return sfxVolume; }
            set { LoadSound(); sfxVolume = Mathf.Clamp01(value); PlayerPrefs.SetFloat(SfxVolKey, sfxVolume); Changed?.Invoke(); }
        }

        /// <summary>Multiplicador final de la música (0 si está apagada).</summary>
        public static float MusicMultiplier => MusicOn ? MusicVolume : 0f;
        /// <summary>Multiplicador final de los efectos (0 si están apagados).</summary>
        public static float SfxMultiplier => SfxOn ? SfxVolume : 0f;

        public static void Flush() => PlayerPrefs.Save();

        /// <summary>¿Puede la aspiradora (vacuum=true) o la mano (false) tomar este objeto según los ajustes?</summary>
        public static bool Allows(Edible e, bool vacuum)
        {
            bool fruitOnly = vacuum ? VacuumFruitOnly : HandsFruitOnly;
            return !fruitOnly || e.kind == EdibleKind.Fruit;
        }
    }
}
