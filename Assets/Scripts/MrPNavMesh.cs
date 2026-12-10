using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class MrPNavMesh : MonoBehaviour
{
    static MrPNavMesh instance;
    static bool failed;

    NavMeshData data;
    NavMeshDataInstance handle;

    public static bool Ready => instance != null;

    public static void Ensure(Transform root, float agentRadius, float agentHeight)
    {
        if (instance != null || failed) return;
        var go = new GameObject("MrP NavMesh");
        var nav = go.AddComponent<MrPNavMesh>();
        if (!nav.Build(root, agentRadius, agentHeight))
        {
            failed = true;
            Destroy(go);
            return;
        }
        instance = nav;
    }

    bool Build(Transform root, float agentRadius, float agentHeight)
    {
        try
        {
            var sources = new List<NavMeshBuildSource>();
            var markups = new List<NavMeshBuildMarkup>();
            foreach (var door in FindObjectsByType<Door>(FindObjectsSortMode.None))
                markups.Add(new NavMeshBuildMarkup { root = door.transform, ignoreFromBuild = true });

            Bounds area;
            if (root != null)
            {
                var renderers = root.GetComponentsInChildren<Renderer>();
                if (renderers.Length == 0) return false;
                area = renderers[0].bounds;
                foreach (var r in renderers) area.Encapsulate(r.bounds);
                NavMeshBuilder.CollectSources(root, ~0, NavMeshCollectGeometry.RenderMeshes, 0, markups, sources);
            }
            else
            {
                area = new Bounds(Vector3.zero, new Vector3(200f, 100f, 200f));
                NavMeshBuilder.CollectSources(area, ~0, NavMeshCollectGeometry.RenderMeshes, 0, markups, sources);
            }
            if (sources.Count == 0) { Debug.LogWarning("MrPNavMesh: no geometry found, MrP will walk straight at you."); return false; }

            area.Expand(new Vector3(4f, 8f, 4f));
            NavMeshBuildSettings settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = agentRadius;
            settings.agentHeight = agentHeight;
            settings.agentClimb = 0.45f;
            settings.agentSlope = 58f;

            data = NavMeshBuilder.BuildNavMeshData(settings, sources, area, Vector3.zero, Quaternion.identity);
            if (data == null) return false;
            handle = NavMesh.AddNavMeshData(data);
            return handle.valid;
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("MrPNavMesh: could not build the NavMesh (" + e.Message + "). MrP will walk straight at you.");
            return false;
        }
    }

    void OnDestroy()
    {
        if (handle.valid) handle.Remove();
        if (instance == this) instance = null;
    }
}
