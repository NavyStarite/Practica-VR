using UnityEngine;

public class GunController : MonoBehaviour
{
    [Header("Prefabs (made by Tools > House > Set Up Scene)")]
    public GameObject gunPrefab;
    public GameObject bulletPrefab;

    [Header("Gun in view")]
    public float gunLength = 0.45f;
    public Vector3 viewOffset = new Vector3(0.22f, -0.22f, 0.5f);
    public float recoil = 0.06f;

    [Header("Glass tank (the fish inside stay visible)")]
    public string tankMaterial = "tank";
    [Range(0.05f, 1f)] public float tankAlpha = 0.25f;
    public Color tankTint = new Color(0.65f, 0.88f, 1f);

    [Header("Shooting")]
    public float fireInterval = 0.25f;
    public float bulletSpeed = 28f;
    public float bulletSpeedMultiplier = 1.75f;
    public float bulletDamage = 25f;
    public float bulletRange = 40f;
    public float bulletLength = 0.22f;
    public float convergeDistance = 5f;
    public float bulletPush = 1.6f;
    public bool flipGun;
    public bool flipBullet;

    [Header("VR (gun in the right hand)")]
    public Vector3 vrGripOffset = new Vector3(0f, 0f, 0.1f);
    public Vector3 vrAimEuler = Vector3.zero;
    public bool vrLaser = true;
    public float vrLaserLength = 12f;

    public bool IsEquipped { get; private set; } = true;

    Transform gunPivot;
    Vector3 muzzleLocal;
    float kick;
    float nextFire;

    public float FireKick { get; private set; }
    ObjectHolder holder;

    Quaternion bulletRelativeRotation = Quaternion.identity;
    Vector3 bulletScale = Vector3.one;

    void Start()
    {
        holder = GetComponent<ObjectHolder>();
        gunPrefab = HousePrefabs.Get("Gun", gunPrefab);
        bulletPrefab = HousePrefabs.Get("Bullet", bulletPrefab);
        BuildGun();
        PrepareBullet();
    }

    public void SetEquipped(bool on)
    {
        IsEquipped = on;
        if (gunPivot != null) gunPivot.gameObject.SetActive(on);
    }

    static GameObject Clone(GameObject template)
    {
        var copy = Instantiate(template);
        copy.transform.SetParent(null, true);
        return copy;
    }

    void BuildGun()
    {
        if (gunPrefab == null) { Debug.LogWarning("GunController: no gun model assigned."); return; }
        var mf = gunPrefab.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return;
        Mesh mesh = mf.sharedMesh;

        if (!ModelDirection.GunMuzzle(gunPrefab.transform, mesh, out Vector3 muzzleDir))
            muzzleDir = Vector3.forward;
        if (flipGun) muzzleDir = -muzzleDir;
        Quaternion rest = gunPrefab.transform.rotation;
        float longest = ModelDirection.LongestSide(gunPrefab.transform, mesh);
        float factor = longest > 0.0001f ? gunLength / longest : 1f;

        var pivotObject = new GameObject("GunPivot");
        gunPivot = pivotObject.transform;
        gunPivot.SetParent(transform, false);
        gunPivot.localPosition = viewOffset;
        pivotObject.SetActive(IsEquipped);

        var gun = Clone(gunPrefab);
        gun.name = "Gun (in hand)";
        gun.transform.SetParent(gunPivot, false);
        Vector3 scale = gunPrefab.transform.localScale * factor;

        Quaternion relative = Quaternion.Inverse(Quaternion.LookRotation(muzzleDir, Vector3.up)) * rest;
        gun.transform.localRotation = relative;
        gun.transform.localScale = scale;
        gun.transform.localPosition = -(relative * Vector3.Scale(mesh.bounds.center, scale));
        gun.SetActive(true);

        foreach (var c in gun.GetComponentsInChildren<Collider>()) Destroy(c);
        muzzleLocal = new Vector3(0f, 0f, gunLength * 0.5f);

        MakeTankTransparent(gun);
    }

    void MakeTankTransparent(GameObject gun)
    {
        if (string.IsNullOrEmpty(tankMaterial)) return;
        bool found = false;
        foreach (var r in gun.GetComponentsInChildren<Renderer>())
        {
            var mats = r.materials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null || !mats[i].name.ToLowerInvariant().Contains(tankMaterial.ToLowerInvariant())) continue;
                if (mats[i].HasProperty("_BaseColor")) mats[i].SetColor("_BaseColor", tankTint);
                if (mats[i].HasProperty("_Color")) mats[i].SetColor("_Color", tankTint);
                SurfaceUtil.MakeTransparent(mats[i], tankAlpha);
                found = true;
            }
            r.materials = mats;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        if (!found) Debug.LogWarning("GunController: no material containing '" + tankMaterial + "' on the gun, so nothing was made transparent.");
    }

    void PrepareBullet()
    {
        if (bulletPrefab == null) return;
        var mf = bulletPrefab.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return;
        Mesh mesh = mf.sharedMesh;

        if (!ModelDirection.BulletHead(bulletPrefab.transform, mesh, out Vector3 headDir))
            headDir = Vector3.forward;
        if (flipBullet) headDir = -headDir;

        bulletRelativeRotation = Quaternion.Inverse(Quaternion.LookRotation(headDir, Vector3.up)) * bulletPrefab.transform.rotation;
        float longest = ModelDirection.LongestSide(bulletPrefab.transform, mesh);
        float factor = longest > 0.0001f ? bulletLength / longest : 1f;
        bulletScale = bulletPrefab.transform.localScale * factor;
    }

    void Update()
    {
        if (gunPivot == null) return;

        kick = Mathf.MoveTowards(kick, 0f, 0.6f * Time.deltaTime);
        if (!VRMode.Active) gunPivot.localPosition = viewOffset - new Vector3(0f, 0f, kick);

        FireKick = Mathf.MoveTowards(FireKick, 0f, 6f * Time.deltaTime);
    }

    LineRenderer laser;
    static readonly RaycastHit[] laserHits = new RaycastHit[12];

    public void UpdateVRPose(Transform hand)
    {
        if (gunPivot == null || hand == null) return;
        Quaternion rot = hand.rotation * Quaternion.Euler(vrAimEuler);
        gunPivot.SetPositionAndRotation(hand.position + rot * (vrGripOffset - new Vector3(0f, 0f, kick)), rot);
        UpdateLaser();
    }

    public void HideLaser() { if (laser != null) laser.enabled = false; }

    void UpdateLaser()
    {
        bool show = vrLaser && IsEquipped && VRMode.Active && !PauseManager.IsPaused;
        if (!show) { if (laser != null) laser.enabled = false; return; }
        if (laser == null) BuildLaser();

        Vector3 start = gunPivot.TransformPoint(muzzleLocal);
        Vector3 dir = gunPivot.forward;
        float len = vrLaserLength;
        int n = Physics.RaycastNonAlloc(start, dir, laserHits, vrLaserLength, ~0, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            if (laserHits[i].collider.transform.IsChildOf(transform.root)) continue;
            if (laserHits[i].distance < len) len = laserHits[i].distance;
        }
        laser.enabled = true;
        laser.SetPosition(0, start);
        laser.SetPosition(1, start + dir * len);
    }

    void BuildLaser()
    {
        var go = new GameObject("GunLaser");
        go.transform.SetParent(gunPivot, false);
        laser = go.AddComponent<LineRenderer>();
        laser.useWorldSpace = true;
        laser.positionCount = 2;
        laser.startWidth = 0.004f;
        laser.endWidth = 0.004f;
        laser.startColor = new Color(1f, 0.15f, 0.1f, 0.85f);
        laser.endColor = new Color(1f, 0.15f, 0.1f, 0.35f);
        laser.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        laser.receiveShadows = false;

        var sr = go.AddComponent<SpriteRenderer>();
        laser.sharedMaterial = sr.sharedMaterial;
        Destroy(sr);
    }

    void LateUpdate()
    {
        if (gunPivot == null) return;
        if (!IsEquipped) return;
        if (PauseManager.IsPaused) return;
        if (PlayerHealth.Instance != null && PlayerHealth.Instance.IsDead) return;
        if (!HouseInput.GameplayActive)
        {
            nextFire = Time.time + 0.2f;
            return;
        }
        if (holder != null && (holder.IsHolding || holder.ChangedThisFrame)) return;

        if (HouseInput.ClickHeld() && Time.time >= nextFire)
            Fire();
    }

    void Fire()
    {
        nextFire = Time.time + fireInterval;
        kick = recoil;
        FireKick = 1f;

        bool vrAim = VRMode.Active && VRHands.Instance != null && VRHands.Instance.RightHand != null;
        Vector3 origin = vrAim ? gunPivot.position : transform.position;
        Vector3 forward = (vrAim ? gunPivot.forward : transform.forward).normalized;
        Vector3 muzzle = gunPivot.TransformPoint(muzzleLocal);

        Vector3 toMuzzle = muzzle - origin;
        if (Physics.Raycast(origin, toMuzzle.normalized, toMuzzle.magnitude, ~0, QueryTriggerInteraction.Ignore))
            muzzle = origin;

        HouseAudio.PlaySplash(muzzle);
        if (vrAim) VRHands.Instance.Pulse(true, 0.6f, 0.08f);

        if (bulletPrefab == null) return;
        var bulletObject = Clone(bulletPrefab);
        bulletObject.name = "Bullet (fired)";
        bulletObject.transform.position = muzzle;
        bulletObject.transform.rotation = Quaternion.LookRotation(forward, Vector3.up) * bulletRelativeRotation;
        bulletObject.transform.localScale = bulletScale;
        foreach (var c in bulletObject.GetComponentsInChildren<Collider>()) Destroy(c);
        bulletObject.SetActive(true);

        bulletObject.AddComponent<Bullet>().Init(origin, forward, muzzle, bulletSpeed * Mathf.Max(0.1f, bulletSpeedMultiplier), bulletDamage, bulletRange, bulletPush, convergeDistance);
    }
}
