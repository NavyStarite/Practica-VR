using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(CharacterController))]
public class MrPEnemy : EnemyBase
{
    [Header("Keeping his distance")]
    public float stayBackDistance = 5f;
    public float distanceTolerance = 0.4f;
    public float catchUpTime = 0.8f;
    public float minChaseSpeed = 2.5f;
    public float maxChaseSpeed = 150f;
    public float brakeDistance = 2.5f;
    public float backOffSpeed = 3.5f;
    public float strafeSpeed = 1.2f;

    [Header("Super jump")]
    public float maxJumpHeight = 5f;
    public float jumpTriggerHeight = 0.7f;
    public float maxJumpDistance = 14f;
    public float jumpCooldown = 2f;
    public float jumpClearance = 0.8f;
    public float maxAirSpeed = 25f;
    public float gravity = -25f;

    [Header("Shooting")]
    public GameObject bulletPrefab;
    public float shootStartDistance = 10f;
    public float fireInterval = 1.6f;
    public float fireSpeedUp = 1.9f;
    public float bulletSpeed = 14f;
    public float bulletRange = 40f;
    public float bulletSize = 0.4f;
    public float bulletSpread = 1.5f;
    [Range(0f, 1f)] public float aimLead = 0.35f;
    public bool requireLineOfSight = true;
    public bool flipBullet;

    [Header("Mouth")]
    public string mouthShapeName = "mouth";
    public bool useMouthShapeKey = true;
    public float mouthOpenWeight = 100f;
    public float mouthOpenTime = 0.12f;
    public float mouthHoldTime = 0.08f;
    public float mouthCloseTime = 0.25f;

    [Header("Health")]
    public float healthMultiplier = 3f;

    [Header("Body")]
    public float bodyRadius = 0.35f;
    public float colliderGrow = 1.3f;
    public float sizeMultiplier = 2f;
    public float maxBodyHeight = 1.9f;

    [Header("Sound")]
    public float moveSoundInterval = 0.55f;
    public float moveSoundMinSpeed = 1.5f;

    [Header("Look")]
    public Shader voidShader;
    public bool voidEyes = true;

    float nextMoveSound;
    CharacterController cc;
    float vy;
    Vector3 hv;
    Vector3 knock;
    float stunUntil;
    bool jumping;
    float airSpeed;
    float nextJump;
    float strafeSign = 1f;
    float nextStrafeFlip;
    float chaseRunSpeed;

    Vector3 lastProgressPos;
    float nextProgressCheck;
    float nudgeUntil;
    Vector3 nudgeDir;

    NavMeshPath path;
    bool navBroken;
    Vector3[] corners;
    float nextRepath;
    bool pathComplete;

    int mouthState;
    float mouthT;
    float mouth01;
    float nextShot;
    float nextShotCheck;
    Vector3 mouthLocal;
    bool hasMouth;
    SkinnedMeshRenderer skinned;
    int mouthIndex = -1;
    Transform modelTop;
    Vector3 modelBaseScale = Vector3.one;
    bool warnedNoShape;

    static Material voidMaterial;

    protected override void Awake()
    {

        float mult = Mathf.Max(0.1f, sizeMultiplier);
        targetHeight *= mult;
        maxHealth *= Mathf.Max(0.1f, healthMultiplier);
        contactRange *= Mathf.Lerp(1f, mult, 0.5f);

        base.Awake();

        cc = GetComponent<CharacterController>();
        AlignModelToRoot();
        SetupBody();

        hasMouth = FindMouth(out Vector3 mouthWorld);
        if (!hasMouth && rend != null)
            mouthWorld = BoundsNow().center + Vector3.down * (BoundsNow().extents.y * 0.3f);
        mouthLocal = transform.InverseTransformPoint(mouthWorld);

        FindMouthShape();
        ApplyLook();

        bulletPrefab = HousePrefabs.Get("EnemyBullet", bulletPrefab);
        nextShot = Time.time + Random.Range(0.3f, FireInterval);
        strafeSign = Random.value < 0.5f ? -1f : 1f;
        lastProgressPos = transform.position;
        nextProgressCheck = Time.time + 0.5f;
    }

    void AlignModelToRoot()
    {
        if (rend == null || rend.transform == transform) return;
        Transform top = rend.transform;
        while (top.parent != null && top.parent != transform) top = top.parent;
        modelTop = top;
        modelBaseScale = top.localScale;

        Bounds b = BoundsNow();
        Vector3 delta = new Vector3(transform.position.x - b.center.x, transform.position.y - b.min.y, transform.position.z - b.center.z);
        top.position += delta;
    }

    public float BodyRadiusWorld => bodyRadius * Mathf.Max(0.1f, sizeMultiplier) * Mathf.Max(0.1f, colliderGrow);

    void SetupBody()
    {
        float scale = Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.y));
        float height = Mathf.Max(0.9f, rend != null ? BoundsNow().size.y : targetHeight);
        height = Mathf.Min(height, Mathf.Max(0.9f, maxBodyHeight));
        float radius = Mathf.Min(BodyRadiusWorld, height * 0.5f - 0.01f);
        cc.height = height / scale;
        cc.radius = radius / scale;
        cc.center = new Vector3(0f, height * 0.5f / scale, 0f);
        cc.stepOffset = Mathf.Min(0.4f, height * 0.3f) / scale;
        cc.slopeLimit = 60f;
        cc.skinWidth = Mathf.Max(0.01f, radius * 0.1f) / scale;
        cc.minMoveDistance = 0f;
    }

    static bool IsVoidName(string materialName)
    {
        string n = materialName.ToLowerInvariant();
        return n.Contains("eye") || n.Contains("mouth") || n.Contains("void");
    }

    Mesh SharedMesh()
    {
        if (rend == null) return null;
        var mf = rend.GetComponent<MeshFilter>();
        if (mf != null) return mf.sharedMesh;
        var sk = rend as SkinnedMeshRenderer;
        return sk != null ? sk.sharedMesh : null;
    }

    bool FindMouth(out Vector3 world)
    {
        world = Vector3.zero;
        var mesh = SharedMesh();
        if (mesh == null) return false;
        var mats = rend.sharedMaterials;
        Vector3[] v;
        try { v = mesh.vertices; } catch { return false; }

        var points = new List<Vector3>();
        for (int slot = 0; slot < mats.Length && slot < mesh.subMeshCount; slot++)
        {
            if (mats[slot] == null || !IsVoidName(mats[slot].name)) continue;
            int[] idx;
            try { idx = mesh.GetIndices(slot); } catch { return false; }
            foreach (int i in idx) points.Add(rend.transform.TransformPoint(v[i]));
        }
        if (points.Count < 6) return false;

        points.Sort((a, b) => a.y.CompareTo(b.y));
        float range = points[points.Count - 1].y - points[0].y;
        if (range < 1e-4f) return false;

        int split = -1; float biggest = 0f;
        for (int i = 1; i < points.Count; i++)
        {
            float gap = points[i].y - points[i - 1].y;
            if (gap > biggest) { biggest = gap; split = i; }
        }
        if (split < 1 || biggest < range * 0.08f) return false;

        Vector3 sum = Vector3.zero;
        for (int i = 0; i < split; i++) sum += points[i];
        world = sum / split;
        return true;
    }

    void FindMouthShape()
    {
        skinned = GetComponentInChildren<SkinnedMeshRenderer>();
        mouthIndex = -1;
        if (skinned == null || skinned.sharedMesh == null) return;
        var mesh = skinned.sharedMesh;
        int count = mesh.blendShapeCount;
        if (count == 0) return;
        string key = (mouthShapeName ?? "").ToLowerInvariant();
        for (int i = 0; i < count; i++)
        {
            if (key.Length > 0 && mesh.GetBlendShapeName(i).ToLowerInvariant().Contains(key)) { mouthIndex = i; break; }
        }
        if (mouthIndex < 0) mouthIndex = 0;

        skinned.updateWhenOffscreen = true;
        Debug.Log("MrPEnemy: shape key '" + mesh.GetBlendShapeName(mouthIndex) + "' (#" + mouthIndex + " of " + count + "), frames: " +
                  mesh.GetBlendShapeFrameCount(mouthIndex) + ", frame weight: " + mesh.GetBlendShapeFrameWeight(mouthIndex, 0) +
                  ", mesh bounds: " + mesh.bounds.size);
    }

    void ApplyLook()
    {
        if (!voidEyes || rend == null) return;
        if (voidMaterial == null)
        {
            var sh = voidShader != null ? voidShader : Shader.Find("House/SolidRedVoid");
            if (sh == null) { Debug.LogWarning("MrPEnemy: shader House/SolidRedVoid not found, the eyes and mouth keep their colour. Run Tools > House > Set Up Scene."); return; }
            voidMaterial = new Material(sh) { name = "MrP Red Void" };
        }
        var mats = rend.sharedMaterials;
        bool changed = false;
        for (int i = 0; i < mats.Length; i++)
        {
            if (mats[i] != null && IsVoidName(mats[i].name)) { mats[i] = voidMaterial; changed = true; }
        }
        if (changed) rend.sharedMaterials = mats;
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
        bool hasPlayer = hp != null && !hp.IsDead;

        Vector3 desired = Vector3.zero;
        if (hasPlayer)
        {
            if (Time.time >= stunUntil) desired = Think(hp, dt);
            Shooting(hp);
        }

        Move(desired, dt);
        MoveSound();
        UpdateMouth(dt);
        base.Update();
    }

    Vector3 Think(PlayerHealth hp, float dt)
    {
        Vector3 toPlayer = hp.Feet - transform.position;
        Vector3 flat = new Vector3(toPlayer.x, 0f, toPlayer.z);
        float dist = flat.magnitude;
        Vector3 dirToPlayer = dist > 0.001f ? flat / dist : transform.forward;
        FaceTowards(dirToPlayer);

        bool grounded = cc.isGrounded;

        if (jumping)
        {
            if (grounded && vy <= 0f) jumping = false;
            else return dist > 1.2f ? dirToPlayer * airSpeed : Vector3.zero;
        }
        if (!grounded) return Vector3.zero;

        TrySuperJump(hp, dist, dirToPlayer);
        if (jumping) return dirToPlayer * airSpeed;

        float gap = dist - stayBackDistance;
        Vector3 moveDir;
        float speed;
        if (gap > distanceTolerance)
        {

            chaseRunSpeed = Mathf.Max(chaseRunSpeed, gap / Mathf.Max(0.05f, catchUpTime));
            speed = Mathf.Min(chaseRunSpeed, maxChaseSpeed);
            if (gap < brakeDistance) speed = Mathf.Min(speed, gap * 4f);
            speed = Mathf.Max(speed, minChaseSpeed);
            moveDir = Steer(hp.Feet, dirToPlayer, out float cornerDistance);
            speed = Mathf.Min(speed, Mathf.Max(minChaseSpeed, cornerDistance * 8f));
        }
        else if (gap < -distanceTolerance)
        {
            chaseRunSpeed = 0f;
            speed = Mathf.Min(backOffSpeed, -gap * 3f);
            moveDir = -dirToPlayer;
        }
        else
        {
            chaseRunSpeed = 0f;

            if (Time.time >= nextStrafeFlip) { strafeSign = -strafeSign; nextStrafeFlip = Time.time + Random.Range(1.5f, 3.5f); }
            speed = strafeSpeed;
            moveDir = Vector3.Cross(Vector3.up, dirToPlayer) * strafeSign;
        }

        moveDir = AvoidGettingStuck(moveDir, speed);
        return moveDir * speed;
    }

    Vector3 Steer(Vector3 target, Vector3 direct, out float cornerDistance)
    {
        cornerDistance = float.MaxValue;
        if (!MrPNavMesh.Ready || navBroken) { pathComplete = false; return direct; }

        if (Time.time >= nextRepath || corners == null)
        {
            nextRepath = Time.time + 0.35f;
            corners = null;
            pathComplete = false;
            try
            {

                path = new NavMeshPath();
                if (NavMesh.SamplePosition(transform.position, out NavMeshHit a, 2f, NavMesh.AllAreas) &&
                    NavMesh.SamplePosition(target, out NavMeshHit b, 3f, NavMesh.AllAreas) &&
                    NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) &&
                    path.corners.Length >= 2)
                {
                    corners = path.corners;
                    pathComplete = path.status == NavMeshPathStatus.PathComplete;
                }
            }
            catch (System.Exception e)
            {

                navBroken = true;
                corners = null;
                Debug.LogWarning("MrPEnemy: NavMesh path failed (" + e.GetType().Name + ": " + e.Message + "). This MrP walks straight at you.");
            }
        }
        if (corners == null) return direct;

        for (int i = 1; i < corners.Length; i++)
        {
            Vector3 d = corners[i] - transform.position;
            d.y = 0f;
            if (d.magnitude > 0.45f)
            {
                cornerDistance = (i == corners.Length - 1) ? float.MaxValue : d.magnitude;
                return d.normalized;
            }
        }
        return direct;
    }

    Vector3 AvoidGettingStuck(Vector3 moveDir, float speed)
    {
        if (Time.time >= nextProgressCheck)
        {
            float moved = Vector3.Distance(new Vector3(transform.position.x, 0f, transform.position.z), new Vector3(lastProgressPos.x, 0f, lastProgressPos.z));
            if (speed > 1f && moved < 0.12f)
            {
                Vector3 side = Vector3.Cross(Vector3.up, moveDir) * (Random.value < 0.5f ? -1f : 1f);
                nudgeDir = (side - moveDir * 0.3f).normalized;
                nudgeUntil = Time.time + 0.7f;
                nextRepath = 0f;
            }
            lastProgressPos = transform.position;
            nextProgressCheck = Time.time + 0.5f;
        }
        if (Time.time < nudgeUntil) return nudgeDir;
        return moveDir;
    }

    float PlayerFloorY(PlayerHealth hp)
    {
        if (Physics.Raycast(hp.Feet + Vector3.up * 0.3f, Vector3.down, out RaycastHit hit, 40f, ~0, QueryTriggerInteraction.Ignore))
            return hit.point.y;
        return hp.Feet.y;
    }

    void TrySuperJump(PlayerHealth hp, float dist, Vector3 dirToPlayer)
    {
        if (Time.time < nextJump) return;
        float dy = PlayerFloorY(hp) - transform.position.y;
        if (dy < jumpTriggerHeight || dy > maxJumpHeight) return;
        if (dist > maxJumpDistance) return;

        if (MrPNavMesh.Ready && pathComplete && dy < 1.5f) return;

        float rise = dy + jumpClearance;
        float g = -gravity;
        vy = Mathf.Sqrt(2f * g * rise);
        float flightTime = vy / g + Mathf.Sqrt(2f * jumpClearance / g);
        float reach = Mathf.Max(0f, dist - 1.2f);
        airSpeed = Mathf.Min(reach / Mathf.Max(0.1f, flightTime), maxAirSpeed);
        jumping = true;
        nextJump = Time.time + jumpCooldown;
    }

    void MoveSound()
    {
        if (Time.time < nextMoveSound) return;
        if (new Vector3(hv.x, 0f, hv.z).magnitude < moveSoundMinSpeed && !jumping) return;
        nextMoveSound = Time.time + moveSoundInterval;
        HouseAudio.PlayMrPMove(transform.position + Vector3.up);
    }

    void Move(Vector3 desired, float dt)
    {
        if (dt <= 0f) return;
        bool grounded = cc.isGrounded;

        float blend = 1f - Mathf.Exp(-(jumping ? 30f : 14f) * dt);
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
        direction.Normalize();
        Vector3 sideways = new Vector3(direction.x, 0f, direction.z);
        knock = sideways.normalized * speed;
        if (cc != null && cc.isGrounded) vy = Mathf.Max(vy, 0f) + Mathf.Clamp(speed * 0.25f, 2f, 5f);
        stunUntil = Time.time + 0.35f;
        jumping = false;
        hv = Vector3.zero;
    }

    float FireInterval => Mathf.Max(0.2f, fireInterval / Mathf.Max(0.1f, fireSpeedUp));

    Vector3 MouthWorld => transform.TransformPoint(mouthLocal);

    void Shooting(PlayerHealth hp)
    {
        if (mouthState != 0 || Time.time < nextShot || Time.time < nextShotCheck) return;

        Vector3 mouth = MouthWorld;
        if (Vector3.Distance(Center, hp.TargetPoint) > shootStartDistance) return;

        if (requireLineOfSight && !ClearShot(mouth, hp.TargetPoint))
        {
            nextShotCheck = Time.time + 0.2f;
            return;
        }
        mouthState = 1;
        mouthT = 0f;
        nextShot = Time.time + FireInterval;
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

    void UpdateMouth(float dt)
    {
        switch (mouthState)
        {
            case 1:
                mouthT += dt;
                mouth01 = Smooth(mouthT / Mathf.Max(0.01f, mouthOpenTime));
                if (mouthT >= mouthOpenTime) { Fire(); mouthState = 2; mouthT = 0f; mouth01 = 1f; }
                break;
            case 2:
                mouthT += dt;
                mouth01 = 1f;
                if (mouthT >= mouthHoldTime) { mouthState = 3; mouthT = 0f; }
                break;
            case 3:
                mouthT += dt;
                mouth01 = 1f - Smooth(mouthT / Mathf.Max(0.01f, mouthCloseTime));
                if (mouthT >= mouthCloseTime) { mouthState = 0; mouth01 = 0f; }
                break;
        }
        ApplyMouth(mouth01);
    }

    static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

    void ApplyMouth(float open)
    {
        if (useMouthShapeKey && skinned != null && mouthIndex >= 0)
        {
            skinned.SetBlendShapeWeight(mouthIndex, open * mouthOpenWeight);
            return;
        }

        if (open > 0f && !warnedNoShape)
        {
            warnedNoShape = true;
            Debug.LogWarning("MrPEnemy: the MrP model has no shape keys (blend shapes), so the mouth cannot open. In Blender's FBX export untick Geometry > Apply Modifiers (it drops shape keys), export again and let Unity re-import it.");
        }
        if (modelTop != null)
            modelTop.localScale = Vector3.Scale(modelBaseScale, new Vector3(1f + 0.12f * open, 1f - 0.18f * open, 1f + 0.12f * open));
    }

    void Fire()
    {
        var hp = PlayerHealth.Instance;
        if (hp == null || hp.IsDead) return;

        Vector3 mouth = MouthWorld;
        Vector3 target = hp.TargetPoint;
        var pcc = hp.GetComponent<CharacterController>();
        if (pcc != null && aimLead > 0f && bulletSpeed > 0.1f)
        {
            float travel = Vector3.Distance(mouth, target) / bulletSpeed;
            target += pcc.velocity * (travel * aimLead);
        }

        Vector3 dir = (target - mouth).normalized;
        if (bulletSpread > 0f)
        {
            Vector3 perpendicular = Vector3.Cross(dir, Vector3.up);
            if (perpendicular.sqrMagnitude < 1e-4f) perpendicular = Vector3.right;
            Vector3 tilted = Quaternion.AngleAxis(Random.Range(0f, bulletSpread), perpendicular.normalized) * dir;
            dir = (Quaternion.AngleAxis(Random.Range(0f, 360f), dir) * tilted).normalized;
        }

        Vector3 muzzle = mouth + dir * 0.3f;
        EnemyBullet.Spawn(bulletPrefab, muzzle, dir, bulletSpeed, bulletRange, bulletSize, flipBullet);
        HouseAudio.PlayEnemyShot(muzzle);
    }

    public override int ScoreValue => 5;

    protected override void OnHitPlayer() { HouseAudio.PlayEnemyContact(null); }
}
