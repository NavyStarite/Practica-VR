using UnityEngine;

public static class ModelDirection
{
    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude > 1e-10f ? v.normalized : Vector3.zero;
    }

    public static int LongestAxis(Transform t, Mesh mesh)
    {
        Vector3 size = mesh.bounds.size, s = t.lossyScale;
        float x = size.x * Mathf.Abs(s.x), y = size.y * Mathf.Abs(s.y), z = size.z * Mathf.Abs(s.z);
        return (x >= y && x >= z) ? 0 : (y >= z ? 1 : 2);
    }

    public static float LongestSide(Transform t, Mesh mesh)
    {
        Vector3 size = mesh.bounds.size, s = t.lossyScale;
        return Mathf.Max(size.x * Mathf.Abs(s.x), Mathf.Max(size.y * Mathf.Abs(s.y), size.z * Mathf.Abs(s.z)));
    }

    static Vector3 AxisWorld(Transform t, int axis)
    {
        Vector3 e = axis == 0 ? Vector3.right : axis == 1 ? Vector3.up : Vector3.forward;
        return t.TransformDirection(e).normalized;
    }

    public static bool Front(Transform t, string materialKeyword, out Vector3 dir)
    {
        dir = Vector3.zero;
        var r = t.GetComponent<Renderer>();
        if (r == null || string.IsNullOrEmpty(materialKeyword)) return false;
        Mesh mesh = null;
        var mf = t.GetComponent<MeshFilter>();
        if (mf != null) mesh = mf.sharedMesh;
        else
        {
            var skinned = r as SkinnedMeshRenderer;
            if (skinned != null) mesh = skinned.sharedMesh;
        }
        if (mesh == null) return false;

        var mats = r.sharedMaterials;
        int slot = -1;
        for (int i = 0; i < mats.Length; i++)
            if (mats[i] != null && mats[i].name.ToLower().Contains(materialKeyword.ToLower())) { slot = i; break; }

        if (slot < 0 || slot >= mesh.subMeshCount) return false;

        Vector3[] v; int[] idx;
        try { v = mesh.vertices; idx = mesh.GetIndices(slot); } catch { return false; }
        if (v == null || v.Length == 0 || idx == null || idx.Length == 0) return false;

        Vector3 c = Vector3.zero;
        foreach (int i in idx) c += v[i];
        c /= idx.Length;

        dir = Flat(t.TransformPoint(c) - t.TransformPoint(mesh.bounds.center));
        return dir != Vector3.zero;
    }

    public static bool GunMuzzle(Transform t, Mesh mesh, out Vector3 dir)
    {
        dir = Vector3.zero;
        Vector3[] v;
        try { v = mesh.vertices; } catch { return false; }
        if (v == null || v.Length == 0) return false;

        Vector3 axis = AxisWorld(t, LongestAxis(t, mesh));
        Vector3 centre = t.TransformPoint(mesh.bounds.center);

        Vector3 lowest = t.TransformPoint(v[0]);
        for (int i = 1; i < v.Length; i++)
        {
            Vector3 p = t.TransformPoint(v[i]);
            if (p.y < lowest.y) lowest = p;
        }

        float along = Vector3.Dot(lowest - centre, axis);
        dir = Flat(along > 0f ? -axis : axis);
        return dir != Vector3.zero;
    }

    public static bool BulletHead(Transform t, Mesh mesh, out Vector3 dir)
    {
        dir = Vector3.zero;
        Vector3[] v;
        try { v = mesh.vertices; } catch { return false; }
        if (v == null || v.Length == 0) return false;

        Vector3 axis = AxisWorld(t, LongestAxis(t, mesh));
        Vector3 centre = t.TransformPoint(mesh.bounds.center);

        float smin = float.MaxValue, smax = float.MinValue;
        var s = new float[v.Length];
        var radial = new float[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            Vector3 d = t.TransformPoint(v[i]) - centre;
            s[i] = Vector3.Dot(d, axis);
            radial[i] = (d - axis * s[i]).magnitude;
            smin = Mathf.Min(smin, s[i]);
            smax = Mathf.Max(smax, s[i]);
        }

        float slice = (smax - smin) * 0.10f;
        float sumMin = 0f, sumMax = 0f; int nMin = 0, nMax = 0;
        for (int i = 0; i < v.Length; i++)
        {
            if (s[i] <= smin + slice) { sumMin += radial[i]; nMin++; }
            if (s[i] >= smax - slice) { sumMax += radial[i]; nMax++; }
        }
        if (nMin == 0 || nMax == 0) return false;

        bool headIsPositive = (sumMax / nMax) < (sumMin / nMin);
        dir = Flat(headIsPositive ? axis : -axis);
        return dir != Vector3.zero;
    }

    public static bool Bat(Transform t, Renderer rend, Mesh mesh, string earKeyword, float gripFraction,
                           out Vector3 headDir, out Vector3 earDir, out Vector3 gripLocal)
    {
        headDir = Vector3.up;
        earDir = Vector3.right;
        gripLocal = mesh.bounds.center;

        Vector3[] v;
        try { v = mesh.vertices; } catch { return false; }
        if (v == null || v.Length == 0) return false;

        Vector3 scale = t.lossyScale;
        scale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
        Bounds b = mesh.bounds;
        int axis = LongestAxis(t, mesh);
        float amin = b.min[axis], amax = b.max[axis], length = amax - amin;
        if (length < 1e-6f) return false;

        float lowWidest = 0f, highWidest = 0f;
        for (int i = 0; i < v.Length; i++)
        {
            float along = (v[i][axis] - amin) / length;
            Vector3 d = v[i] - b.center;
            d[axis] = 0f;
            float width = Vector3.Scale(d, scale).magnitude;
            if (along <= 0.3f) lowWidest = Mathf.Max(lowWidest, width);
            if (along >= 0.7f) highWidest = Mathf.Max(highWidest, width);
        }
        bool headIsPositive = highWidest >= lowWidest;

        Vector3 axisLocal = Vector3.zero;
        axisLocal[axis] = headIsPositive ? 1f : -1f;
        headDir = t.TransformDirection(axisLocal).normalized;

        gripLocal = b.center;
        gripLocal[axis] = headIsPositive ? amin + length * gripFraction : amax - length * gripFraction;

        int a1 = (axis + 1) % 3, a2 = (axis + 2) % 3;
        int earAxis = a1;
        if (rend != null && !string.IsNullOrEmpty(earKeyword))
        {
            var mats = rend.sharedMaterials;
            for (int slot = 0; slot < mats.Length && slot < mesh.subMeshCount; slot++)
            {
                if (mats[slot] == null || !mats[slot].name.ToLowerInvariant().Contains(earKeyword.ToLowerInvariant())) continue;
                int[] idx = mesh.GetIndices(slot);
                if (idx == null || idx.Length == 0) break;
                float min1 = float.MaxValue, max1 = float.MinValue, min2 = float.MaxValue, max2 = float.MinValue;

                for (int pass = 0; pass < 2 && min1 == float.MaxValue; pass++)
                {
                    foreach (int i in idx)
                    {
                        if (pass == 0)
                        {
                            float along = (v[i][axis] - amin) / length;
                            if (headIsPositive ? along < 0.5f : along > 0.5f) continue;
                        }
                        min1 = Mathf.Min(min1, v[i][a1]); max1 = Mathf.Max(max1, v[i][a1]);
                        min2 = Mathf.Min(min2, v[i][a2]); max2 = Mathf.Max(max2, v[i][a2]);
                    }
                }
                earAxis = (max2 - min2) * scale[a2] > (max1 - min1) * scale[a1] ? a2 : a1;
                break;
            }
        }
        Vector3 earLocal = Vector3.zero;
        earLocal[earAxis] = 1f;
        earDir = t.TransformDirection(earLocal).normalized;
        return true;
    }
}
