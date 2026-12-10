using UnityEngine;

public class GameHUD : MonoBehaviour
{
    [Header("Icons (Assets/GUI, assigned by Set Up Scene)")]
    public Texture2D fullHeart;
    public Texture2D emptyHeart;
    public Texture2D gunIcon;
    public Texture2D catIcon;
    public float heartSize = 48f;
    public float weaponIconSize = 80f;

    [Header("Day / night icons (top right): the sun / moon comes out of the toaster")]
    public Texture2D sunIcon;
    public Texture2D moonIcon;
    public Texture2D toasterIcon;
    public Texture2D toasterReadyIcon;
    public float pedestalIconSize = 64f;
    public float popPixels = 20f;
    public float bobPixels = 1f;

    void Awake()
    {
#if UNITY_EDITOR

        if (fullHeart == null) fullHeart = EditorLoad("FullHeart");
        if (emptyHeart == null) emptyHeart = EditorLoad("EmptyHeart");
        if (gunIcon == null) gunIcon = EditorLoad("FishGunUi");
        if (catIcon == null) catIcon = EditorLoad("CatUi");
        if (sunIcon == null) sunIcon = EditorLoad("SunUi");
        if (moonIcon == null) moonIcon = EditorLoad("MoonUi");
        if (toasterIcon == null) toasterIcon = EditorLoad("ToasterUi");
        if (toasterReadyIcon == null) toasterReadyIcon = EditorLoad("ToasterPedestal");
#endif
    }

#if UNITY_EDITOR
    static Texture2D EditorLoad(string textureName)
    {
        foreach (var guid in UnityEditor.AssetDatabase.FindAssets(textureName + " t:Texture2D"))
        {
            string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileNameWithoutExtension(path) != textureName) continue;
            var tex = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex != null) tex.filterMode = FilterMode.Point;
            return tex;
        }
        Debug.LogWarning("GameHUD: picture '" + textureName + ".png' not found under Assets.");
        return null;
    }
#endif

    GUIStyle label, labelLeft, labelRight, title, button, scoreStyle, highStyle, deathScoreStyle, newHighStyle;
    GunController gun;
    MeleeController melee;
    float nextLookup;

    void OnGUI()
    {
        if (VRMode.Active) return;
        UiScale.Begin();
        DrawAll();
        UiScale.End();
    }

    void DrawAll()
    {
        var hp = PlayerHealth.Instance;
        if (hp == null) return;
        EnsureStyles();
        GUI.depth = -1000;

        float barBottom = DrawHealthBar(hp);
        if (!hp.IsDead) DrawScore(barBottom);
        DrawWeaponIcon();
        DrawClock();
        DrawHitFlash(hp);
        if (hp.IsDead) DrawDeathScreen(hp);
    }

    float DrawHealthBar(PlayerHealth hp)
    {
        if (fullHeart != null && emptyHeart != null)
        {
            float size = heartSize, space = 6f;
            for (int i = 0; i < hp.maxHits; i++)
            {
                var tex = i < hp.HitsLeft ? fullHeart : emptyHeart;
                GUI.DrawTexture(new Rect(20f + i * (size + space), 16f, size, size), tex, ScaleMode.ScaleToFit, true);
            }
            return 16f + size;
        }

        const float w = 80f, h = 30f, gap = 8f;
        float x = 20f, y = 20f;

        GUI.Label(new Rect(x, y - 2f, 70f, h + 4f), "LIVES", labelLeft);
        x += 74f;

        for (int i = 0; i < hp.maxHits; i++)
        {
            var r = new Rect(x + i * (w + gap), y, w, h);
            bool alive = i < hp.HitsLeft;
            Fill(new Rect(r.x - 2f, r.y - 2f, r.width + 4f, r.height + 4f), new Color(1f, 1f, 1f, 0.9f));
            Fill(r, alive ? new Color(0.2f, 0.8f, 0.25f, 0.95f) : new Color(0.08f, 0.08f, 0.08f, 0.9f));
        }
        return y + h;
    }

    void DrawScore(float top)
    {
        float y = top + 8f;
        ShadowLabel(new Rect(20f, y, 320f, 30f), "SCORE  " + GameScore.Score, scoreStyle);
        ShadowLabel(new Rect(20f, y + 28f, 320f, 26f), "HIGH SCORE  " + GameScore.HighScore, highStyle);
    }

    static void ShadowLabel(Rect r, string text, GUIStyle style)
    {
        var old = style.normal.textColor;
        style.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
        GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), text, style);
        style.normal.textColor = old;
        GUI.Label(r, text, style);
    }

    void DrawWeaponIcon()
    {
        if (gunIcon == null && catIcon == null) return;
        if ((gun == null || melee == null) && Time.unscaledTime >= nextLookup)
        {
            nextLookup = Time.unscaledTime + 1f;
            if (gun == null) gun = FindFirstObjectByType<GunController>();
            if (melee == null) melee = FindFirstObjectByType<MeleeController>();
        }
        bool bat = melee != null && melee.IsBatEquipped;
        var icon = bat ? catIcon : gunIcon;
        if (icon == null) return;
        float s = weaponIconSize;
        GUI.DrawTexture(new Rect(UiScale.Width - s - 24f, UiScale.Height - s - 24f, s, s), icon, ScaleMode.ScaleToFit, true);
    }

    void DrawClock()
    {
        var dn = DayNightSwitch.Instance;
        if (dn == null) return;

        if (toasterIcon == null)
        {
            if (sunIcon == null && moonIcon == null)
            {
                string text = (dn.IsDay ? "DAY  " : "NIGHT  ") + DayNightSwitch.Format(dn.PhaseSecondsLeft);
                if (!dn.Ready) text += "\nPedestal recharging  " + DayNightSwitch.Format(dn.CooldownLeft);
                GUI.Label(new Rect(UiScale.Width - 320f, 14f, 300f, 60f), text, labelRight);
                return;
            }

            var only = dn.IsDay ? sunIcon : moonIcon;
            if (only != null) GUI.DrawTexture(new Rect(UiScale.Width - 20f - pedestalIconSize, 16f, pedestalIconSize, pedestalIconSize), only, ScaleMode.ScaleToFit, true);
            return;
        }

        float s = pedestalIconSize, u = s / 16f;
        float x = UiScale.Width - 20f - s;
        float y = 12f + Mathf.Max(0f, popPixels + bobPixels - 3f) * u;
        var toaster = new Rect(x, y, s, s);

        DrawOrb(sunIcon, dn.HudOut(true), toaster, u, dn.bobSpeed);
        DrawOrb(moonIcon, dn.HudOut(false), toaster, u, dn.bobSpeed);

        GUI.DrawTexture(toaster, toasterIcon, ScaleMode.ScaleToFit, true);
        if (dn.Ready && toasterReadyIcon != null)
            GUI.DrawTexture(toaster, toasterReadyIcon, ScaleMode.ScaleToFit, true);
    }

    void DrawOrb(Texture2D icon, float out01, Rect toaster, float u, float bobSpeed)
    {
        if (icon == null || out01 <= 0.001f) return;
        float bob = Mathf.Sin(Time.time * bobSpeed * Mathf.PI * 2f) * bobPixels * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((out01 - 0.3f) / 0.7f));
        float rise = Mathf.Round(out01 * popPixels + bob) * u;
        GUI.DrawTexture(new Rect(toaster.x, toaster.y - rise, toaster.width, toaster.height), icon, ScaleMode.ScaleToFit, true);
    }

    void DrawHitFlash(PlayerHealth hp)
    {
        float age = Time.unscaledTime - hp.LastHitTime;
        if (age < 0.35f && !hp.IsDead)
            Fill(new Rect(0f, 0f, UiScale.Width, UiScale.Height), new Color(1f, 0f, 0f, 0.35f * (1f - age / 0.35f)));
    }

    void DrawDeathScreen(PlayerHealth hp)
    {
        Fill(new Rect(0f, 0f, UiScale.Width, UiScale.Height), new Color(0f, 0f, 0f, 0.75f));
        float top = UiScale.Height * 0.28f;
        GUI.Label(new Rect(0f, top, UiScale.Width, 90f), "YOU DIED", title);

        GUI.Label(new Rect(0f, top + 92f, UiScale.Width, 36f), "SCORE  " + GameScore.Score + "      HIGH SCORE  " + GameScore.HighScore, deathScoreStyle);
        if (GameScore.NewHighScore && GameScore.Score > 0)
            GUI.Label(new Rect(0f, top + 128f, UiScale.Width, 32f), "NEW HIGH SCORE!", newHighStyle);

        var retry = new Rect(UiScale.Width * 0.5f - 110f, top + 176f, 220f, 54f);
        if (GUI.Button(retry, "Retry  (R)", button) || HouseInput.RetryPressed())
        {
            hp.Retry();
            return;
        }

        var menu = new Rect(retry.x, retry.yMax + 14f, retry.width, retry.height);
        if (GUI.Button(menu, "Main Menu", button))
            MainMenu.ReturnToMenu();
    }

    static void Fill(Rect r, Color c)
    {
        var old = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = old;
    }

    void EnsureStyles()
    {
        if (label != null) return;
        label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 15, fontStyle = FontStyle.Bold };
        label.normal.textColor = Color.white;

        labelLeft = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontSize = 15, fontStyle = FontStyle.Bold };
        labelLeft.normal.textColor = Color.white;

        labelRight = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperRight, fontSize = 16, fontStyle = FontStyle.Bold };
        labelRight.normal.textColor = Color.white;

        title = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 72, fontStyle = FontStyle.Bold };
        title.normal.textColor = new Color(0.85f, 0.1f, 0.1f);

        button = new GUIStyle(GUI.skin.button) { fontSize = 24, fontStyle = FontStyle.Bold };

        scoreStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontSize = 22, fontStyle = FontStyle.Bold };
        scoreStyle.normal.textColor = Color.white;
        highStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontSize = 16, fontStyle = FontStyle.Bold };
        highStyle.normal.textColor = new Color(1f, 0.85f, 0.3f);
        deathScoreStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 26, fontStyle = FontStyle.Bold };
        deathScoreStyle.normal.textColor = Color.white;
        newHighStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 22, fontStyle = FontStyle.Bold };
        newHighStyle.normal.textColor = new Color(1f, 0.85f, 0.3f);
    }
}
