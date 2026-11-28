using UnityEngine;

namespace BocaDelValle
{
    /// <summary>
    /// Cualquier cosa que el agujero puede comer: fruta (da monedas) u objetos (dan puntos según su tamaño).
    /// Es un objeto físico (Rigidbody) que se puede tomar, lanzar, aspirar y que cae al agujero con física.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class Edible : MonoBehaviour
    {
        public string displayName = "Objeto";
        public EdibleKind kind = EdibleKind.Object;
        [Tooltip("Tamaño 1..5. El agujero solo puede comerlo si su nivel es >= tamaño.")]
        [Range(1, 5)] public int size = 1;
        [Tooltip("Monedas (fruta) o puntos (objeto) que entrega al ser comido.")]
        public int value = 1;
        [Tooltip("Árboles, rocas grandes o muros: quietos (kinematic) hasta que el agujero o la aspiradora los mueven.")]
        public bool startKinematic;
        public GameObject goldenFx;
        public Material goldenMaterial;

        public Rigidbody Body { get; private set; }
        public Collider[] Colliders { get; private set; }
        public bool IsHeld { get; set; }
        public bool Consumed { get; set; }
        public bool Golden { get; private set; }

        public int TotalValue => Golden ? value * GameManager.GoldenMultiplier : value;

        void Awake()
        {
            Body = GetComponent<Rigidbody>();
            Colliders = GetComponentsInChildren<Collider>(true);
            if (startKinematic) Body.isKinematic = true;
        }

        /// <summary>Despierta la física de los objetos que estaban fijos.</summary>
        public void Release()
        {
            if (Body.isKinematic) Body.isKinematic = false;
            Body.WakeUp();
        }

        public void MakeGolden()
        {
            Golden = true;
            if (goldenMaterial != null)
                foreach (var r in GetComponentsInChildren<Renderer>())
                    if (!(r is ParticleSystemRenderer)) r.sharedMaterial = goldenMaterial;
            if (goldenFx != null) goldenFx.SetActive(true);
            displayName = displayName + " dorada";
        }

        void Update()
        {
            // Seguridad: si algo cae fuera del mundo se elimina.
            if (transform.position.y < -80f) Destroy(gameObject);
        }
    }
}
