using System.Collections;
using UnityEngine;

namespace BocaDelValle
{
    /// <summary>
    /// Tomar, sostener y lanzar objetos con física. El objeto sostenido flota frente al personaje
    /// (se le asigna una velocidad hacia el punto de agarre, sin gravedad), así sigue chocando con el
    /// entorno. El mismo botón sirve para interactuar con la cama y la mesa de mejoras.
    /// </summary>
    public class PlayerHands : MonoBehaviour
    {
        public PlayerController player;
        public Interactor interactor;
        public Transform holdPoint;
        public float grabRange = 2.2f;
        [Tooltip("Tamaño máximo que se puede tomar con las manos.")]
        public int maxHandSize = 2;
        public float throwSpeed = 11f;
        public float holdStrength = 14f;

        Edible held;
        Collider playerCollider;
        readonly Collider[] buffer = new Collider[32];

        public bool IsHolding => held != null;
        public Edible Held => held;

        void Awake()
        {
            playerCollider = player.GetComponent<Collider>();
        }

        void Update()
        {
            if (held != null && (held.Consumed || !held.gameObject.activeInHierarchy)) held = null;
            var gm = GameManager.I;
            if (gm == null || !gm.CanControl) return;

            if (GameInput.I.GrabPressed)
            {
                if (held != null) Drop();
                else if (interactor != null && interactor.Current != null) interactor.Current.Interact();
                else TryGrab();
            }
            if (GameInput.I.FirePressed && held != null) Throw();
        }

        void FixedUpdate()
        {
            if (held == null) return;
            var rb = held.Body;
            Vector3 to = holdPoint.position - rb.worldCenterOfMass;
            if (to.magnitude > 2.5f) { Drop(); return; }
            rb.linearVelocity = Vector3.ClampMagnitude(to * holdStrength, 18f);
            rb.angularVelocity *= 0.8f;
        }

        void TryGrab()
        {
            int n = Physics.OverlapSphereNonAlloc(holdPoint.position, grabRange, buffer, ~0, QueryTriggerInteraction.Ignore);
            Edible best = null;
            float bestScore = float.MaxValue;
            Vector3 fwd = player.transform.forward;
            for (int i = 0; i < n; i++)
            {
                var e = buffer[i].GetComponentInParent<Edible>();
                if (e == null || !e.enabled || e.Consumed || e.size > maxHandSize) continue;
                if (!GameSettings.Allows(e, false)) continue; // ajuste "la mano solo agarra frutas"
                Vector3 d = e.Body.worldCenterOfMass - player.transform.position;
                d.y = 0f;
                float score = d.magnitude - Vector3.Dot(d.normalized, fwd); // preferir lo que está al frente
                if (score < bestScore) { bestScore = score; best = e; }
            }
            if (best != null) Grab(best);
        }

        void Grab(Edible e)
        {
            held = e;
            e.IsHeld = true;
            e.Release();
            e.Body.useGravity = false;
            e.Body.interpolation = RigidbodyInterpolation.Interpolate;
            foreach (var c in e.Colliders) if (c != null) Physics.IgnoreCollision(c, playerCollider, true);
            AudioManager.Play(Sfx.Pickup, Random.Range(0.95f, 1.1f));
        }

        public Edible Release()
        {
            if (held == null) return null;
            var e = held;
            held = null;
            e.IsHeld = false;
            e.Body.useGravity = true;
            StartCoroutine(RestoreCollision(e));
            return e;
        }

        IEnumerator RestoreCollision(Edible e)
        {
            yield return new WaitForSeconds(0.6f);
            if (e == null) yield break;
            foreach (var c in e.Colliders) if (c != null) Physics.IgnoreCollision(c, playerCollider, false);
        }

        void Drop()
        {
            var e = Release();
            if (e != null) e.Body.linearVelocity = player.transform.forward * 1.5f;
        }

        void Throw()
        {
            var e = Release();
            if (e == null) return;
            Vector3 dir = player.cam != null ? (player.cam.AimPoint() - holdPoint.position).normalized : player.transform.forward;
            e.Body.linearVelocity = dir * throwSpeed + Vector3.up * 3f;
            e.Body.angularVelocity = Random.insideUnitSphere * 4f;
            AudioManager.Play(Sfx.Throw, Random.Range(0.9f, 1.1f));
        }
    }
}
