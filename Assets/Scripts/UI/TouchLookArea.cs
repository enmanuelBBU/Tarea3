using UnityEngine;
using UnityEngine.EventSystems;

namespace BocaDelValle
{
    /// <summary>Zona invisible de la pantalla táctil: arrastrar el dedo gira la cámara.</summary>
    public class TouchLookArea : MonoBehaviour, IDragHandler, IPointerDownHandler, IPointerUpHandler
    {
        static Vector2 accumulated;
        int pointerId = int.MinValue;

        public static Vector2 ConsumeDelta()
        {
            var d = accumulated;
            accumulated = Vector2.zero;
            return d;
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (pointerId == int.MinValue) pointerId = e.pointerId;
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.pointerId != pointerId) return;
            // Normaliza a una pantalla de 1080 px de alto para que la sensibilidad no dependa del teléfono.
            accumulated += e.delta * (1080f / Mathf.Max(1, Screen.height));
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId == pointerId) pointerId = int.MinValue;
        }
    }
}
