using UnityEngine;
using UnityEngine.XR;

[DefaultExecutionOrder(300)]
public class VRHands : MonoBehaviour
{
    public static VRHands Instance { get; private set; }

    public Transform RightHand;
    public Transform LeftHand;

    public Transform RightAim { get; private set; }

    public bool RightIsTracked { get; private set; }

    public Vector3 virtualHandOffset = new Vector3(0.22f, -0.28f, 0.35f);

    public Vector3 RightVelocity { get; private set; }
    Vector3 lastHandPos;
    bool haveLastHand;

    [Header("Diagnostics and tuning (temporary)")]
    public bool logPoses = true;
    public float logInterval = 2f;
    public float aimTrimStep = 2f;

    GunController gun;
    MeleeController melee;
    Transform virtualRight;
    Transform ovrRight;
    bool ovrTracked;
    Transform xrRight;
    bool xrTracked;
    float nextLog;
    bool warned, warnedUntracked;
    float rightStop, leftStop;

    void Awake()
    {
        Instance = this;
        gun = GetComponentInChildren<GunController>(true);
        melee = GetComponentInChildren<MeleeController>(true);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        StopVibration();
    }

    void Update()
    {
        if (!VRMode.Active || gun == null) return;
        if (HouseInput.CalibrationKey(0)) { gun.vrAimEuler.x -= aimTrimStep; Debug.Log("[VRHands] gun aim pitch (Vr Aim Euler X) = " + gun.vrAimEuler.x); }
        if (HouseInput.CalibrationKey(1)) { gun.vrAimEuler.x += aimTrimStep; Debug.Log("[VRHands] gun aim pitch (Vr Aim Euler X) = " + gun.vrAimEuler.x); }
    }

    void LateUpdate()
    {
        if (!VRMode.Active) return;
        Resolve();
        UpdateOvrPose();
        UpdateXrPose();

        Transform real = ovrTracked && ovrRight != null ? ovrRight : (xrTracked && xrRight != null ? xrRight : RightHand);
        RightAim = real;
        RightIsTracked = real != null && IsPosed(real);
        if (real != null && !RightIsTracked) RightAim = VirtualHand();
        if (logPoses && Time.unscaledTime >= nextLog) { nextLog = Time.unscaledTime + Mathf.Max(0.5f, logInterval); LogPoses(real); }

        var hp = PlayerHealth.Instance;
        bool dead = hp != null && hp.IsDead;
        if (dead && gun != null) gun.HideLaser();
        if (!dead && RightAim != null && gun != null) gun.UpdateVRPose(RightAim);
        if (!dead && RightAim != null && melee != null) melee.UpdateVRPose(RightAim, RightIsTracked);

        if (RightAim != null)
        {
            Vector3 p = RightAim.position;
            if (haveLastHand && Time.deltaTime > 0.0001f)
            {
                Vector3 v = (p - lastHandPos) / Time.deltaTime;
                RightVelocity = Vector3.ClampMagnitude(Vector3.Lerp(RightVelocity, v, 0.35f), 15f);
            }
            lastHandPos = p;
            haveLastHand = true;
        }

        if (rightStop > 0f && Time.unscaledTime >= rightStop) { OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.RTouch); rightStop = 0f; }
        if (leftStop > 0f && Time.unscaledTime >= leftStop) { OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.LTouch); leftStop = 0f; }
    }

    void UpdateOvrPose()
    {
        var rigRef = VRPlayerRig.Instance;
        if (rigRef == null || rigRef.rig == null) return;
        if (ovrRight == null)
        {
            Transform parent = FindDeep(rigRef.rig, "TrackingSpace") ?? rigRef.rig;
            ovrRight = new GameObject("OVRRightPose").transform;
            ovrRight.SetParent(parent, false);
        }
        ovrTracked = OVRInput.GetControllerPositionTracked(OVRInput.Controller.RTouch) && OVRInput.GetControllerOrientationTracked(OVRInput.Controller.RTouch);
        if (!ovrTracked) return;
        ovrRight.localPosition = OVRInput.GetLocalControllerPosition(OVRInput.Controller.RTouch);
        ovrRight.localRotation = OVRInput.GetLocalControllerRotation(OVRInput.Controller.RTouch);
    }

    void UpdateXrPose()
    {
        var rigRef = VRPlayerRig.Instance;
        if (rigRef == null || rigRef.rig == null) return;
        if (xrRight == null)
        {
            Transform parent = FindDeep(rigRef.rig, "TrackingSpace") ?? rigRef.rig;
            xrRight = new GameObject("XRRightPose").transform;
            xrRight.SetParent(parent, false);
        }
        xrTracked = false;
        InputDevice dev = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        if (!dev.isValid) return;
        if (dev.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) && tracked
            && dev.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 pos)
            && dev.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion rot))
        {
            xrRight.localPosition = pos;
            xrRight.localRotation = rot;
            xrTracked = true;
        }
    }

    void LogPoses(Transform real)
    {
        var rigRef = VRPlayerRig.Instance;
        Transform rig = rigRef != null ? rigRef.rig : null;
        string anchor = RightHand != null ? PathOf(RightHand) + " local=" + (rig != null ? rig.InverseTransformPoint(RightHand.position).ToString("F2") : "?") : "NOT FOUND";
        string ovr = "tracked(pos/rot)=" + OVRInput.GetControllerPositionTracked(OVRInput.Controller.RTouch) + "/" + OVRInput.GetControllerOrientationTracked(OVRInput.Controller.RTouch)
                   + " localPos=" + OVRInput.GetLocalControllerPosition(OVRInput.Controller.RTouch).ToString("F2");
        InputDevice xrDev = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        string xr = "valid=" + xrDev.isValid + " tracked=" + xrTracked + (xrTracked && rig != null ? " localPos=" + xrRight.localPosition.ToString("F2") : "");
        string using_ = RightIsTracked ? (ovrTracked ? "OVRInput pose" : (xrTracked ? "XR input pose" : "rig anchor")) : "VIRTUAL hand (the controller is not posed)";
        Debug.Log("[VRHands] connected=" + OVRInput.GetConnectedControllers() + "  active=" + OVRInput.GetActiveController()
                + "\n   OVRInput right: " + ovr + "\n   XR input right: " + xr + "\n   rig anchor: " + anchor
                + "\n   using: " + using_ + (gun != null ? "   gun aim euler=" + gun.vrAimEuler : ""));
    }

    static string PathOf(Transform t)
    {
        string s = t.name;
        while (t.parent != null && s.Length < 160) { t = t.parent; s = t.name + "/" + s; }
        return s;
    }

    void Resolve()
    {
        if (RightHand != null && LeftHand != null) return;
        var rigRef = VRPlayerRig.Instance;
        if (rigRef == null || rigRef.rig == null) return;

        if (RightHand == null) RightHand = FindDeep(rigRef.rig, "RightControllerAnchor") ?? FindDeep(rigRef.rig, "RightHandAnchor");
        if (LeftHand == null) LeftHand = FindDeep(rigRef.rig, "LeftControllerAnchor") ?? FindDeep(rigRef.rig, "LeftHandAnchor");

        if ((RightHand == null || LeftHand == null) && !warned)
        {
            warned = true;
            Debug.LogWarning("VRHands: could not find the " + (RightHand == null ? "right" : "left") + " controller anchor inside the Camera Rig. Drag it into the slot by hand.", this);
        }
    }

    public bool RightRay(out Vector3 origin, out Vector3 direction)
    {
        origin = Vector3.zero;
        direction = Vector3.forward;
        if (!VRMode.Active || RightAim == null) return false;
        Quaternion rot = RightAim.rotation * Quaternion.Euler(gun != null ? gun.vrAimEuler : Vector3.zero);
        origin = RightAim.position;
        direction = rot * Vector3.forward;
        return true;
    }

    bool IsPosed(Transform hand)
    {
        var rigRef = VRPlayerRig.Instance;
        if (rigRef == null || rigRef.rig == null) return true;
        return rigRef.rig.InverseTransformPoint(hand.position).sqrMagnitude > 0.0001f;
    }

    Transform VirtualHand()
    {
        var rigRef = VRPlayerRig.Instance;
        Transform head = rigRef != null ? rigRef.Head : null;
        if (head == null) return RightHand;
        if (virtualRight == null)
        {
            virtualRight = new GameObject("VirtualRightHand").transform;
            virtualRight.SetParent(transform, false);
            if (!warnedUntracked)
            {
                warnedUntracked = true;
                Debug.Log("VRHands: the right controller is not posed (it sits at the floor origin), so the gun uses a virtual hand in front of your head. Move the simulated controller to use the real one.");
            }
        }
        virtualRight.SetPositionAndRotation(head.TransformPoint(virtualHandOffset), head.rotation);
        return virtualRight;
    }

    static Transform FindDeep(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    public void Pulse(bool right, float amplitude, float seconds)
    {
        if (!VRMode.Active) return;
        OVRInput.SetControllerVibration(1f, Mathf.Clamp01(amplitude), right ? OVRInput.Controller.RTouch : OVRInput.Controller.LTouch);
        float stop = Time.unscaledTime + Mathf.Max(0.02f, seconds);
        if (right) rightStop = stop; else leftStop = stop;
    }

    void StopVibration()
    {
        if (!VRMode.Active) return;
        OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.RTouch);
        OVRInput.SetControllerVibration(0f, 0f, OVRInput.Controller.LTouch);
    }
}
