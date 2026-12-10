using UnityEngine;

public class ObjectHolder : MonoBehaviour
{
    public float holdDistance = 0.7f;
    public float holdDown = 0.2f;
    public float throwSpeed = 7f;
    public float followSpeed = 18f;
    [Header("VR")]
    public float vrHoldDistance = 0.4f;
    public float vrMinHandSpeed = 1.5f;
    public float vrThrowBoost = 1.25f;

    Throwable held;
    int changeFrame = -1;
    GUIStyle hintStyle;

    public bool IsHolding => held != null;

    public bool ChangedThisFrame => changeFrame == Time.frameCount;

    public void Pick(Throwable t)
    {
        if (held != null) return;
        held = t;
        changeFrame = Time.frameCount;
        t.OnPickedUp();
        if (VRHands.Instance != null) VRHands.Instance.Pulse(true, 0.3f, 0.05f);
    }

    void Release(bool thrown)
    {
        var t = held;
        held = null;
        changeFrame = Time.frameCount;
        t.OnReleased(thrown ? ThrowVelocity() : Vector3.zero);
    }

    Vector3 ThrowVelocity()
    {
        if (VRHands.Instance != null && VRHands.Instance.RightRay(out Vector3 o, out Vector3 d))
        {
            Vector3 hv = VRHands.Instance.RightVelocity;
            if (hv.magnitude >= vrMinHandSpeed) return Vector3.ClampMagnitude(hv * vrThrowBoost, 15f);
            return d * throwSpeed;
        }
        return transform.forward * throwSpeed;
    }

    void Update()
    {
        if (held == null || ChangedThisFrame) return;
        if (!HouseInput.GameplayActive) return;

        if (HouseInput.InteractPressed()) Release(false);
        else if (HouseInput.ClickPressed()) Release(true);
    }

    void LateUpdate()
    {
        if (held == null) return;

        float extra = Mathf.Max(0f, held.HoldRadius - 0.12f);
        bool vr = VRHands.Instance != null && VRHands.Instance.RightRay(out _, out _);
        Vector3 origin = transform.position, dir = transform.forward;
        if (vr) VRHands.Instance.RightRay(out origin, out dir);
        float dist = (vr ? vrHoldDistance : holdDistance) + extra;
        if (Physics.Raycast(origin, dir, out RaycastHit hit, dist + 0.1f, ~0, QueryTriggerInteraction.Ignore))
            dist = Mathf.Max(0.25f + extra * 0.5f, hit.distance - 0.15f);

        Vector3 target = origin + dir * dist;
        if (!vr) target -= transform.up * (holdDown + extra * 0.4f);
        float k = 1f - Mathf.Exp(-followSpeed * Time.deltaTime);
        held.transform.position = Vector3.Lerp(held.transform.position, target, k);
        held.transform.rotation = Quaternion.Slerp(held.transform.rotation, held.GetHoldRotation(transform), k);
    }

    void OnGUI()
    {
        if (VRMode.Active) return;
        UiScale.Begin();
        DrawHint();
        UiScale.End();
    }

    void DrawHint()
    {
        if (held == null) return;
        if (hintStyle == null)
        {
            hintStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 20, fontStyle = FontStyle.Bold };
            hintStyle.normal.textColor = Color.white;
        }
        GUI.Label(new Rect(UiScale.Width * 0.5f - 250f, UiScale.Height * 0.5f + 20f, 500f, 36f), "[Click] Throw     [E] Drop", hintStyle);
    }
}
