using UnityEngine;

namespace ZombieRush.Core
{
    public enum TouchAction { Fire, Reload, Jump, Crouch, SwapWeapon, ExpandZone /* retired: the zone grows on its own */, Pause, Turret, ToggleView, Aim, ShoulderSwap, Interact, Grenade } // append only: stored as ints in the scene

    /// The one place gameplay reads input from. Keyboard/mouse comes from the
    /// legacy Input Manager; the on-screen touch widgets write into this class.
    /// Gameplay code therefore never knows (or cares) which scheme is active.
    ///
    /// "Consume" methods return a one-shot press and clear it, so each action
    /// must have exactly one reader.
    public static class GameInput
    {
        /// Degrees turned by dragging one full screen height at sensitivity 1.
        const float TouchDegreesPerScreen = 35f;

        static Vector2 touchMove;
        static Vector2 touchLookPixels;
        static bool touchFireHeld, touchAimHeld, touchInteractHeld, touchGrenadeHeld;
        static bool touchCrouchToggled;
        static bool reloadQueued, jumpQueued, swapQueued, pauseQueued, turretQueued, viewQueued, shoulderQueued;

        /// Key that switches first person / third person.
        public const KeyCode ToggleViewKey = KeyCode.V;
        /// Key that moves the third-person camera to the other shoulder.
        public const KeyCode ShoulderSwapKey = KeyCode.Q;

        static bool MouseActive => !GameSettings.UseTouchControls;

        // ---- Written by touch widgets ------------------------------------------------

        public static void SetTouchMove(Vector2 value) => touchMove = Vector2.ClampMagnitude(value, 1f);
        public static void AddTouchLook(Vector2 pixelDelta) => touchLookPixels += pixelDelta;

        public static void TouchPress(TouchAction action)
        {
            switch (action)
            {
                case TouchAction.Fire: touchFireHeld = true; break;
                case TouchAction.Crouch: touchCrouchToggled = !touchCrouchToggled; break;
                case TouchAction.Reload: reloadQueued = true; break;
                case TouchAction.Jump: jumpQueued = true; break;
                case TouchAction.SwapWeapon: swapQueued = true; break;
                case TouchAction.Pause: pauseQueued = true; break;
                case TouchAction.Turret: turretQueued = true; break;
                case TouchAction.ToggleView: viewQueued = true; break;
                case TouchAction.Aim: touchAimHeld = !touchAimHeld; break;   // a toggle on touch: the fire thumb stays free
                case TouchAction.ShoulderSwap: shoulderQueued = true; break;
                case TouchAction.Interact: touchInteractHeld = true; break;
                case TouchAction.Grenade: touchGrenadeHeld = true; break;
            }
        }

        public static void TouchRelease(TouchAction action)
        {
            if (action == TouchAction.Fire) touchFireHeld = false;
            if (action == TouchAction.Interact) touchInteractHeld = false;
            if (action == TouchAction.Grenade) touchGrenadeHeld = false;
        }

        // ---- In-match menu (the base workbench) ----------------------------------------

        static System.Action closeMenu;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetMenu() { closeMenu = null; MenuChanged = null; }

        /// A menu is open during play: moving, looking, firing and aiming stop and the cursor is free
        /// (GameManager). The match itself keeps running.
        public static bool MenuOpen => closeMenu != null;
        public static event System.Action MenuChanged;

        /// Opens a menu; `close` hides it again (called by CloseMenu, e.g. on Escape or when the player dies).
        public static void OpenMenu(System.Action close)
        {
            if (closeMenu != null && closeMenu != close) CloseMenu();
            closeMenu = close;
            ResetTouchState();
            MenuChanged?.Invoke();
        }

        public static void CloseMenu()
        {
            var close = closeMenu;
            if (close == null) return;
            closeMenu = null;
            close();
            ResetTouchState();
            MenuChanged?.Invoke();
        }

        public static bool TouchCrouchActive => touchCrouchToggled;
        public static bool TouchAimActive => touchAimHeld;

        /// Drops held/queued touch state, e.g. when the controls are hidden or the game pauses,
        /// so nothing stays "stuck down" after a finger was lifted off-screen.
        public static void ResetTouchState()
        {
            touchMove = Vector2.zero;
            touchLookPixels = Vector2.zero;
            touchFireHeld = false;
            touchAimHeld = false;
            touchInteractHeld = false;
            touchGrenadeHeld = false;
            ClearQueued();
        }

        public static void ClearQueued()
        {
            reloadQueued = jumpQueued = swapQueued = pauseQueued = turretQueued = viewQueued = shoulderQueued = false;
        }

        // ---- Read by gameplay ---------------------------------------------------------

        public static Vector2 Move
        {
            get
            {
                if (MenuOpen) return Vector2.zero;
                var keys = new Vector2(Input.GetAxis("Horizontal"), Input.GetAxis("Vertical"));
                return Vector2.ClampMagnitude(keys + touchMove, 1f);
            }
        }

        /// Look delta in degrees for this frame (x = yaw, y = pitch-up). Clears accumulated touch drag.
        public static Vector2 ReadLook()
        {
            float sensitivity = GameSettings.LookSensitivity;
            Vector2 look = Vector2.zero;
            if (MenuOpen) { touchLookPixels = Vector2.zero; return look; }

            if (MouseActive)
                look = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * sensitivity;

            if (touchLookPixels != Vector2.zero)
            {
                float scale = TouchDegreesPerScreen * sensitivity / Mathf.Max(1, Screen.height);
                look += touchLookPixels * scale;
                touchLookPixels = Vector2.zero;
            }

            if (GameSettings.InvertY) look.y = -look.y;
            return look;
        }

        public static bool FireHeld => !FireBlocked && !MenuOpen && (touchFireHeld || (MouseActive && Input.GetMouseButton(0)));

        /// Set while a grenade is cooked or thrown: the gun holds fire (GrenadeThrower).
        public static bool FireBlocked;

        /// Grenade: hold G (or the touch grenade button) to pull the pin and cook, let go to throw.
        public static bool GrenadeHeld => !MenuOpen && (touchGrenadeHeld || Input.GetKey(GrenadeKey));
        public const KeyCode GrenadeKey = KeyCode.G;

        /// Aiming: the camera moves in and narrows its view (hold the right mouse button, or tap the touch aim button on/off).
        public static bool AimHeld => !MenuOpen && (touchAimHeld || (MouseActive && Input.GetMouseButton(1)));

        /// Interact (open a loot chest): hold E, or hold the on-screen chest prompt on touch.
        public static bool InteractHeld => touchInteractHeld || Input.GetKey(InteractKey);
        public const KeyCode InteractKey = KeyCode.E;

        /// Keyboard sprint, or on touch: stick pushed (almost) fully forward.
        public static bool SprintHeld => Input.GetKey(KeyCode.LeftShift) || (touchMove.y > 0.8f && touchMove.sqrMagnitude > 0.9f);

        public static bool CrouchHeld => touchCrouchToggled || Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C);

        public static bool ConsumeJump() => Consume(ref jumpQueued) | Input.GetButtonDown("Jump");
        public static bool ConsumeReload() => Consume(ref reloadQueued) | Input.GetKeyDown(KeyCode.R);
        public static bool ConsumeSwapWeapon() => Consume(ref swapQueued) | (MouseActive && Input.mouseScrollDelta.y != 0f);
        public static bool ConsumeTurret() => Consume(ref turretQueued) | Input.GetKeyDown(KeyCode.T);
        public static bool ConsumeToggleView() => Consume(ref viewQueued) | Input.GetKeyDown(ToggleViewKey);
        public static bool ConsumeShoulderSwap() => Consume(ref shoulderQueued) | Input.GetKeyDown(ShoulderSwapKey);

        /// Escape on PC, the Back button on Android, or the on-screen pause button.
        public static bool ConsumePause() => Consume(ref pauseQueued) | Input.GetKeyDown(KeyCode.Escape);

        /// 0-based weapon slot from the number row, or -1.
        public static int WeaponSlotPressed(int slotCount)
        {
            int count = Mathf.Min(slotCount, 9);
            for (int i = 0; i < count; i++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + i)) return i;
            return -1;
        }

        static bool Consume(ref bool flag)
        {
            bool value = flag;
            flag = false;
            return value;
        }
    }
}
