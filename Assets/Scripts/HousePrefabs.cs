using UnityEngine;

public static class HousePrefabs
{
    public static GameObject Get(string prefabName, GameObject assigned)
    {
        if (assigned != null) return assigned;
        var loaded = Resources.Load<GameObject>("HousePrefabs/" + prefabName);
        if (loaded == null) Debug.LogWarning("Prefab '" + prefabName + "' not found. Run Tools > House > Set Up Scene.");
        return loaded;
    }
}
