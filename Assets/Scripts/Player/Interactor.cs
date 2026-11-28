using UnityEngine;

namespace BocaDelValle
{
    /// <summary>Busca el objeto interactuable más cercano (cama, mesa de mejoras) para mostrar el aviso.</summary>
    public class Interactor : MonoBehaviour
    {
        public Interactable Current { get; private set; }

        void Update()
        {
            Current = null;
            if (GameManager.I == null || !GameManager.I.CanControl) return;
            float best = float.MaxValue;
            foreach (var it in Interactable.All)
            {
                if (it == null || !it.Available) continue;
                float d = Vector3.Distance(transform.position, it.transform.position);
                if (d <= it.range && d < best)
                {
                    best = d;
                    Current = it;
                }
            }
        }
    }
}
