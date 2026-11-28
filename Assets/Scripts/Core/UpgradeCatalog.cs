using System.Collections.Generic;
using UnityEngine;

namespace BocaDelValle
{
    /// <summary>Lista ordenada de las mejoras que aparecen en la mesa de mejoras.</summary>
    [CreateAssetMenu(menuName = "Boca del Valle/Catálogo de mejoras")]
    public class UpgradeCatalog : ScriptableObject
    {
        public List<UpgradeDef> upgrades = new List<UpgradeDef>();

        public UpgradeDef Get(UpgradeId id)
        {
            foreach (var u in upgrades)
                if (u != null && u.id == id) return u;
            return null;
        }
    }
}
