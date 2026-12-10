using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class PlanarMirror : MonoBehaviour
{
    public Shader mirrorShader;
    [Range(0.25f, 1f)] public float resolution = 0.75f;
    public float maxDistance = 12f;
    public Color tint = new Color(0.93f, 0.97f, 1f, 1f);

    [Header("VR (a real reflection for each eye)")]
    public bool vrMirror = true;
    [Range(0.25f, 1f)] public float vrResolution = 0.5f;
    public float vrMaxDistance = 6f;
    [Range(1, 4)] public int vrEveryNFrames = 1;
    public bool vrFlipVertical;
    public bool vrSwapEyes;

    [Header("Troubleshooting")]
    public bool flipNormal;
    public bool invertCulling = true;
    public int glassSlot = -1;

    Renderer rend;
    MeshFilter meshFilter;
    Camera reflectionCamera;
    RenderTexture texture;
    RenderTexture leftTex, rightTex;
    Material glassMaterial;
    Vector3 localCenter;
    Vector3 localNormal;
    bool slabMode;
    int thinAxis;
    float halfThicknessWorld;
    bool ready;

    void Start()
    {
        rend = GetComponent<Renderer>();
        meshFilter = GetComponent<MeshFilter>();

        var materials = rend.sharedMaterials;
        if (materials.Length == 0) materials = new Material[1];

        int slot = glassSlot;
        if (slot < 0)
        {
            slot = -1;
            for (int i = 0; i < materials.Length; i++)
                if (materials[i] != null && materials[i].name.ToLower().Contains("mirror")) { slot = i; break; }
        }

        var mesh = meshFilter.sharedMesh;
        if (mesh == null) { enabled = false; return; }

        slabMode = slot < 0 || mesh.subMeshCount < 2;
        if (slabMode)
        {
            slot = 0;
            SetupSlab(mesh);
        }
        else if (!ComputePlane(slot))
        {
            Debug.LogError("PlanarMirror: couldn't read the glass face. Select the FBX and tick Model > Read/Write, then press Apply.");
            enabled = false;
            return;
        }

        if (mirrorShader == null) mirrorShader = Shader.Find("House/MirrorSurface");
        if (mirrorShader == null)
        {
            Debug.LogError("PlanarMirror: shader 'House/MirrorSurface' not found. Is Assets/Shaders/MirrorSurface.shader in the project?");
            enabled = false;
            return;
        }

        glassMaterial = new Material(mirrorShader);
        glassMaterial.SetColor("_Tint", tint);
        materials[slot] = glassMaterial;
        rend.sharedMaterials = materials;

        var go = new GameObject("MirrorCamera") { hideFlags = HideFlags.HideAndDontSave };
        reflectionCamera = go.AddComponent<Camera>();
        reflectionCamera.enabled = false;
        ready = true;
    }

    void SetupSlab(Mesh mesh)
    {
        Vector3 ext = mesh.bounds.extents;
        Vector3 scale = transform.lossyScale;
        float[] world = { ext.x * Mathf.Abs(scale.x), ext.y * Mathf.Abs(scale.y), ext.z * Mathf.Abs(scale.z) };
        thinAxis = 0;
        for (int i = 1; i < 3; i++) if (world[i] < world[thinAxis]) thinAxis = i;
        halfThicknessWorld = world[thinAxis];
        localCenter = mesh.bounds.center;
        localNormal = thinAxis == 0 ? Vector3.right : thinAxis == 1 ? Vector3.up : Vector3.forward;
    }

    bool ComputePlane(int slot)
    {
        var mesh = meshFilter.sharedMesh;
        if (mesh == null) return false;
        if (slot >= mesh.subMeshCount) slot = 0;

        Vector3[] v = mesh.vertices;
        int[] idx = mesh.GetIndices(slot);
        if (v == null || v.Length == 0 || idx == null || idx.Length < 3) return false;

        Vector3 center = Vector3.zero, normal = Vector3.zero;
        for (int i = 0; i + 2 < idx.Length; i += 3)
        {
            Vector3 a = v[idx[i]], b = v[idx[i + 1]], c = v[idx[i + 2]];
            normal += Vector3.Cross(b - a, c - a);
            center += a + b + c;
        }
        localCenter = center / idx.Length;
        localNormal = normal.normalized;
        return localNormal.sqrMagnitude > 0.5f;
    }

    void LateUpdate()
    {
        if (!ready) return;
        bool vr = VRMode.Active;
        if (vr && !vrMirror) return;
        Camera src = vr ? VRSourceCamera() : Camera.main;
        if (src == null || !rend.isVisible) return;

        Vector3 p = transform.TransformPoint(localCenter);
        Vector3 n = transform.worldToLocalMatrix.transpose.MultiplyVector(localNormal).normalized;
        if (flipNormal) n = -n;

        Vector3 toCamera = src.transform.position - p;
        float maxD = vr ? vrMaxDistance : maxDistance;
        if (toCamera.sqrMagnitude > maxD * maxD) return;

        if (slabMode)
        {

            if (Vector3.Dot(toCamera, n) < 0f) n = -n;
            p += n * halfThicknessWorld;
        }
        else if (Vector3.Dot(toCamera, n) <= 0.01f) return;

        if (vr) { RenderStereo(src, p, n); return; }

        glassMaterial.SetFloat("_StereoMirror", 0f);
        EnsureTexture(src);
        glassMaterial.SetTexture("_ReflectionTex", texture);

        Matrix4x4 reflect = ReflectionMatrix(n, -Vector3.Dot(n, p));
        reflectionCamera.CopyFrom(src);
        reflectionCamera.cullingMask |= PlayerAvatar.BodyMask;
        reflectionCamera.enabled = false;
        reflectionCamera.transform.SetPositionAndRotation(reflect.MultiplyPoint(src.transform.position), src.transform.rotation);
        reflectionCamera.worldToCameraMatrix = src.worldToCameraMatrix * reflect;

        Matrix4x4 view = reflectionCamera.worldToCameraMatrix;
        Vector3 cNormal = view.MultiplyVector(n).normalized;
        Vector3 cPoint = view.MultiplyPoint(p + n * 0.01f);
        var clipPlane = new Vector4(cNormal.x, cNormal.y, cNormal.z, -Vector3.Dot(cPoint, cNormal));
        reflectionCamera.projectionMatrix = src.CalculateObliqueMatrix(clipPlane);

        rend.enabled = false;
        bool oldInvert = GL.invertCulling;
        if (invertCulling) GL.invertCulling = true;
        PlayerAvatar.SetMirrorVisible(true);
        Render(texture);
        PlayerAvatar.SetMirrorVisible(false);
        GL.invertCulling = oldInvert;
        rend.enabled = true;
    }

    void Render(RenderTexture target)
    {
#if UNITY_2022_1_OR_NEWER
        if (GraphicsSettings.currentRenderPipeline != null)
        {

            var request = new RenderPipeline.StandardRequest { destination = target };
            if (RenderPipeline.SupportsRenderRequest(reflectionCamera, request))
            {
                RenderPipeline.SubmitRenderRequest(reflectionCamera, request);
                return;
            }
        }
#endif

        reflectionCamera.targetTexture = target;
        reflectionCamera.Render();
    }

    static Camera VRSourceCamera()
    {
        var pr = VRPlayerRig.Instance;
        if (pr != null && pr.Head != null)
        {
            var c = pr.Head.GetComponent<Camera>();
            if (c != null) return c;
        }
        return Camera.main;
    }

    void RenderStereo(Camera src, Vector3 p, Vector3 n)
    {
        if (!src.stereoEnabled) return;

        bool skip = vrEveryNFrames > 1 && Time.frameCount % vrEveryNFrames != 0 && leftTex != null && rightTex != null;
        EnsureEyeTextures(src);
        ApplyEyeTextures();
        if (skip) return;

        Matrix4x4 reflect = ReflectionMatrix(n, -Vector3.Dot(n, p));
        reflectionCamera.CopyFrom(src);
        reflectionCamera.stereoTargetEye = StereoTargetEyeMask.None;
        reflectionCamera.cullingMask |= PlayerAvatar.BodyMask;
        reflectionCamera.enabled = false;

        rend.enabled = false;
        bool oldInvert = GL.invertCulling;
        if (invertCulling) GL.invertCulling = true;
        PlayerAvatar.SetMirrorVisible(true);

        for (int e = 0; e < 2; e++)
        {
            var eye = e == 0 ? Camera.StereoscopicEye.Left : Camera.StereoscopicEye.Right;
            Matrix4x4 eyeView = src.GetStereoViewMatrix(eye);
            Matrix4x4 eyeProj = src.GetStereoProjectionMatrix(eye);

            Matrix4x4 view = eyeView * reflect;
            Vector3 eyePos = eyeView.inverse.MultiplyPoint(Vector3.zero);
            reflectionCamera.transform.SetPositionAndRotation(reflect.MultiplyPoint(eyePos), src.transform.rotation);
            reflectionCamera.worldToCameraMatrix = view;

            Vector3 cNormal = view.MultiplyVector(n).normalized;
            Vector3 cPoint = view.MultiplyPoint(p + n * 0.01f);
            var clipPlane = new Vector4(cNormal.x, cNormal.y, cNormal.z, -Vector3.Dot(cPoint, cNormal));
            reflectionCamera.projectionMatrix = ObliqueMatrix(eyeProj, clipPlane);

            Render(e == 0 ? leftTex : rightTex);
        }

        PlayerAvatar.SetMirrorVisible(false);
        GL.invertCulling = oldInvert;
        rend.enabled = true;
    }

    void ApplyEyeTextures()
    {
        glassMaterial.SetFloat("_StereoMirror", 1f);
        glassMaterial.SetFloat("_FlipV", vrFlipVertical ? 1f : 0f);
        glassMaterial.SetTexture("_LeftTex", vrSwapEyes ? rightTex : leftTex);
        glassMaterial.SetTexture("_RightTex", vrSwapEyes ? leftTex : rightTex);
    }

    void EnsureEyeTextures(Camera src)
    {
        int w = XRSettings.eyeTextureWidth, h = XRSettings.eyeTextureHeight;
        if (w <= 0 || h <= 0) { w = src.pixelWidth; h = src.pixelHeight; }
        w = Mathf.Max(64, Mathf.RoundToInt(w * vrResolution));
        h = Mathf.Max(64, Mathf.RoundToInt(h * vrResolution));
        leftTex = EnsureEye(leftTex, w, h, "MirrorLeftEye");
        rightTex = EnsureEye(rightTex, w, h, "MirrorRightEye");
    }

    static RenderTexture EnsureEye(RenderTexture rt, int w, int h, string name)
    {
        if (rt != null && rt.width == w && rt.height == h) return rt;
        if (rt != null) { rt.Release(); Object.Destroy(rt); }
        rt = new RenderTexture(w, h, 24) { name = name };
        rt.Create();
        return rt;
    }

    static Matrix4x4 ObliqueMatrix(Matrix4x4 projection, Vector4 clipPlane)
    {
        Matrix4x4 m = projection;
        Vector4 q = projection.inverse * new Vector4(Sign(clipPlane.x), Sign(clipPlane.y), 1f, 1f);
        Vector4 c = clipPlane * (2f / Vector4.Dot(clipPlane, q));
        m[2] = c.x - projection[3];
        m[6] = c.y - projection[7];
        m[10] = c.z - projection[11];
        m[14] = c.w - projection[15];
        return m;
    }

    static float Sign(float a) { return a > 0f ? 1f : a < 0f ? -1f : 0f; }

    void EnsureTexture(Camera src)
    {
        int w = Mathf.Max(64, Mathf.RoundToInt(src.pixelWidth * resolution));
        int h = Mathf.Max(64, Mathf.RoundToInt(src.pixelHeight * resolution));
        if (texture != null && texture.width == w && texture.height == h) return;

        if (texture != null) texture.Release();
        texture = new RenderTexture(w, h, 24) { name = "MirrorReflection" };
        texture.Create();
    }

    static Matrix4x4 ReflectionMatrix(Vector3 n, float d)
    {
        var m = Matrix4x4.identity;
        m.m00 = 1f - 2f * n.x * n.x; m.m01 = -2f * n.x * n.y;     m.m02 = -2f * n.x * n.z;     m.m03 = -2f * d * n.x;
        m.m10 = -2f * n.y * n.x;     m.m11 = 1f - 2f * n.y * n.y; m.m12 = -2f * n.y * n.z;     m.m13 = -2f * d * n.y;
        m.m20 = -2f * n.z * n.x;     m.m21 = -2f * n.z * n.y;     m.m22 = 1f - 2f * n.z * n.z; m.m23 = -2f * d * n.z;
        return m;
    }

    void OnDestroy()
    {
        if (reflectionCamera != null) Destroy(reflectionCamera.gameObject);
        if (texture != null) { texture.Release(); Destroy(texture); }
        if (leftTex != null) { leftTex.Release(); Destroy(leftTex); }
        if (rightTex != null) { rightTex.Release(); Destroy(rightTex); }
        if (glassMaterial != null) Destroy(glassMaterial);
    }
}
