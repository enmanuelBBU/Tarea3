using UnityEngine;

namespace BocaDelValle
{
    /// <summary>Una mejora de la tienda: qué hace, con qué moneda se paga y cuánto cuesta cada nivel.</summary>
    [CreateAssetMenu(menuName = "Boca del Valle/Mejora")]
    public class UpgradeDef : ScriptableObject
    {
        public UpgradeId id;
        public string title;
        [TextArea] public string description;
        public Currency currency;
        [Tooltip("Precio de cada nivel. La cantidad de elementos es el nivel máximo.")]
        public int[] costs = { 5 };
        [Tooltip("Mejoras que deben tener al menos nivel 1 antes de poder comprar esta.")]
        public UpgradeId[] requires = new UpgradeId[0];

        public int MaxLevel => costs == null ? 0 : costs.Length;
    }
}
