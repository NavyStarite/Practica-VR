using System.Collections.Generic;
using UnityEngine;

public class EnemyBullet : MonoBehaviour
{
    public float radius = 0.12f;
    public float hitPadding = 0.1f;

    float speed, remaining;
    Vector3 direction;

    struct Prepared { public Quaternion relativeRotation; public Vector3 scale; }
    static readonly Dictionary<GameObject, Prepared> prepared = new Dictionary<GameObject, Prepared>();

    public static EnemyBullet Spawn(GameObject prefab, Vector3 position, Vector3 direction, float speed, float range, float length = 0.4f, bool flipHead = false)
    {
        if (prefab == null || direction.sqrMagnitude < 1e-6f) return null;
        direction.Normalize();
        Prepared p = Prepare(prefab, length, flipHead);

        var go = Instantiate(prefab);
        go.transform.SetParent(null, true);
        go.name = "Enemy Bullet";
        go.transform.position = position;
        go.transform.rotation = Quaternion.LookRotation(direction, Vector3.up) * p.relativeRotation;
        go.transform.localScale = p.scale;
        foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
        foreach (var rb in go.GetComponentsInChildren<Rigidbody>()) Destroy(rb);
        foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        go.SetActive(true);

        var bullet = go.AddComponent<EnemyBullet>();
        bullet.direction = direction;
        bullet.speed = speed;
        bullet.remaining = range;
        return bullet;
    }

    static Prepared Prepare(GameObject prefab, float length, bool flipHead)
    {
        if (prepared.TryGetValue(prefab, out Prepared known) && prefab != null) return known;

        var result = new Prepared { relativeRotation = Quaternion.identity, scale = prefab.transform.localScale };
        var mf = prefab.GetComponent<MeshFilter>();
        if (mf != null && mf.sharedMesh != null)
        {
            Mesh mesh = mf.sharedMesh;
            if (!ModelDirection.BulletHead(prefab.transform, mesh, out Vector3 headDir)) headDir = Vector3.forward;
            if (flipHead) headDir = -headDir;
            result.relativeRotation = Quaternion.Inverse(Quaternion.LookRotation(headDir, Vector3.up)) * prefab.transform.rotation;
            float longest = ModelDirection.LongestSide(prefab.transform, mesh);
            float factor = longest > 0.0001f ? length / longest : 1f;
            result.scale = prefab.transform.localScale * factor;
        }
        prepared[prefab] = result;
        return result;
    }

    void Update()
    {
        float step = speed * Time.deltaTime;
        if (step <= 0f) return;
        Vector3 start = transform.position;

        var hp = PlayerHealth.Instance;
        float playerDistance = float.MaxValue;
        if (hp != null && !hp.IsDead)
        {
            Vector3 feet = hp.Feet;

            TestBody(start, step, feet + Vector3.up * 0.45f, 0.42f, ref playerDistance);
            TestBody(start, step, feet + Vector3.up * 1.0f, 0.5f, ref playerDistance);
            TestBody(start, step, feet + Vector3.up * 1.6f, 0.34f, ref playerDistance);
        }

        float solidDistance = float.MaxValue;
        var hits = Physics.SphereCastAll(start, radius, direction, step, ~0, QueryTriggerInteraction.Ignore);
        foreach (var hit in hits)
        {
            var col = hit.collider;
            if (col == null) continue;
            if (col.GetComponentInParent<PlayerHealth>() != null) continue;
            if (col.GetComponentInParent<EnemyBase>() != null) continue;
            if (col.GetComponentInParent<EnemyBullet>() != null) continue;
            if (col.GetComponentInParent<Bullet>() != null) continue;
            if (hit.distance < solidDistance) solidDistance = hit.distance;
        }

        if (playerDistance <= solidDistance && playerDistance < float.MaxValue)
        {
            if (hp.TakeHit(start + direction * playerDistance)) HouseAudio.PlayEnemyContact(null);
            Destroy(gameObject);
            return;
        }
        if (solidDistance < float.MaxValue)
        {
            Destroy(gameObject);
            return;
        }

        transform.position += direction * step;
        remaining -= step;
        if (remaining <= 0f) Destroy(gameObject);
    }

    void TestBody(Vector3 start, float step, Vector3 centre, float bodyRadius, ref float best)
    {
        if (SegmentSphere(start, direction, step, centre, bodyRadius + radius + hitPadding, out float d) && d < best) best = d;
    }

    static bool SegmentSphere(Vector3 start, Vector3 dir, float length, Vector3 centre, float sphereRadius, out float distance)
    {
        distance = 0f;
        Vector3 m = start - centre;
        float c = Vector3.Dot(m, m) - sphereRadius * sphereRadius;
        if (c <= 0f) return true;
        float b = Vector3.Dot(m, dir);
        if (b > 0f) return false;
        float disc = b * b - c;
        if (disc < 0f) return false;
        float d = -b - Mathf.Sqrt(disc);
        if (d > length) return false;
        distance = Mathf.Max(0f, d);
        return true;
    }
}
