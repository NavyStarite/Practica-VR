using UnityEngine;

public class VRInputDebug : MonoBehaviour
{
    FirstPersonController fpc;
    CharacterController cc;
    float nextStatus;
    bool lastSprint;

    void Awake()
    {
        fpc = GetComponent<FirstPersonController>();
        cc = GetComponent<CharacterController>();
    }

    float Speed() { return cc != null ? new Vector3(cc.velocity.x, 0f, cc.velocity.z).magnitude : 0f; }

    void Update()
    {
        if (!VRMode.Active) return;

        foreach (OVRInput.RawButton rb in System.Enum.GetValues(typeof(OVRInput.RawButton)))
        {
            int v = (int)rb;
            if (v <= 0 || (v & (v - 1)) != 0) continue;
            if (OVRInput.GetDown(rb)) Debug.Log("[VRDebug] RAW button down: " + rb);
        }

        if (OVRInput.GetDown(OVRInput.Button.One))
            Debug.Log("[VRDebug] A/X pressed. VRJumpEnabled=" + HouseInput.VRJumpEnabled + "  JumpPressed()=" + HouseInput.JumpPressed() + "  grounded=" + (fpc != null && fpc.IsGrounded));
        if (OVRInput.GetDown(OVRInput.Button.PrimaryThumbstick) || OVRInput.GetDown(OVRInput.Button.SecondaryThumbstick))
            Debug.Log("[VRDebug] stick click. VRSprintEnabled=" + HouseInput.VRSprintEnabled + "  Sprint()=" + HouseInput.Sprint());

        bool sp = HouseInput.Sprint();
        if (sp != lastSprint)
        {
            lastSprint = sp;
            Debug.Log("[VRDebug] Sprint() became " + sp + "   move input=" + HouseInput.Move().magnitude.ToString("0.00") + "   speed=" + Speed().ToString("0.0") + " m/s");
        }

        if (Time.unscaledTime >= nextStatus)
        {
            nextStatus = Time.unscaledTime + 2f;
            Debug.Log("[VRDebug] status: VR=" + VRMode.Active + "  vrJump(field)=" + (fpc != null && fpc.vrJump) + "  vrSprint(field)=" + (fpc != null && fpc.vrSprint)
                + "  grounded=" + (fpc != null && fpc.IsGrounded) + "  sprint=" + HouseInput.Sprint() + "  moveInput=" + HouseInput.Move().magnitude.ToString("0.00")
                + "  speed=" + Speed().ToString("0.0") + "  paused=" + PauseManager.IsPaused + "  connected=" + OVRInput.GetConnectedControllers() + "  active=" + OVRInput.GetActiveController());
        }
    }
}
