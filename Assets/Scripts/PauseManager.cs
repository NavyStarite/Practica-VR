using UnityEngine;

public class PauseManager : MonoBehaviour
{
    public static PauseManager Instance { get; private set; }

    public static bool IsPaused { get; private set; }

    public bool pauseWhenFocusLost = false;

    GUIStyle title, button, hint;
    float timeScaleBeforePause = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { IsPaused = false; Instance = null; }

    void Awake()
    {
        Instance = this;

        IsPaused = false;
        AudioListener.pause = false;
    }

    void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
            if (IsPaused) { IsPaused = false; AudioListener.pause = false; }
        }
    }

    void Update()
    {
        var hp = PlayerHealth.Instance;
        if (hp != null && hp.IsDead) return;

        if (HouseInput.EscapePressed())
        {
            if (IsPaused) Resume();
            else Pause();
        }
    }

    void OnApplicationFocus(bool focused)
    {
        if (!focused && pauseWhenFocusLost && !IsPaused)
        {
            var hp = PlayerHealth.Instance;
            if (hp == null || !hp.IsDead) Pause();
        }
    }

    public void Pause()
    {
        if (IsPaused) return;
        IsPaused = true;
        timeScaleBeforePause = Time.timeScale > 0f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void Resume()
    {
        if (!IsPaused) return;
        IsPaused = false;
        Time.timeScale = timeScaleBeforePause;
        AudioListener.pause = false;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    public void Restart()
    {
        IsPaused = false;
        AudioListener.pause = false;
        Time.timeScale = 1f;
        var hp = PlayerHealth.Instance;
        if (hp != null) hp.Retry();
        else UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
    }

    public void Quit() { MainMenu.ReturnToMenu(); }

    public static void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void OnGUI()
    {
        if (VRMode.Active) return;
        if (!IsPaused) return;
        var hp = PlayerHealth.Instance;
        if (hp != null && hp.IsDead) return;

        EnsureStyles();
        GUI.depth = -2000;

        var old = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.6f);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = old;

        float cx = Screen.width * 0.5f;
        float top = Screen.height * 0.22f;
        GUI.Label(new Rect(0f, top, Screen.width, 90f), "PAUSED", title);

        const float w = 260f, h = 54f, gap = 14f;
        float y = top + 120f;
        if (GUI.Button(new Rect(cx - w * 0.5f, y, w, h), "Resume  (Esc)", button)) Resume();
        y += h + gap;
        if (GUI.Button(new Rect(cx - w * 0.5f, y, w, h), "Restart", button)) { Restart(); return; }
        y += h + gap;
        if (GUI.Button(new Rect(cx - w * 0.5f, y, w, h), "Main Menu", button)) { MainMenu.ReturnToMenu(); return; }
        y += h + gap * 2f;

        GUI.Label(new Rect(cx - 300f, y, 600f, 120f),
            "WASD move   Shift sprint   Space jump\nE interact   Left click shoot / throw   Q switch weapon", hint);
    }

    void EnsureStyles()
    {
        if (title != null) return;
        title = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 72, fontStyle = FontStyle.Bold };
        title.normal.textColor = Color.white;
        button = new GUIStyle(GUI.skin.button) { fontSize = 24, fontStyle = FontStyle.Bold };
        hint = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontSize = 16 };
        hint.normal.textColor = new Color(1f, 1f, 1f, 0.8f);
    }
}
