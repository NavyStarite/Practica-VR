using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class GhostCape : MonoBehaviour
{
    [Header("Which part is cloth")]
    [Range(0.1f, 1f)] public float capeFraction = 0.55f;

    [Header("Feel")]
    [Range(0.02f, 0.6f)] public float hemStiffness = 0.07f;
    public float drag = 3f;
    public float flutter = 40f;
    public float flutterSpeed = 2.2f;
    public float idleWave = 0.16f;
    public float waveSpeed = 2.4f;
    public float waveCount = 2f;
    [Range(0f, 1f)] public float fabricStiffness = 0.7f;
    [Range(1, 8)] public int iterations = 3;
    public float maxOffset = 0.8f;

    Mesh mesh;
    MeshFilter filter;
    Vector3[] restLocal;
    Vector3[] verts;
    int[] groupOf;
    Vector3[] groupRest;
    float[] weight;
    float[] phase;
    Vector3[] pos, prev;
    int[] edgeA, edgeB;
    float[] edgeLen;
    Vector3 axisLocal;
    Vector3 lastRoot;
    bool ready;

    public bool Init(Renderer r)
    {
        filter = GetComponent<MeshFilter>();
        if (filter == null || filter.sharedMesh == null) return false;
        var source = filter.sharedMesh;
        if (!source.isReadable)
        {
            Debug.LogWarning("GhostCape: the ghost mesh is not Read/Write enabled, so the cape cannot move. Run Tools > House > Set Up Scene (it enables Read/Write on the FBX).");
            return false;
        }

        mesh = Instantiate(source);
        mesh.name = source.name + " (cape)";
        mesh.MarkDynamic();
        filter.sharedMesh = mesh;

        restLocal = mesh.vertices;
        int n = restLocal.Length;
        verts = new Vector3[n];
        groupOf = new int[n];

        var map = new Dictionary<Vector3Int, int>();
        var rest = new List<Vector3>();
        for (int i = 0; i < n; i++)
        {
            var v = restLocal[i];
            var key = new Vector3Int(Mathf.RoundToInt(v.x * 1000f), Mathf.RoundToInt(v.y * 1000f), Mathf.RoundToInt(v.z * 1000f));
            if (!map.TryGetValue(key, out int g)) { g = rest.Count; map[key] = g; rest.Add(v); }
            groupOf[i] = g;
        }
        int count = rest.Count;
        groupRest = rest.ToArray();
        axisLocal = Vector3.zero;
        foreach (var v in groupRest) axisLocal += v;
        axisLocal /= Mathf.Max(1, groupRest.Length);

        float minY = float.MaxValue, maxY = float.MinValue;
        var worldY = new float[count];
        for (int g = 0; g < count; g++)
        {
            worldY[g] = transform.TransformPoint(groupRest[g]).y;
            minY = Mathf.Min(minY, worldY[g]);
            maxY = Mathf.Max(maxY, worldY[g]);
        }
        float startY = minY + (maxY - minY) * capeFraction;
        weight = new float[count];
        phase = new float[count];
        for (int g = 0; g < count; g++)
        {
            float k = Mathf.InverseLerp(startY, minY, worldY[g]);
            weight[g] = k;
            phase[g] = Random.value * 6.2832f;
        }

        var mats = r != null ? r.sharedMaterials : new Material[0];
        var edges = new HashSet<long>();
        var ea = new List<int>(); var eb = new List<int>(); var el = new List<float>();
        for (int s = 0; s < mesh.subMeshCount; s++)
        {
            int[] tris = mesh.GetIndices(s);
            string mname = s < mats.Length && mats[s] != null ? mats[s].name.ToLower() : "";
            bool rigid = mname.Contains("eye") || mname.Contains("horn");
            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                for (int e = 0; e < 3; e++)
                {
                    int a = groupOf[tris[t + e]], b = groupOf[tris[t + (e + 1) % 3]];
                    if (rigid) { weight[a] = 0f; weight[b] = 0f; }
                    if (a == b) continue;
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (!edges.Add(key)) continue;
                    ea.Add(a); eb.Add(b); el.Add(Vector3.Distance(groupRest[a], groupRest[b]));
                }
            }
        }
        edgeA = ea.ToArray(); edgeB = eb.ToArray(); edgeLen = el.ToArray();

        pos = new Vector3[count];
        prev = new Vector3[count];
        ResetPoints();
        ready = true;
        return true;
    }

    void ResetPoints()
    {
        for (int g = 0; g < pos.Length; g++) pos[g] = prev[g] = transform.TransformPoint(groupRest[g]);
        lastRoot = transform.position;
    }

    void LateUpdate()
    {
        if (!ready) return;
        float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
        if (dt <= 0f) return;

        if ((transform.position - lastRoot).sqrMagnitude > 9f) ResetPoints();
        lastRoot = transform.position;

        Matrix4x4 l2w = transform.localToWorldMatrix;
        Matrix4x4 w2l = transform.worldToLocalMatrix;
        float s = Mathf.Abs(transform.lossyScale.y);
        float damp = Mathf.Exp(-drag * dt);
        float time = Time.time;
        float step = dt * 60f;

        for (int g = 0; g < pos.Length; g++)
        {
            Vector3 target = l2w.MultiplyPoint3x4(groupRest[g]);
            float w = weight[g];
            if (w <= 0.0001f) { pos[g] = prev[g] = target; continue; }
            target += RippleOffset(g, target, w, time);

            Vector3 velocity = (pos[g] - prev[g]) * damp;
            prev[g] = pos[g];

            Vector3 breeze = new Vector3(Mathf.Sin(time * flutterSpeed + phase[g]),
                                         0f,
                                         Mathf.Cos(time * flutterSpeed * 0.83f + phase[g] * 1.7f)) * (flutter * w);
            pos[g] += velocity + (Physics.gravity * 0.15f * w + breeze) * (dt * dt);

            float k = Mathf.Lerp(1f, hemStiffness, w);
            float a = 1f - Mathf.Pow(1f - k, step);
            pos[g] = Vector3.Lerp(pos[g], target, a);
        }

        for (int it = 0; it < iterations; it++)
        {
            for (int e = 0; e < edgeA.Length; e++)
            {
                int a = edgeA[e], b = edgeB[e];
                float wa = weight[a], wb = weight[b], sum = wa + wb;
                if (sum <= 0.0001f) continue;
                Vector3 d = pos[b] - pos[a];
                float len = d.magnitude;
                if (len < 1e-5f) continue;
                float diff = (len - edgeLen[e] * s) / len;
                Vector3 corr = d * (diff * fabricStiffness / sum);
                pos[a] += corr * wa;
                pos[b] -= corr * wb;
            }
        }

        for (int g = 0; g < pos.Length; g++)
        {
            float w = weight[g];
            if (w <= 0.0001f) continue;
            Vector3 target = l2w.MultiplyPoint3x4(groupRest[g]);
            Vector3 off = pos[g] - target;
            float max = maxOffset * w;
            if (off.sqrMagnitude > max * max) pos[g] = target + off.normalized * max;
        }

        for (int i = 0; i < verts.Length; i++)
        {
            int g = groupOf[i];
            verts[i] = weight[g] <= 0.0001f ? restLocal[i] : w2l.MultiplyPoint3x4(pos[g]);
        }

        mesh.SetVertices(verts, 0, verts.Length, UnityEngine.Rendering.MeshUpdateFlags.DontRecalculateBounds);
    }

    Vector3 RippleOffset(int g, Vector3 targetWorld, float w, float time)
    {
        if (idleWave <= 0f) return Vector3.zero;
        Vector3 centre = transform.TransformPoint(axisLocal);
        Vector3 radial = targetWorld - centre;
        radial.y = 0f;
        if (radial.sqrMagnitude < 1e-6f) return Vector3.zero;
        radial.Normalize();
        float angle = Mathf.Atan2(radial.z, radial.x);
        float travel = time * waveSpeed - targetWorld.y * 3f;
        float inOut = Mathf.Sin(angle * waveCount + travel + phase[g] * 0.15f);
        float side = Mathf.Cos(angle * (waveCount + 1f) - travel * 0.8f);
        Vector3 tangent = new Vector3(-radial.z, 0f, radial.x);
        return (radial * inOut + tangent * side * 0.6f) * (idleWave * w * w);
    }

    void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
    }
}
