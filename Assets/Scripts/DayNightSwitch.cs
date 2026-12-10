using UnityEngine;
using UnityEngine.Rendering;

public class DayNightSwitch : MonoBehaviour, IInteractable
{

    public static DayNightSwitch Instance { get; private set; }

    [Header("Scene objects")]
    public Light sun;
    public GameObject sunVisual;
    public GameObject moonVisual;
    public bool startAsDay = true;

    [Header("3D pedestal: sun / moon shown only while the switch is ready")]
    public bool alignMoonToSun = true;
    public float worldFadeSeconds = 0.4f;
    public float spinSpeed = 40f;
    public float bobHeight = 0.12f;
    public float bobSpeed = 0.5f;

    [Header("HUD toaster: sun / moon coming out of it (drawn by GameHUD)")]
    public float popSeconds = 0.35f;
    public float retractSeconds = 0f;
    public float closeSeconds = 0.5f;

    [Header("Timing")]
    public float dayMinutes = 10f;
    public float nightMinutes = 10f;
    public float cooldownMinutes = 3f;
    public float fadeSeconds = 6f;

    [Header("Day")]
    public float daySunIntensity = 1.1f;
    public Color daySunColor = new Color(1f, 0.96f, 0.88f);
    public Color dayAmbient = new Color(0.55f, 0.60f, 0.70f);
    public float daySkyExposure = 1.3f;

    [Header("Night (moonlight)")]
    public float nightSunIntensity = 0.08f;
    public Color nightSunColor = new Color(0.55f, 0.65f, 1f);
    public Color nightAmbient = new Color(0.03f, 0.04f, 0.09f);
    public float nightSkyExposure = 0.05f;

    public bool IsDay { get; private set; }

    public float PhaseSecondsLeft { get; private set; }

    public float CooldownLeft { get; private set; }
    public bool Ready => CooldownLeft <= 0f;

    public string Prompt => Ready
        ? (IsDay ? "Change to night" : "Change to day")
        : "Pedestal recharging  " + Format(CooldownLeft);

    Material skyInstance;
    float blend;

    class Orb
    {
        public Transform t;
        public Vector3 baseScale, basePos;
        public float show;
    }
    Orb sunOrb, moonOrb;

    class HudOrb
    {
        public float e;
        public bool popping;
    }
    readonly HudOrb hudSun = new HudOrb(), hudMoon = new HudOrb();
    float phaseAge;

    public float HudOut(bool sunOrMoon)
    {
        var o = sunOrMoon ? hudSun : hudMoon;
        return o.popping ? 1f - (1f - o.e) * (1f - o.e) * (1f - o.e) : o.e;
    }

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {

        if (RenderSettings.skybox != null)
        {
            skyInstance = new Material(RenderSettings.skybox);
            RenderSettings.skybox = skyInstance;
        }
        IsDay = startAsDay;
        blend = IsDay ? 1f : 0f;
        PhaseSecondsLeft = PhaseLength(IsDay);
        CooldownLeft = 0f;
        ApplyLook();
        SetupOrbs();
        if (HouseAudio.Instance != null) HouseAudio.Instance.SetDay(IsDay);
    }

    float PhaseLength(bool day) { return Mathf.Max(1f, (day ? dayMinutes : nightMinutes) * 60f); }

    void Update()
    {

        PhaseSecondsLeft -= Time.deltaTime;
        if (PhaseSecondsLeft <= 0f) SetPhase(!IsDay);

        if (CooldownLeft > 0f)
        {
            CooldownLeft -= Time.deltaTime;
            if (CooldownLeft <= 0f)
            {
                CooldownLeft = 0f;
                HouseAudio.PlayPedestal(false);
            }
        }

        phaseAge += Time.deltaTime;
        AnimateHudOrbs();
        AnimateWorldOrbs();

        float target = IsDay ? 1f : 0f;
        if (!Mathf.Approximately(blend, target))
        {
            blend = Mathf.MoveTowards(blend, target, Time.deltaTime / Mathf.Max(0.1f, fadeSeconds));
            ApplyLook();
        }
    }

    public void Interact(Transform player)
    {
        if (!Ready) return;
        HouseAudio.PlayPedestal();
        SetPhase(!IsDay);
        CooldownLeft = Mathf.Max(0f, cooldownMinutes * 60f);
    }

    void SetPhase(bool day)
    {
        IsDay = day;
        PhaseSecondsLeft = PhaseLength(day);
        phaseAge = 0f;
        StartHudPop(day);
        if (HouseAudio.Instance != null) HouseAudio.Instance.SetDay(day);
    }

    Orb MakeOrb(GameObject go)
    {
        if (go == null) return null;
        return new Orb { t = go.transform, baseScale = go.transform.localScale, basePos = go.transform.position, show = 0f };
    }

    void SetupOrbs()
    {

        if (alignMoonToSun && sunVisual != null && moonVisual != null)
            moonVisual.transform.position = sunVisual.transform.position;

        sunOrb = MakeOrb(sunVisual);
        moonOrb = MakeOrb(moonVisual);
        if (sunOrb != null) sunOrb.show = (IsDay && Ready) ? 1f : 0f;
        if (moonOrb != null) moonOrb.show = (!IsDay && Ready) ? 1f : 0f;
        ApplyWorldOrb(sunOrb, 0f);
        ApplyWorldOrb(moonOrb, 0f);

        phaseAge = 0f;
        hudSun.e = hudMoon.e = 0f;
        StartHudPop(IsDay);
    }

    void AnimateWorldOrbs()
    {
        UpdateWorldOrb(sunOrb, IsDay && Ready);
        UpdateWorldOrb(moonOrb, !IsDay && Ready);
    }

    void UpdateWorldOrb(Orb o, bool shown)
    {
        if (o == null || o.t == null) return;
        float dt = Time.deltaTime;
        o.show = Mathf.MoveTowards(o.show, shown ? 1f : 0f, dt / Mathf.Max(0.05f, worldFadeSeconds));
        ApplyWorldOrb(o, dt);
    }

    void ApplyWorldOrb(Orb o, float dt)
    {
        if (o == null || o.t == null) return;
        bool visible = o.show > 0.001f;
        if (o.t.gameObject.activeSelf != visible) o.t.gameObject.SetActive(visible);
        if (!visible) return;

        float bob = Mathf.Sin(Time.time * bobSpeed * Mathf.PI * 2f) * bobHeight;
        o.t.position = new Vector3(o.basePos.x, o.basePos.y + bob, o.basePos.z);
        o.t.localScale = o.baseScale * Mathf.SmoothStep(0f, 1f, o.show);
        o.t.Rotate(Vector3.up, spinSpeed * dt, Space.World);
    }

    void StartHudPop(bool day)
    {
        (day ? hudSun : hudMoon).popping = true;
    }

    void AnimateHudOrbs()
    {
        MoveHudOrb(hudSun, IsDay);
        MoveHudOrb(hudMoon, !IsDay);
    }

    void MoveHudOrb(HudOrb o, bool current)
    {
        float dt = Time.deltaTime;
        if (!current)
        {
            o.popping = false;
            o.e = Mathf.MoveTowards(o.e, 0f, dt / Mathf.Max(0.05f, closeSeconds));
        }
        else if (o.popping)
        {
            o.e = Mathf.MoveTowards(o.e, 1f, dt / Mathf.Max(0.05f, popSeconds));
            if (o.e >= 1f) o.popping = false;
        }
        else
        {
            float target = retractSeconds > 0f
                ? Mathf.Clamp01(1f - (phaseAge - popSeconds) / retractSeconds)
                : Mathf.Clamp01(PhaseSecondsLeft / PhaseLength(IsDay));
            o.e = Mathf.Min(o.e, target);
        }
    }

    void ApplyLook()
    {
        if (sun != null)
        {
            sun.intensity = Mathf.Lerp(nightSunIntensity, daySunIntensity, blend);
            sun.color = Color.Lerp(nightSunColor, daySunColor, blend);
        }

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Color.Lerp(nightAmbient, dayAmbient, blend);

        if (skyInstance != null && skyInstance.HasProperty("_Exposure"))
            skyInstance.SetFloat("_Exposure", Mathf.Lerp(nightSkyExposure, daySkyExposure, blend));
    }

    public static string Format(float seconds)
    {
        int s = Mathf.CeilToInt(Mathf.Max(0f, seconds));
        return (s / 60) + ":" + (s % 60).ToString("00");
    }
}
