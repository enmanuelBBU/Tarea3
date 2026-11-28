using System.Collections.Generic;
using UnityEngine;

namespace BocaDelValle
{
    /// <summary>Algo con lo que el jugador interactúa con el botón de acción (X / E / "Agarrar").</summary>
    public abstract class Interactable : MonoBehaviour
    {
        public static readonly List<Interactable> All = new List<Interactable>();
        public float range = 2.4f;

        public abstract string Prompt { get; }
        public virtual bool Available => true;
        public abstract void Interact();

        protected virtual void OnEnable() => All.Add(this);
        protected virtual void OnDisable() => All.Remove(this);
    }
}
