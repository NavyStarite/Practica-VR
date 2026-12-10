using System.Collections.Generic;
using UnityEngine;

public class MeleeController : MonoBehaviour
{
    [Header("Prefab (made by Tools > House > Set Up Scene)")]
    public GameObject batPrefab;

    [Header("Bat in view")]
    public float batLength = 0.95f;
    public Vector3 gripPosition = new Vector3(0.32f, -0.34f, 0.42f);
    [Range(0f, 0.4f)] public float gripFraction = 0.12f;
    public Vector3 restDirection = new Vector3(-0.15f, 0.65f, 0.75f);
    public Vector3 windUpDirection = new Vector3(0.40f, 0.90f, -0.10f);
    public Vector3 strikeDirection = new Vector3(-0.60f, -0.15f, 0.80f);
    public bool flipBat;

    [Header("VR (real swing, in the right hand)")]
    public Vector3 vrBatEuler = new Vector3(45f, 0f, 0f);
    public Vector3 vrGripOffset = Vector3.zero;
    public float vrMinSwingSpeed = 2.5f;
    public float vrFullSpeed = 6f;
    public float vrHitRadius = 0.18f;

    [Header("Switching weapons")]
    public bool startWithBat;

    [Header("Swing")]
    public float windUpSeconds = 0.09f;
    public float strikeSeconds = 0.10f;
    public float recoverSeconds = 0.28f;

    [Header("Hit")]
    public float reach = 2.2f;
    public float hitRadius = 0.45f;
    public float damage = 25f;
    public float launchSpeed = 14f;
    [Range(0f, 1f)] public float launchUp = 0.35f;
    public int maxHitSounds = 3;

    enum Phase { Idle, WindUp, Strike, Recover }

    GunController gun;
    ObjectHolder holder;
    Transform batPivot;
    bool batEquipped;
    Phase phase = Phase.Idle;
    float phaseTime;
    bool hitDone;
    float draw = 1f;
    GUIStyle hintStyle;

    public bool IsBatEquipped => batEquipped;

    void Start()
    {
        holder = GetComponent<ObjectHolder>();
        gun = GetComponent<GunController>();
        batPrefab = HousePrefabs.Get("CatBat", batPrefab);
        BuildBat();
        Equip(startWithBat);
    }

    void BuildBat()
    {
        if (batPrefab == null) { Debug.LogWarning("MeleeController: no Cat Bat model assigned, so there is no bat. Run Tools > House > Set Up Scene."); return; }
        var mf = batPrefab.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) { Debug.LogWarning("MeleeController: the CatBat prefab has no mesh."); return; }
        Mesh mesh = mf.sharedMesh;

        Vector3 head, ears, gripLocal;
        if (!ModelDirection.Bat(batPrefab.transform, batPrefab.GetComponent<Renderer>(), mesh, "ear", gripFraction, out head, out ears, out gripLocal))
        {
            head = Vector3.up;
            ears = Vector3.right;
            gripLocal = mesh.bounds.center;
        }
        if (flipBat) head = -head;

        Vector3 y = head.normalized;
        Vector3 x = ears - Vector3.Dot(ears, y) * y;
        if (x.sqrMagnitude < 1e-6f) x = Vector3.Cross(y, Vector3.forward);
        if (x.sqrMagnitude < 1e-6f) x = Vector3.Cross(y, Vector3.right);
        x.Normalize();
        Vector3 z = Vector3.Cross(x, y);
        Quaternion frame = Quaternion.LookRotation(z, y);

        Quaternion rest = batPrefab.transform.rotation;
        Quaternion relative = Quaternion.Inverse(frame) * rest;

        float longest = ModelDirection.LongestSide(batPrefab.transform, mesh);
        float factor = longest > 0.0001f ? batLength / longest : 1f;
        Vector3 scale = batPrefab.transform.localScale * factor;

        var pivotObject = new GameObject("BatPivot");
        batPivot = pivotObject.transform;
        batPivot.SetParent(transform, false);
        batPivot.localPosition = gripPosition;

        var bat = Instantiate(batPrefab);
        bat.transform.SetParent(null, true);
        bat.name = "Cat Bat (in hand)";
        bat.transform.SetParent(batPivot, false);
        bat.transform.localRotation = relative;
        bat.transform.localScale = scale;
        bat.transform.localPosition = -(relative * Vector3.Scale(gripLocal, scale));
        bat.SetActive(true);

        foreach (var c in bat.GetComponentsInChildren<Collider>()) Destroy(c);
        foreach (var rb in bat.GetComponentsInChildren<Rigidbody>()) Destroy(rb);
        foreach (var r in bat.GetComponentsInChildren<Renderer>())
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    public void Equip(bool bat)
    {
        if (gun == null) gun = GetComponent<GunController>();
        if (batPivot == null) bat = false;

        batEquipped = bat;
        phase = Phase.Idle;
        phaseTime = 0f;
        hitDone = false;
        draw = bat ? 0f : 1f;

        if (batPivot != null) batPivot.gameObject.SetActive(bat);
        if (gun != null) gun.SetEquipped(!bat);
        if (bat) ApplyPose(restDirection, gripPosition);
    }

    void Update()
    {
        if (batPivot == null) return;

        var health = PlayerHealth.Instance;
        bool dead = health != null && health.IsDead;
        bool carrying = holder != null && (holder.IsHolding || holder.ChangedThisFrame);
        bool canAct = !dead && !carrying && HouseInput.GameplayActive;

        if (canAct && phase == Phase.Idle)
        {
            if (HouseInput.GunKeyPressed()) { if (batEquipped) Equip(false); }
            else if (HouseInput.BatKeyPressed()) { if (!batEquipped) Equip(true); }
            else if (HouseInput.SwitchWeaponPressed()) Equip(!batEquipped);
        }

        if (!batEquipped) return;

        if (VRMode.Active && VRHands.Instance != null && VRHands.Instance.RightIsTracked) return;

        if (draw < 1f) draw = Mathf.MoveTowards(draw, 1f, Time.deltaTime / 0.18f);

        if (phase == Phase.Idle)
        {
            if (canAct && HouseInput.ClickHeld()) StartSwing();
            else ApplyPose(restDirection, gripPosition);
        }
        if (phase != Phase.Idle) UpdateSwing();
    }

    void StartSwing()
    {
        phase = Phase.WindUp;
        phaseTime = 0f;
        hitDone = false;
        HouseAudio.PlayMeow(transform.position + transform.forward * 0.5f);
    }

    void UpdateSwing()
    {
        phaseTime += Time.deltaTime;

        Vector3 windPos = gripPosition + new Vector3(0.12f, 0.10f, -0.10f);
        Vector3 strikePos = gripPosition + new Vector3(-0.22f, -0.06f, 0.16f);

        switch (phase)
        {
            case Phase.WindUp:
            {
                float k = Mathf.Clamp01(phaseTime / Mathf.Max(0.01f, windUpSeconds));
                k = 1f - (1f - k) * (1f - k);
                Blend(restDirection, gripPosition, windUpDirection, windPos, k);
                if (phaseTime >= windUpSeconds) { phase = Phase.Strike; phaseTime = 0f; }
                break;
            }
            case Phase.Strike:
            {
                float k = Mathf.Clamp01(phaseTime / Mathf.Max(0.01f, strikeSeconds));
                Blend(windUpDirection, windPos, strikeDirection, strikePos, k * k);
                if (!hitDone && k >= 0.5f) { hitDone = true; DoHit(); }
                if (phaseTime >= strikeSeconds)
                {
                    if (!hitDone) { hitDone = true; DoHit(); }
                    phase = Phase.Recover;
                    phaseTime = 0f;
                }
                break;
            }
            case Phase.Recover:
            {
                float k = Mathf.Clamp01(phaseTime / Mathf.Max(0.01f, recoverSeconds));
                k = k * k * (3f - 2f * k);
                Blend(strikeDirection, strikePos, restDirection, gripPosition, k);
                if (phaseTime >= recoverSeconds) phase = Phase.Idle;
                break;
            }
        }
    }

    void Blend(Vector3 fromDir, Vector3 fromPos, Vector3 toDir, Vector3 toPos, float k)
    {
        Quaternion a = Quaternion.FromToRotation(Vector3.up, fromDir.normalized);
        Quaternion b = Quaternion.FromToRotation(Vector3.up, toDir.normalized);
        batPivot.localRotation = Quaternion.Slerp(a, b, k);
        batPivot.localPosition = Vector3.Lerp(fromPos, toPos, k) + Vector3.down * (0.35f * (1f - draw));
    }

    void ApplyPose(Vector3 direction, Vector3 position)
    {
        if (batPivot == null) return;
        batPivot.localRotation = Quaternion.FromToRotation(Vector3.up, direction.normalized);
        batPivot.localPosition = position + Vector3.down * (0.35f * (1f - draw));
    }

    Vector3 vrLastLocal;
    bool vrHaveLast, vrSwinging;
    float vrSpeed, vrNextMeow;
    readonly HashSet<EnemyBase> vrHitEnemies = new HashSet<EnemyBase>();

    public void UpdateVRPose(Transform hand, bool tracked)
    {
        if (batPivot == null || !batEquipped || hand == null || !tracked) { vrHaveLast = false; vrSwinging = false; return; }
        var rigRef = VRPlayerRig.Instance;
        if (rigRef == null || rigRef.rig == null) return;

        batPivot.SetPositionAndRotation(hand.position + hand.rotation * vrGripOffset, hand.rotation * Quaternion.Euler(vrBatEuler));

        Vector3 headWorld = batPivot.position + batPivot.up * batLength;
        Vector3 local = rigRef.rig.InverseTransformPoint(headWorld);
        if (vrHaveLast && Time.deltaTime > 0.0001f)
        {
            float speed = (local - vrLastLocal).magnitude / Time.deltaTime;
            vrSpeed = Mathf.Lerp(vrSpeed, speed, 0.5f);

            var health = PlayerHealth.Instance;
            bool dead = health != null && health.IsDead;
            bool carrying = holder != null && (holder.IsHolding || holder.ChangedThisFrame);
            bool canAct = !dead && !carrying && HouseInput.GameplayActive;

            if (canAct && vrSpeed >= vrMinSwingSpeed)
            {
                if (!vrSwinging)
                {
                    vrSwinging = true;
                    vrHitEnemies.Clear();
                    if (Time.time >= vrNextMeow) { HouseAudio.PlayMeow(headWorld); vrNextMeow = Time.time + 0.4f; }
                }
                VRHitSweep(rigRef.rig.TransformPoint(vrLastLocal), headWorld, hand.position, vrSpeed);
            }
            else if (vrSpeed < vrMinSwingSpeed * 0.6f) vrSwinging = false;
        }
        vrLastLocal = local;
        vrHaveLast = true;
    }

    void VRHitSweep(Vector3 from, Vector3 to, Vector3 handPos, float speed)
    {
        Vector3 move = to - from;
        float dist = move.magnitude;
        if (dist < 0.002f) return;
        Vector3 dir = move / dist;
        float power = Mathf.Clamp(speed / Mathf.Max(0.1f, vrFullSpeed), 0.6f, 1.6f);
        int sounds = 0;
        bool hitSomething = false;

        foreach (var enemy in new List<EnemyBase>(EnemyBase.All))
        {
            if (enemy == null || enemy.IsDead || vrHitEnemies.Contains(enemy)) continue;
            if (!enemy.SegmentHit(from, dir, dist, vrHitRadius, out float d)) continue;
            Vector3 point = from + dir * d;
            if (Blocked(handPos, point)) continue;

            vrHitEnemies.Add(enemy);
            Vector3 away = enemy.HitCenter - handPos;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) { away = dir; away.y = 0f; }
            Vector3 launch = (away.normalized + Vector3.up * launchUp).normalized;

            if (damage > 0f) enemy.TakeDamage(damage * Mathf.Clamp(power, 0.8f, 1.25f), point);
            if (sounds++ < maxHitSounds) HouseAudio.PlayHit(point);
            if (!enemy.IsDead) enemy.Knockback(launch, launchSpeed * power);
            hitSomething = true;
        }

        var moved = new HashSet<Rigidbody>();
        var hits = Physics.SphereCastAll(from, vrHitRadius, dir, dist, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (var hit in hits)
        {
            var col = hit.collider;
            if (col.GetComponentInParent<PlayerHealth>() != null) continue;
            if (col.GetComponentInParent<EnemyBase>() != null) continue;
            if (col.GetComponentInParent<Bullet>() != null) continue;

            Vector3 point = hit.distance > 0f ? hit.point : from;

            var target = col.GetComponentInParent<IDamageable>();
            if (target != null && damage > 0f)
            {
                target.TakeDamage(damage * Mathf.Clamp(power, 0.8f, 1.25f), point);
                if (sounds++ < maxHitSounds) HouseAudio.PlayHit(point);
                hitSomething = true;
            }

            var body = col.attachedRigidbody;
            if (body != null && !body.isKinematic)
            {
                if (!moved.Add(body)) continue;
                Vector3 away = body.worldCenterOfMass - handPos;
                away.y = 0f;
                if (away.sqrMagnitude < 0.01f) { away = dir; away.y = 0f; }
                Vector3 launch = (away.normalized + Vector3.up * launchUp).normalized;
                float launchV = launchSpeed * power / (1f + body.mass * 0.5f);
                body.AddForce(launch * launchV, ForceMode.VelocityChange);
                body.AddTorque(Random.insideUnitSphere * launchV * 0.3f, ForceMode.VelocityChange);
                if (sounds++ < maxHitSounds) HouseAudio.PlayHit(point);
                hitSomething = true;
                continue;
            }
            break;
        }

        if (hitSomething && VRHands.Instance != null) VRHands.Instance.Pulse(true, 0.9f, 0.12f);
    }

    static readonly float[] FanYaw = { 0f, -30f, 30f };
    static readonly float[] FanPitch = { 0f, -15f, 15f };

    void DoHit()
    {
        Vector3 origin = transform.position;
        Vector3 forward = transform.forward;
        int sounds = 0;

        foreach (var enemy in new List<EnemyBase>(EnemyBase.All))
        {
            if (enemy == null || enemy.IsDead) continue;
            if (!EnemyInSwing(enemy, origin, out Vector3 point)) continue;
            if (Blocked(origin, enemy.HitCenter)) continue;

            Vector3 away = enemy.HitCenter - origin;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) { away = forward; away.y = 0f; }
            Vector3 launch = (away.normalized + Vector3.up * launchUp).normalized;

            if (damage > 0f) enemy.TakeDamage(damage, point);
            if (sounds++ < maxHitSounds) HouseAudio.PlayHit(point);
            if (!enemy.IsDead) enemy.Knockback(launch, launchSpeed);
        }

        var moved = new HashSet<Rigidbody>();
        var hits = Physics.SphereCastAll(origin, hitRadius * 0.8f, forward, reach, ~0, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (var hit in hits)
        {
            var col = hit.collider;
            if (col.GetComponentInParent<PlayerHealth>() != null) continue;
            if (col.GetComponentInParent<EnemyBase>() != null) continue;
            if (col.GetComponentInParent<Bullet>() != null) continue;

            Vector3 point = hit.distance > 0f ? hit.point : origin + forward * 0.5f;

            var target = col.GetComponentInParent<IDamageable>();
            if (target != null && damage > 0f)
            {
                target.TakeDamage(damage, point);
                if (sounds++ < maxHitSounds) HouseAudio.PlayHit(point);
            }

            var body = col.attachedRigidbody;
            if (body != null && !body.isKinematic)
            {
                if (!moved.Add(body)) continue;

                Vector3 away = body.worldCenterOfMass - origin;
                away.y = 0f;
                if (away.sqrMagnitude < 0.01f) { away = forward; away.y = 0f; }
                Vector3 launch = (away.normalized + Vector3.up * launchUp).normalized;

                float speed = launchSpeed / (1f + body.mass * 0.5f);
                body.AddForce(launch * speed, ForceMode.VelocityChange);
                body.AddTorque(Random.insideUnitSphere * speed * 0.3f, ForceMode.VelocityChange);
                if (sounds++ < maxHitSounds) HouseAudio.PlayHit(point);
                continue;
            }

            break;
        }
    }

    bool EnemyInSwing(EnemyBase enemy, Vector3 origin, out Vector3 point)
    {
        point = enemy.HitCenter;
        Quaternion look = transform.rotation;
        foreach (float yaw in FanYaw)
            foreach (float pitch in FanPitch)
            {
                Vector3 dir = look * (Quaternion.Euler(pitch, yaw, 0f) * Vector3.forward);
                if (enemy.SegmentHit(origin, dir, reach, hitRadius, out float distance))
                {
                    point = origin + dir * distance;
                    return true;
                }
            }
        return false;
    }

    static bool Blocked(Vector3 from, Vector3 to)
    {
        Vector3 d = to - from;
        float distance = d.magnitude;
        if (distance < 0.5f) return false;
        var hits = Physics.RaycastAll(from, d / distance, distance, ~0, QueryTriggerInteraction.Ignore);
        foreach (var h in hits)
        {
            var c = h.collider;
            if (c.GetComponentInParent<PlayerHealth>() != null) continue;
            if (c.GetComponentInParent<EnemyBase>() != null) continue;
            if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) continue;
            if (h.distance < distance - 0.25f) return true;
        }
        return false;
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
        if (batPivot == null || !HouseInput.GameplayActive) return;
        if (hintStyle == null)
        {
            hintStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleRight, fontSize = 16, fontStyle = FontStyle.Bold };
            hintStyle.normal.textColor = Color.white;
        }
        GUI.Label(new Rect(UiScale.Width - 320f, UiScale.Height - 44f, 300f, 30f),
            (batEquipped ? "CAT BAT" : "GUN") + "   [Q] switch", hintStyle);
    }
}
