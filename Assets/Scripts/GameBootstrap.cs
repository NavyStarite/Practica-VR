using UnityEngine;
using UnityEngine.SceneManagement;

public static class GameBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void First() { Ensure(); }

    static void OnLoaded(Scene scene, LoadSceneMode mode) { Ensure(); }

    static void Ensure()
    {
        if (Object.FindFirstObjectByType<MainMenu>() != null) return;
        GameObject player = null;
        var health = Object.FindFirstObjectByType<PlayerHealth>();
        if (health != null) player = health.gameObject;
        else
        {
            try { player = GameObject.FindGameObjectWithTag("Player"); } catch (UnityException) { }
            if (player == null)
            {
                var cc = Object.FindFirstObjectByType<CharacterController>();
                if (cc != null) player = cc.gameObject;
            }
            if (player != null) { player.AddComponent<PlayerHealth>(); Debug.Log("GameBootstrap: added PlayerHealth to the Player."); }
            else Debug.LogWarning("GameBootstrap: no Player found (tag it 'Player' or give it a CharacterController).");
        }

        if (Object.FindFirstObjectByType<GameHUD>() == null)
            new GameObject("GameHUD").AddComponent<GameHUD>();

        if (Object.FindFirstObjectByType<PauseManager>() == null)
            new GameObject("PauseManager").AddComponent<PauseManager>();

        if (player == null) return;

        var interactor = player.GetComponentInChildren<Interactor>(true);
        if (interactor != null)
        {
            if (interactor.GetComponent<ObjectHolder>() == null) interactor.gameObject.AddComponent<ObjectHolder>();
            if (interactor.GetComponent<GunController>() == null)
            {
                interactor.gameObject.AddComponent<GunController>();
                Debug.Log("GameBootstrap: added the gun.");
            }
            if (interactor.GetComponent<MeleeController>() == null)
            {
                interactor.gameObject.AddComponent<MeleeController>();
                Debug.Log("GameBootstrap: added the Cat Bat.");
            }
        }
        if (player.GetComponent<PlayerAvatar>() == null) player.AddComponent<PlayerAvatar>();

        if (Object.FindFirstObjectByType<NightSpawner>() == null)
            new GameObject("NightSpawner").AddComponent<NightSpawner>();
    }
}
