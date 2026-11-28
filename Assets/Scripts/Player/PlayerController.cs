using UnityEngine;

namespace BocaDelValle
{
    /// <summary>
    /// Movimiento en tercera persona con CharacterController, relativo a la cámara.
    /// Maneja el Animator del granjero (parámetros Speed y Holding) y llama al agujero.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController : MonoBehaviour
    {
        public static PlayerController Instance { get; private set; }

        public Animator animator;
        public ThirdPersonCamera cam;
        public PlayerHands hands;
        public Vacuum vacuum;
        public float gravity = -22f;
        public float turnSpeed = 900f;
        public float jumpHeight = 1.25f;
        [Tooltip("Tiempo extra para saltar justo después de dejar el suelo")]
        public float coyoteTime = 0.12f;
        [Tooltip("Un salto pulsado un poco antes de tocar el suelo igual se ejecuta")]
        public float jumpBuffer = 0.12f;
        public float slideSpeed = 7f;

        static readonly int SpeedHash = Animator.StringToHash("Speed");
        static readonly int HoldingHash = Animator.StringToHash("Holding");

        CharacterController cc;
        float verticalSpeed;
        float lastGroundedTime = -1f, lastJumpPressTime = -1f;
        Vector3 groundNormal = Vector3.up;
        int groundNormalFrame;

        /// <summary>Suelo más empinado de lo que el personaje puede pisar: resbala y no puede saltar.</summary>
        bool OnSteepSlope => cc.isGrounded && Time.frameCount - groundNormalFrame <= 2 && Vector3.Angle(groundNormal, Vector3.up) > cc.slopeLimit;

        /// <summary>Se mantiene por compatibilidad: el personaje ya mira siempre hacia donde apunta la cámara.</summary>
        public bool FaceCamera { get; set; }

        void Awake()
        {
            Instance = this;
            cc = GetComponent<CharacterController>();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            var gm = GameManager.I;
            bool control = gm != null && gm.CanControl;
            Vector3 dir = Vector3.zero;

            if (control)
            {
                Vector2 m = GameInput.I.Move;
                Vector3 fwd = cam != null ? cam.FlatForward : Vector3.forward;
                Vector3 right = Vector3.Cross(Vector3.up, fwd);
                dir = fwd * m.y + right * m.x;
                if (dir.sqrMagnitude > 1f) dir.Normalize();

                if (GameInput.I.JumpPressed) lastJumpPressTime = Time.time;

                if (GameInput.I.CallHolePressed && Hole.Instance != null)
                {
                    Hole.Instance.CallTo(transform.position);
                    if (Hole.Instance.Awake01) GameManager.I.Say("¡Ven aquí, agujero!");
                }
            }

            bool steep = OnSteepSlope;
            if (cc.isGrounded && !steep) lastGroundedTime = Time.time;
            if (cc.isGrounded && verticalSpeed < 0f) verticalSpeed = -2f;

            if (control && Time.time - lastJumpPressTime <= jumpBuffer && Time.time - lastGroundedTime <= coyoteTime)
            {
                verticalSpeed = Mathf.Sqrt(2f * jumpHeight * -gravity);
                lastJumpPressTime = lastGroundedTime = -1f;
                AudioManager.Play(Sfx.Jump, Random.Range(0.95f, 1.05f), 0.8f);
            }
            verticalSpeed += gravity * Time.deltaTime;

            float speed = gm != null ? gm.PlayerSpeed : 5f;
            Vector3 velocity = dir * speed + Vector3.up * verticalSpeed;
            if (steep)
            {
                // Resbala cuesta abajo y no puede avanzar hacia arriba de la pendiente
                Vector3 downhill = Vector3.ProjectOnPlane(Vector3.down, groundNormal).normalized;
                Vector3 flatUp = new Vector3(-groundNormal.x, 0f, -groundNormal.z).normalized;
                float into = Vector3.Dot(velocity, flatUp);
                if (into > 0f) velocity -= flatUp * into;
                velocity += downhill * slideSpeed;
            }
            cc.Move(velocity * Time.deltaTime);

            // El personaje mira siempre hacia donde apunta la cámara (y la mira)
            Vector3 face = control && cam != null ? cam.FlatForward : dir;
            if (face.sqrMagnitude > 0.01f)
            {
                var target = Quaternion.LookRotation(face, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeed * Time.deltaTime);
            }

            if (animator != null)
            {
                animator.SetFloat(SpeedHash, dir.magnitude * speed, 0.1f, Time.deltaTime);
                bool holding = (hands != null && hands.IsHolding) || (vacuum != null && vacuum.IsActive);
                animator.SetBool(HoldingHash, holding);
            }
        }

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            // Solo cuenta lo que está bajo los pies
            if (hit.point.y > transform.position.y + cc.radius) return;
            if (hit.normal.y <= 0.05f) return;
            if (groundNormalFrame != Time.frameCount || hit.normal.y > groundNormal.y)
                groundNormal = hit.normal;
            groundNormalFrame = Time.frameCount;
        }

        public void TeleportTo(Transform t)
        {
            cc.enabled = false;
            transform.SetPositionAndRotation(t.position, Quaternion.Euler(0f, t.eulerAngles.y, 0f));
            cc.enabled = true;
            verticalSpeed = 0f;
            if (cam != null) cam.SnapBehind(t.eulerAngles.y);
        }
    }
}
