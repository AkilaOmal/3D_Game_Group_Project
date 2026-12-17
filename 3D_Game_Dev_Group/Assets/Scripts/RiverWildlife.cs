using System.Collections.Generic;
using UnityEngine;

internal sealed class RiverWildlife : MonoBehaviour
{
    private sealed class School
    {
        public Vector3 center;
        public GameObject root;
        public float radius;
        public float phase;
        public float speed;
        public readonly List<(Transform body, Transform tail, Quaternion tailRest)> fish = new();
    }

    private readonly List<School> schools = new();
    private Transform viewer;

    public static void Spawn(Transform water)
    {
        if (water == null || !water.TryGetComponent(out Renderer surface) ||
            water.root.Find("Level 3 River Wildlife") != null)
            return;

        var root = new GameObject("Level 3 River Wildlife");
        // Keep generated models in world metres despite the scaled river plane.
        root.transform.SetParent(water.root, true);
        root.AddComponent<RiverWildlife>().Populate(surface.bounds, water.position.y);
    }

    private void Populate(Bounds river, float surface)
    {
        Terrain[] terrains = Terrain.activeTerrains;
        var random = new System.Random(3253);
        GameObject fishPrefab = Resources.Load<GameObject>("RiverWildlife/RiverFish");
        GameObject plantPrefab = Resources.Load<GameObject>("RiverWildlife/RiverKelp");
        if (fishPrefab == null || plantPrefab == null)
        {
            Debug.LogWarning("Level 3 river wildlife models could not be loaded.", this);
            return;
        }

        var sites = new List<(Vector3 center, float radius)>();
        float Floor(Vector3 point)
        {
            foreach (Terrain terrain in terrains)
            {
                Vector3 origin = terrain.GetPosition();
                Vector3 local = point - origin;
                Vector3 size = terrain.terrainData.size;
                if (local.x >= 0 && local.x <= size.x && local.z >= 0 && local.z <= size.z)
                    return terrain.SampleHeight(point) + origin.y;
            }
            return float.PositiveInfinity;
        }

        float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

        for (float x = river.min.x + 6; x < river.max.x - 6; x += 5)
        for (float z = river.min.z + 6; z < river.max.z - 6; z += 5)
        {
            Vector3 point = new Vector3(x + Range(-2, 2), 0, z + Range(-2, 2));
            float floor = Floor(point);
            float depth = surface - floor;
            if (depth < 1.2f)
                continue;

            if (random.NextDouble() < 0.28)
            {
                for (int i = 0; i < 3; i++)
                {
                    Vector3 plant = point + new Vector3(Range(-0.6f, 0.6f), 0, Range(-0.6f, 0.6f));
                    plant.y = Floor(plant);
                    if (plant.y > surface - 1f)
                        continue;
                    Transform leaf = AddModel(plantPrefab, transform, "River plant",
                        Range(0.65f, 1.30f), true);
                    leaf.SetPositionAndRotation(plant, Quaternion.Euler(0, Range(0, 360), 0));
                }
            }

            if (depth < 1.45f)
                continue;

            // Keep schools within the first few metres of a dive, including shallow approaches.
            float y = surface - Mathf.Clamp(depth * Range(0.22f, 0.50f), 0.72f, 2.6f);
            float radius = Mathf.Min(3.4f, depth);
            while (radius >= 0.9f)
            {
                bool clear = true;
                // Check the turn and the space occupied by the fish around it.
                for (int i = 0; i < 16 && clear; i++)
                {
                    float angle = i * Mathf.PI / 8;
                    Vector3 direction = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                    for (float distance = 0f; distance <= radius + 1.4f; distance += 0.5f)
                        if (Floor(point + direction * distance) > y - 0.45f)
                        {
                            clear = false;
                            break;
                        }
                }

                if (clear)
                {
                    sites.Add((new Vector3(point.x, y, point.z), radius));
                    break;
                }
                radius -= 0.65f;
            }
        }

        // Prefer a spread across the river with jitter within each group's swimming area.
        if (sites.Count > 0)
        {
            int next = random.Next(sites.Count);
            var distanceToSchool = new float[sites.Count];
            System.Array.Fill(distanceToSchool, float.PositiveInfinity);
            for (int i = 0; i < 100 && next >= 0; i++)
            {
                var site = sites[next];
                distanceToSchool[next] = -1f;
                var colony = new GameObject($"Fish school {i + 1}");
                colony.transform.SetParent(transform, false);
                colony.transform.position = site.center;
                var group = new School { root = colony, center = site.center, radius = site.radius,
                    phase = Range(0, 6.28f), speed = Range(0.40f, 0.85f) };
                int fishCount = random.Next(4, 7);
                for (int j = 0; j < fishCount; j++)
                {
                    Transform body = AddModel(fishPrefab, colony.transform, "Schooling fish", Range(0.65f, 1.05f), false);
                    Transform tail = System.Array.Find(body.GetComponentsInChildren<Transform>(),
                        bone => bone.name == "Tail");
                    group.fish.Add((body, tail, tail != null ? tail.localRotation : Quaternion.identity));
                }

                schools.Add(group);
                next = -1;
                float best = -1f;
                for (int j = 0; j < sites.Count; j++)
                {
                    if (distanceToSchool[j] < 0f)
                        continue;
                    Vector3 offset = sites[j].center - site.center;
                    offset.y = 0f;
                    distanceToSchool[j] = Mathf.Min(distanceToSchool[j], offset.sqrMagnitude);
                    float score = distanceToSchool[j] * Range(0.8f, 1.2f);
                    if (score > best)
                    {
                        best = score;
                        next = j;
                    }
                }
            }
        }
        Camera main = Camera.main;
        viewer = main != null ? main.transform : null;
        Update();
    }

    private static Transform AddModel(GameObject prefab, Transform parent, string label, float size, bool plant)
    {
        var pivot = new GameObject(label).transform;
        pivot.SetParent(parent, false);
        Transform model = Instantiate(prefab, pivot).transform;
        Renderer[] renderers = model.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
            return pivot;

        Bounds bounds = renderers[0].bounds;
        foreach (Renderer renderer in renderers)
            bounds.Encapsulate(renderer.bounds);
        Vector3 anchor = bounds.center;
        if (plant)
            anchor.y = bounds.min.y;
        float extent = plant ? bounds.size.y : Mathf.Max(bounds.size.x, bounds.size.z);
        float multiplier = size / Mathf.Max(0.001f, extent);
        model.localScale *= multiplier;
        model.localPosition = -pivot.InverseTransformPoint(anchor) * multiplier;
        if (!plant)
        {
            Transform[] bones = model.GetComponentsInChildren<Transform>();
            Transform face = System.Array.Find(bones, bone => bone.name == "Face");
            Transform tail = System.Array.Find(bones, bone => bone.name == "Tail");
            if (face != null && tail != null)
            {
                Vector3 forward = pivot.InverseTransformDirection(face.position - tail.position);
                forward.y = 0f;
                if (forward.sqrMagnitude > 0.00001f)
                {
                    Quaternion alignment = Quaternion.FromToRotation(forward, Vector3.forward);
                    model.localRotation = alignment * model.localRotation;
                    model.localPosition = alignment * model.localPosition;
                }
            }
        }
        return pivot;
    }

    private void Update()
    {
        float time = Time.time;
        if (viewer == null && Camera.main != null)
            viewer = Camera.main.transform;
        foreach (School school in schools)
        {
            bool nearby = viewer == null || (school.center - viewer.position).sqrMagnitude < 85f * 85f;
            if (school.root.activeSelf != nearby)
                school.root.SetActive(nearby);
            if (!nearby)
                continue;

            for (int i = 0; i < school.fish.Count; i++)
            {
                var fish = school.fish[i];
                float angle = school.phase + time * school.speed + Mathf.Sin(time * 0.23f + school.phase) * 0.35f - (i / 3) * 0.28f;
                float radius = school.radius + (i % 3 - 1) * 0.58f + Mathf.Sin(angle * 3f) * 0.25f;
                Vector3 offset = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(time * 2 + i) * 0.14f,
                    Mathf.Sin(angle) * radius);
                Vector3 tangent = new Vector3(-Mathf.Sin(angle), 0, Mathf.Cos(angle));
                fish.body.SetPositionAndRotation(school.center + offset, Quaternion.LookRotation(tangent));
                if (fish.tail != null)
                    fish.tail.localRotation = fish.tailRest * Quaternion.Euler(0, 0, Mathf.Sin(time * 13 + i) * 24f);
            }
        }
    }

}
