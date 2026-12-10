using UnityEngine;
using UnityEngine.XR;

public static class VRMode
{

    public static bool Active
    {
        get { return XRSettings.isDeviceActive; }
    }
}
