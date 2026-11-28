using UnityEngine;

namespace BocaDelValle
{
    /// <summary>
    /// Muro de piedra que tapa el paso entre zonas. Sus bloques son objetos físicos quietos;
    /// al romperlo salen disparados (fuerza de explosión), se levanta polvo y los bloques pasan
    /// a ser comestibles (1 punto cada uno).
    /// </summary>
    public class BreakableWall : MonoBehaviour
    {
        public Edible[] pieces = new Edible[0];
        public ParticleSystem dustFx;
        public float force = 9f;

        public bool Broken { get; private set; }

        void Start()
        {
            foreach (var p in pieces)
                if (p != null) p.enabled = false; // no comestibles mientras el muro está en pie
        }

        public void Break(string zoneName)
        {
            if (Broken) return;
            Broken = true;
            Vector3 origin = transform.position - transform.forward * 2f + Vector3.up;
            foreach (var p in pieces)
            {
                if (p == null) continue;
                p.enabled = true;
                p.Release();
                p.Body.AddExplosionForce(force, origin, 12f, 0.4f, ForceMode.VelocityChange);
                p.Body.AddTorque(Random.insideUnitSphere * 3f, ForceMode.VelocityChange);
            }
            if (dustFx != null) dustFx.Play();
            AudioManager.Play(Sfx.WallBreak);
            GameManager.I.Say($"¡El muro se derrumbó! Se abrió el paso hacia {zoneName}");
        }
    }
}
