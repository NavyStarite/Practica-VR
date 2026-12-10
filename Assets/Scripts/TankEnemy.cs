using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(CharacterController))]
public class TankEnemy : EnemyBase
{

    public const int TuningVersion = 2;
    [HideInInspector] public int tuningVersion;

    [Header("Following (the whole AI)")]
    public float followRadius = 20f;
    public float moveSpeed = 1.6f;
    public float stopDistance = 10f;
    public float turnSpeed = 90f;
    public float gravity = -25f;

    [Header("Shooting (slower than MrP)")]
    public GameObject bulletPrefab;
    public float shootRadius = 20f;
    public float fireInterval = 3f;
    public float bulletSpeed = 9f;
    public float bulletRange = 35f;
    public float bulletSize = 0.5f;
    public float bulletSpread = 2f;
    [Range(0f, 1f)] public float aimLead = 0.2f;
    public float aimTolerance = 20f;
    public bool requireLineOfSight = true;
    public bool flipBullet;

    [Header("Body")]
    public float bodyRadius = 0.6f;
    public float maxBodyHeight = 2.2f;
    [Range(0f, 1f)] public float knockbackScale = 0.3f;

    CharacterController cc;
    float vy;
    Vector3 hv;
    Vector3 knock;
    float stunUntil;
    bool wasInRadius;

    Vector3 lastProgressPos;
    float nextProgressCheck;
    float nudgeUntil;
    Vector3 nudgeDir;

    Vector3[] corners;
    float nextRepath;
    bool navBroken;

    float nextShot;
    float nextShotCheck;
    Vector3 muzzleLocal;

    public void ApplyDefaultTuning()
    {
        followRadius = 20f;
        shootRadius = 20f;
        stopDistance = 10f;
        bulletRange = Mathf.Max(bulletRange, 35f);
        tuningVersion = TuningVersion;
    }

    public float BodyRadiusWorld => bodyRadius;

    protected override void Awake()
    {
        if (tuningVersion < TuningVersion) ApplyDefaultTuning();
        base.Awake();

        cc = GetComponent<CharacterController>();
        AlignModelToRoot();
        SetupBody();

        if (!FindMuzzle(out Vector3 muzzleWorld))
            muzzleWorld = Center + FrontNow * (rend != null ? BoundsNow().extents.magnitude * 0.8f : 1f);
        muzzleLocal = transform.InverseTransformPoint(muzzleWorld);

        bulletPrefab = HousePrefabs.Get("EnemyBullet", bulletPrefab);
        nextShot = Time.time + Random.Range(1f, 2f);
        lastProgressPos = transform.position;
        nextProgressCheck = Time.time + 0.8f;
    }

    void AlignModelToRoot()
    {
        if (rend == null || rend.transform == transform) return;
        Transform top = rend.transform;
        while (top.parent != null && top.parent != transform) top = top.parent;

        Bounds b = BoundsNow();
        Vector3 delta = new Vector3(transform.position.x - b.center.x, transform.position.y - b.min.y, transform.position.z - b.center.z);
        top.position += delta;
    }

    void SetupBody()
    {
        float scale = Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.y));
        float height = Mathf.Max(0.9f, rend != null ? BoundsNow().size.y : targetHeight);
        height = Mathf.Min(height, Mathf.Max(0.9f, maxBodyHeight));
        float radius = Mathf.Min(bodyRadius, height * 0.5f - 0.01f);
        cc.height = height / scale;
        cc.radius = radius / scale;
        cc.center = new Vector3(0f, height * 0.5f / scale, 0f);
        cc.stepOffset = Mathf.Min(0.4f, height * 0.3f) / scale;
        cc.slopeLimit = 60f;
        cc.skinWidth = Mathf.Max(0.01f, radius * 0.1f) / scale;
        cc.minMoveDistance = 0f;
    }

    Mesh SharedMesh()
    {
        if (rend == null) return null;
        var mf = rend.GetComponent<MeshFilter>();
        if (mf != null) return mf.sharedMesh;
        var sk = rend as SkinnedMeshRenderer;
        return sk != null ? sk.sharedMesh : null;
    }

    bool FindMuzzle(out Vector3 world)
    {
        world = Vector3.zero;
        var mesh = SharedMesh();
        if (mesh == null) return false;
        Vector3[] v;
        try { v = mesh.vertices; } catch { return false; }
        if (v == null || v.Length == 0) return false;

        Vector3 front = FrontNow;
        var points = new Vector3[v.Length];
        float best = float.MinValue;
        for (int i = 0; i < v.Length; i++)
        {
            points[i] = rend.transform.TransformPoint(v[i]);
            float d = Vector3.Dot(points[i], front);
            if (d > best) best = d;
        }

        float tolerance = Mathf.Max(0.04f, BoundsNow().size.magnitude * 0.03f);
        Vector3 sum = Vector3.zero;
        int count = 0;
        for (int i = 0; i < points.Length; i++)
        {
            if (Vector3.Dot(points[i], front) >= best - tolerance) { sum += points[i]; count++; }
        }
        if (count == 0) return false;
        world = sum / count;
        return true;
    }

    protected override void Update()
    {
        if (dead)
        {
            if (cc != null && cc.enabled) cc.enabled = false;
            return;
        }
        if (transform.position.y < -50f) { Destroy(gameObject); return; }

        float dt = Time.deltaTime;
        var hp = PlayerHealth.Instance;
        float distance = hp != null && !hp.IsDead ? Vector3.Distance(Center, hp.TargetPoint) : float.MaxValue;
        bool canFollow = distance <= followRadius;
        bool canShoot = distance <= shootRadius;
        bool awake = canFollow || canShoot;

        Vector3 desired = Vector3.zero;
        if (awake)
        {
            if (!wasInRadius) nextShot = Mathf.Max(nextShot, Time.time + Random.Range(0.8f, 1.6f));
            if (Time.time >= stunUntil)
            {
                desired = Follow(hp, dt, canFollow);
                if (canShoot) Shooting(hp);
            }
        }
        wasInRadius = awake;

        Move(desired, dt);
        base.Update();
    }

    Vector3 Follow(PlayerHealth hp, float dt, bool drive)
    {
        Vector3 toPlayer = hp.Feet - transform.position;
        Vector3 flat = new Vector3(toPlayer.x, 0f, toPlayer.z);
        float dist = flat.magnitude;
        Vector3 dirToPlayer = dist > 0.001f ? flat / dist : FrontNow;

        TurnTowards(dirToPlayer, turnSpeed * dt);

        if (!drive || !cc.isGrounded) return Vector3.zero;
        if (dist <= stopDistance) return Vector3.zero;

        Vector3 moveDir = Steer(hp.Feet, dirToPlayer);

        float align = Vector3.Dot(FrontNow, moveDir);
        float gate = Mathf.Clamp01((align - 0.2f) / 0.6f);

        float speed = moveSpeed * gate;
        speed = Mathf.Min(speed, Mathf.Max(0.4f, (dist - stopDistance) * 1.5f));

        moveDir = AvoidGettingStuck(moveDir, speed);
        return moveDir * speed;
    }

    Vector3 Steer(Vector3 target, Vector3 direct)
    {
        if (!MrPNavMesh.Ready || navBroken) return direct;

        if (Time.time >= nextRepath || corners == null)
        {
            nextRepath = Time.time + 0.5f;
            corners = null;
            try
            {
                var path = new NavMeshPath();
                if (NavMesh.SamplePosition(transform.position, out NavMeshHit a, 2f, NavMesh.AllAreas) &&
                    NavMesh.SamplePosition(target, out NavMeshHit b, 3f, NavMesh.AllAreas) &&
                    NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) &&
                    path.corners.Length >= 2)
                {
                    corners = path.corners;
                }
            }
            catch (System.Exception e)
            {
                navBroken = true;
                corners = null;
                Debug.LogWarning("TankEnemy: NavMesh path failed (" + e.GetType().Name + ": " + e.Message + "). This tank drives straight at you.");
            }
        }
        if (corners == null) return direct;

        for (int i = 1; i < corners.Length; i++)
        {
            Vector3 d = corners[i] - transform.position;
            d.y = 0f;
            if (d.magnitude > 0.5f) return d.normalized;
        }
        return direct;
    }

    Vector3 AvoidGettingStuck(Vector3 moveDir, float speed)
    {
        if (Time.time >= nextProgressCheck)
        {
            float moved = Vector3.Distance(new Vector3(transform.position.x, 0f, transform.position.z), new Vector3(lastProgressPos.x, 0f, lastProgressPos.z));
            if (speed > 0.5f && moved < 0.08f)
            {
                Vector3 side = Vector3.Cross(Vector3.up, moveDir) * (Random.value < 0.5f ? -1f : 1f);
                nudgeDir = (side - moveDir * 0.3f).normalized;
                nudgeUntil = Time.time + 0.8f;
                nextRepath = 0f;
            }
            lastProgressPos = transform.position;
            nextProgressCheck = Time.time + 0.8f;
        }
        if (Time.time < nudgeUntil) return nudgeDir;
        return moveDir;
    }

    void Move(Vector3 desired, float dt)
    {
        if (dt <= 0f) return;
        bool grounded = cc.isGrounded;

        float blend = 1f - Mathf.Exp(-6f * dt);
        hv = Vector3.Lerp(hv, desired, blend);

        if (grounded && vy < 0f) vy = -2f;
        vy += gravity * dt;

        knock *= Mathf.Exp(-knockDrag * dt);
        if (knock.sqrMagnitude < 0.01f) knock = Vector3.zero;

        Vector3 velocity = hv + knock + Vector3.up * vy;
        CollisionFlags flags = cc.Move(velocity * dt);
        if ((flags & CollisionFlags.Above) != 0 && vy > 0f) vy = 0f;
    }

    void OnControllerColliderHit(ControllerColliderHit hit)
    {
        var door = hit.collider != null ? hit.collider.GetComponentInParent<Door>() : null;
        if (door != null && !door.isOpen) door.Interact(transform);
    }

    public override void Knockback(Vector3 direction, float speed)
    {
        if (dead || direction.sqrMagnitude < 1e-6f) return;
        Vector3 sideways = new Vector3(direction.x, 0f, direction.z);
        if (sideways.sqrMagnitude < 1e-6f) return;
        knock = sideways.normalized * speed * knockbackScale;
        stunUntil = Time.time + 0.25f;
        hv = Vector3.zero;
    }

    Vector3 MuzzleWorld => transform.TransformPoint(muzzleLocal);

    void Shooting(PlayerHealth hp)
    {
        if (Time.time < nextShot || Time.time < nextShotCheck) return;

        Vector3 muzzle = MuzzleWorld;
        Vector3 target = hp.TargetPoint;

        Vector3 flat = new Vector3(target.x - transform.position.x, 0f, target.z - transform.position.z);
        if (flat.sqrMagnitude > 0.01f && Vector3.Angle(FrontNow, flat) > aimTolerance) return;

        if (requireLineOfSight && !ClearShot(muzzle, target))
        {
            nextShotCheck = Time.time + 0.3f;
            return;
        }

        Fire(hp, muzzle);
        nextShot = Time.time + Mathf.Max(0.2f, fireInterval);
    }

    bool ClearShot(Vector3 from, Vector3 to)
    {
        Vector3 d = to - from;
        float length = d.magnitude;
        if (length < 0.01f) return true;
        var hits = Physics.RaycastAll(from, d / length, length, ~0, QueryTriggerInteraction.Ignore);
        foreach (var h in hits)
        {
            var col = h.collider;
            if (col == null || col.transform.IsChildOf(transform)) continue;
            if (col.GetComponentInParent<PlayerHealth>() != null) continue;
            if (col.GetComponentInParent<EnemyBase>() != null) continue;
            return false;
        }
        return true;
    }

    void Fire(PlayerHealth hp, Vector3 muzzle)
    {
        Vector3 target = hp.TargetPoint;
        var pcc = hp.GetComponent<CharacterController>();
        if (pcc != null && aimLead > 0f && bulletSpeed > 0.1f)
        {
            float travel = Vector3.Distance(muzzle, target) / bulletSpeed;
            target += pcc.velocity * (travel * aimLead);
        }

        Vector3 dir = (target - muzzle).normalized;
        if (bulletSpread > 0f)
        {
            Vector3 perpendicular = Vector3.Cross(dir, Vector3.up);
            if (perpendicular.sqrMagnitude < 1e-4f) perpendicular = Vector3.right;
            Vector3 tilted = Quaternion.AngleAxis(Random.Range(0f, bulletSpread), perpendicular.normalized) * dir;
            dir = (Quaternion.AngleAxis(Random.Range(0f, 360f), dir) * tilted).normalized;
        }

        Vector3 start = muzzle + dir * 0.3f;
        EnemyBullet.Spawn(bulletPrefab, start, dir, bulletSpeed, bulletRange, bulletSize, flipBullet);
        HouseAudio.PlayEnemyShot(start);
    }

    public override int ScoreValue => 2;

    protected override void OnHitPlayer() { HouseAudio.PlayEnemyContact(null); }
}
