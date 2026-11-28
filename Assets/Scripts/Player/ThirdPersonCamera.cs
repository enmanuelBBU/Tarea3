using UnityEngine;

namespace BocaDelValle
{
    /// <summary>
    /// Cámara orbital en tercera persona: stick derecho (gamepad), mouse (PC) o arrastrar el dedo
    /// sobre la pantalla (Android). Evita atravesar el terreno y las paredes con un SphereCast.
    /// </summary>
    public class ThirdPersonCamera : MonoBehaviour
    {
        public Transform target;
        public float distance = 3.1f;
        public float height = 1.55f;
        [Tooltip("Desplazamiento lateral de la cámara (sobre el hombro derecho): el personaje queda a la izquierda de la pantalla")]
        public float shoulderOffset = 0.85f;
        public float stickSpeed = 150f;
        public float mouseSensitivity = 0.12f;
        public float touchSensitivity = 0.2f;
        public float minPitch = -15f;
        public float maxPitch = 70f;
        public LayerMask obstacleMask = (1 << Layers.Ground) | (1 << Layers.Structure);

        float yaw;
        float pitch = 16f;
        float currentDistance;
        float currentShoulder;

        public Vector3 FlatForward => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        public float Yaw => yaw;

        // Vista fija desde arriba (modo mudanza): la cámara se desliza hacia esta pose.
        bool hasOverride;
        Vector3 overridePos;
        Quaternion overrideRot;

        public void SetOverride(Vector3 pos, Quaternion rot) { hasOverride = true; overridePos = pos; overrideRot = rot; }
        public void ClearOverride() => hasOverride = false;

        void Start()
        {
            currentDistance = distance;
            currentShoulder = shoulderOffset;
            if (target != null) yaw = target.eulerAngles.y;
        }

        public void SnapBehind(float newYaw)
        {
            yaw = newYaw;
            pitch = 16f;
        }

        /// <summary>Punto al que apunta el centro de la pantalla (para lanzar y disparar).</summary>
        public Vector3 AimPoint(float maxDistance = 60f)
        {
            // Parte a la altura del personaje para no apuntar a cosas que quedan entre la cámara y él
            var ray = new Ray(transform.position + transform.forward * Mathf.Max(0f, currentDistance - 0.5f), transform.forward);
            int mask = ~((1 << Layers.Player) | (1 << Layers.IgnoreRaycast) | (1 << Layers.HoleBlocker) | (1 << Layers.Coin));
            if (Physics.Raycast(ray, out var hit, maxDistance, mask, QueryTriggerInteraction.Ignore))
                return hit.point;
            return ray.GetPoint(maxDistance);
        }

        void LateUpdate()
        {
            if (target == null) return;
            var gm = GameManager.I;
            float dt = Time.unscaledDeltaTime;
            if (hasOverride)
            {
                float k = 1f - Mathf.Exp(-dt * 6f);
                transform.SetPositionAndRotation(Vector3.Lerp(transform.position, overridePos, k), Quaternion.Slerp(transform.rotation, overrideRot, k));
                return;
            }
            if (gm != null && gm.CanControl)
            {
                Vector2 look = GameInput.I.LookStick * stickSpeed * dt;
                if (Cursor.lockState == CursorLockMode.Locked) look += GameInput.I.LookMouse * mouseSensitivity;
                look += TouchLookArea.ConsumeDelta() * touchSensitivity;
                yaw += look.x;
                pitch = Mathf.Clamp(pitch - look.y, minPitch, maxPitch);
            }
            else if (gm != null && gm.Phase == GamePhase.Menu)
            {
                yaw += 5f * dt; // vista giratoria en el menú
            }

            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 head = target.position + Vector3.up * height;
            // Hombro: se acorta si hay una pared al costado
            Vector3 side = rot * Vector3.right;
            float wantedShoulder = shoulderOffset;
            if (Physics.SphereCast(head, 0.25f, side, out var sideHit, shoulderOffset, obstacleMask, QueryTriggerInteraction.Ignore))
                wantedShoulder = Mathf.Max(0f, sideHit.distance - 0.05f);
            currentShoulder = wantedShoulder < currentShoulder ? wantedShoulder : Mathf.Lerp(currentShoulder, wantedShoulder, dt * 4f);
            Vector3 pivot = head + side * currentShoulder;
            float wanted = distance;
            if (Physics.SphereCast(pivot, 0.3f, rot * Vector3.back, out var hit, distance, obstacleMask, QueryTriggerInteraction.Ignore))
                wanted = Mathf.Max(0.6f, hit.distance - 0.1f);
            currentDistance = wanted < currentDistance ? wanted : Mathf.Lerp(currentDistance, wanted, dt * 4f);
            transform.SetPositionAndRotation(pivot - rot * Vector3.forward * currentDistance, rot);
        }
    }
}
