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

            float side = 1f;
            var player = PlayerController.Instance;
            if (player != null && Vector3.Dot(transform.forward, transform.position - player.transform.position) < 0f)
                side = -1f;

            // Altura relativa de cada bloque (0 base .. 1 almenas) para repartir la caída sin tapar la puerta.
            float minY = float.MaxValue, maxY = float.MinValue;
            foreach (var p in pieces)
            {
                if (p == null) continue;
                float ly = transform.InverseTransformPoint(p.transform.position).y;
                if (ly < minY) minY = ly;
                if (ly > maxY) maxY = ly;
            }
            float spanY = Mathf.Max(0.1f, maxY - minY);

            // Al arrancar el derrumbe los bloques están pegados entre sí, a las torres y enterrados ~0,2 m en el suelo:
            // ignoramos esas colisiones durante 0,18 s para que despeguen limpios sin trabarse en el vano.
            int launchMask = (1 << 0) | (1 << Layers.Ground) | (1 << Layers.Structure);

            for (int i = 0; i < pieces.Length; i++)
            {
                var p = pieces[i];
                if (p == null) continue;
                // Al romperse, se elimina la mitad de los ladrillos (alternados) para no llenar la zona de restos
                if (i % 2 == 1)
                {
                    Destroy(p.gameObject);
                    pieces[i] = null;
                    continue;
                }
                p.enabled = true;
                p.Release();
                if (p.Colliders != null)
                    foreach (var col in p.Colliders)
                        if (col != null) col.excludeLayers |= launchMask;
                if (p.Body == null) continue;

                Vector3 local = transform.InverseTransformPoint(p.transform.position);
                float t = Mathf.Clamp01((local.y - minY) / spanY);

                // La base sale más rápida y alta para despejar por completo la puerta;
                // las hiladas superiores (ya altas) caen a distancia similar formando escombros en la zona nueva.
                float fwd = Mathf.Lerp(force * 1.15f, force * 0.85f, t) + Random.Range(-0.8f, 0.8f);
                float up = Mathf.Lerp(5.8f, 3.2f, t) + Random.Range(-0.5f, 0.5f);
                // Ligero abanico sin empujar los bordes hacia las torres
                float lat = Mathf.Clamp(local.x * 0.25f, -1.2f, 1.2f) + Random.Range(-0.8f, 0.8f);

                p.Body.linearVelocity = transform.forward * (side * fwd)
                                      + transform.right * lat
                                      + Vector3.up * up;
                p.Body.angularVelocity = Random.insideUnitSphere * 4.5f;
            }

            StartCoroutine(RestoreCollisions(launchMask));
            if (dustFx != null) dustFx.Play();
            AudioManager.Play(Sfx.WallBreak);
            GameManager.I.Say($"¡El muro se derrumbó! Se abrió el paso hacia {zoneName}");
        }

        System.Collections.IEnumerator RestoreCollisions(int mask)
        {
            yield return new WaitForSeconds(0.18f);
            foreach (var p in pieces)
            {
                if (p == null || p.Colliders == null) continue;
                foreach (var col in p.Colliders)
                    if (col != null) col.excludeLayers &= ~mask;
            }
        }
    }
}
