using UnityEngine;
using UnityEngine.SceneManagement;

public class PlayerHealth : MonoBehaviour, IDamageable
{
    public static PlayerHealth Instance { get; private set; }

    public int maxHits = 3;
    public float hitInvulnerability = 0.75f;

    [Header("Kill zone (under the house / below the ground)")]
    public float killMargin = 20f;
    public bool useAbsoluteKillY = false;
    public float absoluteKillY = -5f;
    public float fallbackKillDepth = 5f;

    public float KillY { get; private set; } = float.NegativeInfinity;
    bool killYReady;
    float startFeetY;

    public int HitsTaken { get; private set; }
    public int HitsLeft => Mathf.Max(0, maxHits - HitsTaken);
    public bool IsDead { get; private set; }

    public float LastHitTime { get; private set; } = -100f;

    public Vector3 TargetPoint => Feet + Vector3.up * 1.0f;

    public Vector3 Feet
    {
        get
        {
            var cc = GetComponent<CharacterController>();
            if (cc == null) return transform.position;
            Vector3 p = transform.TransformPoint(cc.center);
            p.y -= cc.height * 0.5f * Mathf.Abs(transform.lossyScale.y);
            return p;
        }
    }

    bool retrying;

    void Awake()
    {
        Instance = this;
        GameScore.ResetRun();
        HitsTaken = 0;
        Time.timeScale = 1f;
        AudioListener.pause = false;
    }

    void Start()
    {
        startFeetY = Feet.y;
        ComputeKillY();
    }

    void Update()
    {
        if (IsDead) return;
        if (!killYReady) ComputeKillY();
        if (Feet.y < KillY) Kill();
    }

    void ComputeKillY()
    {
        if (useAbsoluteKillY) { KillY = absoluteKillY; killYReady = true; return; }

        var grass = GameObject.Find("Grass");
        if (grass != null)
        {
            Bounds b;
            bool found = false;
            var col = grass.GetComponentInChildren<Collider>();
            if (col != null) { b = col.bounds; found = true; }
            else
            {
                var r = grass.GetComponentInChildren<Renderer>();
                b = r != null ? r.bounds : new Bounds();
                found = r != null;
            }
            if (found)
            {
                KillY = b.max.y - Mathf.Max(0.1f, killMargin);
                killYReady = true;
                return;
            }
        }

        if (Physics.Raycast(Feet + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 100f, ~0, QueryTriggerInteraction.Ignore))
            KillY = hit.point.y - Mathf.Max(0.1f, killMargin);
        else
            KillY = startFeetY - fallbackKillDepth;
        killYReady = Time.timeSinceLevelLoad > 1f;
    }

    public void Kill()
    {
        if (IsDead) return;
        HitsTaken = maxHits;
        LastHitTime = Time.unscaledTime;
        Die();
    }

    public bool TakeHit(Vector3 from)
    {
        if (IsDead) return false;
        if (Time.unscaledTime < LastHitTime + hitInvulnerability) return false;

        HitsTaken++;
        LastHitTime = Time.unscaledTime;
        if (HitsTaken >= maxHits) Die();
        return true;
    }

    public void TakeDamage(float amount, Vector3 hitPoint)
    {
        if (amount > 0f) TakeHit(hitPoint);
    }

    public void Heal(int hits = 1)
    {
        if (IsDead) return;
        HitsTaken = Mathf.Max(0, HitsTaken - hits);
    }

    void Die()
    {
        IsDead = true;
        GameScore.Save();

        foreach (var behaviour in GetComponentsInChildren<MonoBehaviour>())
        {
            if (behaviour == this) continue;
            if (KeepRunningWhenDead(behaviour)) continue;
            behaviour.enabled = false;
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Time.timeScale = 0f;

        if (HouseAudio.Instance != null) HouseAudio.Instance.PlayDeath();
    }

    static bool KeepRunningWhenDead(MonoBehaviour b)
    {
        if (b is VRPlayerRig || b is VRHands) return true;
        var pr = VRPlayerRig.Instance;
        return pr != null && pr.rig != null && b.transform.IsChildOf(pr.rig);
    }

    public void Retry()
    {
        if (retrying) return;
        retrying = true;
        Time.timeScale = 1f;
        AudioListener.pause = false;

        var scene = SceneManager.GetActiveScene();
#if UNITY_EDITOR
        if (scene.buildIndex < 0)
        {
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path, new LoadSceneParameters(LoadSceneMode.Single));
            return;
        }
#endif
        SceneManager.LoadScene(scene.buildIndex);
    }
}
