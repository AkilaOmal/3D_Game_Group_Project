using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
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

    internal int Stage { get; private set; }

    internal string Letter => Stage switch
    {
        WrenchStage => "Look inside the big house for the pipe wrench. Press E to pick it up.",
        TesterStage => $"Dive into the river and find the three water testing machines. Press E next to each machine to repair it. Repaired {repaired}/3.",
        TapStage => $"Dive to the old pipeline and repair its three taps. Press E next to each tap. Repaired {repaired}/3.",
        _ => "The testers and pipeline taps are repaired. Meet the Village Leader."
    };

    internal Level3RiverRepair(Scene scene)
    {
        var named = new Dictionary<string, Transform>(System.StringComparer.OrdinalIgnoreCase);
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform node in root.GetComponentsInChildren<Transform>(true))
                named.TryAdd(node.name, node);

        wrench = Find(named, "pipewrench");
        for (int i = 0; i < testers.Length; i++)
        {
            testers[i] = Find(named, $"water_tester{i + 1}");
        }

        Target pipeline = Find(named, "pipeLine");
        if (pipeline == null)
            return;

        string[] tapNames = { "01_3", "02_4", "03_3" };
        for (int i = 0; i < taps.Length; i++)
        {
            Transform tap = null;
            foreach (Transform child in pipeline.Root.GetComponentsInChildren<Transform>(true))
                if (child.name == tapNames[i])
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

    internal bool Tick(Vector3 position, Vector3 feet, bool diving, Keyboard keyboard, GameManager game)
    {
        bool pressed = keyboard != null && keyboard.eKey.wasPressedThisFrame;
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
            TesterStage => FindNearest(position, Reach, testers),
            TapStage => FindNearest(position, Reach, taps),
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
        game.ShowMessage(Stage == FinishedStage
            ? "Meet the Village Leader."
            : "Find the old pipeline and repair its three taps.", 4f);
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
    }

    internal void Dispose()
    {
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
