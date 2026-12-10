using UnityEngine;

public static class UiScale
{

    public static float Factor = 1.1f;

    public static float Width => Screen.width / Factor;
    public static float Height => Screen.height / Factor;

    public static void Begin() { GUI.matrix = Matrix4x4.Scale(new Vector3(Factor, Factor, 1f)); }
    public static void End() { GUI.matrix = Matrix4x4.identity; }
}
