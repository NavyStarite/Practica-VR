using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public static class HouseInput
{

    public static bool GameplayActive
    {
        get
        {
            if (VRMode.Active) return !PauseManager.IsPaused;
            return Cursor.lockState == CursorLockMode.Locked;
        }
    }

    public static bool VRClickBlocked;

    public static bool VRABlocked;

    public static bool VRJumpEnabled = true;
    public static bool VRSprintEnabled = true;

    static int snapFrame = -1;
    static int snapResult;
    static bool snapArmed = true;

    public static int SnapTurn()
    {
        if (!VRMode.Active) return 0;
        if (Time.frameCount == snapFrame) return snapResult;
        snapFrame = Time.frameCount;
        snapResult = 0;
        float x = OVRInput.Get(OVRInput.Axis2D.SecondaryThumbstick).x;
        if (snapArmed)
        {
            if (x > 0.7f) { snapResult = 1; snapArmed = false; }
            else if (x < -0.7f) { snapResult = -1; snapArmed = false; }
        }
        else if (Mathf.Abs(x) < 0.3f) snapArmed = true;
        return snapResult;
    }

    public static Vector2 Move()
    {
        if (VRMode.Active) { Vector2 st = OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick); if (st.sqrMagnitude > 0.04f) return Vector2.ClampMagnitude(st, 1f); }
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k == null) return Vector2.zero;
        float x = (k.dKey.isPressed || k.rightArrowKey.isPressed ? 1f : 0f) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1f : 0f);
        float y = (k.wKey.isPressed || k.upArrowKey.isPressed ? 1f : 0f) - (k.sKey.isPressed || k.downArrowKey.isPressed ? 1f : 0f);
        return Vector2.ClampMagnitude(new Vector2(x, y), 1f);
#else
        return Vector2.ClampMagnitude(new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")), 1f);
#endif
    }

    public static bool CalibrationKey(int which)
    {
#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb == null) return false;
        return which == 0 ? kb.leftBracketKey.wasPressedThisFrame : kb.rightBracketKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(which == 0 ? KeyCode.LeftBracket : KeyCode.RightBracket);
#endif
    }

    public static Vector2 Look()
    {
#if ENABLE_INPUT_SYSTEM
        var m = Mouse.current;
        return m != null ? m.delta.ReadValue() : Vector2.zero;
#else
        return new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 10f;
#endif
    }

    static bool sprintLatched;
    static int sprintFrame = -1;
    static float sprintIdle;

    static void UpdateSprintLatch()
    {
        if (sprintFrame == Time.frameCount) return;
        sprintFrame = Time.frameCount;
        if (!VRMode.Active || !VRSprintEnabled) { sprintLatched = false; return; }

        bool clicked = OVRInput.GetDown(OVRInput.Button.PrimaryThumbstick) || OVRInput.GetDown(OVRInput.Button.SecondaryThumbstick)
                    || OVRInput.GetDown(OVRInput.RawButton.LThumbstick) || OVRInput.GetDown(OVRInput.RawButton.RThumbstick);
        if (clicked) { sprintLatched = !sprintLatched; sprintIdle = 0f; }

        if (Move().sqrMagnitude > 0.01f) sprintIdle = 0f;
        else sprintIdle += Time.unscaledDeltaTime;
        if (sprintIdle > 0.25f) sprintLatched = false;
    }

    public static bool Sprint()
    {
        if (VRMode.Active && VRSprintEnabled)
        {
            UpdateSprintLatch();
            bool held = OVRInput.Get(OVRInput.Button.PrimaryThumbstick) || OVRInput.Get(OVRInput.Button.SecondaryThumbstick)
                     || OVRInput.Get(OVRInput.RawButton.LThumbstick) || OVRInput.Get(OVRInput.RawButton.RThumbstick);
            if (held || sprintLatched) return true;
        }
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed;
#else
        return Input.GetKey(KeyCode.LeftShift);
#endif
    }

    public static bool JumpPressed()
    {
        if (VRMode.Active && VRABlocked && !OVRInput.Get(OVRInput.Button.One)) VRABlocked = false;
        if (VRMode.Active && !VRABlocked && VRJumpEnabled && OVRInput.GetDown(OVRInput.Button.One)) return true;
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Space);
#endif
    }

    public static bool InteractPressed()
    {
        if (VRMode.Active && (OVRInput.GetDown(OVRInput.Button.PrimaryHandTrigger) || OVRInput.GetDown(OVRInput.Button.SecondaryHandTrigger))) return true;
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.E);
#endif
    }

    public static bool EscapePressed()
    {
        if (VRMode.Active && OVRInput.GetDown(OVRInput.Button.Start)) return true;
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Escape);
#endif
    }

    public static bool EnterPressed()
    {
        if (VRMode.Active && OVRInput.GetDown(OVRInput.Button.One)) return true;
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame);
#else
        return Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter);
#endif
    }

    public static bool ClickPressed()
    {
        if (VRMode.Active && VRClickBlocked && !OVRInput.Get(OVRInput.Button.SecondaryIndexTrigger)) VRClickBlocked = false;
        if (VRMode.Active && !VRClickBlocked && OVRInput.GetDown(OVRInput.Button.SecondaryIndexTrigger)) return true;
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#else
        return Input.GetMouseButtonDown(0);
#endif
    }

    public static bool ClickHeld()
    {
        if (VRMode.Active && VRClickBlocked && !OVRInput.Get(OVRInput.Button.SecondaryIndexTrigger)) VRClickBlocked = false;
        if (VRMode.Active && !VRClickBlocked && OVRInput.Get(OVRInput.Button.SecondaryIndexTrigger)) return true;
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null && Mouse.current.leftButton.isPressed;
#else
        return Input.GetMouseButton(0);
#endif
    }

    public static bool ViewTogglePressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.vKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.V);
#endif
    }

    public static bool SwitchWeaponPressed()
    {
        if (VRMode.Active && OVRInput.GetDown(OVRInput.Button.Two)) return true;
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        var m = Mouse.current;
        return (k != null && k.qKey.wasPressedThisFrame) || (m != null && Mathf.Abs(m.scroll.ReadValue().y) > 0.1f);
#else
        return Input.GetKeyDown(KeyCode.Q) || Mathf.Abs(Input.mouseScrollDelta.y) > 0.1f;
#endif
    }

    public static bool GunKeyPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.digit1Key.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Alpha1);
#endif
    }

    public static bool BatKeyPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.digit2Key.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Alpha2);
#endif
    }

    public static bool RetryPressed()
    {
        if (VRMode.Active && OVRInput.GetDown(OVRInput.Button.One)) return true;
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.R);
#endif
    }
}
