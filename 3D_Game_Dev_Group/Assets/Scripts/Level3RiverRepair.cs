using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

internal sealed class Level3RiverRepair
{
    private const float Reach = 3f;
    private const float WrenchVerticalReach = 6f;
    private const float HighlightReach = 1f;
    private const int WrenchStage = 0;
    private const int TesterStage = 1;
    private const int TapStage = 2;
    private const int FinishedStage = 3;
    private readonly Target wrench;
    private readonly Target[] testers = new Target[3];
    private readonly Target[] taps = new Target[3];
    private int repaired;
    private Target prompted;
    private float nextPrompt;
    private LineRenderer repairMarker;
    private Material markerMaterial;
    private Material supplyMaterial;
    private readonly List<ParticleSystem> supplyStreams = new();

    internal int Stage { get; private set; }
    internal bool RepairsComplete => Stage == FinishedStage;

    internal string Letter => Stage switch
    {
        WrenchStage => "Look inside the big house for the pipe wrench. Press E to pick it up.",
        TesterStage => $"Dive into the river and find the three water testing machines. Press E next to each machine to repair it. Repaired {repaired}/3.",
        TapStage => $"Dive to the old pipeline and repair its three taps. Press E next to each tap. Repaired {repaired}/3.",
        _ => "The testers and pipeline taps are repaired. Go to the purification center to start the water supply."
    };

    internal Level3RiverRepair(Scene scene, Transform river, float surface, Transform player = null)
    {
        var named = new Dictionary<string, Transform>(System.StringComparer.OrdinalIgnoreCase);
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform node in root.GetComponentsInChildren<Transform>(true))
                named.TryAdd(node.name, node);

        Terrain[] terrains = Terrain.activeTerrains;
        wrench = FindOptional(named, "pipewrench");
        if (wrench == null)
            wrench = CreateWrenchPickup(scene, player);
        if (wrench != null)
        {
            wrench.Root.gameObject.SetActive(true);
            foreach (Renderer renderer in wrench.Root.GetComponentsInChildren<Renderer>(true))
                renderer.enabled = true;
            Bounds bounds = wrench.Bounds;
            if (TrySampleBed(terrains, bounds.center, out float ground) && bounds.max.y < ground)
                wrench.Root.position += Vector3.up * (ground - bounds.min.y + 0.15f);
        }
        for (int i = 0; i < testers.Length; i++)
        {
            testers[i] = Find(named, $"water_tester{i + 1}");
            if (testers[i] != null)
                testers[i].Root.gameObject.SetActive(true);
        }

        Target pipeline = Find(named, "pipeLine");
        if (pipeline == null)
            return;

        pipeline.Root.gameObject.SetActive(true);
        string[] tapNames = { "01_3", "02_4", "03_3" };
        for (int i = 0; i < taps.Length; i++)
        {
            Transform tap = null;
            foreach (Transform child in pipeline.Root.GetComponentsInChildren<Transform>(true))
                if (child.name == tapNames[i] || child.name.StartsWith(tapNames[i] + " (",
                    System.StringComparison.Ordinal))
                {
                    tap = child;
                    break;
                }
            if (tap != null)
                taps[i] = new Target(tap);
            else
                Debug.LogError($"Level 3 pipeline tap is missing: {tapNames[i]}");
        }
    }

    private static Target FindOptional(Dictionary<string, Transform> objects, string name)
    {
        return objects.TryGetValue(name, out Transform target) ? new Target(target) : null;
    }

    private static Target CreateWrenchPickup(Scene scene, Transform player)
    {
        GameObject model = Resources.Load<GameObject>("Level3/pipewrench");
        if (model == null)
            return null;

        GameObject pickup = Object.Instantiate(model);
        pickup.name = "pipewrench";
        if (player != null)
            pickup.transform.position = player.position + player.forward * 2f + Vector3.up * 0.4f;
        SceneManager.MoveGameObjectToScene(pickup, scene);
        return new Target(pickup.transform);
    }

    private static bool TrySampleBed(Terrain[] terrains, Vector3 world, out float height)
    {
        foreach (Terrain terrain in terrains)
        {
            Vector3 origin = terrain.GetPosition();
            Vector3 offset = world - origin;
            Vector3 size = terrain.terrainData.size;
            if (offset.x < 0f || offset.z < 0f || offset.x > size.x || offset.z > size.z)
                continue;
            height = terrain.SampleHeight(world) + origin.y;
            return true;
        }
        height = 0f;
        return false;
    }

    private static void PlaceReachable(Transform model, Target[] targets, Terrain[] terrains,
        Bounds river, float surface)
    {
        Bounds combined = default;
        var bounds = new List<Bounds>();
        foreach (Target target in targets)
        {
            if (target == null)
                continue;
            Bounds part = target.Bounds;
            if (bounds.Count == 0)
                combined = part;
            else
                combined.Encapsulate(part);
            bounds.Add(part);
        }
        if (bounds.Count == 0)
            return;

        bool IsReachable(Vector3 offset)
        {
            foreach (Bounds part in bounds)
            {
                Vector3 center = part.center + offset;
                if (center.x < river.min.x || center.x > river.max.x ||
                    center.z < river.min.z || center.z > river.max.z ||
                    center.y < surface - 13f || center.y > surface - 1.2f ||
                    !TrySampleBed(terrains, center, out float bed) || center.y < bed + 0.2f)
                    return false;
            }
            return true;
        }

        if (IsReachable(Vector3.zero))
            return;

        for (int radius = 0; radius <= 360; radius += 4)
        {
            int samples = radius == 0 ? 1 : Mathf.Max(12, Mathf.CeilToInt(2f * Mathf.PI * radius / 6f));
            for (int i = 0; i < samples; i++)
            {
                float angle = i * 2f * Mathf.PI / samples;
                Vector3 offset = new(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                if (!TrySampleBed(terrains, combined.center + offset, out float bed))
                    continue;

                float desiredCenter = Mathf.Max(bed + combined.extents.y + 0.25f, surface - 3.5f);
                offset.y = desiredCenter - combined.center.y;
                if (IsReachable(offset))
                {
                    model.position += offset;
                    return;
                }
            }
        }
        Debug.LogError($"Level 3 could not find a reachable underwater site for {model.name}.", model);
    }

    internal void StartWaterSupply()
    {
        if (!RepairsComplete || supplyStreams.Count > 0)
            return;

        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null)
            return;
        supplyMaterial = new Material(shader) { name = "Village water stream" };
        supplyMaterial.SetColor("_BaseColor", new Color(0.58f, 0.89f, 1f));

        foreach (Target tap in taps)
        {
            if (tap == null)
                continue;
            var outlet = new GameObject("Village water supply");
            outlet.transform.SetParent(tap.Root, false);
            outlet.transform.SetPositionAndRotation(tap.Bounds.center, Quaternion.LookRotation(Vector3.up));
            var stream = outlet.AddComponent<ParticleSystem>();
            stream.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = stream.main;
            main.loop = true;
            main.startLifetime = 1.15f;
            main.startSpeed = 2.2f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.15f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var shape = stream.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 8f;
            shape.radius = 0.05f;
            var emission = stream.emission;
            emission.rateOverTime = 24f;
            stream.GetComponent<ParticleSystemRenderer>().sharedMaterial = supplyMaterial;
            stream.Play();
            supplyStreams.Add(stream);
        }
    }

    internal bool Tick(Vector3 position, Vector3 feet, bool diving, bool repairPressed, GameManager game)
    {
        bool pressed = repairPressed;
        if (Stage == WrenchStage && diving)
        {
            Target blockedTarget = FindNearest(position, Reach, testers) ?? FindNearest(position, Reach, taps);
            if (blockedTarget != null)
            {
                if (pressed || blockedTarget != prompted || Time.time >= nextPrompt)
                {
                    game.ShowMessage("Need pipe wrench", 2f);
                    prompted = blockedTarget;
                    nextPrompt = Time.time + 2f;
                }
                return pressed;
            }
        }

        Target nearbyRepair = diving ? Stage switch
        {
            TesterStage => FindNearest(position, Reach, testers) ?? FindNearest(feet, Reach, testers),
            TapStage => FindNearest(position, Reach, taps) ?? FindNearest(feet, Reach, taps),
            _ => null
        } : null;
        ShowRepairMarker(nearbyRepair != null && nearbyRepair.Bounds.SqrDistance(position) <= HighlightReach * HighlightReach
            ? nearbyRepair : null);

        Target target = Stage switch
        {
            WrenchStage => CanReachWrench(feet) ? wrench : null,
            _ when nearbyRepair != null => nearbyRepair,
            _ => null
        };
        if (target == null)
        {
            prompted = null;
            return false;
        }

        if (!pressed)
        {
            if (target != prompted || Time.time >= nextPrompt)
            {
                string action = Stage == WrenchStage ? "pick up the pipe wrench" :
                    Stage == TesterStage ? "repair the water testing machine" : "repair the pipeline tap";
                game.ShowMessage("Press E to " + action, 2f);
                prompted = target;
                nextPrompt = Time.time + 2f;
            }
            return false;
        }

        target.Done = true;
        HideRepairMarker();
        prompted = null;
        if (Stage == WrenchStage)
        {
            target.Root.gameObject.SetActive(false);
            Stage = TesterStage;
            game.ShowMessage("Pipe wrench collected. Dive to repair the three water testing machines.", 4f);
            return true;
        }

        repaired++;
        if (repaired < 3)
        {
            string part = Stage == TesterStage ? "Water testing machines" : "Pipeline taps";
            game.ShowMessage($"{part} repaired: {repaired}/3", 3f);
            return true;
        }

        repaired = 0;
        Stage++;
        if (Stage != FinishedStage)
            game.ShowMessage("Find the old pipeline and repair its three taps.", 4f);
        return true;
    }

    private bool CanReachWrench(Vector3 feet)
    {
        if (wrench == null || wrench.Done || !wrench.Root.gameObject.activeInHierarchy)
            return false;

        Bounds pickupBounds = wrench.Bounds;
        if (wrench.Root.TryGetComponent(out Collider pickupCollider) && pickupCollider.enabled)
            pickupBounds.Encapsulate(pickupCollider.bounds);

        Vector3 offset = feet - pickupBounds.ClosestPoint(feet);
        return Mathf.Abs(offset.y) <= WrenchVerticalReach &&
            offset.x * offset.x + offset.z * offset.z <= Reach * Reach;
    }

    private static Target Find(Dictionary<string, Transform> objects, string name)
    {
        if (objects.TryGetValue(name, out Transform target))
            return new Target(target);
        Debug.LogError("Level 3 repair target is missing: " + name);
        return null;
    }

    private static Target FindNearest(Vector3 position, float reach, params Target[] targets)
    {
        Target nearest = null;
        float distance = reach * reach;
        foreach (Target target in targets)
        {
            if (target == null || target.Done || !target.Root.gameObject.activeInHierarchy)
                continue;
            float squared = target.Bounds.SqrDistance(position);
            if (squared > distance)
                continue;
            distance = squared;
            nearest = target;
        }
        return nearest;
    }

    private void ShowRepairMarker(Target target)
    {
        if (target == null)
        {
            HideRepairMarker();
            return;
        }

        if (repairMarker == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
                return;

            markerMaterial = new Material(shader) { name = "Level 3 yellow repair marker" };
            markerMaterial.SetColor("_BaseColor", new Color(1f, 0.86f, 0.02f));
            repairMarker = new GameObject("Level 3 repair point").AddComponent<LineRenderer>();
            repairMarker.sharedMaterial = markerMaterial;
            repairMarker.useWorldSpace = false;
            repairMarker.loop = true;
            repairMarker.widthMultiplier = 0.12f;
            repairMarker.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            repairMarker.receiveShadows = false;
            repairMarker.positionCount = 32;
            for (int i = 0; i < repairMarker.positionCount; i++)
            {
                float angle = i * Mathf.PI * 2f / repairMarker.positionCount;
                repairMarker.SetPosition(i, new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)));
            }
        }

        Bounds bounds = target.Bounds;
        float radius = Mathf.Clamp(Mathf.Max(bounds.extents.x, bounds.extents.z) + 0.2f, 0.55f, 2.4f);
        repairMarker.transform.position = bounds.center + Vector3.up * (bounds.extents.y + 0.12f);
        repairMarker.transform.localScale = new Vector3(radius, 1f, radius);
        repairMarker.enabled = Time.unscaledTime % 0.8f < 0.48f;
    }

    internal void HideRepairMarker()
    {
        if (repairMarker != null)
            repairMarker.enabled = false;
    }

    internal void Reset()
    {
        Stage = WrenchStage;
        repaired = 0;
        prompted = null;
        nextPrompt = 0f;
        if (wrench != null)
        {
            wrench.Done = false;
            wrench.Root.gameObject.SetActive(true);
        }
        foreach (Target tester in testers)
            if (tester != null)
                tester.Done = false;
        foreach (Target tap in taps)
            if (tap != null)
                tap.Done = false;
        HideRepairMarker();
        ClearWaterSupply();
    }

    private void ClearWaterSupply()
    {
        foreach (ParticleSystem stream in supplyStreams)
            if (stream != null)
                Object.Destroy(stream.gameObject);
        supplyStreams.Clear();
        if (supplyMaterial != null)
            Object.Destroy(supplyMaterial);
        supplyMaterial = null;
    }

    internal void Dispose()
    {
        ClearWaterSupply();
        if (repairMarker != null)
            Object.Destroy(repairMarker.gameObject);
        if (markerMaterial != null)
            Object.Destroy(markerMaterial);
    }

    private sealed class Target
    {
        internal readonly Transform Root;
        internal bool Done;
        private readonly Renderer[] renderers;

        internal Target(Transform root)
        {
            Root = root;
            renderers = root.GetComponentsInChildren<Renderer>(true);
        }

        internal Bounds Bounds
        {
            get
            {
                if (renderers.Length == 0)
                    return new Bounds(Root.position, Vector3.zero);
                Bounds bounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++)
                    bounds.Encapsulate(renderers[i].bounds);
                return bounds;
            }
        }
    }
}
