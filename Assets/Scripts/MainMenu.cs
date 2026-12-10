using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenu : MonoBehaviour
{

    public const string MenuSceneName = "MainMenu";

    public string gameSceneName = "";
    public string gameTitle = "";
    public string subtitle = "A night in the house";

    GUIStyle title, sub, button, hint;
    AsyncOperation loading;

    void Awake()
    {

        Time.timeScale = 1f;
        AudioListener.pause = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void Update()
    {
        if (loading == null && HouseInput.EnterPressed()) StartGame();
    }

    public void StartGame()
    {
        if (loading != null) return;
        if (!string.IsNullOrEmpty(gameSceneName) && Application.CanStreamedLevelBeLoaded(gameSceneName))
            loading = SceneManager.LoadSceneAsync(gameSceneName);
        else if (SceneManager.sceneCountInBuildSettings > 1)
            loading = SceneManager.LoadSceneAsync(1);
        else
            Debug.LogError("MainMenu: no game scene to load. Run Tools > House > Create Main Menu Scene (it adds the menu and the game scene to Build Settings), or type the game scene's name in 'Game Scene Name'.");
    }

    public static void ReturnToMenu()
    {
        Time.timeScale = 1f;
        AudioListener.pause = false;
        if (Application.CanStreamedLevelBeLoaded(MenuSceneName)) SceneManager.LoadScene(MenuSceneName);
        else if (SceneManager.GetActiveScene().buildIndex != 0 && SceneManager.sceneCountInBuildSettings > 0) SceneManager.LoadScene(0);
        else Debug.LogError("MainMenu: the '" + MenuSceneName + "' scene is not in Build Settings. Run Tools > House > Create Main Menu Scene.");
    }

    void OnGUI()
    {
        if (VRMode.Active) return;
        EnsureStyles();
        var old = GUI.color;
        GUI.color = new Color(0.04f, 0.04f, 0.07f, 1f);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = old;

        float cx = Screen.width * 0.5f;
        float top = Screen.height * 0.16f;
        string name = string.IsNullOrEmpty(gameTitle) ? Application.productName : gameTitle;
        GUI.Label(new Rect(0f, top, Screen.width, 100f), name.ToUpperInvariant(), title);
        GUI.Label(new Rect(0f, top + 95f, Screen.width, 40f), subtitle, sub);

        if (loading != null)
        {
            GUI.Label(new Rect(0f, top + 200f, Screen.width, 60f), "Loading...", sub);
            return;
        }

        const float w = 280f, h = 58f, gap = 16f;
        float y = top + 190f;
        if (GUI.Button(new Rect(cx - w * 0.5f, y, w, h), "Start  (Enter)", button)) { StartGame(); return; }
        y += h + gap;
        if (GUI.Button(new Rect(cx - w * 0.5f, y, w, h), "Quit", button)) PauseManager.QuitGame();
        y += h + gap * 2f;

        GUI.Label(new Rect(cx - 320f, y, 640f, 120f),
            "WASD move   Shift sprint   Space jump   Esc pause\nE interact   Left click shoot / throw   Q switch weapon", hint);
    }

    void EnsureStyles()
    {
        if (title != null) return;
        title = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 80, fontStyle = FontStyle.Bold };
        title.normal.textColor = Color.white;
        sub = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 24, fontStyle = FontStyle.Italic };
        sub.normal.textColor = new Color(1f, 1f, 1f, 0.7f);
        button = new GUIStyle(GUI.skin.button) { fontSize = 26, fontStyle = FontStyle.Bold };
        hint = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontSize = 16 };
        hint.normal.textColor = new Color(1f, 1f, 1f, 0.8f);
    }
}
