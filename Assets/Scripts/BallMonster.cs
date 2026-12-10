using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class BallMonster : EnemyBase
{
    [Header("Ball movement")]
    public float jumpSpeed = 4f;
    public float rollSpeed = 2.5f;
    public float spin = 6f;
    public float minWait = 0.8f;
    public float maxWait = 2.2f;
    public float mass = 3f;

    [Header("Electricity")]
    public bool electric = true;
    public Shader electricShader;

    [Header("Green glow (skin)")]
    public bool greenGlow = true;
    public string skinMaterialName = "Face";
    public Color glowColor = new Color(0.2f, 1f, 0.3f, 1f);
    [Range(0f, 1f)] public float skinTint = 0.15f;
    public float skinGlowIntensity = 0.5f;
    [Range(0f, 1f)] public float glowFlicker = 0.35f;
    public bool greenLight = true;
    public float greenLightIntensity = 1.2f;
    public float greenLightRange = 3f;

    Rigidbody body;
    float nextAction;
    float ballRadius;

    Material[] skin;
    Light skinLight;
    float glowFade = 1f;
    float glowSeed;
    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    protected override void Awake()
    {
        base.Awake();
        body = GetComponent<Rigidbody>();
        body.mass = mass;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        nextAction = Time.time + Random.Range(minWait, maxWait);

        if (rend != null)
        {
            Vector3 e = rend.bounds.extents;
            ballRadius = (e.x + e.y + e.z) / 3f;
        }
        else ballRadius = targetHeight * 0.5f;

        if (electric) AttachElectricity();
        if (greenGlow) SetUpGreenGlow();
    }

    void SetUpGreenGlow()
    {
        glowSeed = Random.value * 100f;

        if (rend != null)
        {
            var all = rend.materials;
            var list = new System.Collections.Generic.List<Material>();
            for (int i = 0; i < all.Length; i++)
            {
                var m = all[i];
                if (m == null) continue;
                if (m.name.IndexOf(string.IsNullOrEmpty(skinMaterialName) ? "Face" : skinMaterialName, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                list.Add(m);
            }
            if (list.Count == 0)
                Debug.LogWarning("BallMonster: no material with '" + skinMaterialName + "' in its name, so there is no green glow. Check 'skinMaterialName'.");

            skin = list.ToArray();
            for (int i = 0; i < skin.Length; i++)
            {
                var m = skin[i];

                int colorId = m.HasProperty("_BaseColor") ? Shader.PropertyToID("_BaseColor")
                            : m.HasProperty("_Color") ? Shader.PropertyToID("_Color") : -1;
                if (colorId != -1)
                {
                    Color c = m.GetColor(colorId);
                    Color tinted = Color.Lerp(c, glowColor, skinTint);
                    tinted.a = c.a;
                    m.SetColor(colorId, tinted);
                }

                Texture tex = null;
                if (m.HasProperty("_BaseMap")) tex = m.GetTexture("_BaseMap");
                if (tex == null && m.HasProperty("_MainTex")) tex = m.GetTexture("_MainTex");
                if (tex != null) m.SetTexture("_EmissionMap", tex);

                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                m.SetColor(EmissionId, glowColor * skinGlowIntensity);
            }
        }

        if (greenLight)
        {
            var go = new GameObject("GreenGlow");
            go.transform.SetParent(transform, false);
            skinLight = go.AddComponent<Light>();
            skinLight.type = LightType.Point;
            skinLight.color = glowColor;
            skinLight.range = greenLightRange;
            skinLight.intensity = greenLightIntensity;
            skinLight.shadows = LightShadows.None;
        }
    }

    void LateUpdate()
    {
        if (!greenGlow) return;

        glowFade = dead ? Mathf.MoveTowards(glowFade, 0f, Time.deltaTime * 2f) : 1f;
        float flicker = 1f - glowFlicker + glowFlicker * 2f * Mathf.PerlinNoise(Time.time * 18f, glowSeed);
        float k = skinGlowIntensity * flicker * glowFade;

        if (skin != null)
            for (int i = 0; i < skin.Length; i++)
                if (skin[i] != null) skin[i].SetColor(EmissionId, glowColor * k);

        if (skinLight != null)
        {
            skinLight.transform.position = Center;
            skinLight.intensity = greenLightIntensity * flicker * glowFade;
        }
    }

    void OnDestroy()
    {
        if (skin != null)
            foreach (var m in skin) if (m != null) Destroy(m);
    }

    void AttachElectricity()
    {
        var go = new GameObject("ElectricAura (" + name + ")");
        var aura = go.AddComponent<ElectricAura>();
        aura.shader = electricShader;
        aura.Init(transform, rend, ballRadius);
    }

    public override bool SegmentHit(Vector3 start, Vector3 direction, float length, float pad, out float distance)
    {
        return SegmentSphere(start, direction, length, Center, ballRadius * Mathf.Max(0.3f, hitBoxScale + 0.1f) + pad, out distance);
    }

    protected override void OnHitPlayer()
    {
        HouseAudio.PlayEnemyContact(null);
        HouseAudio.PlayElectricKick(Center);
    }

    bool OnGround()
    {
        float reach = ballRadius + 0.12f;
        return Physics.Raycast(Center, Vector3.down, reach, ~0, QueryTriggerInteraction.Ignore);
    }

    protected override void Update()
    {
        if (dead) return;
        if (transform.position.y < -50f) { Destroy(gameObject); return; }
        base.Update();

        if (Time.time >= nextAction && OnGround())
        {
            Vector2 c = Random.insideUnitCircle.normalized;
            Vector3 direction = new Vector3(c.x, 0f, c.y);

            HouseAudio.PlayElectricKick(Center);
            body.AddForce(Vector3.up * jumpSpeed + direction * rollSpeed, ForceMode.VelocityChange);
            body.AddTorque(Vector3.Cross(Vector3.up, direction) * spin, ForceMode.VelocityChange);
            nextAction = Time.time + Random.Range(minWait, maxWait);
        }
    }
}
