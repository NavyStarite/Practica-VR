using System.Collections;
using UnityEngine;

public class Toilet : MonoBehaviour, IInteractable
{
    public Transform handle;
    public float handleDip = 0.015f;
    public float handleSeconds = 0.3f;

    AudioSource source;
    bool flushing;
    Vector3 handleStart;

    public string Prompt => flushing ? "Flushing..." : "Flush toilet";

    void Awake()
    {
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 1f;
        source.minDistance = 1f;
        source.maxDistance = 15f;

        if (handle == null)
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name == "Handle") { handle = t; break; }
        if (handle != null) handleStart = handle.position;
    }

    public void Interact(Transform player)
    {
        if (flushing) return;
        StartCoroutine(Flush());
    }

    IEnumerator Flush()
    {
        flushing = true;

        var audio = HouseAudio.Instance;
        AudioClip clip = audio != null ? audio.toiletClip : null;
        if (clip != null)
        {
            source.clip = clip;
            source.volume = audio.sfxVolume;
            source.Play();
        }
        else Debug.LogWarning("Toilet: no toilet clip. Put toilet.wav under Assets and run Tools > House > Set Up Scene (or drag it onto the HouseAudio object).");

        if (handle != null)
        {
            for (float t = 0f; t < handleSeconds; t += Time.deltaTime)
            {
                float k = Mathf.Sin(Mathf.Clamp01(t / handleSeconds) * Mathf.PI);
                handle.position = handleStart + Vector3.down * (handleDip * k);
                yield return null;
            }
            handle.position = handleStart;
        }

        while (source.isPlaying) yield return null;

        flushing = false;
    }
}
