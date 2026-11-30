using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.Layouts;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.UI;

namespace BocaDelValle
{
    /// <summary>
    /// Joystick flotante para pantallas táctiles. Va en una zona invisible (la parte izquierda de la
    /// pantalla): al tocar en cualquier punto de esa zona el joystick aparece bajo el dedo, y si el
    /// dedo se aleja más que el radio la base lo sigue. Al soltar vuelve a su posición de reposo.
    /// Envía el valor al stick izquierdo del gamepad virtual, igual que un OnScreenStick.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class FloatingJoystick : OnScreenControl, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        [Tooltip("Base del joystick (hija de esta zona, anclada abajo a la izquierda)")]
        public RectTransform stickBase;
        [Tooltip("Palanca (hija de la base, anclada al centro)")]
        public RectTransform knob;
        [Tooltip("Radio de recorrido de la palanca, en unidades del canvas")]
        public float movementRange = 110f;
        [Tooltip("Si el dedo se aleja más que el radio, la base lo sigue")]
        public bool baseFollowsFinger = true;
        [Range(0f, 1f)] public float idleAlpha = 0.45f;

        [InputControl(layout = "Vector2")]
        [SerializeField] string m_ControlPath = "<Gamepad>/leftStick";
        protected override string controlPathInternal { get => m_ControlPath; set => m_ControlPath = value; }

        RectTransform zone;
        CanvasGroup group;
        Vector2 restPosition;
        int pointerId = int.MinValue;

        void Awake()
        {
            zone = (RectTransform)transform;
            if (stickBase != null)
            {
                restPosition = stickBase.anchoredPosition;
                group = stickBase.GetComponent<CanvasGroup>();
                if (group == null) group = stickBase.gameObject.AddComponent<CanvasGroup>();
                group.blocksRaycasts = false; // los toques los recibe la zona, no la base
                group.alpha = idleAlpha;
            }
        }

        protected override void OnDisable()
        {
            Release();
            base.OnDisable();
        }

        public void OnPointerDown(PointerEventData e)
        {
            if (pointerId != int.MinValue || stickBase == null) return;
            pointerId = e.pointerId;
            stickBase.anchoredPosition = ClampInsideZone(ToZone(e));
            if (group != null) group.alpha = 1f;
            UpdateStick(e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.pointerId != pointerId) return;
            UpdateStick(e);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId != pointerId) return;
            Release();
        }

        void UpdateStick(PointerEventData e)
        {
            Vector2 finger = ToZone(e);
            Vector2 offset = finger - stickBase.anchoredPosition;
            if (offset.magnitude > movementRange)
            {
                if (baseFollowsFinger)
                {
                    stickBase.anchoredPosition = ClampInsideZone(finger - offset.normalized * movementRange);
                    offset = finger - stickBase.anchoredPosition;
                }
                offset = Vector2.ClampMagnitude(offset, movementRange);
            }
            if (knob != null) knob.anchoredPosition = offset;
            SendValueToControl(offset / movementRange);
        }

        void Release()
        {
            pointerId = int.MinValue;
            if (stickBase != null) stickBase.anchoredPosition = restPosition;
            if (knob != null) knob.anchoredPosition = Vector2.zero;
            if (group != null) group.alpha = idleAlpha;
            if (control != null) SendValueToControl(Vector2.zero);
        }

        /// <summary>Posición del puntero medida desde la esquina inferior izquierda de la zona.</summary>
        Vector2 ToZone(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(zone, e.position, e.pressEventCamera, out var local);
            return local - zone.rect.min;
        }

        /// <summary>Evita que la base quede cortada por el borde de la pantalla.</summary>
        Vector2 ClampInsideZone(Vector2 p)
        {
            float r = stickBase.rect.width * 0.5f;
            var size = zone.rect.size;
            return new Vector2(Mathf.Clamp(p.x, r, Mathf.Max(r, size.x - r)), Mathf.Clamp(p.y, r, Mathf.Max(r, size.y - r)));
        }
    }
}
