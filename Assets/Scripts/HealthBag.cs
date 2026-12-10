using UnityEngine;

public class HealthBag : MonoBehaviour
{
    [Header("Size")]
    public float targetHeight = 0.7f;

    [Header("Falling")]
    public float gravity = -20f;
    public float maxFallSpeed = 25f;

    [Header("Pick-up")]
    public int healAmount = 1;
    public float pickupRadius = 1.2f;
    public bool onlyWhenHurt = true;

    [Header("Look")]
    public float spinOnGround = 90f;
    public float spinInAir = 240f;
    public float bobHeight = 0.08f;
    public float bobSpeed = 2f;

    [Header("Light (shows it can be picked up)")]
    public bool glowLight = true;
    public Color pickupLightColor = new Color(1f, 0.55f, 0.1f, 1f);
    public float pickupLightIntensity = 5f;
    public float pickupLightRange = 6f;
    [Range(0f, 1f)] public float lightPulse = 0.25f;
    public float lightPulseSpeed = 3f;
    public bool dimWhenNotNeeded = true;
    [Range(0f, 1f)] public float dimFactor = 0.2f;

    [Header("Light on the bag itself")]
    public bool lightBag = true;
    public Color bagGlowColor = new Color(1f, 0.6f, 0.25f, 1f);
    public float bagGlowIntensity = 0.9f;

    [Header("Ring of light")]
    public bool ring = true;
    public Color ringColor = new Color(1f, 0.55f, 0.1f, 1f);
    public float ringRadius = 0.6f;
    public float ringWidth = 0.05f;
    [Range(0f, 0.5f)] public float ringBreath = 0.12f;
    public float ringBrightness = 2.5f;
    public Shader ringShader;

    [Header("Life")]
    public float lifetime = 120f;

    Renderer rend;
    Quaternion baseRotation;
    float bottomOffset;
    float groundY;
    float vy;
    bool landed;
    float yaw, age;
    bool leaving;
    float leaveT;
    Vector3 leaveStartScale, leaveStartPos;
    Light glow;
    Material[] bagMaterials;
    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
    LineRenderer ringCore, ringHalo;
    Material ringMaterial;
    float glowLevel = 1f;

    void Awake()
    {
        rend = GetComponent<Renderer>();
        if (rend == null) rend = GetComponentInChildren<Renderer>();
        if (rend != null && rend.bounds.size.y > 0.01f)
            transform.localScale *= targetHeight / rend.bounds.size.y;

        baseRotation = transform.rotation;
        bottomOffset = rend != null ? Mathf.Max(0f, transform.position.y - rend.bounds.min.y) : 0f;
        yaw = Random.value * 360f;

        if (lightBag) BuildBagGlow();
        if (glowLight) BuildLight();
        if (ring) BuildRing();
    }

    void BuildBagGlow()
    {
        if (rend == null) return;
        bagMaterials = rend.materials;
        foreach (var m in bagMaterials)
        {
            if (m == null) continue;
            Texture tex = null;
            if (m.HasProperty("_BaseMap")) tex = m.GetTexture("_BaseMap");
            if (tex == null && m.HasProperty("_MainTex")) tex = m.GetTexture("_MainTex");
            if (tex != null) m.SetTexture("_EmissionMap", tex);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetColor(EmissionId, bagGlowColor * bagGlowIntensity);
        }
    }

    void SetBagGlow(float k)
    {
        if (bagMaterials == null) return;
        foreach (var m in bagMaterials)
            if (m != null) m.SetColor(EmissionId, bagGlowColor * (bagGlowIntensity * k));
    }

    const int RingPoints = 48;

    void BuildRing()
    {
        Shader sh = ringShader;
        if (sh == null) sh = Shader.Find("House/ElectricArc");
        if (sh == null) sh = Shader.Find("Legacy Shaders/Particles/Additive");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        if (sh == null) { Debug.LogWarning("HealthBag: no shader for the ring of light. Run Tools > House > Set Up Scene again."); return; }

        ringMaterial = new Material(sh);
        if (ringMaterial.HasProperty("_Intensity")) ringMaterial.SetFloat("_Intensity", ringBrightness);

        ringHalo = MakeRing("RingHalo");
        ringCore = MakeRing("RingCore");
        PlaceRing(1f, 1f, 1f);
    }

    LineRenderer MakeRing(string ringName)
    {
        var go = new GameObject(ringName + " (" + name + ")");
        go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = false;
        lr.loop = true;
        lr.positionCount = RingPoints;
        lr.sharedMaterial = ringMaterial;
        lr.alignment = LineAlignment.TransformZ;
        lr.numCornerVertices = 2;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        lr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        return lr;
    }

    void PlaceRing(float level, float pulse, float size)
    {
        if (ringCore == null) return;

        Vector3 c = rend != null ? rend.bounds.center : transform.position;
        float breath = 1f + ringBreath * Mathf.Sin(age * lightPulseSpeed);
        float r = ringRadius * breath * size;

        foreach (var lr in new[] { ringHalo, ringCore })
        {
            lr.transform.position = c;
            for (int i = 0; i < RingPoints; i++)
            {
                float a = i / (float)RingPoints * Mathf.PI * 2f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f));
            }
        }

        float k = level * pulse;
        ringCore.widthMultiplier = ringWidth * size;
        ringHalo.widthMultiplier = ringWidth * 5f * size;
        SetRingColor(ringCore, Color.Lerp(ringColor, Color.white, 0.35f), Mathf.Clamp01(k));
        SetRingColor(ringHalo, ringColor, Mathf.Clamp01(k * 0.45f));
    }

    static void SetRingColor(LineRenderer lr, Color c, float alpha)
    {
        c.a = alpha;
        lr.startColor = c;
        lr.endColor = c;
    }

    void BuildLight()
    {
        var go = new GameObject("PickupLight");
        go.transform.SetParent(transform, false);

        go.transform.position = (rend != null ? rend.bounds.center : transform.position) + Vector3.up * (targetHeight * 0.9f);
        glow = go.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = pickupLightColor;
        glow.range = pickupLightRange;
        glow.intensity = pickupLightIntensity;
        glow.shadows = LightShadows.None;
    }

    void UpdateLight(float dt, float leaveFade)
    {
        if (glow == null && ringCore == null && bagMaterials == null) return;

        bool pickable = true;
        if (dimWhenNotNeeded && onlyWhenHurt)
        {
            var hp = PlayerHealth.Instance;
            pickable = hp != null && !hp.IsDead && hp.HitsTaken > 0;
        }
        glowLevel = Mathf.MoveTowards(glowLevel, pickable ? 1f : dimFactor, dt * 2f);

        float pulse = 1f - lightPulse + lightPulse * (0.5f + 0.5f * Mathf.Sin(age * lightPulseSpeed));
        if (glow != null) glow.intensity = pickupLightIntensity * glowLevel * pulse * leaveFade;
        SetBagGlow(glowLevel * Mathf.Lerp(0.75f, 1.15f, pulse) * leaveFade);
        PlaceRing(Mathf.Lerp(0.35f, 1f, Mathf.InverseLerp(dimFactor, 1f, glowLevel)) * leaveFade, pulse, Mathf.Max(0.01f, leaveFade));
    }

    void OnDestroy()
    {
        if (ringCore != null) Destroy(ringCore.gameObject);
        if (ringHalo != null) Destroy(ringHalo.gameObject);
        if (ringMaterial != null) Destroy(ringMaterial);
        if (bagMaterials != null) foreach (var m in bagMaterials) if (m != null) Destroy(m);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        age += dt;

        if (leaving)
        {
            leaveT += dt;
            float k = Mathf.Clamp01(leaveT / 0.3f);
            transform.localScale = leaveStartScale * (1f - k);
            transform.position = leaveStartPos + Vector3.up * (0.5f * k);
            yaw += 360f * dt;
            ApplyRotation();
            UpdateLight(dt, 1f - k);
            if (k >= 1f) Destroy(gameObject);
            return;
        }

        if (lifetime > 0f && age >= lifetime) { StartLeaving(); return; }

        if (!landed) Fall(dt);
        else
        {
            Vector3 p = transform.position;
            p.y = groundY + bobHeight + Mathf.Sin(age * bobSpeed) * bobHeight;
            transform.position = p;
        }
        yaw += (landed ? spinOnGround : spinInAir) * dt;
        ApplyRotation();
        UpdateLight(dt, 1f);

        TryPickUp();
    }

    void Fall(float dt)
    {
        vy = Mathf.Max(vy + gravity * dt, -maxFallSpeed);
        float step = -vy * dt;
        Vector3 pos = transform.position;

        var hits = Physics.RaycastAll(pos, Vector3.down, step + bottomOffset + 0.02f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        Vector3 point = pos;
        foreach (var h in hits)
        {
            var col = h.collider;
            if (col == null) continue;
            if (col.GetComponentInParent<PlayerHealth>() != null) continue;
            if (col.GetComponentInParent<EnemyBase>() != null) continue;
            if (col.GetComponentInParent<HealthBag>() != null) continue;
            if (h.distance < best) { best = h.distance; point = h.point; }
        }

        if (best < float.MaxValue)
        {
            landed = true;
            groundY = point.y + bottomOffset;
            transform.position = new Vector3(pos.x, groundY + bobHeight, pos.z);
        }
        else transform.position = pos + Vector3.down * step;
    }

    void ApplyRotation()
    {
        transform.rotation = Quaternion.AngleAxis(yaw, Vector3.up) * baseRotation;
    }

    void TryPickUp()
    {
        var hp = PlayerHealth.Instance;
        if (hp == null || hp.IsDead) return;
        if (onlyWhenHurt && hp.HitsTaken <= 0) return;

        Vector3 centre = rend != null ? rend.bounds.center : transform.position;
        Vector3 feet = hp.Feet;
        Vector2 flat = new Vector2(centre.x - feet.x, centre.z - feet.z);
        if (flat.magnitude > pickupRadius) return;
        if (centre.y < feet.y - 0.5f || centre.y > feet.y + 2.2f) return;

        hp.Heal(healAmount);
        HouseAudio.PlayCrunch(centre);
        StartLeaving();
    }

    void StartLeaving()
    {
        leaving = true;
        leaveT = 0f;
        leaveStartScale = transform.localScale;
        leaveStartPos = transform.position;
    }
}
