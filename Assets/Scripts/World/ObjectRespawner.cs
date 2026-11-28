using System.Collections.Generic;
using UnityEngine;

namespace BocaDelValle
{
    /// <summary>
    /// Para que los puntos nunca se acaben (y no quedarse trabado sin poder pagar "Romper muro"),
    /// cada mañana vuelve a aparecer parte de lo que el agujero se comió: piedras, hongos, sillas,
    /// árboles... en su lugar original, si está libre. La fruta no cuenta (la dan los arbustos) y
    /// los bloques de los muros tampoco.
    /// </summary>
    public class ObjectRespawner : MonoBehaviour
    {
        [Tooltip("Fracción de lo comido que reaparece cada mañana")]
        [Range(0f, 1f)] public float respawnFraction = 0.5f;
        [Tooltip("Siempre reaparecen al menos estos (si faltan)")]
        public int minPerMorning = 6;

        class Slot
        {
            public Edible instance;
            public string key;
            public Transform parent;
            public Vector3 pos;
            public Quaternion rot;
            public Vector3 scale;
        }

        readonly List<Slot> slots = new List<Slot>();
        readonly Dictionary<string, Edible> templates = new Dictionary<string, Edible>();
        readonly List<Slot> missing = new List<Slot>();
        Transform templateRoot;
        int blockMask;

        void Start()
        {
            blockMask = ~((1 << Layers.Ground) | (1 << Layers.IgnoreRaycast) | (1 << Layers.Coin) | (1 << Layers.HoleBlocker));
            // Copias desactivadas de cada tipo, tomadas antes de que nada cambie (sirven de molde)
            templateRoot = new GameObject("MoldesReaparicion").transform;
            templateRoot.gameObject.SetActive(false);
            foreach (var e in FindObjectsByType<Edible>())
            {
                if (e.kind != EdibleKind.Object || e.GetComponentInParent<BreakableWall>() != null) continue;
                string key = e.gameObject.name;
                if (!templates.ContainsKey(key))
                {
                    var t = Instantiate(e, templateRoot);
                    t.name = key;
                    templates[key] = t;
                }
                slots.Add(new Slot
                {
                    instance = e, key = key, parent = e.transform.parent,
                    pos = e.transform.position, rot = e.transform.rotation, scale = e.transform.localScale
                });
            }
            GameManager.I.PhaseChanged += OnPhase;
        }

        void OnPhase(GamePhase p)
        {
            if (p == GamePhase.Day && GameManager.I.Day > 1) RespawnSome();
        }

        void RespawnSome()
        {
            missing.Clear();
            foreach (var s in slots) if (s.instance == null) missing.Add(s); // destruido = se lo comió el agujero
            if (missing.Count == 0) return;
            int want = Mathf.Min(missing.Count, Mathf.Max(minPerMorning, Mathf.CeilToInt(missing.Count * respawnFraction)));
            // Orden al azar para que no reaparezca siempre lo mismo
            for (int i = missing.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (missing[i], missing[j]) = (missing[j], missing[i]);
            }
            int done = 0;
            foreach (var s in missing)
            {
                if (done >= want) break;
                if (!IsFree(s)) continue;
                var e = Instantiate(templates[s.key], s.pos, s.rot, s.parent);
                e.name = s.key;
                e.transform.localScale = s.scale;
                s.instance = e;
                done++;
            }
            if (done > 0)
                GameManager.I.ShowToast($"Durante la noche reaparecieron {done} objetos", new Color(0.55f, 0.85f, 1f));
        }

        bool IsFree(Slot s)
        {
            var hole = Hole.Instance;
            if (hole != null)
            {
                Vector3 h = hole.transform.position;
                // Radio del agujero despierto (de mañana todavía está creciendo desde el tamaño "dormido")
                float r = hole.radiusByLevel[Mathf.Clamp(GameManager.I.HoleLevel, 1, hole.radiusByLevel.Length - 1)];
                if (new Vector2(s.pos.x - h.x, s.pos.z - h.z).magnitude < r + 2.5f) return false;
            }
            var pc = PlayerController.Instance;
            if (pc != null && (pc.transform.position - s.pos).sqrMagnitude < 4f) return false;
            // Nada encima (la casa si se mudó ahí, otro objeto, el jugador...)
            return !Physics.CheckSphere(s.pos + Vector3.up * 0.9f, 0.7f, blockMask, QueryTriggerInteraction.Ignore);
        }
    }
}
