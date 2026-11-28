using UnityEngine;

namespace BocaDelValle
{
    /// <summary>Configuración de un modo de juego (Demo / Normal). Se edita como asset en el Inspector.</summary>
    [CreateAssetMenu(menuName = "Boca del Valle/Modo de juego")]
    public class ModeConfig : ScriptableObject
    {
        public string displayName = "Demo";
        [TextArea] public string description;
        [Tooltip("Días que hay que cumplir para ganar. 0 = modo infinito (sin victoria).")]
        public int daysToWin = 3;
        [Tooltip("Duración del día en segundos. Después empieza la noche (sin límite de tiempo).")]
        public float dayDuration = 90f;
        [Tooltip("Cuota de cada día. Si el juego dura más días que la lista, la última cuota crece con quotaGrowth.")]
        public int[] quotas = { 10, 30, 60 };
        public float quotaGrowth = 1.4f;
        public int startCoins;
        public int startPoints;

        public bool Infinite => daysToWin <= 0;

        public int QuotaForDay(int day)
        {
            if (quotas == null || quotas.Length == 0) return 0;
            if (day <= quotas.Length) return quotas[Mathf.Max(0, day - 1)];
            return Mathf.RoundToInt(quotas[quotas.Length - 1] * Mathf.Pow(quotaGrowth, day - quotas.Length));
        }
    }
}
