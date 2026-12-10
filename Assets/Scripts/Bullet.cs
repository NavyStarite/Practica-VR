using System;
using UnityEngine;

public class Bullet : MonoBehaviour
{
    const float MaxStep = 0.05f;

    float speed, damage, remaining, push;
    Vector3 direction;
    Vector3 position;
    Vector3 visualOffset;
    float blendDistance = 5f, travelled;
    public float radius = 0.06f;

    public void Init(Vector3 start, Vector3 dir, Vector3 visualStart, float speed, float damage, float range, float push = 0f, float blendDistance = 5f)
    {
        direction = dir.normalized;
        position = start;
        visualOffset = visualStart - start;

        visualOffset -= direction * Vector3.Dot(visualOffset, direction);
        this.blendDistance = Mathf.Max(0.5f, blendDistance);
        this.speed = speed;
        this.damage = damage;
        remaining = range;
        this.push = push;
        ApplyVisual();
    }

    void ApplyVisual()
    {
        float k = 1f - Mathf.Clamp01(travelled / blendDistance);
        transform.position = position + visualOffset * (k * k);
    }

    void Update()
    {
        float step = speed * Mathf.Min(Time.deltaTime, MaxStep);
        if (step <= 0f) return;
        Vector3 start = position;

        EnemyBase enemy = EnemyBase.FirstHit(start, direction, step, radius, out float enemyDistance);

        float solidDistance = float.MaxValue;
        Vector3 solidPoint = start;
        IDamageable solidTarget = null;
        Rigidbody solidBody = null;

        var hits = Physics.SphereCastAll(start, radius, direction, step, ~0, QueryTriggerInteraction.Ignore);
        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (var hit in hits)
        {
            var col = hit.collider;
            if (col.GetComponentInParent<PlayerHealth>() != null) continue;
            if (col.GetComponentInParent<Bullet>() != null) continue;
            if (col.GetComponentInParent<EnemyBase>() != null) continue;

            solidDistance = hit.distance;
            solidPoint = hit.distance > 0f ? hit.point : start;
            solidTarget = col.GetComponentInParent<IDamageable>();
            solidBody = col.attachedRigidbody;
            break;
        }

        if (enemy != null && enemyDistance <= solidDistance)
        {
            Vector3 point = start + direction * enemyDistance;
            enemy.TakeDamage(damage, point);
            var enemyBody = enemy.GetComponent<Rigidbody>();
            if (enemyBody != null && !enemyBody.isKinematic) enemyBody.AddForceAtPosition(direction * push * 0.5f, point, ForceMode.Impulse);
            HouseAudio.PlayHit(point);
            Destroy(gameObject);
            return;
        }

        if (solidDistance < float.MaxValue)
        {
            if (solidTarget != null)
            {
                solidTarget.TakeDamage(damage, solidPoint);
                HouseAudio.PlayHit(solidPoint);
            }

            if (solidBody != null && !solidBody.isKinematic && push > 0f)
            {
                solidBody.AddForceAtPosition(direction * push, solidPoint, ForceMode.Impulse);
                solidBody.AddTorque(UnityEngine.Random.insideUnitSphere * push * 0.5f, ForceMode.Impulse);
                HouseAudio.PlayHit(solidPoint);
            }
            Destroy(gameObject);
            return;
        }

        position += direction * step;
        travelled += step;
        remaining -= step;
        ApplyVisual();
        if (remaining <= 0f) Destroy(gameObject);
    }
}
