using System.Collections.Generic;
using UnityEngine;

public abstract class EnemyBase : MonoBehaviour, IDamageable
{

    public static readonly List<EnemyBase> All = new List<EnemyBase>();

    [Header("Stats")]
    public float maxHealth = 50f;
    public float contactRange = 1f;
    public float damageCooldown = 1f;

    [Header("Size")]
    public float targetHeight = 1.6f;

    [Header("Being shot")]
    [Range(0.3f, 1.5f)] public float hitBoxScale = 0.85f;

    [Header("Facing")]
    public string frontMaterial = "";

    [Header("Death")]
    public float deathShrinkSeconds = 0.5f;

    [Header("Knockback (Cat Bat)")]
    public float knockDrag = 3f;

    protected Renderer rend;
    protected float health;
    protected bool dead;
    Vector3 frontDirection;
    bool hasFront;
    Quaternion restRotation;
    float nextDamageTime;
    Vector3 knockVelocity;

    public bool IsDead => dead;

    public virtual int ScoreValue => 1;
    protected Vector3 Center => rend != null ? rend.bounds.center : transform.position;

    public Vector3 HitCenter => Center;

    public bool IsKnockedBack => knockVelocity.sqrMagnitude > 4f;

    protected virtual void Awake()
    {
        rend = GetComponent<Renderer>();
        if (rend == null) rend = GetComponentInChildren<Renderer>();
        health = maxHealth;

        if (rend != null && BoundsNow().size.y > 0.01f)
            transform.localScale *= targetHeight / BoundsNow().size.y;

        restRotation = transform.rotation;
        hasFront = ModelDirection.Front(rend != null ? rend.transform : transform, frontMaterial, out frontDirection);
    }

    protected Bounds BoundsNow()
    {
        var sk = rend as SkinnedMeshRenderer;
        if (sk == null || sk.sharedMesh == null) return rend.bounds;
        Bounds b = sk.sharedMesh.bounds;
        Matrix4x4 m = rend.transform.localToWorldMatrix;
        Vector3 c = b.center, e = b.extents;
        Bounds result = new Bounds(m.MultiplyPoint3x4(c), Vector3.zero);
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
            result.Encapsulate(m.MultiplyPoint3x4(corner));
        }
        return result;
    }

    protected virtual void OnEnable()  { if (!All.Contains(this)) All.Add(this); }
    protected virtual void OnDisable() { All.Remove(this); }

    protected virtual void Update()
    {
        if (dead) return;

        if (knockVelocity.sqrMagnitude > 0.0004f)
        {
            transform.position += knockVelocity * Time.deltaTime;
            knockVelocity *= Mathf.Exp(-knockDrag * Time.deltaTime);
        }
        else knockVelocity = Vector3.zero;

        var hp = PlayerHealth.Instance;
        if (hp != null && !hp.IsDead && Time.time >= nextDamageTime &&
            Vector3.Distance(Center, hp.TargetPoint) <= contactRange)
        {
            if (hp.TakeHit(Center))
            {
                nextDamageTime = Time.time + damageCooldown;
                OnHitPlayer();
            }
        }
    }

    protected virtual void OnHitPlayer() { HouseAudio.PlayEnemyContact(null); }

    protected void FaceTowards(Vector3 horizontalDirection)
    {
        if (!hasFront) return;
        horizontalDirection.y = 0f;
        if (horizontalDirection.sqrMagnitude < 0.0001f) return;
        float yaw = Vector3.SignedAngle(frontDirection, horizontalDirection.normalized, Vector3.up);
        transform.rotation = Quaternion.AngleAxis(yaw, Vector3.up) * restRotation;
    }

    protected void TurnTowards(Vector3 horizontalDirection, float maxDegrees)
    {
        horizontalDirection.y = 0f;
        if (horizontalDirection.sqrMagnitude < 0.0001f) return;
        Quaternion target;
        if (hasFront)
        {
            float yaw = Vector3.SignedAngle(frontDirection, horizontalDirection.normalized, Vector3.up);
            target = Quaternion.AngleAxis(yaw, Vector3.up) * restRotation;
        }
        else target = Quaternion.LookRotation(horizontalDirection.normalized, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, target, maxDegrees);
    }

    protected Vector3 FrontNow
    {
        get
        {
            Vector3 f = hasFront ? (transform.rotation * Quaternion.Inverse(restRotation)) * frontDirection : transform.forward;
            f.y = 0f;
            return f.sqrMagnitude > 1e-6f ? f.normalized : Vector3.forward;
        }
    }

    public virtual void Knockback(Vector3 direction, float speed)
    {
        if (dead || direction.sqrMagnitude < 1e-6f) return;
        direction.Normalize();

        var body = GetComponent<Rigidbody>();
        if (body != null && !body.isKinematic)
        {
            body.AddForce(direction * speed, ForceMode.VelocityChange);
            body.AddTorque(Random.insideUnitSphere * speed * 0.4f, ForceMode.VelocityChange);
        }
        else knockVelocity = direction * speed;
    }

    public virtual void TakeDamage(float amount, Vector3 hitPoint)
    {
        if (dead) return;
        health -= amount;
        if (health <= 0f) Die();
    }

    protected virtual void Die()
    {
        dead = true;
        All.Remove(this);
        GameScore.Add(ScoreValue);
        StartCoroutine(ShrinkRoutine(0f, deathShrinkSeconds, 0f));
    }

    public void BurnAway(float delay = 0f)
    {
        if (dead) return;
        dead = true;
        All.Remove(this);
        StartCoroutine(ShrinkRoutine(delay, 0.8f, 0.6f));
    }

    System.Collections.IEnumerator ShrinkRoutine(float delay, float seconds, float rise)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);
        var body = GetComponent<Rigidbody>();
        if (body != null) body.isKinematic = true;
        foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;

        Vector3 start = transform.localScale;
        seconds = Mathf.Max(0.05f, seconds);
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            float k = t / seconds;
            transform.localScale = start * (1f - k * k * (3f - 2f * k));
            if (rise > 0f) transform.position += Vector3.up * (rise * Time.deltaTime);
            yield return null;
        }
        Destroy(gameObject);
    }

    public virtual bool SegmentHit(Vector3 start, Vector3 direction, float length, float pad, out float distance)
    {
        distance = 0f;
        Bounds box;
        if (rend != null)
        {
            box = rend.bounds;
            box.extents *= hitBoxScale;
        }
        else
        {
            box = new Bounds(transform.position, Vector3.one * targetHeight * hitBoxScale);
        }
        box.Expand(pad * 2f);

        if (box.Contains(start)) return true;
        var ray = new Ray(start, direction);
        if (box.IntersectRay(ray, out float d) && d >= 0f && d <= length)
        {
            distance = d;
            return true;
        }
        return false;
    }

    protected static bool SegmentSphere(Vector3 start, Vector3 direction, float length, Vector3 centre, float radius, out float distance)
    {
        distance = 0f;
        Vector3 m = start - centre;
        float c = Vector3.Dot(m, m) - radius * radius;
        if (c <= 0f) return true;
        float b = Vector3.Dot(m, direction);
        if (b > 0f) return false;
        float disc = b * b - c;
        if (disc < 0f) return false;
        float d = -b - Mathf.Sqrt(disc);
        if (d > length) return false;
        distance = Mathf.Max(0f, d);
        return true;
    }

    public static EnemyBase FirstHit(Vector3 start, Vector3 direction, float length, float pad, out float distance)
    {
        EnemyBase best = null;
        distance = float.MaxValue;
        for (int i = All.Count - 1; i >= 0; i--)
        {
            var e = All[i];
            if (e == null) { All.RemoveAt(i); continue; }
            if (e.dead) continue;
            if (e.SegmentHit(start, direction, length, pad, out float d) && d < distance)
            {
                distance = d;
                best = e;
            }
        }
        if (best == null) distance = 0f;
        return best;
    }
}
