using UnityEngine;
using UnityEngine.InputSystem;

public sealed class PurificationRepairMission : MonoBehaviour
{
    private static readonly string[][] Points =
    {
        new[] { "fuel_point" },
        new[] { "motor_position1", "motor_position2", "motor_position3" },
        new[] { "pipe_position" },
        new[] { "Capsule_point1", "Capsule_point2", "Capsule_point3" }
    };

    private static readonly string[][] Parts =
    {
        new[] { "fuelcan" },
        new[] { "water_pump1", "water_pump2", "water_pump3" },
        new[] { "new pipe" },
        new[] { "capsulas_energy1", "capsulas_energy2", "capsulas_energy3" }
    };

    private static readonly string[] Hints =
    {
        "Find the fuel tank, search near the oak tree.",
        "Find the water pumps.",
        "Find the new pipe.",
        "Find the energy capsules."
    };

    private static readonly string[] PartNames =
        { "fuel tank", "water pump", "new pipe", "energy capsule" };

    private const float Reach = 5f;
    private Transform[][] sockets;
    private Transform[][] items;
    private Transform[] markers;
    private Material gold;
    private int stage;
    private bool receivingCapsules;
    private GameObject loadBlue;
    private int installed;
    private bool[] carried;
    private bool[] fitted;
    private string shownPrompt;
    private float nextPrompt;
    private Transform controlPanel;
    private bool engineStarted;
    public bool HasNearbyPrompt { get; private set; }
    public bool IsShowingResult => shownPrompt == null && Time.time < nextPrompt;

    public bool Initialize()
    {
        loadBlue = GameObject.Find("god");
        controlPanel = FindSceneTransform("Control Panel");
        sockets = new Transform[Points.Length][];
        items = new Transform[Parts.Length][];
        for (int i = 0; i < Points.Length; i++)
        {
            sockets[i] = new Transform[Points[i].Length];
            items[i] = new Transform[Parts[i].Length];
            for (int j = 0; j < Points[i].Length; j++)
            {
                sockets[i][j] = FindSceneTransform(Points[i][j]);
                items[i][j] = FindSceneTransform(Parts[i][j]);
                if (sockets[i][j] == null || items[i][j] == null)
                {
                    Debug.LogError($"Purification repair is missing {Points[i][j]} or {Parts[i][j]}.", this);
                    return false;
                }
            }
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null)
            shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
            return false;
        gold = new Material(shader);
        gold.SetColor("_BaseColor", new Color(1f, 0.72f, 0.08f));
        BeginStage();
        return true;
    }

    public bool Tick(Vector3 interactionPosition, bool inside, Keyboard keyboard, GameManager game)
    {
        HasNearbyPrompt = false;
        if (stage >= Points.Length)
        {
            CheckStartEngine(interactionPosition, inside, keyboard, game);
            return false;
        }

        bool blink = Time.unscaledTime % 0.9f < 0.55f;
        for (int i = 0; i < markers.Length; i++)
            markers[i].gameObject.SetActive(inside && blink && !fitted[i]);

        if (keyboard == null)
            return false;

        if (!inside && stage == 3 && loadBlue != null && loadBlue.activeInHierarchy)
        {
            if (!receivingCapsules && (loadBlue.transform.position - interactionPosition).sqrMagnitude <= Reach * Reach)
            {
                Prompt(game, "Press T to talk to Load Blue");
                if (keyboard.tKey.wasPressedThisFrame)
                {
                    var village = FindAnyObjectByType<VillageConversation>();
                    if (village != null)
                    {
                        receivingCapsules = true;
                        StartCoroutine(ReceiveCapsules(village, game));
                    }
                }
            }
            return false;
        }

        int index = FindNearest(inside ? sockets[stage] : items[stage], interactionPosition, inside);
        if (index < 0)
        {
            shownPrompt = null;
            return false;
        }

        HasNearbyPrompt = true;
        if (!inside)
        {
            if (keyboard.eKey.wasPressedThisFrame)
            {
                carried[index] = true;
                items[stage][index].gameObject.SetActive(false);
                Notify(game, $"Collected the {PartNames[stage]}. Return to the purification center.");
                return true;
            }
            Prompt(game, $"Press E to collect the {PartNames[stage]}");
            return false;
        }

        if (!carried[index])
        {
            Prompt(game, (stage == 3 && loadBlue != null && loadBlue.activeInHierarchy
                ? "Find Load Blue near the oak tree for the medical capsules."
                : Hints[stage]) + " Press E to exit.");
            return false;
        }

        if (!keyboard.qKey.wasPressedThisFrame)
        {
            Prompt(game, $"Press Q to install the {PartNames[stage]}");
            return false;
        }

        Transform item = items[stage][index];
        Transform socket = sockets[stage][index];
        if (stage == 1)
            PlacePumpOnSlot(item, socket);
        else
        {
            item.SetParent(socket, true);
            item.SetPositionAndRotation(socket.position, socket.rotation);
            item.gameObject.SetActive(true);
        }
        fitted[index] = true;
        markers[index].gameObject.SetActive(false);
        installed++;
        if (installed < markers.Length)
        {
            Notify(game, $"Successfully installed the {PartNames[stage]}.");
            return false;
        }

        bool first = stage == 0;
        ClearMarkers();
        stage++;
        if (stage == Points.Length)
            Notify(game, "Go to the Control Panel to start the purification center.");
        else
        {
            BeginStage();
            Notify(game, first ? "Successfully collected first item." : "Successfully installed all parts for this step.");
        }
        return false;
    }

    private System.Collections.IEnumerator ReceiveCapsules(VillageConversation village, GameManager game)
    {
        yield return village.PlayLoadBlue(loadBlue);
        receivingCapsules = false;
        if (loadBlue.activeInHierarchy)
            yield break;

        for (int i = 0; i < carried.Length; i++)
        {
            carried[i] = true;
            items[stage][i].gameObject.SetActive(false);
        }
        Notify(game, "Capsules are collected go to repair purify machine");
    }

    private static void PlacePumpOnSlot(Transform pump, Transform socket)
    {
        // Move the original object without inheriting the slot's scale.
        pump.position = socket.position;
        pump.gameObject.SetActive(true);
        Renderer[] renderers = pump.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
            return;

        Bounds pumpBounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            pumpBounds.Encapsulate(renderers[i].bounds);

        Renderer slotRenderer = socket.GetComponent<Renderer>();
        Collider slotCollider = socket.GetComponent<Collider>();
        Bounds slotBounds = slotRenderer != null ? slotRenderer.bounds :
            slotCollider != null && slotCollider.enabled ? slotCollider.bounds :
            new Bounds(socket.position, Vector3.zero);
        pump.position += new Vector3(slotBounds.center.x - pumpBounds.center.x,
            slotBounds.max.y - pumpBounds.min.y, slotBounds.center.z - pumpBounds.center.z);
    }

    private void CheckStartEngine(Vector3 position, bool inside, Keyboard keyboard, GameManager game)
    {
        if (engineStarted || !inside || controlPanel == null ||
            (controlPanel.position - position).sqrMagnitude > Reach * Reach)
            return;

        HasNearbyPrompt = true;
        if (keyboard == null || !keyboard.qKey.wasPressedThisFrame)
        {
            Prompt(game, "Start Engine - Press Q");
            return;
        }

        var leader = FindAnyObjectByType<VillageConversation>();
        if (leader == null)
            return;

        engineStarted = true;
        leader.QueuePurificationEnding();
        Notify(game, "Purifying started. Meet the Village Leader.");
    }

    private int FindNearest(Transform[] candidates, Vector3 position, bool inside)
    {
        int nearest = -1;
        float limit = Reach * Reach;
        for (int i = 0; i < candidates.Length; i++)
        {
            if (inside ? fitted[i] : carried[i] || !candidates[i].gameObject.activeInHierarchy)
                continue;
            float distance = (candidates[i].position - position).sqrMagnitude;
            if (distance <= limit)
            {
                limit = distance;
                nearest = i;
            }
        }
        return nearest;
    }

    private void BeginStage()
    {
        installed = 0;
        int count = sockets[stage].Length;
        carried = new bool[count];
        fitted = new bool[count];
        markers = new Transform[count];
        for (int i = 0; i < count; i++)
        {
            GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            marker.name = "Repair marker";
            marker.GetComponent<Collider>().enabled = false;
            marker.GetComponent<Renderer>().sharedMaterial = gold;
            Transform socket = sockets[stage][i];
            Collider socketCollider = socket.GetComponent<Collider>();
            float markerHeight = socketCollider != null && socketCollider.enabled
                ? Mathf.Max(socket.position.y, socketCollider.bounds.max.y) + 0.65f
                : socket.position.y + 0.85f;
            marker.transform.position = new Vector3(socket.position.x, markerHeight, socket.position.z);
            marker.transform.localScale = Vector3.one * 1.2f;
            marker.transform.SetParent(sockets[stage][i], true);
            marker.SetActive(false);
            markers[i] = marker.transform;
        }
    }

    private Transform FindSceneTransform(string objectName)
    {
        foreach (GameObject root in gameObject.scene.GetRootGameObjects())
            foreach (Transform node in root.GetComponentsInChildren<Transform>(true))
                if (node.name == objectName)
                    return node;
        return null;
    }

    private void Notify(GameManager game, string message)
    {
        game.ShowMessage(message, 3f);
        shownPrompt = null;
        nextPrompt = Time.time + 3f;
    }

    private void Prompt(GameManager game, string message)
    {
        if (Time.time < nextPrompt && shownPrompt == null)
            return;
        if (shownPrompt == message && Time.time < nextPrompt)
            return;
        game.ShowMessage(message, 3f);
        shownPrompt = message;
        nextPrompt = Time.time + 2.5f;
    }

    private void ClearMarkers()
    {
        if (markers == null)
            return;
        foreach (Transform marker in markers)
            if (marker != null)
                Destroy(marker.gameObject);
        markers = null;
    }

    private void OnDestroy()
    {
        ClearMarkers();
        if (gold != null)
            Destroy(gold);
    }
}
