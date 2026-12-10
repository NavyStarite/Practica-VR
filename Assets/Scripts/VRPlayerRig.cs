using UnityEngine;

[RequireComponent(typeof(CharacterController))]
[DefaultExecutionOrder(100)]
public class VRPlayerRig : MonoBehaviour
{
    public static VRPlayerRig Instance { get; private set; }

    public Transform rig;
    public Transform head;

    [Header("Capsule")]
    public float minHeight = 0.8f;
    public float maxHeight = 2.2f;
    public float aboveEyes = 0.1f;

    public Transform Head => head;

    CharacterController cc;
    FirstPersonController fpc;
    Camera[] desktopCams;
    AudioListener[] desktopListeners;
    bool? appliedVR;
    bool warned;

    void Awake()
    {
        Instance = this;
        cc = GetComponent<CharacterController>();
        fpc = GetComponent<FirstPersonController>();

        if (fpc != null && fpc.cameraPivot != null)
        {
            desktopCams = fpc.cameraPivot.GetComponentsInChildren<Camera>(true);
            desktopListeners = fpc.cameraPivot.GetComponentsInChildren<AudioListener>(true);
        }
        if (rig != null)
        {
            if (rig.parent != transform) rig.SetParent(transform, false);
            rig.localPosition = Vector3.zero;
            rig.localRotation = Quaternion.identity;
            if (head == null)
            {
                var cam = rig.GetComponentInChildren<Camera>(true);
                if (cam != null) head = cam.transform;
            }
        }
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    void LateUpdate()
    {
        bool vr = VRMode.Active;
        if (appliedVR == null || appliedVR.Value != vr) Apply(vr);
        if (!vr) return;
        if (rig == null || head == null)
        {
            if (!warned)
            {
                warned = true;
                Debug.LogWarning("VRPlayerRig: VR is active but " + (rig == null ? "the Rig slot is empty (drag the OVRCameraRig into it)." : "no head camera was found inside the Rig (assign the Head slot).") + " The player will not follow the headset.", this);
            }
            return;
        }

        Vector3 want = head.position - transform.position;
        want.y = 0f;
        cc.Move(want);

        rig.position -= want;

        float eye = Mathf.Max(0f, rig.InverseTransformPoint(head.position).y);
        float h = Mathf.Clamp(eye + aboveEyes, minHeight, maxHeight);
        cc.height = h;
        cc.center = new Vector3(0f, h * 0.5f, 0f);

        if (fpc != null && fpc.cameraPivot != null)
            fpc.cameraPivot.SetPositionAndRotation(head.position, head.rotation);
    }

    void Apply(bool vr)
    {
        appliedVR = vr;
        if (rig != null) rig.gameObject.SetActive(vr);
        if (desktopCams != null) foreach (var c in desktopCams) if (c != null) c.enabled = !vr;
        if (desktopListeners != null) foreach (var l in desktopListeners) if (l != null) l.enabled = !vr;
    }
}
