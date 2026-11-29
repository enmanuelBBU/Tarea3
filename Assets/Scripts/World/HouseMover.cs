using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace BocaDelValle
{
    /// <summary>
    /// Modo mudanza: después de dormir, si se abrió una zona nueva, el jugador puede llevar la casa
    /// (con la cama, la mesa de mejoras y los faroles) a cualquier lugar del valle ya abierto.
    /// El agujero se muda con ella y su lugar nuevo pasa a ser el centro de su alcance.
    /// La cámara pasa a una vista desde arriba; la casa se mueve en vivo y un contorno verde/rojo
    /// indica si el lugar sirve (zona abierta, terreno plano, espacio para el agujero).
    /// </summary>
    public class HouseMover : MonoBehaviour
    {
        public static HouseMover I { get; private set; }

        [Header("Referencias")]
        public Transform house;
        public Hole hole;
        public ZoneMap zones;
        public Terrain terrain;
        public ThirdPersonCamera cam;
        public PlayerController player;
        public LineRenderer outline;
        public LineRenderer holeMarker;

        [Header("Huella de la casa (coordenadas locales)")]
        [Tooltip("Casa + faroles: todo esto debe quedar sobre terreno abierto y plano")]
        public Rect footprint = new Rect(-4.3f, -3.5f, 8.6f, 9.3f);
        [Tooltip("Cuerpo de la casa: define la altura del piso")]
        public Rect body = new Rect(-4f, -3f, 8f, 6f);
        [Tooltip("Área donde el centro del agujero no puede entrar (huella real de la casa, permite que pase la mitad del agujero por el borde)")]
        public Rect noHoleLocal = new Rect(-4f, -3f, 8f, 6f);

        [Header("Reglas")]
        public float moveSpeed = 12f;
        public float maxHeightDiff = 1.2f;
        public float maxSlope = 25f;

        public bool Active { get; private set; }
        /// <summary>null si el lugar actual sirve; si no, el motivo para mostrar en pantalla.</summary>
        public string Problem { get; private set; }

        Vector3 startPos;
        Quaternion startRot;
        Vector3 ghost;
        float yaw;
        float viewYaw;
        float beginTime;
        Vector3 holeLocalOffset;
        Vector3 holeSpot;
        bool dirty;
        bool mouseDragging;
        Renderer[] playerRenderers;
        readonly List<Vector3> tmp = new List<Vector3>();

        void Awake() => I = this;

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        void Start()
        {
            GameManager.I.PhaseChanged += OnPhase;
            if (outline != null) outline.enabled = false;
            if (holeMarker != null) holeMarker.enabled = false;
        }

        void OnPhase(GamePhase p)
        {
            if (p == GamePhase.Relocate) Begin();
            else if (Active) Cleanup();
        }

        // ------------------------------------------------------------------ inicio / fin

        void Begin()
        {
            Active = true;
            mouseDragging = false;
            beginTime = Time.unscaledTime;
            startPos = house.position;
            startRot = house.rotation;
            ghost = startPos;
            yaw = Mathf.Round(house.eulerAngles.y / 90f) * 90f;
            viewYaw = cam != null ? Mathf.Round(cam.Yaw / 90f) * 90f : 0f;
            Vector3 off = Quaternion.Inverse(startRot) * (hole.Origin - startPos);
            off.y = 0f;
            holeLocalOffset = off;
            if (player != null)
            {
                playerRenderers = player.GetComponentsInChildren<Renderer>();
                foreach (var r in playerRenderers) r.enabled = false;
            }
            if (outline != null) outline.enabled = true;
            if (holeMarker != null) holeMarker.enabled = true;
            dirty = true;
            ApplyPose();
            UpdateCamera();
        }

        void Cleanup()
        {
            Active = false;
            if (cam != null) cam.ClearOverride();
            if (playerRenderers != null)
                foreach (var r in playerRenderers) if (r != null) r.enabled = true;
            if (outline != null) outline.enabled = false;
            if (holeMarker != null) holeMarker.enabled = false;
        }

        public void Confirm()
        {
            if (!Active) return;
            Validate();
            if (Problem != null)
            {
                AudioManager.Play(Sfx.Error);
                return;
            }
            ApplyPose();
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            if (zones != null && zones.noHoleAreas.Length > 0) zones.noHoleAreas[0] = WorldAabb(noHoleLocal, ghost, rot);
            ClearFootprint(rot);
            hole.Relocate(holeSpot);
            AudioManager.Play(Sfx.Buy);
            GameManager.I.ShowToast("¡Casa trasladada! El agujero se mudó contigo", new Color(1f, 0.84f, 0.4f));
            Cleanup();
            GameManager.I.FinishRelocation(true);
        }

        public void Cancel()
        {
            if (!Active) return;
            house.SetPositionAndRotation(startPos, startRot);
            AudioManager.Play(Sfx.Click);
            GameManager.I.ShowToast("La casa se queda donde estaba", new Color(0.85f, 0.85f, 0.8f));
            Cleanup();
            GameManager.I.FinishRelocation(false);
        }

        public void Rotate(int dir)
        {
            if (!Active) return;
            yaw = Mathf.Repeat(yaw + 90f * dir, 360f);
            dirty = true;
            AudioManager.Play(Sfx.Click);
        }

        // ------------------------------------------------------------------ cada frame

        void Update()
        {
            if (!Active) return;
            var input = GameInput.I;
            float dt = Time.unscaledDeltaTime;

            Vector2 m = input.Move;
            if (m.sqrMagnitude > 0.0001f)
            {
                Quaternion view = Quaternion.Euler(0f, viewYaw, 0f);
                ghost += (view * Vector3.forward * m.y + view * Vector3.right * m.x) * moveSpeed * dt;
                dirty = true;
            }

            // Con el mouse: clic (o mantener) sobre el mapa lleva la casa ahí
            // (solo si el clic empezó dentro de la ventana del juego y no sobre un botón)
            var mouse = Mouse.current;
            if (mouse != null)
            {
                Vector2 mp = mouse.position.ReadValue();
                bool inScreen = mp.x >= 0f && mp.y >= 0f && mp.x <= Screen.width && mp.y <= Screen.height;
                if (mouse.leftButton.wasPressedThisFrame)
                    mouseDragging = Application.isFocused && inScreen &&
                                    (EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject());
                if (!mouse.leftButton.isPressed || !inScreen) mouseDragging = false;
            }
            if (mouseDragging && Camera.main != null)
            {
                var ray = Camera.main.ScreenPointToRay(mouse.position.ReadValue());
                if (Physics.Raycast(ray, out var hit, 300f, 1 << Layers.Ground, QueryTriggerInteraction.Ignore))
                {
                    ghost = new Vector3(hit.point.x, ghost.y, hit.point.z);
                    dirty = true;
                }
            }

            float lo = zones != null ? zones.border : 10f, hi = (zones != null ? zones.mapSize : 90f) - lo;
            ghost.x = Mathf.Clamp(ghost.x, lo, hi);
            ghost.z = Mathf.Clamp(ghost.z, lo, hi);

            var kb = Keyboard.current;
            var pad = Gamepad.current;
            if ((kb != null && kb.qKey.wasPressedThisFrame) || (pad != null && pad.leftShoulder.wasPressedThisFrame)) Rotate(-1);
            if ((kb != null && kb.eKey.wasPressedThisFrame) || (pad != null && pad.rightShoulder.wasPressedThisFrame)) Rotate(1);

            if (dirty)
            {
                dirty = false;
                ApplyPose();
                Validate();
                DrawMarkers();
            }
            UpdateCamera();

            // Pequeña espera: la misma pulsación que abrió el modo no lo confirma ni lo cancela
            if (Time.unscaledTime - beginTime < 0.35f) return;
            if (input.JumpPressed || (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))) Confirm();
            else if (input.PausePressed || (pad != null && pad.buttonEast.wasPressedThisFrame)) Cancel();
        }

        void ApplyPose()
        {
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            float floor = float.MinValue;
            foreach (var p in SamplePoints(body, ghost, rot, 1f)) floor = Mathf.Max(floor, Ground(p));
            ghost.y = floor;
            house.SetPositionAndRotation(new Vector3(ghost.x, floor - 0.15f, ghost.z), rot);
        }

        void UpdateCamera()
        {
            if (cam == null) return;
            Quaternion view = Quaternion.Euler(0f, viewYaw, 0f);
            Vector3 pos = ghost + view * new Vector3(0f, 30f, -12f);
            cam.SetOverride(pos, Quaternion.LookRotation(ghost + Vector3.up * 1.5f - pos));
        }

        // ------------------------------------------------------------------ reglas del lugar

        void Validate()
        {
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Problem = PlaceProblem(rot);
            if (Problem == null && !FindHoleSpot(rot, out holeSpot))
                Problem = "No queda lugar para el agujero cerca de la casa";
            DrawMarkers();
        }

        string PlaceProblem(Quaternion rot)
        {
            var td = terrain.terrainData;
            Vector3 tp = terrain.transform.position;
            float lo = float.MaxValue, hi = float.MinValue;
            int zone = zones != null ? zones.ZoneAt(ghost) : 0;
            foreach (var p in SamplePoints(footprint, ghost, rot, 1.1f))
            {
                if (zones != null && !zones.IsUnlocked(zones.ZoneAt(p))) return "Esa zona todavía está cerrada por un muro";
                if (zones != null && (zones.ZoneAt(p) != zone || zones.WallClearance(p, false) < 1f)) return "La casa no cabe sobre la muralla";
                if (zones != null && !zones.InsidePlayableArea(p, 0.3f)) return "Muy cerca del borde del valle";
                if (td.GetSteepness((p.x - tp.x) / td.size.x, (p.z - tp.z) / td.size.z) > maxSlope) return "El terreno es muy empinado";
                float h = Ground(p);
                lo = Mathf.Min(lo, h);
                hi = Mathf.Max(hi, h);
            }
            if (hi - lo > maxHeightDiff) return "El terreno es muy disparejo para la casa";
            return null;
        }

        bool FindHoleSpot(Quaternion rot, out Vector3 spot)
        {
            Rect avoid = WorldAabb(noHoleLocal, ghost, rot);
            float[] angles = { 0f, 25f, -25f, 50f, -50f, 80f, -80f, 115f, -115f, 150f, -150f, 180f };
            float[] scales = { 1f, 0.8f, 1.25f, 0.65f, 1.5f };
            foreach (float s in scales)
                foreach (float a in angles)
                {
                    Vector3 p = ghost + rot * (Quaternion.Euler(0f, a, 0f) * holeLocalOffset * s);
                    p.y = Ground(p);
                    if (hole.SpotProblem(p, avoid) == null) { spot = p; return true; }
                }
            spot = default;
            return false;
        }

        // ------------------------------------------------------------------ despejar el lugar

        /// <summary>Lo que quedó debajo de la casa nueva (objetos, arbustos, monedas) se corre hacia afuera.</summary>
        void ClearFootprint(Quaternion rot)
        {
            Quaternion inv = Quaternion.Inverse(rot);
            var grown = new Rect(footprint.x - 0.8f, footprint.y - 0.8f, footprint.width + 1.6f, footprint.height + 1.6f);
            bool Inside(Vector3 w)
            {
                Vector3 l = inv * (w - ghost);
                return grown.Contains(new Vector2(l.x, l.z));
            }

            foreach (var e in FindObjectsByType<Edible>())
            {
                if (e.IsHeld || e.Consumed || !e.gameObject.activeInHierarchy || !Inside(e.transform.position)) continue;
                Vector3 p = FreeSpotOutside(e.transform.position, grown, rot);
                e.transform.position = p + Vector3.up * (e.Body.isKinematic ? 0f : 0.4f);
                e.Body.position = e.transform.position;
                if (!e.Body.isKinematic) { e.Body.linearVelocity = Vector3.zero; e.Body.angularVelocity = Vector3.zero; }
            }
            foreach (var b in FindObjectsByType<FruitBush>())
                if (Inside(b.transform.position)) b.transform.position = FreeSpotOutside(b.transform.position, grown, rot);
            foreach (var c in FindObjectsByType<Coin>())
                if (Inside(c.transform.position)) c.PlaceAt(FreeSpotOutside(c.transform.position, grown, rot));
        }

        Vector3 FreeSpotOutside(Vector3 from, Rect localRect, Quaternion rot)
        {
            Vector3 dir = from - ghost;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = rot * Vector3.back;
            dir.Normalize();
            float radius = new Vector2(localRect.width, localRect.height).magnitude * 0.5f;
            Quaternion inv = Quaternion.Inverse(rot);
            for (int i = 0; i < 16; i++)
            {
                Vector3 d = Quaternion.Euler(0f, (i % 2 == 0 ? 1 : -1) * (i / 2) * 25f, 0f) * dir;
                Vector3 p = ghost + d * (radius + 1f + Random.Range(0f, 2.5f));
                Vector3 l = inv * (p - ghost);
                if (localRect.Contains(new Vector2(l.x, l.z))) continue;
                if (zones != null && (!zones.IsUnlocked(zones.ZoneAt(p)) || !zones.InsidePlayableArea(p, 0.5f))) continue;
                if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(holeSpot.x, holeSpot.z)) < 4.5f) continue;
                p.y = Ground(p);
                return p;
            }
            Vector3 fallback = ghost + dir * (radius + 1.5f);
            fallback.y = Ground(fallback);
            return fallback;
        }

        // ------------------------------------------------------------------ ayudas

        float Ground(Vector3 w) => terrain.SampleHeight(w) + terrain.transform.position.y;

        List<Vector3> SamplePoints(Rect local, Vector3 center, Quaternion rot, float step)
        {
            tmp.Clear();
            int nx = Mathf.Max(1, Mathf.CeilToInt(local.width / step)), nz = Mathf.Max(1, Mathf.CeilToInt(local.height / step));
            for (int i = 0; i <= nx; i++)
                for (int j = 0; j <= nz; j++)
                {
                    var l = new Vector3(local.x + local.width * i / nx, 0f, local.y + local.height * j / nz);
                    tmp.Add(center + rot * l);
                }
            return tmp;
        }

        static Rect WorldAabb(Rect local, Vector3 center, Quaternion rot)
        {
            float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
            for (int i = 0; i < 4; i++)
            {
                var l = new Vector3(i % 2 == 0 ? local.xMin : local.xMax, 0f, i < 2 ? local.yMin : local.yMax);
                Vector3 w = center + rot * l;
                minX = Mathf.Min(minX, w.x); maxX = Mathf.Max(maxX, w.x);
                minZ = Mathf.Min(minZ, w.z); maxZ = Mathf.Max(maxZ, w.z);
            }
            return Rect.MinMaxRect(minX, minZ, maxX, maxZ);
        }

        void DrawMarkers()
        {
            Color c = Problem == null ? new Color(0.45f, 1f, 0.45f) : new Color(1f, 0.35f, 0.3f);
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            if (outline != null)
            {
                const int perEdge = 8;
                outline.positionCount = perEdge * 4;
                outline.loop = true;
                outline.useWorldSpace = true;
                Vector2[] corners = { new Vector2(footprint.xMin, footprint.yMin), new Vector2(footprint.xMax, footprint.yMin),
                                      new Vector2(footprint.xMax, footprint.yMax), new Vector2(footprint.xMin, footprint.yMax) };
                int k = 0;
                for (int e = 0; e < 4; e++)
                    for (int i = 0; i < perEdge; i++)
                    {
                        Vector2 l = Vector2.Lerp(corners[e], corners[(e + 1) % 4], i / (float)perEdge);
                        Vector3 w = ghost + rot * new Vector3(l.x, 0f, l.y);
                        w.y = Ground(w) + 0.3f;
                        outline.SetPosition(k++, w);
                    }
                outline.startColor = outline.endColor = c;
            }
            if (holeMarker != null)
            {
                bool show = Problem == null;
                holeMarker.enabled = show;
                if (show)
                {
                    float r = hole.radiusByLevel[Mathf.Clamp(GameManager.I.HoleLevel, 1, hole.radiusByLevel.Length - 1)];
                    const int n = 32;
                    holeMarker.positionCount = n;
                    holeMarker.loop = true;
                    holeMarker.useWorldSpace = true;
                    for (int i = 0; i < n; i++)
                    {
                        float a = i * Mathf.PI * 2f / n;
                        Vector3 w = holeSpot + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                        w.y = Ground(w) + 0.3f;
                        holeMarker.SetPosition(i, w);
                    }
                    holeMarker.startColor = holeMarker.endColor = new Color(0.75f, 0.5f, 1f);
                }
            }
        }
    }
}
