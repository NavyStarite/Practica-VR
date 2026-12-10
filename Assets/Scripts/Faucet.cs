using UnityEngine;

public class Faucet : MonoBehaviour, IInteractable
{
    public string metalMaterial = "metal";
    public float hitboxPadding = 0.05f;
    public bool loopWhileOn = true;

    const string InteractableTag = "Interactable";

    AudioSource source;
    bool running;

    public bool IsOn => running;
    public string Prompt => running ? "Turn faucet off" : "Turn faucet on";

    void Start()
    {
        BuildHitbox();
    }

    void BuildHitbox()
    {
        var rend = GetComponent<Renderer>();
        var mf = GetComponent<MeshFilter>();
        if (rend == null || mf == null || mf.sharedMesh == null) { Debug.LogWarning("Faucet: it must sit on the Counter mesh."); return; }

        Bounds box;
        if (!MetalBounds(rend, mf.sharedMesh, out box))
        {
            Debug.LogWarning("Faucet: no material containing '" + metalMaterial + "' on the counter (or the mesh isn't readable), so there is no faucet to click.");
            return;
        }
        box.Expand(hitboxPadding * 2f);

        var go = new GameObject("Faucet hit box");
        go.transform.position = box.center;
        var col = go.AddComponent<BoxCollider>();
        col.size = box.size;

        try { go.tag = InteractableTag; }
        catch (UnityException) { Debug.LogError("Faucet: the tag '" + InteractableTag + "' doesn't exist. Run Tools > House > Set Up Scene."); }

        var relay = go.AddComponent<InteractableRelay>();
        relay.target = this;

        source = go.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.minDistance = 1f;
        source.maxDistance = 12f;
    }

    bool MetalBounds(Renderer rend, Mesh mesh, out Bounds result)
    {
        result = new Bounds();
        Vector3[] v;
        try { v = mesh.vertices; } catch { return false; }
        var mats = rend.sharedMaterials;
        bool any = false;
        for (int s = 0; s < mats.Length && s < mesh.subMeshCount; s++)
        {
            if (mats[s] == null || !mats[s].name.ToLowerInvariant().Contains(metalMaterial.ToLowerInvariant())) continue;
            foreach (int i in mesh.GetIndices(s))
            {
                Vector3 w = rend.transform.TransformPoint(v[i]);
                if (!any) { result = new Bounds(w, Vector3.zero); any = true; }
                else result.Encapsulate(w);
            }
        }
        return any;
    }

    public void Interact(Transform player)
    {
        if (source == null) return;
        if (running) { TurnOff(); return; }

        var audio = HouseAudio.Instance;
        running = true;
        if (audio != null && audio.faucetClip != null)
        {
            source.clip = audio.faucetClip;
            source.volume = audio.sfxVolume;
            source.loop = loopWhileOn;
            source.Play();
        }
        else Debug.LogWarning("Faucet: no faucet clip. Put faucet.wav under Assets and run Tools > House > Set Up Scene (or drag it onto the HouseAudio object).");
    }

    void TurnOff()
    {
        running = false;
        source.Stop();
    }

    void Update()
    {

        if (running && source != null && !loopWhileOn && !source.isPlaying) running = false;
    }
}
