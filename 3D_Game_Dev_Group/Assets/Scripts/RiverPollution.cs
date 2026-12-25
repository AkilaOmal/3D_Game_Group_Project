using System.Collections.Generic;
using UnityEngine;

internal sealed class RiverPollution : MonoBehaviour
{
    private readonly List<(Transform pile, Vector3 position, float yaw, float phase)> floating = new();

    internal static RiverPollution Spawn(Transform water)
    {
        if (water == null || !water.TryGetComponent(out Renderer renderer))
            return null;

        var debris = Resources.Load<GameObject>("RiverPollution/Debris");
        var bags = Resources.Load<GameObject>("RiverPollution/TrashBags");
        if (debris == null || bags == null)
        {
            Debug.LogWarning("River pollution models could not be loaded.");
            return null;
        }

        var root = new GameObject("Floating River Pollution");
        root.transform.SetParent(water.root, true);
        var pollution = root.AddComponent<RiverPollution>();
        Bounds bounds = renderer.bounds;
        float surface = water.position.y;
        Terrain[] terrains = Terrain.activeTerrains;
        var random = new System.Random(1428);
        float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

        bool IsSubmerged(Vector3 position)
        {
            foreach (Terrain terrain in terrains)
            {
                Vector3 origin = terrain.GetPosition();
                Vector3 local = position - origin;
                Vector3 size = terrain.terrainData.size;
                if (local.x >= 0f && local.z >= 0f && local.x <= size.x && local.z <= size.z)
                    return terrain.SampleHeight(position) + origin.y < surface - 0.55f;
            }
            return false;
        }

        for (float z = bounds.min.z + 6f; z < bounds.max.z - 6f; z += 9f)
        for (float x = bounds.min.x + 6f; x < bounds.max.x - 6f; x += 9f)
        {
            for (int attempt = 0; attempt < 3; attempt++)
            {
                var site = new Vector3(x + Range(-3f, 3f), surface, z + Range(-3f, 3f));
                if (!IsSubmerged(site) || !IsSubmerged(site + Vector3.right * 2f) ||
                    !IsSubmerged(site - Vector3.right * 2f) || !IsSubmerged(site + Vector3.forward * 2f) ||
                    !IsSubmerged(site - Vector3.forward * 2f))
                    continue;

                var pivot = new GameObject("Floating Trash Pile").transform;
                pivot.SetParent(root.transform, false);
                Transform model = Instantiate(random.Next(2) == 0 ? debris : bags, pivot).transform;
                var parts = model.GetComponentsInChildren<Renderer>();
                if (parts.Length == 0)
                {
                    Destroy(pivot.gameObject);
                    break;
                }

                Bounds meshBounds = parts[0].bounds;
                foreach (Renderer part in parts)
                    meshBounds.Encapsulate(part.bounds);
                float scale = Range(1.5f, 3.5f) / Mathf.Max(0.01f, meshBounds.size.x, meshBounds.size.z);
                model.localScale *= scale;
                model.localPosition -= pivot.InverseTransformPoint(meshBounds.center) * scale;
                site.y += meshBounds.extents.y * scale * 0.45f;
                float yaw = Range(0f, 360f);
                pivot.SetPositionAndRotation(site, Quaternion.Euler(0f, yaw, 0f));
                pollution.floating.Add((pivot, site, yaw, Range(0f, 6.28f)));
                break;
            }
        }

        return pollution;
    }

    internal static void ClearSceneTrash(UnityEngine.SceneManagement.Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        foreach (Transform item in root.GetComponentsInChildren<Transform>())
        {
            string label = item.name;
            if (label.StartsWith("FlotingTrash", System.StringComparison.OrdinalIgnoreCase) ||
                label.StartsWith("FloatingTrash", System.StringComparison.OrdinalIgnoreCase) ||
                label.StartsWith("trashpile", System.StringComparison.OrdinalIgnoreCase) ||
                label == "Boat Trash Pickup" || label == "Disposed Boat Trash" ||
                item.TryGetComponent<FloatingTrash>(out _) || item.TryGetComponent<TrashCollect>(out _))
                item.gameObject.SetActive(false);
        }
    }

    private void Update()
    {
        float time = Time.time;
        foreach (var item in floating)
        {
            float phase = time * 1.1f + item.phase;
            Vector3 offset = new Vector3(Mathf.Sin(phase * 0.5f) * 0.22f,
                Mathf.Sin(phase) * 0.12f, Mathf.Cos(phase * 0.45f) * 0.22f);
            item.pile.SetPositionAndRotation(item.position + offset,
                Quaternion.Euler(Mathf.Sin(phase) * 4f, item.yaw, Mathf.Cos(phase) * 4f));
        }
    }
}
