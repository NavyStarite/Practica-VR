using System.Collections;
using UnityEngine;

public class Microwave : MonoBehaviour, IInteractable
{
    [Header("Cooking")]
    public float cookSeconds = 10f;
    public float duckDegreesPerSecond = 180f;

    [Header("Window")]
    [Range(0f, 1f)] public float windowAlpha = 0.25f;

    [Header("Duck inside")]
    public GameObject duckPrefab;
    public float duckHeight = 0f;
    public Vector3 duckOffset = Vector3.zero;

    AudioSource source;
    Transform duck;
    Vector3 duckCentre;
    bool running;
    Coroutine routine;

    public string Prompt => running ? "Stop microwave" : "Start microwave";

    void Awake()
    {
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.minDistance = 1f;
        source.maxDistance = 15f;

        MakeWindowTransparent();
    }

    void Start()
    {
        PlaceDuck();
    }

    void MakeWindowTransparent()
    {
        foreach (var r in GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.materials;
            bool changed = false;
            for (int i = 0; i < mats.Length; i++)
                if (mats[i] != null && mats[i].name.ToLower().Contains("glass")) { SurfaceUtil.MakeTransparent(mats[i], windowAlpha); changed = true; }
            if (changed) r.materials = mats;
        }
    }

    void PlaceDuck()
    {
        duckPrefab = HousePrefabs.Get("MicrowaveDuck", duckPrefab);
        if (duckPrefab == null) { Debug.LogWarning("Microwave: no duck prefab assigned. Run Tools > House > Set Up Scene."); return; }
        var rend = GetComponent<Renderer>();
        if (rend == null) return;
        Bounds box = rend.bounds;

        var copy = Instantiate(duckPrefab);
        copy.transform.SetParent(null, true);
        foreach (var c in copy.GetComponentsInChildren<Collider>()) Destroy(c);
        foreach (var rb in copy.GetComponentsInChildren<Rigidbody>()) Destroy(rb);
        foreach (var mb in copy.GetComponentsInChildren<MonoBehaviour>()) Destroy(mb);
        copy.name = "Microwave duck";
        copy.SetActive(true);
        duck = copy.transform;

        var renderers = copy.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;

        Vector3 cavity = box.center;
        float windowHeight = box.size.y * 0.6f;
        float floorY = box.min.y + box.size.y * 0.2f;
        if (TryWindowBounds(rend, out Bounds glass))
        {
            bool thinIsX = glass.size.x < glass.size.z;
            float glassPlane = thinIsX ? glass.center.x : glass.center.z;
            float bodyMin = thinIsX ? box.min.x : box.min.z, bodyMax = thinIsX ? box.max.x : box.max.z;
            float back = Mathf.Abs(glassPlane - bodyMin) < Mathf.Abs(glassPlane - bodyMax) ? bodyMax : bodyMin;
            float depth = (glassPlane + back) * 0.5f;
            cavity = thinIsX ? new Vector3(depth, glass.center.y, glass.center.z) : new Vector3(glass.center.x, glass.center.y, depth);
            windowHeight = glass.size.y;
            floorY = glass.min.y + glass.size.y * 0.08f;

            if (TryDish(rend, glass, thinIsX, glassPlane, back, out Vector3 dishCentre, out float dishTop))
            {
                cavity = new Vector3(dishCentre.x, cavity.y, dishCentre.z);
                floorY = dishTop;
            }
        }

        float want = duckHeight > 0.01f ? duckHeight : windowHeight * 0.45f;
        Bounds b = BoundsOf(renderers);
        if (b.size.y > 0.001f) duck.localScale *= want / b.size.y;

        b = BoundsOf(renderers);
        Vector3 target = cavity + duckOffset;
        duck.position += new Vector3(target.x - b.center.x, (floorY + duckOffset.y) - b.min.y, target.z - b.center.z);

        duckCentre = BoundsOf(renderers).center;
    }

    static bool TryDish(Renderer rend, Bounds glass, bool thinIsX, float glassPlane, float back, out Vector3 centre, out float top)
    {
        centre = Vector3.zero;
        top = 0f;
        var mf = rend.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return false;
        Vector3[] v;
        try { v = mf.sharedMesh.vertices; } catch { return false; }

        float lo = Mathf.Min(glassPlane, back), hi = Mathf.Max(glassPlane, back);
        float margin = (hi - lo) * 0.04f;
        float sideMin = thinIsX ? glass.min.z : glass.min.x;
        float sideMax = thinIsX ? glass.max.z : glass.max.x;
        float bottom = rend.bounds.min.y, middle = glass.center.y;

        bool any = false;
        float best = float.MinValue;
        foreach (var p in v)
        {
            Vector3 w = rend.transform.TransformPoint(p);
            float depth = thinIsX ? w.x : w.z;
            float side = thinIsX ? w.z : w.x;
            if (depth < lo + margin || depth > hi - margin) continue;
            if (side < sideMin || side > sideMax) continue;
            if (w.y < bottom || w.y > middle) continue;
            if (w.y > best) { best = w.y; any = true; }
        }
        if (!any) return false;

        bool first = true;
        Bounds plate = new Bounds(Vector3.zero, Vector3.zero);
        foreach (var p in v)
        {
            Vector3 w = rend.transform.TransformPoint(p);
            float depth = thinIsX ? w.x : w.z;
            float side = thinIsX ? w.z : w.x;
            if (depth < lo || depth > hi) continue;
            if (side < sideMin || side > sideMax) continue;
            if (Mathf.Abs(w.y - best) > 0.004f) continue;
            if (first) { plate = new Bounds(w, Vector3.zero); first = false; }
            else plate.Encapsulate(w);
        }
        if (first) return false;
        centre = plate.center;
        top = best;
        return true;
    }

    static bool TryWindowBounds(Renderer rend, out Bounds result)
    {
        result = new Bounds();
        var mf = rend.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return false;
        var mesh = mf.sharedMesh;
        var mats = rend.sharedMaterials;
        Vector3[] v;
        try { v = mesh.vertices; } catch { return false; }
        bool any = false;
        for (int s = 0; s < mats.Length && s < mesh.subMeshCount; s++)
        {
            if (mats[s] == null || !mats[s].name.ToLower().Contains("glass")) continue;
            foreach (int i in mesh.GetIndices(s))
            {
                Vector3 w = rend.transform.TransformPoint(v[i]);
                if (!any) { result = new Bounds(w, Vector3.zero); any = true; } else result.Encapsulate(w);
            }
        }
        return any;
    }

    static Bounds BoundsOf(Renderer[] renderers)
    {
        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
        return b;
    }

    public void Interact(Transform player)
    {
        if (running) { Stop(); return; }
        routine = StartCoroutine(Cook());
    }

    void Stop()
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;
        source.Stop();
        running = false;
    }

    IEnumerator Cook()
    {
        running = true;

        var audio = HouseAudio.Instance;
        if (audio != null && audio.microwaveClip != null)
        {
            source.clip = audio.microwaveClip;
            source.volume = audio.sfxVolume;
            source.loop = audio.microwaveClip.length < cookSeconds;
            source.Play();
        }
        else Debug.LogWarning("Microwave: no microwave clip. Check the HouseAudio object in the scene.");

        for (float t = 0f; t < cookSeconds; t += Time.deltaTime)
        {
            if (duck != null) duck.RotateAround(duckCentre, Vector3.up, duckDegreesPerSecond * Time.deltaTime);
            yield return null;
        }

        source.Stop();
        running = false;
        routine = null;
    }
}
