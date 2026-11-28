using System.Collections.Generic;
using UnityEngine;

namespace BocaDelValle
{
    /// <summary>
    /// Aspiradora (herramienta comprada). Mantener "Aspirar" atrae con fuerzas físicas los objetos
    /// dentro de un cono frente a la boquilla; al llegar se guardan en el depósito. "Lanzar" los
    /// dispara de a uno hacia donde apunta la cámara. La potencia limita el tamaño que puede aspirar.
    /// </summary>
    public class Vacuum : MonoBehaviour
    {
        public PlayerController player;
        public PlayerHands hands;
        public Transform nozzle;
        public GameObject model;
        public ParticleSystem suctionFx;
        public AudioSource loopSource;
        public float range = 7f;
        public float coneAngle = 55f;
        public float pullAcceleration = 38f;
        public float shootSpeed = 16f;
        [Header("Ráfaga (mantener Lanzar)")]
        [Tooltip("Pausa entre el primer y el segundo disparo")]
        public float burstStartInterval = 0.16f;
        [Tooltip("Cada disparo de la ráfaga acorta la pausa por este factor")]
        public float burstAcceleration = 0.85f;
        public float burstMinInterval = 0.05f;

        readonly List<Edible> stored = new List<Edible>();
        readonly Collider[] buffer = new Collider[64];
        bool sucking;
        readonly Dictionary<Edible, float> recentlyShot = new Dictionary<Edible, float>();
        float nextShot;
        float burstInterval;
        int burstCount;

        public bool IsActive => sucking;
        public int StoredCount => stored.Count;

        float loopBaseVolume = 0.35f;

        void Start()
        {
            GameManager.I.PhaseChanged += OnPhase;
            if (loopSource != null) loopBaseVolume = loopSource.volume;
        }

        void OnPhase(GamePhase p)
        {
            if (p == GamePhase.Summary) EmptyAtHome();
        }

        /// <summary>Al dormir la aspiradora se vacía: lo guardado queda en el suelo frente a la puerta de la casa.</summary>
        void EmptyAtHome()
        {
            if (stored.Count == 0) return;
            var gm = GameManager.I;
            Transform house = gm.wakePoint != null ? gm.wakePoint.parent : null;
            Vector3 center = house != null ? house.position + house.forward * 7.5f : player.transform.position;
            var terrain = Terrain.activeTerrain;
            int n = 0;
            foreach (var e in stored)
            {
                if (e == null) continue;
                Vector2 off = Random.insideUnitCircle * 2.5f;
                Vector3 p = center + new Vector3(off.x, 0f, off.y);
                if (terrain != null) p.y = terrain.SampleHeight(p) + terrain.transform.position.y;
                e.transform.position = p + Vector3.up * (0.5f + 0.3f * (n++ % 6));
                e.gameObject.SetActive(true);
                e.Release();
            }
            stored.Clear();
            gm.ShowToast("La aspiradora se vació frente a la casa", new Color(0.6f, 1f, 0.9f));
        }

        void Update()
        {
            var gm = GameManager.I;
            bool owned = gm != null && gm.HasVacuum;
            if (model != null && model.activeSelf != owned) model.SetActive(owned);

            bool wantSuck = owned && gm.CanControl && GameInput.I.SuckHeld && !hands.IsHolding;
            if (wantSuck != sucking)
            {
                sucking = wantSuck;
                if (suctionFx != null) { if (sucking) suctionFx.Play(); else suctionFx.Stop(); }
                if (loopSource != null) { if (sucking) loopSource.Play(); else loopSource.Stop(); }
            }
            player.FaceCamera = sucking;
            if (loopSource != null) loopSource.volume = loopBaseVolume * GameSettings.SfxMultiplier;

            // Lanzar: un toque dispara uno; si se mantiene, sigue disparando cada vez más rápido
            if (owned && gm.CanControl && !hands.IsHolding && stored.Count > 0)
            {
                if (GameInput.I.FirePressed)
                {
                    burstCount = 0;
                    burstInterval = burstStartInterval;
                    Shoot();
                    nextShot = Time.time + burstInterval;
                }
                else if (GameInput.I.FireHeld && Time.time >= nextShot)
                {
                    burstCount++;
                    burstInterval = Mathf.Max(burstMinInterval, burstInterval * burstAcceleration);
                    Shoot();
                    nextShot = Time.time + burstInterval;
                }
            }
        }

        void FixedUpdate()
        {
            if (!sucking) return;
            var gm = GameManager.I;
            Vector3 origin = nozzle.position;
            Vector3 aim = AimDirection();
            float reach = gm.VacuumRange;
            int n = Physics.OverlapSphereNonAlloc(origin, reach, buffer, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var col = buffer[i];
                var coin = col.GetComponentInParent<Coin>();
                if (coin != null)
                {
                    coin.PullTowards(player.transform.position + Vector3.up, 12f);
                    continue;
                }
                var e = col.GetComponentInParent<Edible>();
                if (e == null || !e.enabled || e.Consumed || e.IsHeld || e.size > gm.VacuumPower) continue;
                if (!GameSettings.Allows(e, true)) continue; // ajuste "la aspiradora solo atrae frutas"
                if (recentlyShot.TryGetValue(e, out float shotAt) && Time.time - shotAt < 0.6f) continue;
                Vector3 to = origin - e.Body.worldCenterOfMass;
                float dist = to.magnitude;
                if (Vector3.Angle(aim, -to) > coneAngle) continue;
                // Zona de captura generosa: lo que pasa cerca de la boquilla se guarda aunque no llegue justo
                if (dist < 1.5f + e.size * 0.3f && stored.Count < gm.VacuumCapacity)
                {
                    Store(e);
                    continue;
                }
                e.Release();
                e.Body.AddForce(to.normalized * pullAcceleration * gm.VacuumPull - Physics.gravity * 0.8f, ForceMode.Acceleration);
                // Cerca de la boquilla se frena más, para que no pase de largo
                e.Body.linearVelocity *= dist < 3f ? 0.88f : 0.96f;
            }
        }

        Vector3 AimDirection()
        {
            if (player.cam == null) return player.transform.forward;
            return (player.cam.AimPoint() - nozzle.position).normalized;
        }

        void Store(Edible e)
        {
            if (!e.Body.isKinematic) e.Body.linearVelocity = Vector3.zero;
            e.gameObject.SetActive(false);
            stored.Add(e);
            AudioManager.Play(Sfx.VacuumPop, Random.Range(0.9f, 1.2f), 0.7f);
            GameManager.I.ShowToast($"Aspiradora {stored.Count}/{GameManager.I.VacuumCapacity}", new Color(0.6f, 1f, 0.9f));
        }

        void Shoot()
        {
            var e = stored[stored.Count - 1];
            stored.RemoveAt(stored.Count - 1);
            if (e == null) return;
            Vector3 dir = AimDirection();
            e.transform.position = nozzle.position + dir * (0.6f + e.size * 0.3f);
            e.gameObject.SetActive(true);
            e.Release();
            recentlyShot[e] = Time.time;
            if (recentlyShot.Count > 64) recentlyShot.Clear();
            // En ráfaga, cada disparo sale un poco más rápido (hasta +40%)
            float burstBoost = 1f + Mathf.Min(0.4f, burstCount * 0.05f);
            e.Body.linearVelocity = dir * shootSpeed * burstBoost + Vector3.up * 1.5f;
            e.Body.angularVelocity = Random.insideUnitSphere * 5f;
            AudioManager.Play(Sfx.Shoot, Random.Range(0.9f, 1.1f) + Mathf.Min(0.3f, burstCount * 0.03f), burstCount > 0 ? 0.8f : 1f);
        }
    }
}
