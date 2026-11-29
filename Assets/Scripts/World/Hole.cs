using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BocaDelValle
{
    /// <summary>
    /// El agujero. Técnica de "agujero falso" (como Donut County / Hole.io):
    ///  - Un disco negro sobre el terreno es lo que se ve.
    ///  - Cuando el centro de un objeto que cabe entra en el radio, se desactiva su colisión con el
    ///    terreno (Physics.IgnoreCollision) y cae por gravedad dentro de un pozo bajo el suelo.
    ///  - Un anillo de colisión alrededor del borde sostiene la parte del objeto que queda afuera,
    ///    así los objetos se inclinan y ruedan hacia adentro de forma natural.
    ///  - Al llegar al fondo se consume: la fruta hace que escupa una moneda; los objetos dan puntos.
    /// El agujero se puede llamar para que se deslice hacia el jugador, dentro de un radio de alcance.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Hole : MonoBehaviour
    {
        public static Hole Instance { get; private set; }

        [Header("Referencias")]
        public Terrain terrain;
        public ZoneMap zones;
        public MeshFilter diskFilter;
        public MeshFilter edgeFilter;
        public MeshCollider rimCollider;
        public MeshCollider tubeCollider;
        public CapsuleCollider blocker;
        public CapsuleCollider sensor;
        public LineRenderer rangeLine;
        public ParticleSystem swallowFx;
        public ParticleSystem motesFx;
        public Coin coinPrefab;

        [Header("Forma")]
        public float[] radiusByLevel = { 0f, 0.65f, 1.05f, 1.55f, 2.15f, 2.85f, 3.55f, 4.25f };
        public float sleepingRadius = 0.30f;
        public float pitDepth = 6f;
        public float rimWidth = 2.5f;
        [Tooltip("Margen extra: un objeto que cabe empieza a caer si su centro está a esta distancia del borde visible")]
        public float edgeGrace = 0.12f;
        public int segments = 40;

        [Header("Movimiento")]
        public float moveSpeed = 3f;
        public float maxSlope = 32f;

        public float Radius => currentRadius;
        public Vector3 Origin => origin;
        public bool IsMoving => target.HasValue;
        public bool Awake01 => awake;
        /// <summary>Valor total de monedas que el agujero está a punto de escupir (durante el retardo de SpitCoin).</summary>
        public int PendingCoinValue { get; private set; }
        /// <summary>True si todavía hay alguna fruta cayendo dentro del pozo del agujero.</summary>
        public bool HasFallingFruit
        {
            get
            {
                foreach (var e in falling)
                    if (e != null && !e.Consumed && e.kind == EdibleKind.Fruit) return true;
                return false;
            }
        }

        Rigidbody body;
        TerrainCollider terrainCollider;
        Vector3 origin;
        Vector3? target;
        float currentRadius;
        bool awake = true;
        float builtRadius = -1f;
        Vector3 builtPos;
        float drawnRange = -1f;
        float lastBlockedMsg;

        readonly HashSet<Edible> nearby = new HashSet<Edible>();
        readonly HashSet<Edible> falling = new HashSet<Edible>();
        readonly List<Edible> scratch = new List<Edible>();

        Mesh diskMesh, edgeMesh, rimMesh, tubeMesh;

        void Awake()
        {
            Instance = this;
            body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            terrainCollider = terrain.GetComponent<TerrainCollider>();
            origin = transform.position;
            diskMesh = NewMesh("HoleDisk"); edgeMesh = NewMesh("HoleEdge");
            rimMesh = NewMesh("HoleRim"); tubeMesh = NewMesh("HoleTube");
            diskFilter.sharedMesh = diskMesh;
            edgeFilter.sharedMesh = edgeMesh;
        }

        static Mesh NewMesh(string n)
        {
            var m = new Mesh { name = n };
            m.MarkDynamic();
            return m;
        }

        void Start()
        {
            GameManager.I.PhaseChanged += OnPhase;
            currentRadius = radiusByLevel[1];
            var p = transform.position;
            p.y = GroundHeight(p);
            transform.position = p;
            body.position = p;
            Rebuild(p);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void OnPhase(GamePhase phase)
        {
            awake = phase == GamePhase.Day || phase == GamePhase.Menu;
            if (!awake) target = null;
            var em = motesFx != null ? motesFx.emission : default;
            if (motesFx != null) em.enabled = awake;
        }

        // ------------------------------------------------------------------ movimiento

        /// <summary>Llama al agujero: se desliza hacia la posición del jugador.</summary>
        public void CallTo(Vector3 worldPos)
        {
            if (!awake)
            {
                GameManager.I.Say("El agujero duerme. Vuelve a llamarlo mañana");
                AudioManager.Play(Sfx.Error);
                return;
            }
            target = worldPos;
        }

        public void StopMoving() => target = null;

        string BlockReason(Vector3 p)
        {
            float dist = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(origin.x, origin.z));
            if (dist > GameManager.I.HoleRange) return "El agujero no puede alejarse más. Mejora su alcance";
            if (zones != null && !zones.IsUnlocked(zones.ZoneAt(p))) return "Un muro bloquea el paso del agujero";
            // Muralla: permite meter hasta la mitad del agujero contra la muralla (solo el centro no la cruza fuera de las puertas)
            if (zones != null && zones.HitsWall(p, 0.05f) && zones.WallClearance(p) < zones.WallClearance(body.position))
                return zones.InAnyGate(p)
                    ? "Un muro bloquea el paso del agujero"
                    : "La muralla no deja pasar al agujero: llévalo por la puerta";
            // Casa: solo el centro no entra en la huella real de la casa (hasta la mitad del agujero puede meterse bajo el borde)
            if (zones != null && zones.IsNoHoleArea(p) && !zones.IsNoHoleArea(body.position))
                return "El agujero no puede entrar en la casa";
            if (zones != null && !zones.InsidePlayableArea(p, 0.5f)) return "El agujero no puede salir del valle";
            Vector3 tp = terrain.transform.position;
            var td = terrain.terrainData;
            float steep = td.GetSteepness((p.x - tp.x) / td.size.x, (p.z - tp.z) / td.size.z);
            float curSteep = td.GetSteepness((body.position.x - tp.x) / td.size.x, (body.position.z - tp.z) / td.size.z);
            if (steep > maxSlope && steep >= curSteep) return "El terreno es demasiado empinado para el agujero";
            return null;
        }

        /// <summary>
        /// ¿Puede quedar el agujero (de su tamaño actual, ya despierto) en p? Sin contar el alcance.
        /// avoid: zona que debe esquivar (la casa en su lugar nuevo). Devuelve null si sirve.
        /// </summary>
        public string SpotProblem(Vector3 p, Rect avoid)
        {
            float r = radiusByLevel[Mathf.Clamp(GameManager.I.HoleLevel, 1, radiusByLevel.Length - 1)];
            var avoidGrown = new Rect(avoid.x - r, avoid.y - r, avoid.width + 2f * r, avoid.height + 2f * r);
            if (avoidGrown.Contains(new Vector2(p.x, p.z))) return "El agujero no cabe junto a la casa";
            if (zones != null && !zones.IsUnlocked(zones.ZoneAt(p))) return "El agujero no puede ir a una zona cerrada";
            if (zones != null && zones.WallClearance(p, false) < r + 0.5f) return "El agujero no cabe junto a la muralla";
            if (zones != null && !zones.InsidePlayableArea(p, r + 1f)) return "El agujero quedaría fuera del valle";
            Vector3 tp = terrain.transform.position;
            var td = terrain.terrainData;
            for (int i = 0; i < 9; i++)
            {
                // Centro y 8 puntos del borde: todo el disco debe quedar en terreno suave
                Vector3 q = i == 0 ? p : p + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * r;
                if (td.GetSteepness((q.x - tp.x) / td.size.x, (q.z - tp.z) / td.size.z) > maxSlope)
                    return "El terreno es muy empinado para el agujero";
            }
            return null;
        }

        /// <summary>Lleva el agujero a un lugar nuevo: ese lugar pasa a ser el centro de su alcance.</summary>
        public void Relocate(Vector3 p)
        {
            foreach (var e in new List<Edible>(falling))
                if (e != null) SetFalling(e, false);
            falling.Clear();
            nearby.Clear();
            target = null;
            p.y = GroundHeight(p);
            transform.position = p;
            body.position = p;
            origin = p;
            Rebuild(p);
            DrawRange(GameManager.I.HoleRange);
        }

        void MoveStep()
        {
            if (!target.HasValue) return;
            Vector3 p = body.position;
            Vector3 d = target.Value - p;
            d.y = 0f;
            if (d.magnitude < 0.25f) { target = null; return; }
            float step = Mathf.Min(moveSpeed * Time.fixedDeltaTime, d.magnitude);
            Vector3 dir = d.normalized;
            Vector3 next = p + dir * step;
            string reason = BlockReason(next);
            if (reason != null)
            {
                // Si el paso diagonal choca contra una pared o la casa, intenta deslizarse paralelo por X o Z
                Vector3 slideX = new Vector3(p.x + Mathf.Sign(d.x) * Mathf.Min(Mathf.Abs(d.x), step), p.y, p.z);
                Vector3 slideZ = new Vector3(p.x, p.y, p.z + Mathf.Sign(d.z) * Mathf.Min(Mathf.Abs(d.z), step));
                bool okX = Mathf.Abs(d.x) > 0.1f && BlockReason(slideX) == null;
                bool okZ = Mathf.Abs(d.z) > 0.1f && BlockReason(slideZ) == null;
                if (okX && (!okZ || Mathf.Abs(d.x) >= Mathf.Abs(d.z))) next = slideX;
                else if (okZ) next = slideZ;
                else
                {
                    target = null;
                    if (Time.time - lastBlockedMsg > 2f)
                    {
                        lastBlockedMsg = Time.time;
                        GameManager.I.Say(reason);
                    }
                    return;
                }
            }
            next.y = GroundHeight(next);
            body.MovePosition(next);
            if ((next - builtPos).sqrMagnitude > 0.0025f) Rebuild(next);
        }

        // ------------------------------------------------------------------ física de caída

        void FixedUpdate()
        {
            if (GameManager.I == null) return;
            MoveStep();
            ProcessEdibles();
        }

        readonly Collider[] overlapBuffer = new Collider[64];
        float nextScan;

        /// <summary>Busca objetos cerca de la boca (respaldo de los triggers, que no siempre se informan entre cuerpos kinematic).</summary>
        void ScanNearby(Vector3 c0)
        {
            if (Time.time < nextScan) return;
            nextScan = Time.time + 0.05f;
            int n = Physics.OverlapSphereNonAlloc(c0, currentRadius + 2.4f, overlapBuffer, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var e = overlapBuffer[i].GetComponentInParent<Edible>();
                if (e != null && e.enabled) nearby.Add(e);
            }
        }

        /// <summary>Distancia horizontal mínima del segmento [a, b] al punto c0 en XZ.</summary>
        static float SegmentDistXZ(Vector3 a, Vector3 b, Vector3 c0)
        {
            Vector2 p = new Vector2(a.x - c0.x, a.z - c0.z);
            Vector2 d = new Vector2(b.x - a.x, b.z - a.z);
            float lenSq = d.sqrMagnitude;
            float t = lenSq > 1e-6f ? Mathf.Clamp01(-Vector2.Dot(p, d) / lenSq) : 0f;
            return (p + d * t).magnitude;
        }

        void ProcessEdibles()
        {
            Vector3 c0 = body.position;
            ScanNearby(c0);
            int level = GameManager.I.HoleLevel;
            float dt = Time.fixedDeltaTime;
            float captureR = currentRadius + Mathf.Max(edgeGrace, 0.14f);
            float consumeY = c0.y - Mathf.Min(pitDepth - 0.5f, 2.2f);
            scratch.Clear();
            scratch.AddRange(nearby);
            foreach (var e in scratch)
            {
                if (e == null || !e.isActiveAndEnabled || e.Consumed)
                {
                    nearby.Remove(e);
                    falling.Remove(e);
                    continue;
                }
                if (e.IsHeld)
                {
                    if (falling.Contains(e)) SetFalling(e, false);
                    continue;
                }

                Vector3 c = e.Body.worldCenterOfMass;
                Vector3 v = e.Body.isKinematic ? Vector3.zero : e.Body.linearVelocity;
                // Usamos la base real del objeto (bounds.min.y) para la altura: los árboles miden ~7 m
                // y su centro de masa está a >3 m del suelo aunque su tronco esté apoyado en la boca.
                float bottomY = float.MaxValue;
                if (e.Colliders != null)
                {
                    foreach (var col in e.Colliders)
                        if (col != null && col.enabled) bottomY = Mathf.Min(bottomY, col.bounds.min.y);
                }
                if (bottomY == float.MaxValue) bottomY = e.transform.position.y;

                // Predice el tramo de este paso de física [c -> c + v*dt] para que lanzamientos rápidos
                // en diagonal no reboten contra el terreno ni atraviesen la boca sin detectarse.
                Vector3 nextC = c + v * dt;
                float distNow = new Vector2(c.x - c0.x, c.z - c0.z).magnitude;
                float segDist = SegmentDistXZ(c, nextC, c0);
                float minBottomY = Mathf.Min(bottomY, bottomY + v.y * dt);

                bool nearMouthHeight = minBottomY <= c0.y + 0.95f;
                bool insideNow = distNow < captureR && bottomY <= c0.y + 0.95f;
                bool entersMouth = segDist < captureR && nearMouthHeight;
                // Una vez que la base o el centro baja bajo el nivel del suelo queda comprometido a ser tragado
                // (nunca se vuelve a activar el terreno ni se pierde bajo el mapa).
                bool committed = bottomY < c0.y - 0.15f || c.y < c0.y - 0.05f;

                if (!falling.Contains(e) && distNow > currentRadius + 3.5f) { nearby.Remove(e); continue; }

                if (falling.Contains(e))
                {
                    if (!insideNow && !entersMouth && !committed)
                    {
                        SetFalling(e, false);
                    }
                    else if (!e.Body.isKinematic)
                    {
                        // Frena el impulso horizontal de lanzamientos en diagonal y guía el objeto hacia el pozo
                        Vector2 toCenter = new Vector2(c0.x - c.x, c0.z - c.z);
                        float d = toCenter.magnitude;
                        Vector2 pull = d > 0.02f ? toCenter / d * Mathf.Min(d * 8f, 6f) : Vector2.zero;
                        v.x = v.x * 0.78f + pull.x * dt * 10f;
                        v.z = v.z * 0.78f + pull.y * dt * 10f;
                        if (v.y > -1.5f) v.y -= 9f * dt;
                        e.Body.linearVelocity = v;
                    }
                }
                else if (awake && entersMouth && e.size <= level)
                {
                    SetFalling(e, true);
                    if (!e.Body.isKinematic)
                    {
                        // Amortigua de inmediato la velocidad horizontal al entrar en diagonal para que caiga adentro
                        v.x *= 0.45f;
                        v.z *= 0.45f;
                        v.y = Mathf.Min(v.y, -1.5f);
                        e.Body.linearVelocity = v;
                    }
                }

                if (falling.Contains(e) && c.y < consumeY) Consume(e);
            }
        }

        void SetFalling(Edible e, bool on)
        {
            IgnoreHoleColliders(e, on);
            if (on)
            {
                falling.Add(e);
                e.Release();
            }
            else
            {
                falling.Remove(e);
            }
        }

        /// <summary>Si cabe, cae derecho: no lo frenan el terreno, el anillo del borde ni las paredes del pozo.</summary>
        void IgnoreHoleColliders(Edible e, bool on)
        {
            foreach (var col in e.Colliders)
            {
                if (col == null) continue;
                Physics.IgnoreCollision(col, terrainCollider, on);
                if (rimCollider != null) Physics.IgnoreCollision(col, rimCollider, on);
                if (tubeCollider != null) Physics.IgnoreCollision(col, tubeCollider, on);
            }
        }

        void OnTriggerEnter(Collider other)
        {
            var e = other.GetComponentInParent<Edible>();
            if (e != null && e.enabled) nearby.Add(e);
        }

        void OnTriggerExit(Collider other)
        {
            var e = other.GetComponentInParent<Edible>();
            if (e != null && !falling.Contains(e)) nearby.Remove(e);
        }

        void Consume(Edible e)
        {
            e.Consumed = true;
            nearby.Remove(e);
            falling.Remove(e);
            int v = e.TotalValue;
            Vector3 top = body.position + Vector3.up * 0.2f;
            if (swallowFx != null)
            {
                swallowFx.transform.position = top;
                swallowFx.Play();
            }
            AudioManager.Play(Sfx.Gulp, Mathf.Lerp(1.25f, 0.7f, (e.size - 1) / 4f));
            if (e.kind == EdibleKind.Fruit)
            {
                PendingCoinValue += v;
                StartCoroutine(SpitCoin(v, e.Golden));
            }
            else
                GameManager.I.AddPoints(v, e.displayName);
            Destroy(e.gameObject);
        }

        IEnumerator SpitCoin(int value, bool golden)
        {
            yield return new WaitForSeconds(0.35f);
            PendingCoinValue = Mathf.Max(0, PendingCoinValue - value);
            if (coinPrefab == null) { GameManager.I.AddCoins(value); yield break; }
            Vector3 top = body.position + Vector3.up * 0.6f;
            var coin = Instantiate(coinPrefab, top, Quaternion.identity);
            coin.Init(value, golden);
            // Cae justo afuera del borde: distancia = radio + 1..2 m, con un salto corto.
            Vector2 dir2 = Random.insideUnitCircle.normalized;
            const float up = 4.5f;
            float flight = 2f * up / -Physics.gravity.y;
            float horizontal = (currentRadius + Random.Range(1f, 2f)) / flight;
            var rb = coin.GetComponent<Rigidbody>();
            rb.linearVelocity = new Vector3(dir2.x, 0f, dir2.y) * horizontal + Vector3.up * up;
            rb.angularVelocity = Random.insideUnitSphere * 8f;
            AudioManager.Play(Sfx.Spit, Random.Range(0.9f, 1.1f));
        }

        // ------------------------------------------------------------------ visual y colisiones del borde

        void Update()
        {
            if (GameManager.I == null) return;
            float wanted = awake ? radiusByLevel[Mathf.Clamp(GameManager.I.HoleLevel, 1, radiusByLevel.Length - 1)] : sleepingRadius;
            currentRadius = Mathf.MoveTowards(currentRadius, wanted, Time.deltaTime * 1.2f);
            if (Mathf.Abs(currentRadius - builtRadius) > 0.01f) Rebuild(body.position);

            float range = GameManager.I.HoleRange;
            if (!Mathf.Approximately(range, drawnRange)) DrawRange(range);
            if (rangeLine != null) rangeLine.enabled = awake && range < 1000f && GameManager.I.Phase != GamePhase.Menu;
        }

        float GroundHeight(Vector3 w) => terrain.SampleHeight(w) + terrain.transform.position.y;

        void Rebuild(Vector3 center)
        {
            builtPos = center;
            builtRadius = currentRadius;
            float r = Mathf.Max(0.05f, currentRadius);
            float edgeW = Mathf.Clamp(r * 0.12f, 0.05f, 0.16f);
            BuildDisk(center, r);
            BuildRing(edgeMesh, center, r, r + edgeW, 0.06f, true);
            BuildRing(rimMesh, center, r, r + rimWidth, 0.0f, false);
            BuildTube(center, r);
            rimCollider.sharedMesh = null; rimCollider.sharedMesh = rimMesh;
            tubeCollider.sharedMesh = null; tubeCollider.sharedMesh = tubeMesh;
            // Cambiar la malla puede reiniciar los IgnoreCollision: se vuelven a aplicar a lo que va cayendo
            foreach (var e in falling) if (e != null) IgnoreHoleColliders(e, true);
            blocker.radius = Mathf.Max(0.15f, r - 0.1f);
            blocker.height = 6f;
            blocker.center = new Vector3(0f, 2.5f, 0f);
            sensor.radius = r + 2.4f;
            sensor.height = pitDepth * 2f + 12f;
            sensor.center = Vector3.zero;
            if (motesFx != null)
            {
                var sh = motesFx.shape;
                sh.radius = r * 0.8f;
            }
        }

        void BuildDisk(Vector3 center, float r)
        {
            const int rings = 3;
            var verts = new List<Vector3> { new Vector3(0f, GroundHeight(center) - center.y + 0.05f, 0f) };
            var tris = new List<int>();
            for (int k = 1; k <= rings; k++)
            {
                float rr = r * k / rings;
                for (int i = 0; i < segments; i++)
                {
                    float a = i * Mathf.PI * 2f / segments;
                    var off = new Vector3(Mathf.Cos(a) * rr, 0f, Mathf.Sin(a) * rr);
                    off.y = GroundHeight(center + off) - center.y + 0.05f;
                    verts.Add(off);
                }
            }
            for (int i = 0; i < segments; i++)
            {
                int a = 1 + i, b = 1 + (i + 1) % segments;
                tris.Add(0); tris.Add(b); tris.Add(a);
            }
            for (int k = 1; k < rings; k++)
            {
                int s0 = 1 + (k - 1) * segments, s1 = 1 + k * segments;
                for (int i = 0; i < segments; i++)
                {
                    int i1 = (i + 1) % segments;
                    tris.Add(s0 + i); tris.Add(s0 + i1); tris.Add(s1 + i1);
                    tris.Add(s0 + i); tris.Add(s1 + i1); tris.Add(s1 + i);
                }
            }
            diskMesh.Clear();
            diskMesh.SetVertices(verts);
            diskMesh.SetTriangles(tris, 0);
            diskMesh.RecalculateNormals();
            diskMesh.RecalculateBounds();
        }

        void BuildRing(Mesh mesh, Vector3 center, float r0, float r1, float lift, bool withUV)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            const int rows = 3;
            for (int k = 0; k <= rows; k++)
            {
                float rr = Mathf.Lerp(r0, r1, k / (float)rows);
                for (int i = 0; i < segments; i++)
                {
                    float a = i * Mathf.PI * 2f / segments;
                    var off = new Vector3(Mathf.Cos(a) * rr, 0f, Mathf.Sin(a) * rr);
                    off.y = GroundHeight(center + off) - center.y + lift;
                    verts.Add(off);
                    uvs.Add(new Vector2(k / (float)rows, i / (float)segments));
                }
            }
            for (int k = 0; k < rows; k++)
            {
                int s0 = k * segments, s1 = (k + 1) * segments;
                for (int i = 0; i < segments; i++)
                {
                    int i1 = (i + 1) % segments;
                    tris.Add(s0 + i); tris.Add(s0 + i1); tris.Add(s1 + i1);
                    tris.Add(s0 + i); tris.Add(s1 + i1); tris.Add(s1 + i);
                }
            }
            mesh.Clear();
            mesh.SetVertices(verts);
            if (withUV) mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        void BuildTube(Vector3 center, float r)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                var off = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                verts.Add(new Vector3(off.x, GroundHeight(center + off) - center.y - 0.1f, off.z));
                verts.Add(new Vector3(off.x, -pitDepth - 3f, off.z));
            }
            for (int i = 0; i < segments; i++)
            {
                int a0 = i * 2, a1 = a0 + 1, b0 = ((i + 1) % segments) * 2, b1 = b0 + 1;
                tris.Add(a0); tris.Add(a1); tris.Add(b1);
                tris.Add(a0); tris.Add(b1); tris.Add(b0);
            }
            tubeMesh.Clear();
            tubeMesh.SetVertices(verts);
            tubeMesh.SetTriangles(tris, 0);
            tubeMesh.RecalculateNormals();
            tubeMesh.RecalculateBounds();
        }

        void DrawRange(float range)
        {
            drawnRange = range;
            if (rangeLine == null) return;
            if (range > 1000f) { rangeLine.enabled = false; return; }
            rangeLine.enabled = true;
            const int n = 96;
            rangeLine.positionCount = n;
            rangeLine.loop = true;
            rangeLine.useWorldSpace = true;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                var p = origin + new Vector3(Mathf.Cos(a) * range, 0f, Mathf.Sin(a) * range);
                p.y = GroundHeight(p) + 0.25f;
                rangeLine.SetPosition(i, p);
            }
        }
    }
}
