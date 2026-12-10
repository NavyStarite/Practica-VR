using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class SlopeClimb : MonoBehaviour
{
    [Range(30f, 80f)] public float slopeLimit = 65f;
    [Range(0.1f, 0.9f)] public float stepOffset = 0.45f;

    void Awake()
    {
        var cc = GetComponent<CharacterController>();
        cc.slopeLimit = Mathf.Max(cc.slopeLimit, slopeLimit);

        float maxStep = Mathf.Max(0.1f, cc.height + cc.radius * 2f - 0.05f);
        cc.stepOffset = Mathf.Min(Mathf.Max(cc.stepOffset, stepOffset), maxStep);
    }
}
