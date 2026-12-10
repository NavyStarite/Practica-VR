using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class VRUI : MonoBehaviour
{

    static bool hooked;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        if (hooked) return;
        hooked = true;
        SceneManager.sceneLoaded += (s, m) => Ensure();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void First() { Ensure(); }

    static void Ensure()
    {
        if (FindFirstObjectByType<VRUI>() != null) return;
        new GameObject("VRUI").AddComponent<VRUI>();
        Debug.Log("VRUI: created in scene '" + SceneManager.GetActiveScene().name + "'. It only draws anything while a VR device is active.");
    }

    class Btn
    {
        public RectTransform rt;
        public Image img;
        public Action click;
    }

    class Panel
    {
        public GameObject go;
        public Transform t;
        public readonly List<Btn> buttons = new List<Btn>();
        public bool shown;
        public float placeUntil;
        public void Show(bool on)
        {
            if (go == null) return;
            if (go.activeSelf != on) go.SetActive(on);
            if (!on) shown = false;
        }
    }

    static readonly Color BtnNormal = new Color(0.16f, 0.16f, 0.22f, 0.95f);
    static readonly Color BtnHover = new Color(0.30f, 0.52f, 0.95f, 1f);
    static readonly Color Gold = new Color(1f, 0.85f, 0.3f);

    static readonly Vector2 TopLeft = new Vector2(0f, 1f), TopRight = new Vector2(1f, 1f), BottomRight = new Vector2(1f, 0f),
                            Center = new Vector2(0.5f, 0.5f), TopCenter = new Vector2(0.5f, 1f);

    Panel hud, death, pause, menu;
    Transform headT;
    OVRCameraRig rigRef;
    bool warnedRig, menuLoading;

    GameHUD gh;
    MainMenu menuScript;
    Interactor interactor;
    ObjectHolder holder;
    MeleeController melee;
    float nextLookup;

    readonly List<Image> hearts = new List<Image>();
    int heartCount = -1;
    Text scoreText, highText, clockText;
    Image weaponImg, sunImg, moonImg, toasterImg, sigilImg;
    float toasterY;
    float hudYaw;
    bool hudYawInit;

    Text deathScore, deathNewHigh;

    Panel label;
    Text labelText;

    LineRenderer pointer;

    SpriteRenderer flash;
    Transform flashParent;
    float lastHitTime = -100f, flashLeft;
    bool lastReady;
    bool readyKnown;

    readonly Dictionary<Texture2D, Sprite> sprites = new Dictionary<Texture2D, Sprite>();
    static Font font;

    void Update()
    {
        if (!VRMode.Active)
        {
            HideAll();
            return;
        }

        if (Time.unscaledTime >= nextLookup)
        {
            nextLookup = Time.unscaledTime + 1f;
            if (gh == null) gh = FindFirstObjectByType<GameHUD>();
            if (menuScript == null) menuScript = FindFirstObjectByType<MainMenu>();
            if (interactor == null) interactor = FindFirstObjectByType<Interactor>();
            if (holder == null) holder = FindFirstObjectByType<ObjectHolder>();
            if (melee == null) melee = FindFirstObjectByType<MeleeController>();
        }

        Transform head = Head();
        if (head == null) return;

        var hp = PlayerHealth.Instance;
        bool inGame = hp != null;
        bool dead = inGame && hp.IsDead;
        bool paused = inGame && PauseManager.IsPaused && !dead;
        bool inMenu = menuScript != null && !inGame;

        UpdateFlash(hp, head, dead);

        bool showHud = inGame && !dead && !paused;
        if (showHud) { if (hud == null) BuildHud(); hud.Show(true); UpdateHud(hp, head); }
        else if (hud != null) hud.Show(false);

        if (dead)
        {
            if (death == null) BuildDeath(hp);
            if (!death.shown) { death.Show(true); death.shown = true; death.placeUntil = Time.unscaledTime + 1.2f; RefreshDeath(); }
            if (Time.unscaledTime < death.placeUntil) Place(death, 1.8f, -0.05f, head);
        }
        else if (death != null) death.Show(false);

        if (paused)
        {
            if (pause == null) BuildPause();
            if (!pause.shown) { pause.Show(true); pause.shown = true; pause.placeUntil = Time.unscaledTime + 1.2f; }
            if (Time.unscaledTime < pause.placeUntil) Place(pause, 1.8f, -0.05f, head);
        }
        else if (pause != null) pause.Show(false);

        if (inMenu)
        {
            if (menu == null) BuildMenu();
            if (!menu.shown) { menu.Show(true); menu.shown = true; menu.placeUntil = Time.unscaledTime + 2.5f; }

            if (Time.unscaledTime < menu.placeUntil) Place(menu, 2.2f, 0f, head);
        }
        else if (menu != null) menu.Show(false);

        Panel active = dead ? death : paused ? pause : inMenu ? menu : null;
        UpdatePointer(active);

        UpdateLabel(head, inGame && !dead && !paused);
    }

    void HideAll()
    {
        if (hud != null) hud.Show(false);
        if (death != null) death.Show(false);
        if (pause != null) pause.Show(false);
        if (menu != null) menu.Show(false);
        if (label != null) label.Show(false);
        if (pointer != null) pointer.enabled = false;
        if (flash != null) flash.enabled = false;
    }

    Transform Head()
    {
        var pr = VRPlayerRig.Instance;
        if (pr != null && pr.Head != null) return pr.Head;
        if (headT != null && headT.gameObject.activeInHierarchy) return headT;

        if (rigRef == null) rigRef = FindFirstObjectByType<OVRCameraRig>();
        if (rigRef != null) headT = FindByName(rigRef.transform, "CenterEyeAnchor");
        if (headT != null) return headT;

        var cam = Camera.main;
        if (cam != null)
        {
            if (!warnedRig)
            {
                warnedRig = true;
                Debug.LogWarning("VRUI: there is no Camera Rig in this scene, so the menu may not follow your head. Add the Meta 'Camera Rig' building block to the " + SceneManager.GetActiveScene().name + " scene.");
            }
            return cam.transform;
        }
        return null;
    }

    static Transform FindByName(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
        return null;
    }

    void PointerRay(Transform head, out Vector3 origin, out Vector3 dir)
    {
        if (VRHands.Instance != null && VRHands.Instance.RightRay(out origin, out dir)) return;

        if (rigRef == null) rigRef = FindFirstObjectByType<OVRCameraRig>();
        if (rigRef != null)
        {
            Transform hand = FindByName(rigRef.transform, "RightControllerAnchor") ?? FindByName(rigRef.transform, "RightHandAnchor");
            if (hand != null && rigRef.transform.InverseTransformPoint(hand.position).sqrMagnitude > 0.0001f)
            {
                origin = hand.position;
                dir = hand.forward;
                return;
            }
        }
        origin = head.position;
        dir = head.forward;
    }

    static bool TriggerDown()
    {
        return OVRInput.GetDown(OVRInput.Button.SecondaryIndexTrigger) || OVRInput.GetDown(OVRInput.Button.PrimaryIndexTrigger);
    }

    void UpdatePointer(Panel p)
    {
        if (p == null || !p.shown || p.go == null || !p.go.activeInHierarchy)
        {
            if (pointer != null) pointer.enabled = false;
            return;
        }
        Transform head = Head();
        if (head == null) return;
        if (pointer == null) BuildPointer();

        PointerRay(head, out Vector3 o, out Vector3 d);
        var plane = new Plane(-p.t.forward, p.t.position);
        Vector3 end = o + d * 4f;
        Btn over = null;
        if (plane.Raycast(new Ray(o, d), out float dist) && dist > 0f && dist < 10f)
        {
            Vector3 hit = o + d * dist;
            end = hit;
            foreach (var b in p.buttons)
            {
                bool inside = b.rt.rect.Contains(b.rt.InverseTransformPoint(hit));
                if (inside && over == null) over = b;
            }
        }
        foreach (var b in p.buttons) if (b.img != null) b.img.color = b == over ? BtnHover : BtnNormal;

        pointer.enabled = true;
        pointer.SetPosition(0, o + d * 0.05f);
        pointer.SetPosition(1, end);

        bool aDown = (p == pause || p == death) && OVRInput.GetDown(OVRInput.Button.One);
        Btn pressed = null;
        if (over != null && TriggerDown()) pressed = over;
        else if (aDown) pressed = over != null ? over : (p.buttons.Count > 0 ? p.buttons[0] : null);

        if (pressed != null)
        {
            HouseInput.VRClickBlocked = true;
            if (aDown) HouseInput.VRABlocked = true;
            if (VRHands.Instance != null) VRHands.Instance.Pulse(true, 0.35f, 0.05f);
            pressed.click?.Invoke();
        }
    }

    void BuildPointer()
    {
        var go = new GameObject("VRUIPointer");
        go.transform.SetParent(transform, false);
        pointer = go.AddComponent<LineRenderer>();
        pointer.useWorldSpace = true;
        pointer.positionCount = 2;
        pointer.startWidth = 0.004f;
        pointer.endWidth = 0.004f;
        pointer.startColor = new Color(0.6f, 0.8f, 1f, 0.9f);
        pointer.endColor = new Color(0.6f, 0.8f, 1f, 0.6f);
        pointer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        pointer.receiveShadows = false;
        var sr = go.AddComponent<SpriteRenderer>();
        pointer.sharedMaterial = sr.sharedMaterial;
        Destroy(sr);
    }

    static void Place(Panel p, float distance, float yOffset, Transform head)
    {
        Vector3 fwd = head.forward;
        fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
        fwd.Normalize();
        Vector3 pos = head.position + fwd * distance;
        pos.y = head.position.y + yOffset;
        p.t.position = pos;
        p.t.rotation = Quaternion.LookRotation(fwd);
    }

    static Font GetFont()
    {
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        return font;
    }

    Panel NewPanel(string name, float widthPx, float heightPx, float worldWidth)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        var rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(widthPx, heightPx);
        go.transform.localScale = Vector3.one * (worldWidth / widthPx);
        var p = new Panel { go = go, t = go.transform };
        go.SetActive(false);
        return p;
    }

    static RectTransform MakeRect(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var g = new GameObject(name, typeof(RectTransform));
        var r = g.GetComponent<RectTransform>();
        r.SetParent(parent, false);
        r.anchorMin = anchor;
        r.anchorMax = anchor;
        r.pivot = anchor;
        r.anchoredPosition = pos;
        r.sizeDelta = size;
        return r;
    }

    static Image MakeImage(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color color, Sprite sprite = null)
    {
        var r = MakeRect(name, parent, anchor, pos, size);
        var img = r.gameObject.AddComponent<Image>();
        img.color = color;
        img.sprite = sprite;
        img.preserveAspect = sprite != null;
        img.raycastTarget = false;
        return img;
    }

    static Text MakeText(Transform parent, string name, string s, int fontSize, Color color, TextAnchor align, Vector2 anchor, Vector2 pos, Vector2 box)
    {
        var r = MakeRect(name, parent, anchor, pos, box);
        var t = r.gameObject.AddComponent<Text>();
        t.font = GetFont();
        t.text = s;
        t.fontSize = fontSize;
        t.fontStyle = FontStyle.Bold;
        t.color = color;
        t.alignment = align;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    Btn MakeButton(Panel p, string text, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, Action click)
    {
        var img = MakeImage(p.t, "Button " + text, anchor, pos, size, BtnNormal);
        MakeText(img.transform, "Label", text, fontSize, Color.white, TextAnchor.MiddleCenter, Center, Vector2.zero, size);
        var b = new Btn { rt = img.rectTransform, img = img, click = click };
        p.buttons.Add(b);
        return b;
    }

    Sprite SpriteOf(Texture2D tex)
    {
        if (tex == null) return null;
        if (sprites.TryGetValue(tex, out var s) && s != null) return s;
        tex.filterMode = FilterMode.Point;
        s = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 16f);
        sprites[tex] = s;
        return s;
    }

    void BuildHud()
    {
        hud = NewPanel("VRHud", 800f, 300f, 0.9f);
        MakeImage(hud.t, "Backdrop", Center, Vector2.zero, new Vector2(800f, 300f), new Color(0f, 0f, 0f, 0.38f));

        scoreText = MakeText(hud.t, "Score", "SCORE  0", 38, Color.white, TextAnchor.MiddleLeft, TopLeft, new Vector2(24f, -100f), new Vector2(420f, 48f));
        highText = MakeText(hud.t, "High", "HIGH SCORE  0", 28, Gold, TextAnchor.MiddleLeft, TopLeft, new Vector2(24f, -150f), new Vector2(420f, 40f));

        weaponImg = MakeImage(hud.t, "Weapon", BottomRight, new Vector2(-24f, 24f), new Vector2(110f, 110f), Color.white);

        float s = gh != null ? gh.pedestalIconSize : 64f;
        s = Mathf.Max(48f, s * 1.25f);
        float u = s / 16f;
        float room = gh != null ? Mathf.Max(0f, gh.popPixels + gh.bobPixels - 3f) : 18f;
        toasterY = -(12f + room * u);
        Vector2 size = new Vector2(s, s);
        Vector2 pos = new Vector2(-24f, toasterY);
        sunImg = MakeImage(hud.t, "Sun", TopRight, pos, size, Color.white, gh != null ? SpriteOf(gh.sunIcon) : null);
        moonImg = MakeImage(hud.t, "Moon", TopRight, pos, size, Color.white, gh != null ? SpriteOf(gh.moonIcon) : null);
        toasterImg = MakeImage(hud.t, "Toaster", TopRight, pos, size, Color.white, gh != null ? SpriteOf(gh.toasterIcon) : null);
        sigilImg = MakeImage(hud.t, "Sigil", TopRight, pos, size, Color.white, gh != null ? SpriteOf(gh.toasterReadyIcon) : null);
        clockText = MakeText(hud.t, "Clock", "", 26, Color.white, TextAnchor.UpperRight, TopRight, new Vector2(-24f, -16f), new Vector2(300f, 80f));
        sunImg.enabled = moonImg.enabled = sigilImg.enabled = false;
        toasterImg.enabled = toasterImg.sprite != null;
    }

    void UpdateHud(PlayerHealth hp, Transform head)
    {

        float yaw = head.eulerAngles.y;
        if (!hudYawInit) { hudYaw = yaw; hudYawInit = true; }
        hudYaw = Mathf.LerpAngle(hudYaw, yaw, 1f - Mathf.Exp(-2.5f * Time.unscaledDeltaTime));
        Vector3 dir = Quaternion.Euler(0f, hudYaw, 0f) * Vector3.forward;
        Vector3 pos = head.position + dir * 1.3f;
        pos.y = head.position.y - 0.55f;
        hud.t.position = pos;
        hud.t.rotation = Quaternion.LookRotation(pos - head.position);

        if (heartCount != hp.maxHits) RebuildHearts(hp.maxHits);
        Sprite full = gh != null ? SpriteOf(gh.fullHeart) : null, empty = gh != null ? SpriteOf(gh.emptyHeart) : null;
        for (int i = 0; i < hearts.Count; i++)
        {
            bool alive = i < hp.HitsLeft;
            if (full != null && empty != null) { hearts[i].sprite = alive ? full : empty; hearts[i].color = Color.white; }
            else { hearts[i].sprite = null; hearts[i].color = alive ? new Color(0.2f, 0.8f, 0.25f, 0.95f) : new Color(0.08f, 0.08f, 0.08f, 0.9f); }
        }

        scoreText.text = "SCORE  " + GameScore.Score;
        highText.text = "HIGH SCORE  " + GameScore.HighScore;

        bool bat = melee != null && melee.IsBatEquipped;
        Sprite icon = gh != null ? SpriteOf(bat ? gh.catIcon : gh.gunIcon) : null;
        weaponImg.sprite = icon;
        weaponImg.enabled = icon != null;

        UpdateClock();
    }

    void RebuildHearts(int count)
    {
        foreach (var h in hearts) if (h != null) Destroy(h.gameObject);
        hearts.Clear();
        heartCount = count;
        for (int i = 0; i < count; i++)
            hearts.Add(MakeImage(hud.t, "Heart " + i, TopLeft, new Vector2(24f + i * 76f, -20f), new Vector2(68f, 68f), Color.white));
    }

    void UpdateClock()
    {
        var dn = DayNightSwitch.Instance;
        if (dn == null) { clockText.text = ""; sunImg.enabled = moonImg.enabled = sigilImg.enabled = toasterImg.enabled = false; return; }

        if (readyKnown && dn.Ready && !lastReady && VRHands.Instance != null)
        {
            VRHands.Instance.Pulse(true, 0.4f, 0.15f);
            VRHands.Instance.Pulse(false, 0.4f, 0.15f);
        }
        lastReady = dn.Ready;
        readyKnown = true;

        if (toasterImg.sprite == null)
        {
            string text = (dn.IsDay ? "DAY  " : "NIGHT  ") + DayNightSwitch.Format(dn.PhaseSecondsLeft);
            if (!dn.Ready) text += "\nPedestal recharging  " + DayNightSwitch.Format(dn.CooldownLeft);
            clockText.text = text;
            sunImg.enabled = moonImg.enabled = sigilImg.enabled = toasterImg.enabled = false;
            return;
        }

        clockText.text = "";
        toasterImg.enabled = true;
        float u = toasterImg.rectTransform.sizeDelta.x / 16f;
        Orb(sunImg, dn.HudOut(true), u, dn);
        Orb(moonImg, dn.HudOut(false), u, dn);
        sigilImg.enabled = dn.Ready && sigilImg.sprite != null;
    }

    void Orb(Image img, float out01, float u, DayNightSwitch dn)
    {
        bool show = img.sprite != null && out01 > 0.001f;
        img.enabled = show;
        if (!show) return;
        float pop = gh != null ? gh.popPixels : 20f, bobPx = gh != null ? gh.bobPixels : 1f;
        float bob = Mathf.Sin(Time.time * dn.bobSpeed * Mathf.PI * 2f) * bobPx * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((out01 - 0.3f) / 0.7f));
        float rise = Mathf.Round(out01 * pop + bob) * u;
        img.rectTransform.anchoredPosition = new Vector2(-24f, toasterY + rise);
    }

    void UpdateFlash(PlayerHealth hp, Transform head, bool dead)
    {
        if (hp != null && hp.LastHitTime != lastHitTime)
        {
            lastHitTime = hp.LastHitTime;
            if (!dead)
            {
                flashLeft = 0.4f;
                if (VRHands.Instance != null)
                {
                    VRHands.Instance.Pulse(true, 0.8f, 0.2f);
                    VRHands.Instance.Pulse(false, 0.8f, 0.2f);
                }
            }
        }
        if (flash == null || flashParent != head) BuildFlash(head);
        flashLeft = Mathf.Max(0f, flashLeft - Time.unscaledDeltaTime);
        flash.enabled = flashLeft > 0f;
        if (flash.enabled) flash.color = new Color(1f, 0f, 0f, 0.22f * (flashLeft / 0.4f));
    }

    void BuildFlash(Transform head)
    {
        if (flash != null) Destroy(flash.gameObject);
        flashParent = head;
        var go = new GameObject("VRHitFlash");
        go.transform.SetParent(head, false);
        go.transform.localPosition = new Vector3(0f, 0f, 0.2f);
        go.transform.localScale = new Vector3(3f, 3f, 1f);
        flash = go.AddComponent<SpriteRenderer>();
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        tex.SetPixels32(new[] { new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255) });
        tex.Apply(false, true);
        flash.sprite = Sprite.Create(tex, new Rect(0f, 0f, 2f, 2f), new Vector2(0.5f, 0.5f), 2f);
        flash.sortingOrder = 31999;
        flash.enabled = false;
        flash.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        flash.receiveShadows = false;
    }

    void BuildDeath(PlayerHealth hp)
    {
        death = NewPanel("VRDeath", 900f, 600f, 1.6f);
        MakeImage(death.t, "Backdrop", Center, Vector2.zero, new Vector2(900f, 600f), new Color(0f, 0f, 0f, 0.85f));
        MakeText(death.t, "Title", "YOU DIED", 120, new Color(0.85f, 0.1f, 0.1f), TextAnchor.MiddleCenter, TopCenter, new Vector2(0f, -30f), new Vector2(880f, 150f));
        deathScore = MakeText(death.t, "Score", "", 46, Color.white, TextAnchor.MiddleCenter, TopCenter, new Vector2(0f, -190f), new Vector2(880f, 60f));
        deathNewHigh = MakeText(death.t, "NewHigh", "NEW HIGH SCORE!", 40, Gold, TextAnchor.MiddleCenter, TopCenter, new Vector2(0f, -250f), new Vector2(880f, 50f));
        MakeButton(death, "Retry  (A)", TopCenter, new Vector2(0f, -330f), new Vector2(420f, 100f), 46, () => { var h = PlayerHealth.Instance; if (h != null) h.Retry(); });
        MakeButton(death, "Main Menu", TopCenter, new Vector2(0f, -450f), new Vector2(420f, 100f), 46, () => MainMenu.ReturnToMenu());
    }

    void RefreshDeath()
    {
        deathScore.text = "SCORE  " + GameScore.Score + "      HIGH SCORE  " + GameScore.HighScore;
        deathNewHigh.enabled = GameScore.NewHighScore && GameScore.Score > 0;
    }

    void BuildPause()
    {
        pause = NewPanel("VRPause", 900f, 760f, 1.6f);
        MakeImage(pause.t, "Backdrop", Center, Vector2.zero, new Vector2(900f, 760f), new Color(0f, 0f, 0f, 0.82f));
        MakeText(pause.t, "Title", "PAUSED", 110, Color.white, TextAnchor.MiddleCenter, TopCenter, new Vector2(0f, -30f), new Vector2(880f, 140f));
        MakeButton(pause, "Resume  (A)", TopCenter, new Vector2(0f, -180f), new Vector2(460f, 96f), 44, () => { if (PauseManager.Instance != null) PauseManager.Instance.Resume(); });
        MakeButton(pause, "Restart", TopCenter, new Vector2(0f, -294f), new Vector2(460f, 96f), 44, () => { if (PauseManager.Instance != null) PauseManager.Instance.Restart(); });
        MakeButton(pause, "Main Menu", TopCenter, new Vector2(0f, -408f), new Vector2(460f, 96f), 44, () => MainMenu.ReturnToMenu());
        MakeText(pause.t, "Hint", "Left stick: move     Right stick: turn\nTrigger: shoot / throw     Grip: use / drop\nB: switch weapon     A: jump     Stick click: sprint\nIn this menu: trigger or A presses a button",
                 28, new Color(1f, 1f, 1f, 0.85f), TextAnchor.UpperCenter, TopCenter, new Vector2(0f, -540f), new Vector2(860f, 200f));
    }

    void BuildMenu()
    {
        menu = NewPanel("VRMainMenu", 1000f, 760f, 2.0f);
        MakeImage(menu.t, "Backdrop", Center, Vector2.zero, new Vector2(1000f, 760f), new Color(0.04f, 0.04f, 0.07f, 0.92f));
        string title = string.IsNullOrEmpty(menuScript.gameTitle) ? Application.productName : menuScript.gameTitle;
        MakeText(menu.t, "Title", title.ToUpperInvariant(), 96, Color.white, TextAnchor.MiddleCenter, TopCenter, new Vector2(0f, -40f), new Vector2(980f, 130f));
        MakeText(menu.t, "Subtitle", menuScript.subtitle, 44, new Color(1f, 1f, 1f, 0.7f), TextAnchor.MiddleCenter, TopCenter, new Vector2(0f, -175f), new Vector2(980f, 60f));
        var loading = MakeText(menu.t, "Loading", "Loading...", 56, Color.white, TextAnchor.MiddleCenter, TopCenter, new Vector2(0f, -320f), new Vector2(980f, 80f));
        loading.enabled = false;
        var start = MakeButton(menu, "Start  (A)", TopCenter, new Vector2(0f, -300f), new Vector2(460f, 100f), 46, null);
        var quit = MakeButton(menu, "Quit", TopCenter, new Vector2(0f, -420f), new Vector2(460f, 100f), 46, () => PauseManager.QuitGame());
        start.click = () =>
        {
            if (menuLoading || menuScript == null) return;
            menuLoading = true;
            menuScript.StartGame();
            loading.enabled = true;
            start.rt.gameObject.SetActive(false);
            quit.rt.gameObject.SetActive(false);
            menu.buttons.Clear();
        };
        MakeText(menu.t, "Hint", "Left stick: move     Right stick: turn\nTrigger: shoot / throw     Grip: use / drop\nB: switch weapon     A: jump     Stick click: sprint     Menu: pause",
                 28, new Color(1f, 1f, 1f, 0.8f), TextAnchor.UpperCenter, TopCenter, new Vector2(0f, -570f), new Vector2(960f, 170f));
    }

    void UpdateLabel(Transform head, bool allowed)
    {
        string text = null;
        Vector3 at = Vector3.zero;

        if (allowed && holder != null && holder.IsHolding && VRHands.Instance != null && VRHands.Instance.RightAim != null)
        {
            text = "Trigger: throw     Grip: drop";
            at = VRHands.Instance.RightAim.position + Vector3.up * 0.16f;
        }
        else if (allowed && interactor != null && !string.IsNullOrEmpty(interactor.PromptText))
        {
            text = "[Grip]  " + interactor.PromptText;
            at = interactor.PromptPoint + Vector3.up * 0.18f;
        }

        if (text == null) { if (label != null) label.Show(false); return; }
        if (label == null)
        {
            label = NewPanel("VRLabel", 560f, 90f, 0.6f);
            MakeImage(label.t, "Backdrop", Center, Vector2.zero, new Vector2(560f, 90f), new Color(0f, 0f, 0f, 0.6f));
            labelText = MakeText(label.t, "Text", "", 36, Color.white, TextAnchor.MiddleCenter, Center, Vector2.zero, new Vector2(540f, 80f));
        }
        label.Show(true);
        labelText.text = text;
        label.t.position = at;
        Vector3 away = at - head.position;
        if (away.sqrMagnitude > 0.0001f) label.t.rotation = Quaternion.LookRotation(away);
        float scale = (0.6f / 560f) * Mathf.Clamp(away.magnitude / 1.5f, 0.6f, 2.2f);
        label.t.localScale = Vector3.one * scale;
    }
}
