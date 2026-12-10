using UnityEngine;

public class ElectricAura : MonoBehaviour
{
    [Header("Look")]
    public Shader shader;
    public Color coreColor = new Color(0.9f, 0.98f, 1f, 1f);
    public Color glowColor = new Color(0.25f, 0.6f, 1f, 1f);

    [Header("Bolts")]
    public int boltCount = 6;
    public int pointsPerBolt = 9;
    public float boltWidth = 0.035f;
    public bool glowLines = true;
    [Range(0f, 0.5f)] public float jitter = 0.14f;
    [Range(0f, 1f)] public float longBoltChance = 0.3f;
    public float longBoltReach = 1.1f;
    public Vector2 refreshTime = new Vector2(0.03f, 0.12f);
    [Range(0f, 1f)] public float onChance = 0.9f;

    [Header("Light")]
    public bool glowLight = true;
    public float lightIntensity = 2.5f;
    public float lightRange = 3.5f;

    [Header("Sparks")]
    public bool sparks = true;
    public float sparksPerSecond = 35f;

    class Bolt
    {
        public LineRenderer core, halo;
        public Vector3[] offsets;
        public float nextRefresh;
    }

    Transform target;
    Renderer targetRenderer;
    float radius = 0.45f;

    Bolt[] bolts;
    Vector3[] scratch;
    Light glow;
    ParticleSystem sparkSystem;
    Material lineMaterial, sparkMaterial;
    Texture2D dotTexture;
    float noiseSeed;

    Vector3 Centre => targetRenderer != null ? targetRenderer.bounds.center : target.position;

    public void Init(Transform target, Renderer targetRenderer, float radius)
    {
        this.target = target;
        this.targetRenderer = targetRenderer;
        this.radius = Mathf.Max(0.05f, radius);
        noiseSeed = Random.value * 100f;

        Shader s = shader;
        if (s == null) s = Shader.Find("House/ElectricArc");
        if (s == null) s = Shader.Find("Legacy Shaders/Particles/Additive");
        if (s == null) s = Shader.Find("Sprites/Default");
        if (s == null)
        {
            Debug.LogWarning("ElectricAura: no shader found (House/ElectricArc). Run Tools > House > Set Up Scene again.");
            Destroy(gameObject);
            return;
        }
        lineMaterial = new Material(s);

        transform.position = Centre;
        BuildBolts();
        if (glowLight) BuildLight();
        if (sparks) BuildSparks();
    }

    void BuildBolts()
    {
        int n = Mathf.Max(3, pointsPerBolt);
        scratch = new Vector3[n];
        bolts = new Bolt[Mathf.Max(0, boltCount)];

        var coreGradient = new Gradient();
        coreGradient.SetKeys(
            new[] { new GradientColorKey(glowColor, 0f), new GradientColorKey(coreColor, 0.5f), new GradientColorKey(glowColor, 1f) },
            new[] { new GradientAlphaKey(0.7f, 0f), new GradientAlphaKey(1f, 0.5f), new GradientAlphaKey(0.5f, 1f) });

        var haloGradient = new Gradient();
        haloGradient.SetKeys(
            new[] { new GradientColorKey(glowColor, 0f), new GradientColorKey(glowColor, 1f) },
            new[] { new GradientAlphaKey(0.25f, 0f), new GradientAlphaKey(0.35f, 0.5f), new GradientAlphaKey(0.15f, 1f) });

        var taper = new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0.25f));

        for (int i = 0; i < bolts.Length; i++)
        {
            var b = new Bolt { offsets = new Vector3[n] };
            b.core = MakeLine("Bolt", n, coreGradient, taper);
            if (glowLines) b.halo = MakeLine("BoltGlow", n, haloGradient, taper);
            b.nextRefresh = Time.time + Random.Range(0f, refreshTime.y);
            bolts[i] = b;
            Refresh(b);
        }
    }

    LineRenderer MakeLine(string lineName, int points, Gradient gradient, AnimationCurve widthCurve)
    {
        var go = new GameObject(lineName);
        go.transform.SetParent(transform, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.positionCount = points;
        lr.sharedMaterial = lineMaterial;
        lr.colorGradient = gradient;
        lr.widthCurve = widthCurve;
        lr.widthMultiplier = boltWidth;
        lr.numCapVertices = 2;
        lr.numCornerVertices = 2;
        lr.alignment = LineAlignment.View;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lr.receiveShadows = false;
        lr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        lr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        return lr;
    }

    void BuildLight()
    {
        var go = new GameObject("Glow");
        go.transform.SetParent(transform, false);
        glow = go.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = glowColor;
        glow.range = lightRange;
        glow.intensity = lightIntensity;
        glow.shadows = LightShadows.None;
    }

    void BuildSparks()
    {
        dotTexture = MakeSoftDot();
        sparkMaterial = new Material(lineMaterial) { mainTexture = dotTexture };

        var go = new GameObject("Sparks");
        go.transform.SetParent(transform, false);
        sparkSystem = go.AddComponent<ParticleSystem>();
        sparkSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = sparkSystem.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
        main.startColor = coreColor;
        main.gravityModifier = 0f;
        main.maxParticles = 80;

        var emission = sparkSystem.emission;
        emission.rateOverTime = sparksPerSecond;

        var shape = sparkSystem.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = radius;
        shape.radiusThickness = 0f;

        var fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(glowColor, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        var colorOverLifetime = sparkSystem.colorOverLifetime;
        colorOverLifetime.enabled = true;
        colorOverLifetime.color = fade;

        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.renderMode = ParticleSystemRenderMode.Billboard;
        pr.sharedMaterial = sparkMaterial;
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        pr.receiveShadows = false;

        sparkSystem.Play();
    }

    static Texture2D MakeSoftDot()
    {
        const int N = 32;
        var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f) / N - 0.5f, dy = (y + 0.5f) / N - 0.5f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy) * 2f);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
        t.Apply();
        return t;
    }

    void Refresh(Bolt b)
    {
        b.nextRefresh = Time.time + Random.Range(refreshTime.x, Mathf.Max(refreshTime.x, refreshTime.y));

        bool on = Random.value < onChance;
        b.core.enabled = on;
        if (b.halo != null) b.halo.enabled = on;
        if (!on) return;

        int n = b.offsets.Length;
        Vector3 a = Random.onUnitSphere;
        bool shootOut = Random.value < longBoltChance;

        Vector3 axis = Vector3.Cross(a, Random.onUnitSphere);
        if (axis.sqrMagnitude < 1e-4f) axis = Vector3.Cross(a, Mathf.Abs(a.x) < 0.9f ? Vector3.right : Vector3.up);
        Vector3 other = Quaternion.AngleAxis(Random.Range(45f, 110f), axis.normalized) * a;

        float outLength = radius * longBoltReach * Random.Range(0.5f, 1f);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)(n - 1);
            Vector3 p;
            if (shootOut)
                p = a * (radius * 0.9f + outLength * t);
            else
                p = Vector3.Slerp(a, other, t) * (radius * (1.02f + 0.25f * Mathf.Sin(t * Mathf.PI)));

            if (i > 0) p += Random.insideUnitSphere * (radius * jitter);
            b.offsets[i] = p;
        }

        float w = boltWidth * Random.Range(0.6f, 1.5f);
        b.core.widthMultiplier = w;
        if (b.halo != null) b.halo.widthMultiplier = w * 5f;
    }

    void LateUpdate()
    {
        if (target == null) { Destroy(gameObject); return; }
        if (bolts == null) return;

        Vector3 c = Centre;
        transform.position = c;

        for (int i = 0; i < bolts.Length; i++)
        {
            var b = bolts[i];
            if (Time.time >= b.nextRefresh) Refresh(b);

            for (int k = 0; k < scratch.Length; k++) scratch[k] = c + b.offsets[k];
            b.core.SetPositions(scratch);
            if (b.halo != null) b.halo.SetPositions(scratch);
        }

        if (glow != null)
        {
            float flicker = Mathf.Lerp(0.3f, 1.3f, Mathf.PerlinNoise(Time.time * 22f, noiseSeed));
            if (Random.value < 0.06f) flicker *= 1.8f;
            glow.intensity = lightIntensity * flicker;
        }
    }

    void OnDestroy()
    {
        if (lineMaterial != null) Destroy(lineMaterial);
        if (sparkMaterial != null) Destroy(sparkMaterial);
        if (dotTexture != null) Destroy(dotTexture);
    }
}
