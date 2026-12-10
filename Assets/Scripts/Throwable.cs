using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class Throwable : MonoBehaviour, IInteractable
{
    public string displayName = "";
    public float mass = 0.3f;

    [Header("Start of the game")]
    public bool startFrozen = false;
    public float spawnLift = 0f;
    public float killHeight = -10f;

    [Header("Physics")]
    [Range(0f, 1f)] public float bounciness = 0f;

    [Header("Facing while held")]
    public string frontMaterial = "";

    Rigidbody rb;
    Collider[] colliders;
    Vector3 startPosition;
    Quaternion startRotation;
    Vector3 frontDirection;
    bool hasFront;
    bool held;

    public float HoldRadius { get; private set; }

    public string Prompt => "Pick up " + (string.IsNullOrEmpty(displayName) ? name.ToLower() : displayName);

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        colliders = GetComponentsInChildren<Collider>();

        transform.position += Vector3.up * spawnLift;
        startPosition = transform.position;
        startRotation = transform.rotation;

        rb.mass = mass;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.isKinematic = startFrozen;

        MeasureSize();
        ApplyBounce();
        FindFront();
    }

    void MeasureSize()
    {
        bool any = false;
        Bounds b = new Bounds(transform.position, Vector3.zero);
        foreach (var c in colliders) { if (!any) { b = c.bounds; any = true; } else b.Encapsulate(c.bounds); }
        if (!any)
        {
            var r = GetComponent<Renderer>();
            if (r != null) b = r.bounds;
        }
        HoldRadius = Mathf.Max(b.extents.x, Mathf.Max(b.extents.y, b.extents.z));
    }

    void ApplyBounce()
    {
        if (bounciness <= 0f || colliders.Length == 0) return;
#if UNITY_6000_0_OR_NEWER
        var bouncy = new PhysicsMaterial(name + " bounce")
        {
            bounciness = bounciness,
            bounceCombine = PhysicsMaterialCombine.Maximum,
            dynamicFriction = 0.4f,
            staticFriction = 0.4f
        };
#else
        var bouncy = new PhysicMaterial(name + " bounce")
        {
            bounciness = bounciness,
            bounceCombine = PhysicMaterialCombine.Maximum,
            dynamicFriction = 0.4f,
            staticFriction = 0.4f
        };
#endif
        foreach (var c in colliders) c.sharedMaterial = bouncy;
    }

    void FindFront()
    {
        if (string.IsNullOrEmpty(frontMaterial)) return;
        var r = GetComponent<Renderer>();
        var mf = GetComponent<MeshFilter>();
        if (r == null || mf == null || mf.sharedMesh == null) return;

        var mats = r.sharedMaterials;
        int slot = -1;
        for (int i = 0; i < mats.Length; i++)
            if (mats[i] != null && mats[i].name.ToLower().Contains(frontMaterial.ToLower())) { slot = i; break; }

        var mesh = mf.sharedMesh;
        if (slot < 0 || slot >= mesh.subMeshCount) return;

        Vector3[] verts;
        int[] indices;
        try { verts = mesh.vertices; indices = mesh.GetIndices(slot); }
        catch { return; }
        if (verts == null || verts.Length == 0 || indices == null || indices.Length == 0) return;

        Vector3 centre = Vector3.zero;
        foreach (int i in indices) centre += verts[i];
        centre /= indices.Length;

        Vector3 dir = transform.TransformDirection(centre - mesh.bounds.center);
        dir.y = 0f;
        if (dir.sqrMagnitude < 1e-8f) return;

        frontDirection = dir.normalized;
        hasFront = true;
    }

    void Update()
    {
        if (!held && transform.position.y < killHeight)
        {

            rb.isKinematic = true;
            transform.SetPositionAndRotation(startPosition, startRotation);
            rb.isKinematic = startFrozen;
        }
    }

    public void Interact(Transform player)
    {
        var holder = player.GetComponentInChildren<ObjectHolder>();
        if (holder != null) holder.Pick(this);
        else Debug.LogWarning("Throwable: the player has no ObjectHolder on the camera. Run Tools > House > Set Up Scene.");
    }

    public Quaternion GetHoldRotation(Transform viewer)
    {
        if (!hasFront) return startRotation;

        Vector3 toPlayer = -viewer.forward;
        toPlayer.y = 0f;
        if (toPlayer.sqrMagnitude < 0.0001f) return transform.rotation;
        float yaw = Vector3.SignedAngle(frontDirection, toPlayer.normalized, Vector3.up);
        return Quaternion.AngleAxis(yaw, Vector3.up) * startRotation;
    }

    public void OnPickedUp()
    {
        held = true;
        rb.isKinematic = true;
        foreach (var c in colliders) c.enabled = false;
    }

    public void OnReleased(Vector3 throwVelocity)
    {
        held = false;
        foreach (var c in colliders) c.enabled = true;
        rb.isKinematic = false;
        if (throwVelocity != Vector3.zero)
        {
            rb.AddForce(throwVelocity, ForceMode.VelocityChange);
            rb.AddTorque(Random.insideUnitSphere * 6f, ForceMode.VelocityChange);
        }
    }
}
