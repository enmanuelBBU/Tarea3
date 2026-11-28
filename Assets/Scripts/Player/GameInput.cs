using UnityEngine;
using UnityEngine.InputSystem;

namespace BocaDelValle
{
    /// <summary>
    /// Lee el asset de Input System "GameControls". Gamepad, teclado/mouse y los controles táctiles
    /// en pantalla (OnScreenStick / OnScreenButton, que simulan un gamepad virtual) alimentan las
    /// mismas acciones, así toda la lógica de juego es una sola para PC y Android.
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public class GameInput : MonoBehaviour
    {
        public static GameInput I { get; private set; }

        public InputActionAsset actions;

        InputAction move, lookStick, lookMouse, jump, grab, fire, suck, callHole, pause, toggleTouch;

        // Entradas simuladas (pruebas automáticas desde el editor).
        public static Vector2 SimMove;
        public static bool SimSuck;
        public static bool SimFireHeld;
        static int simJump = -1, simGrab = -1, simFire = -1, simCall = -1;
        static bool Sim(int frame) => frame == Time.frameCount;

        void Awake()
        {
            I = this;
            var map = actions.FindActionMap("Gameplay", true);
            move = map.FindAction("Move", true);
            lookStick = map.FindAction("LookStick", true);
            lookMouse = map.FindAction("LookMouse", true);
            jump = map.FindAction("Jump", true);
            grab = map.FindAction("Grab", true);
            fire = map.FindAction("Fire", true);
            suck = map.FindAction("Suck", true);
            callHole = map.FindAction("CallHole", true);
            pause = map.FindAction("Pause", true);
            toggleTouch = map.FindAction("ToggleTouch", true);
            map.Enable();
        }

        void OnDestroy()
        {
            if (I == this) I = null;
            if (actions != null) actions.FindActionMap("Gameplay")?.Disable();
        }

        // La pulsación simulada vale solo para el frame siguiente.
        public static void SimulateJump() => simJump = Time.frameCount + 1;
        public static void SimulateGrab() => simGrab = Time.frameCount + 1;
        public static void SimulateFire() => simFire = Time.frameCount + 1;
        public static void SimulateCallHole() => simCall = Time.frameCount + 1;

        public Vector2 Move => Vector2.ClampMagnitude(move.ReadValue<Vector2>() + SimMove, 1f);
        public Vector2 LookStick => lookStick.ReadValue<Vector2>();
        public Vector2 LookMouse => lookMouse.ReadValue<Vector2>();
        public bool JumpPressed => jump.WasPressedThisFrame() || Sim(simJump);
        public bool GrabPressed => grab.WasPressedThisFrame() || Sim(simGrab);
        public bool FirePressed => fire.WasPressedThisFrame() || Sim(simFire);
        public bool FireHeld => fire.IsPressed() || SimFireHeld;
        public bool SuckHeld => suck.IsPressed() || SimSuck;
        public bool CallHolePressed => callHole.WasPressedThisFrame() || Sim(simCall);
        public bool PausePressed => pause.WasPressedThisFrame();
        public bool ToggleTouchPressed => toggleTouch.WasPressedThisFrame();
    }
}
