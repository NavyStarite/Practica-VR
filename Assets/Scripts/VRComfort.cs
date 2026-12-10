using UnityEngine;

[DefaultExecutionOrder(200)]
public class VRComfort : MonoBehaviour
{
    public bool vignetteEnabled = true;
    [Range(0f, 1f)]
    public float strength = 0.7f;
    public float fadeIn = 0.15f;
    public float fadeOut = 0.35f;
    public float fallSpeed = 4f;
    public float distance = 0.2f;

    CharacterController cc;
    SpriteRenderer ring;
    Transform ringT;
    Transform attachedTo;
    float amount;

    void Awake() { cc = GetComponent<CharacterController>(); }

    void LateUpdate()
    {
        var rigRef = VRPlayerRig.Instance;
        Transform head = rigRef != null ? rigRef.Head : null;
        if (!VRMode.Active || !vignetteEnabled || head == null)
        {
            if (ring != null) ring.enabled = false;
            amount = 0f;
            return;
        }
        if (ring == null || attachedTo != head) Build(head);

        float moving = HouseInput.Move().magnitude;
        bool falling = cc != null && Mathf.Abs(cc.velocity.y) > fallSpeed;
        float target = (!PauseManager.IsPaused && (moving > 0.1f || falling)) ? 1f : 0f;
        float rate = target > amount ? 1f / Mathf.Max(0.01f, fadeIn) : 1f / Mathf.Max(0.01f, fadeOut);
        amount = Mathf.MoveTowards(amount, target, rate * Time.unscaledDeltaTime);

        float k = amount * strength;
        ring.enabled = k > 0.01f;

        float size = Mathf.Lerp(2.0f, 0.5f, k);
        ringT.localScale = new Vector3(size, size, 1f);
    }

    void Build(Transform head)
    {
        if (ringT != null) Destroy(ringT.gameObject);
        attachedTo = head;

        const int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 1f, r));
                px[y * n + x] = new Color32(0, 0, 0, (byte)Mathf.RoundToInt(a * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        var sprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);

        var go = new GameObject("VRVignette");
        ringT = go.transform;
        ringT.SetParent(head, false);
        ringT.localPosition = new Vector3(0f, 0f, distance);
        ringT.localRotation = Quaternion.identity;
        ring = go.AddComponent<SpriteRenderer>();
        ring.sprite = sprite;
        ring.sortingOrder = 32000;
        ring.enabled = false;
        ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ring.receiveShadows = false;
    }

    void OnDestroy() { if (ringT != null) Destroy(ringT.gameObject); }
}
