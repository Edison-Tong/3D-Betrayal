using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Scatters pickup items across the rooms of a generated house. Driven by the same
/// seeded rng as HouseGenerator, so the same seed produces the same items in the same
/// places. Call Populate() after the house is built (HouseGenerator does this).
/// </summary>
public class ItemSpawner : MonoBehaviour
{
    [SerializeField] private List<GameObject> itemPrefabs = new List<GameObject>();
    [SerializeField] private int itemsToSpawn = 15;
    [SerializeField] private bool skipStartRoom = true;
    [SerializeField] private float spawnHeight = 0.4f;
    [Tooltip("Max random offset from a cell's center, so items don't stack dead-center. Keep < 5 so they stay off the walls.")]
    [SerializeField] private float maxOffsetFromCenter = 3f;
    [SerializeField] private string floorGroupPath = "Geometry/Floor";

    private const string ItemsRootName = "SpawnedItems";

    public void Populate(System.Random rng, Transform houseRoot)
    {
        if (houseRoot == null) return;
        if (itemPrefabs == null || itemPrefabs.Count == 0) { Debug.LogWarning("ItemSpawner: no item prefabs assigned."); return; }

        Transform old = houseRoot.Find(ItemsRootName);
        if (old != null) { if (Application.isPlaying) Destroy(old.gameObject); else DestroyImmediate(old.gameObject); }
        Transform itemsRoot = new GameObject(ItemsRootName).transform;
        itemsRoot.SetParent(houseRoot, false);

        // Collect one candidate position per floor cell (skipping the start room if requested).
        List<Vector3> candidates = new List<Vector3>();
        foreach (Transform room in houseRoot)
        {
            if (room == itemsRoot) continue;
            if (skipStartRoom && room.name.Contains("Start_Hub")) continue;
            Transform floor = room.Find(floorGroupPath);
            if (floor == null) continue;
            foreach (Transform tile in floor) candidates.Add(tile.position);
        }

        // Deterministic Fisher-Yates so items scatter across the whole house.
        for (int i = candidates.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
        }

        int n = Mathf.Min(itemsToSpawn, candidates.Count);
        for (int i = 0; i < n; i++)
        {
            float ox = (float)(rng.NextDouble() * 2.0 - 1.0) * maxOffsetFromCenter;
            float oz = (float)(rng.NextDouble() * 2.0 - 1.0) * maxOffsetFromCenter;
            Vector3 pos = candidates[i] + new Vector3(ox, spawnHeight, oz);
            GameObject prefab = itemPrefabs[rng.Next(itemPrefabs.Count)];
            float yaw = (float)(rng.NextDouble() * 360.0);
            Spawn(prefab, pos, Quaternion.Euler(0f, yaw, 0f), itemsRoot);
        }
        Debug.Log($"ItemSpawner: spawned {n} items across {candidates.Count} candidate cells.");
    }

    private GameObject Spawn(GameObject prefab, Vector3 pos, Quaternion rot, Transform parent)
    {
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            GameObject e = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            e.transform.SetPositionAndRotation(pos, rot);
            return e;
        }
#endif
        return Instantiate(prefab, pos, rot, parent);
    }

#if UNITY_EDITOR
    [ContextMenu("Auto-Populate Item Prefabs From Folder")]
    public void AutoPopulateItems()
    {
        itemPrefabs.Clear();
        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Game/Prefabs/Items" });
        foreach (string g in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(g);
            GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (go != null) itemPrefabs.Add(go);
        }
        EditorUtility.SetDirty(this);
        Debug.Log($"ItemSpawner: populated {itemPrefabs.Count} item prefabs.");
    }
#endif
}
