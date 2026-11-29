using UnityEngine;
using UnityEngine.Rendering;

namespace BocaDelValle
{
    /// <summary>
    /// Iluminación coherente con la fase: el sol recorre el cielo durante el día y al llegar la noche
    /// todo se vuelve muy oscuro (luz ambiental casi nula, niebla negra, skybox nocturno).
    /// Solo quedan el farol del jugador, las ventanas de la casa y el brillo de las monedas.
    /// </summary>
    public class DayNightCycle : MonoBehaviour
    {
        public Light sun;
        public Material daySkybox;
        public Material nightSkybox;
        public Light lantern;
        public Light houseLight;

        [Header("Día")]
        public Color ambientSky = new Color(0.62f, 0.7f, 0.85f);
        public Color ambientEquator = new Color(0.5f, 0.55f, 0.5f);
        public Color ambientGround = new Color(0.3f, 0.27f, 0.22f);
        public Color fogDay = new Color(0.72f, 0.8f, 0.9f);
        public float fogDensityDay = 0.0035f;
        public Gradient sunColor;

        [Header("Noche")]
        public Color ambientNight = new Color(0.012f, 0.016f, 0.035f);
        public Color fogNight = new Color(0.005f, 0.007f, 0.016f);
        public float fogDensityNight = 0.05f;
        public Color moonColor = new Color(0.45f, 0.55f, 0.9f);
        public float moonIntensity = 0.04f;

        public float lanternIntensity = 3.2f;
        public float houseLightIntensity = 3.5f;

        float night01;
        bool usingNightSky;

        void Reset()
        {
            sunColor = new Gradient();
            sunColor.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.72f, 0.5f), 0f), new GradientColorKey(new Color(1f, 0.96f, 0.88f), 0.25f),
                        new GradientColorKey(new Color(1f, 0.96f, 0.88f), 0.7f), new GradientColorKey(new Color(1f, 0.55f, 0.3f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        }

        void Awake()
        {
            if (sunColor == null || sunColor.colorKeys.Length < 2) Reset();
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.ambientMode = AmbientMode.Trilight;
        }

        void Update()
        {
            var gm = GameManager.I;
            float t = 0.35f; // hora del día 0..1 (en el menú se ve una mañana)
            float targetNight = 0f;
            if (gm != null && gm.Mode != null)
            {
                t = Mathf.Clamp01(gm.DayElapsed / gm.DayDuration);
                bool nightPhase = gm.Phase == GamePhase.Night || (gm.Phase != GamePhase.Day && t >= 1f);
                targetNight = nightPhase ? 1f : 0f;
            }
            night01 = Mathf.MoveTowards(night01, targetNight, Time.deltaTime / 3f);
            float n = Mathf.SmoothStep(0f, 1f, night01);

            float vis = gm != null ? 1f - gm.Blackout01 : 1f;
            float lanternMul = gm != null ? gm.LanternDimMultiplier : 1f;

            // Sol: sale por el este, cruza el cielo y se pone (elevación 12° -> 168°)
            float elev = Mathf.Lerp(12f, 168f, t);
            Quaternion sunRot = Quaternion.Euler(elev, -35f, 0f);
            Quaternion moonRot = Quaternion.Euler(55f, 150f, 0f);
            sun.transform.rotation = Quaternion.Slerp(sunRot, moonRot, n);
            float dayIntensity = Mathf.Lerp(0.55f, 1.25f, Mathf.Sin(Mathf.PI * t));
            sun.intensity = Mathf.Lerp(dayIntensity, moonIntensity, n) * vis;
            sun.color = Color.Lerp(sunColor.Evaluate(t), moonColor, n);
            sun.shadowStrength = Mathf.Lerp(0.85f, 0.2f, n);

            // Atardecer: el cielo y el ambiente se apagan un poco antes de la noche
            float dusk = Mathf.InverseLerp(0.75f, 1f, t);
            float dayLight = Mathf.Lerp(1f, 0.55f, dusk);
            RenderSettings.ambientSkyColor = Color.Lerp(ambientSky * dayLight, ambientNight, n) * vis;
            RenderSettings.ambientEquatorColor = Color.Lerp(ambientEquator * dayLight, ambientNight * 0.8f, n) * vis;
            RenderSettings.ambientGroundColor = Color.Lerp(ambientGround * dayLight, ambientNight * 0.5f, n) * vis;
            RenderSettings.fogColor = Color.Lerp(Color.Lerp(fogDay, new Color(0.9f, 0.6f, 0.45f), dusk * 0.6f), fogNight, n) * vis;
            RenderSettings.fogDensity = Mathf.Lerp(fogDensityDay, fogDensityNight, n);

            // Skybox: se oscurece al atardecer y se cambia por el nocturno
            bool wantNight = n > 0.5f;
            if (wantNight != usingNightSky)
            {
                usingNightSky = wantNight;
                RenderSettings.skybox = wantNight ? nightSkybox : daySkybox;
            }
            if (daySkybox != null) daySkybox.SetFloat("_Exposure", Mathf.Lerp(1f, 0.45f, dusk) * Mathf.Lerp(1f, 0.2f, n) * vis);
            if (nightSkybox != null) nightSkybox.SetFloat("_Exposure", Mathf.Lerp(0.2f, 0.9f, n) * vis);

            if (lantern != null)
            {
                lantern.enabled = n > 0.02f && lanternMul > 0.005f;
                lantern.intensity = lanternIntensity * n * lanternMul;
            }
            if (houseLight != null) houseLight.intensity = Mathf.Lerp(0.6f, houseLightIntensity, n) * vis;
        }

        void OnDisable()
        {
            if (daySkybox != null) daySkybox.SetFloat("_Exposure", 1f);
        }
    }
}
