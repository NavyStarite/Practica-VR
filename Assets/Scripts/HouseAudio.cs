using System.Collections;
using UnityEngine;

public class HouseAudio : MonoBehaviour
{
    public static HouseAudio Instance { get; private set; }

    [Header("Sound effects")]
    public AudioClip clickClip;
    public AudioClip microwaveClip;
    public AudioClip gunClip;
    public AudioClip hitClip;
    public AudioClip electricKickClip;
    public AudioClip ghostStabClip;
    public AudioClip ghostNearClip;
    public AudioClip meowClip;
    public AudioClip toiletClip;
    public AudioClip faucetClip;
    public AudioClip crunchClip;
    public AudioClip footstepsClip;
    public AudioClip jumpClip;
    public AudioClip mrpMoveClip;
    public AudioClip pedestalClip;
    [Range(0f, 1f)] public float sfxVolume = 1f;

    [Header("Background music")]
    public AudioClip dayMusic;
    public AudioClip nightMusic;
    public AudioClip deathMusic;
    [Range(0f, 1f)] public float musicVolume = 0.4f;
    public float fadeSeconds = 1.5f;

    AudioSource music;
    AudioSource sfxSource;
    bool? isDay;
    bool dead;
    Coroutine fade;

    static bool musicOff;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { musicOff = false; }

    public bool MusicOn => !musicOff;

    void Awake()
    {
        Instance = this;
        music = gameObject.AddComponent<AudioSource>();
        music.loop = true;
        music.playOnAwake = false;
        music.spatialBlend = 0f;
        music.volume = 0f;

        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        sfxSource.spatialBlend = 0f;
    }

    void Start()
    {
        if (!isDay.HasValue) SetDay(true);
#if UNITY_EDITOR

        if (crunchClip == null) crunchClip = EditorLoad("crunch");
        if (footstepsClip == null) footstepsClip = EditorLoad("footsteps");
        if (jumpClip == null) jumpClip = EditorLoad("jump");
        if (mrpMoveClip == null) mrpMoveClip = EditorLoad("808-shot-gravity_C");
        if (pedestalClip == null) pedestalClip = EditorLoad("pedestal");

        if (deathMusic == null || Letters(deathMusic.name) == Letters("I just Wanna Be loved"))
        {
            var d = EditorLoad("AreWeDeadYet");
            if (d != null) deathMusic = d;
        }
#endif
    }

#if UNITY_EDITOR
    static string Letters(string n) { var sb = new System.Text.StringBuilder(); foreach (char c in n) if (char.IsLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c)); return sb.ToString(); }

    static AudioClip EditorLoad(string fileName)
    {
        foreach (var guid in UnityEditor.AssetDatabase.FindAssets("t:AudioClip"))
        {
            string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
            if (path.StartsWith("Packages/")) continue;
            if (Letters(System.IO.Path.GetFileNameWithoutExtension(path)) == Letters(fileName))
                return UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }
        Debug.LogWarning("HouseAudio: sound '" + fileName + "' not found under Assets.");
        return null;
    }
#endif

    static void PlayAt(AudioClip clip, Vector3 position, float volumeScale = 1f)
    {
        if (Instance != null && clip != null)
            AudioSource.PlayClipAtPoint(clip, position, Instance.sfxVolume * volumeScale);
    }

    public static void PlayClick(Vector3 position) { if (Instance != null) PlayAt(Instance.clickClip, position); }
    public static void PlaySplash(Vector3 position) { if (Instance != null) PlayAt(Instance.gunClip, position, 0.7f); }
    public static void PlayHit(Vector3 position) { if (Instance != null) PlayAt(Instance.hitClip, position); }
    public static void PlayElectricKick(Vector3 position) { if (Instance != null) PlayAt(Instance.electricKickClip, position, 0.8f); }
    public static void PlayGhostNear(Vector3 position) { if (Instance != null) PlayAt(Instance.ghostNearClip, position, 1f); }
    public static void PlayGhostStab(Vector3 position) { if (Instance != null) PlayAt(Instance.ghostStabClip, position, 0.9f); }
    public static void PlayMeow(Vector3 position) { if (Instance != null) PlayAt(Instance.meowClip, position, 0.9f); }

    public static void PlayCrunch(Vector3 position)
    {
        if (Instance == null) return;
        PlayAt(Instance.crunchClip != null ? Instance.crunchClip : Instance.clickClip, position, 1f);
    }

    public static void PlayPedestal(bool fallbackToClick = true)
    {
        if (Instance == null) return;
        var clip = Instance.pedestalClip != null ? Instance.pedestalClip : (fallbackToClick ? Instance.clickClip : null);
        if (clip != null && Instance.sfxSource != null) Instance.sfxSource.PlayOneShot(clip, Instance.sfxVolume);
    }
    public static void PlayJump(Vector3 position) { if (Instance != null) PlayAt(Instance.jumpClip, position, 0.8f); }

    public static void PlayMrPMove(Vector3 position) { if (Instance != null) PlayAt(Instance.mrpMoveClip, position, 0.9f); }

    public static void PlayEnemyShot(Vector3 position) { if (Instance != null) PlayAt(Instance.gunClip, position, 0.55f); }

    public static void PlayEnemyContact(AudioClip clip)
    {
        if (Instance == null) return;
        var c = clip != null ? clip : Instance.hitClip;
        if (c != null) Instance.sfxSource.PlayOneShot(c, Instance.sfxVolume);
    }

    public void SetDay(bool day)
    {
        if (dead || isDay == day) return;
        isDay = day;
        if (musicOff) return;
        StartFade(day ? dayMusic : nightMusic, true, fadeSeconds);
    }

    public void SetMusicOn(bool on)
    {
        if (musicOff == !on) return;
        musicOff = !on;
        if (dead || !isDay.HasValue) return;
        if (on) StartFade(isDay.Value ? dayMusic : nightMusic, true, 0.6f);
        else StartFade(null, true, 0.4f);
    }

    public bool ToggleMusic()
    {
        SetMusicOn(musicOff);
        return MusicOn;
    }

    public void PlayDeath()
    {
        if (dead) return;
        dead = true;
        StartFade(deathMusic, false, 0.4f);
    }

    void StartFade(AudioClip next, bool loop, float seconds)
    {
        if (fade != null) StopCoroutine(fade);
        fade = StartCoroutine(Crossfade(next, loop, seconds));
    }

    IEnumerator Crossfade(AudioClip next, bool loop, float seconds)
    {
        float half = Mathf.Max(0.01f, seconds * 0.5f);

        float startVolume = music.volume;
        for (float t = 0f; t < half; t += Time.unscaledDeltaTime)
        {
            while (PauseManager.IsPaused) yield return null;
            music.volume = Mathf.Lerp(startVolume, 0f, t / half);
            yield return null;
        }
        music.volume = 0f;
        music.Stop();

        music.clip = next;
        music.loop = loop;
        if (next == null) yield break;
        music.Play();
        for (float t = 0f; t < half; t += Time.unscaledDeltaTime)
        {
            while (PauseManager.IsPaused) yield return null;
            music.volume = Mathf.Lerp(0f, musicVolume, t / half);
            yield return null;
        }
        music.volume = musicVolume;
    }
}
