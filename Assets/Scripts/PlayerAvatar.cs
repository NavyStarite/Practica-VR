using System.Collections.Generic;
using UnityEngine;

public class PlayerAvatar : MonoBehaviour
{
    public const string LayerName = "PlayerBody";

    public GameObject duckPrefab;
    public string frontMaterial = "Beak";
    public bool flipFront;
    public float height = 0f;

    static readonly List<Renderer> parts = new List<Renderer>();
    static int bodyLayer = -1;

    public static int BodyMask => bodyLayer >= 0 ? 1 << bodyLayer : 0;

    void Start()
    {
        Build();
    }

    void OnDestroy()
    {
        parts.Clear();
        bodyLayer = -1;
    }

    void Build()
    {
        duckPrefab = HousePrefabs.Get("PlayerDuck", duckPrefab);
        if (duckPrefab == null) { Debug.LogWarning("PlayerAvatar: no duck prefab assigned. Run Tools > House > Set Up Scene."); return; }

        bool hasFront = ModelDirection.Front(duckPrefab.transform, frontMaterial, out Vector3 frontDirection);
        if (flipFront) frontDirection = -frontDirection;

        var duck = Instantiate(duckPrefab);
        duck.name = "PlayerDuck";
        duck.transform.SetParent(null, true);
        duck.SetActive(true);
        foreach (var c in duck.GetComponentsInChildren<Collider>()) Destroy(c);
        foreach (var rb in duck.GetComponentsInChildren<Rigidbody>()) Destroy(rb);
        duck.transform.SetParent(transform, true);

        if (hasFront)
        {
            float yaw = Vector3.SignedAngle(frontDirection, transform.forward, Vector3.up);
            duck.transform.rotation = Quaternion.AngleAxis(yaw, Vector3.up) * duck.transform.rotation;
        }

        var renderers = duck.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;
        if (height > 0.01f)
        {
            float current = BoundsOf(renderers).size.y;
            if (current > 0.01f) duck.transform.localScale *= height / current;
        }

        Bounds b = BoundsOf(renderers);
        Vector3 feet = transform.position;
        var health = GetComponent<PlayerHealth>();
        if (health != null) feet = health.Feet;
        duck.transform.position += new Vector3(feet.x - b.center.x, feet.y - b.min.y, feet.z - b.center.z);

        parts.Clear();
        parts.AddRange(renderers);

        bodyLayer = LayerMask.NameToLayer(LayerName);
        if (bodyLayer >= 0)
        {
            foreach (var t in duck.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = bodyLayer;

            foreach (var cam in GetComponentsInChildren<Camera>(true)) cam.cullingMask &= ~(1 << bodyLayer);
        }
        else
        {
            Debug.LogWarning("PlayerAvatar: layer '" + LayerName + "' doesn't exist (run Tools > House > Set Up Scene). Using the shadow-mode fallback.");
            SetMirrorVisible(false);
        }
    }

    static Bounds BoundsOf(Renderer[] renderers)
    {
        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
        return b;
    }

    public static void SetMirrorVisible(bool visible)
    {
        if (bodyLayer >= 0) return;
        for (int i = 0; i < parts.Count; i++)
        {
            if (parts[i] == null) continue;
            parts[i].shadowCastingMode = visible
                ? UnityEngine.Rendering.ShadowCastingMode.On
                : UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            parts[i].receiveShadows = visible;
        }
    }
}
