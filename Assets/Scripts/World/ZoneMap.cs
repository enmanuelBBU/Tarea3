using UnityEngine;

namespace BocaDelValle
{
    /// <summary>
    /// El valle está dividido en 4 zonas (cuadrantes del terreno) separadas por cerros.
    /// Cada mejora "Romper muro" derrumba el muro de piedra que tapa el paso a la siguiente zona.
    ///   0 Pradera (SO, inicio)  -> 1 Cantera (SE) -> 2 Bosque (NE) -> 3 Granja (NO)
    /// </summary>
    public class ZoneMap : MonoBehaviour
    {
        public float mapSize = 130f;
        public float border = 14f;
        public string[] zoneNames = { "la Pradera", "la Cantera", "el Bosque", "la Granja" };
        [Tooltip("walls[i] abre la zona i+1")]
        public BreakableWall[] walls = new BreakableWall[3];
        [Tooltip("Rectángulos (x, z, ancho, largo) donde el agujero no puede entrar, por ejemplo la casa.")]
        public Rect[] noHoleAreas = new Rect[0];

        void Start()
        {
            GameManager.I.UpgradeBought += OnUpgrade;
        }

        void OnUpgrade(UpgradeId id, int level)
        {
            if (id != UpgradeId.BreakWall) return;
            int i = level - 1;
            if (i >= 0 && i < walls.Length && walls[i] != null) walls[i].Break(zoneNames[i + 1]);
        }

        public int ZoneAt(Vector3 p)
        {
            float h = mapSize * 0.5f;
            bool east = p.x >= h, north = p.z >= h;
            if (!east && !north) return 0;
            if (east && !north) return 1;
            if (east) return 2;
            return 3;
        }

        public bool IsUnlocked(int zone) => zone == 0 || (GameManager.I != null && GameManager.I.WallsBroken >= zone);

        public bool IsNoHoleArea(Vector3 p)
        {
            foreach (var r in noHoleAreas)
                if (r.Contains(new Vector2(p.x, p.z))) return true;
            return false;
        }

        public bool InsidePlayableArea(Vector3 p, float margin)
        {
            float lo = border + margin, hi = mapSize - border - margin;
            return p.x > lo && p.x < hi && p.z > lo && p.z < hi;
        }
    }
}
