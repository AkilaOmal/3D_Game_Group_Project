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
        "Find the fuel tank near the broken car.",
        "Find the water pumps.",
        "Find the new pipe.",
        "Find the energy capsules."
    };

    private static readonly string[] PartNames =
        { "fuel tank", "water pump", "new pipe", "energy capsule" };

    private static readonly string[] RepairLetters =
    {
        "Look near the broken car. The fuel tank was left beside it.",
        "Search around the abandoned houses for the water pumps.",
        "Look for the new pipe at the small old house.",
        "Go to the old oak tree and speak to Load Blue about the medical capsules."
    };

    private const float Reach = 5f;
    private const float BoardReach = 3f;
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
    private Transform noticeBoard;
    private Renderer[] boardRenderers;
    private VillageConversation villageConversation;
    private PlayerMovement player;
    private bool noticeBoardNearby;
    private bool letterOpen;
    private string letterHint;
    private GUIStyle letterText;
    private GUIStyle letterTitle;
    private Level3RiverRepair riverRepair;
    private bool returnedToBank;
    private bool villageSupplyStarted;
    private bool readDistributionNotice;

    private int lastReadRiverStage = -1;
    private bool readRiverIntroduction = true;
    public bool HasNearbyPrompt { get; private set; }
    public bool IsShowingResult => shownPrompt == null && Time.time < nextPrompt;

    public bool Initialize()
    {
        loadBlue = GameObject.Find("god");
        controlPanel = FindSceneTransform("Control Panel");
        noticeBoard = FindSceneTransform("notice_board");
        if (noticeBoard != null)
            boardRenderers = noticeBoard.GetComponentsInChildren<Renderer>();
        villageConversation = FindAnyObjectByType<VillageConversation>();
        player = villageConversation != null ? villageConversation.MissionPlayer : FindAnyObjectByType<PlayerMovement>();
        if (villageConversation != null && villageConversation.Level3OpeningCompleted)
        {
            riverRepair = new Level3RiverRepair(gameObject.scene, villageConversation.Level3River,
                villageConversation.Level3RiverSurface, player != null ? player.transform : null);
            return true;
        }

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
        if (villageConversation != null && villageConversation.Level3OpeningCompleted)
        {
            if (riverRepair == null)
                riverRepair = new Level3RiverRepair(gameObject.scene, villageConversation.Level3River,
                    villageConversation.Level3RiverSurface, player != null ? player.transform : null);
            if (riverRepair.RepairsComplete)
            {
                if (!returnedToBank)
                    return TickVillageSupply(interactionPosition, inside, false, game);
                if (UpdateNoticeBoard(interactionPosition, inside, keyboard))
                    return true;
                return TickVillageSupply(interactionPosition, inside, keyboard?.qKey.wasPressedThisFrame == true, game);
            }
            if (UpdateNoticeBoard(interactionPosition, inside, keyboard))
            {
                riverRepair.HideRepairMarker();
                return true;
            }
            if (!inside)
            {
                bool handled = riverRepair.Tick(interactionPosition, player.transform.position,
                    player.IsDiving, keyboard?.eKey.wasPressedThisFrame == true, game);
                if (riverRepair.RepairsComplete)
                    return TickVillageSupply(interactionPosition, false, false, game);
                return handled;
            }
            riverRepair.HideRepairMarker();
            return false;
        }
        if (UpdateNoticeBoard(interactionPosition, inside, keyboard))
            return true;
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

    private bool UpdateNoticeBoard(Vector3 position, bool inside, Keyboard keyboard)
    {
        letterHint = riverRepair != null
            ? GetRiverLetter()
            : stage < RepairLetters.Length ? RepairLetters[stage] : null;
        noticeBoardNearby = !inside && noticeBoard != null && noticeBoard.gameObject.activeInHierarchy &&
            letterHint != null && IsNearNoticeBoard(position);
        if (!noticeBoardNearby)
        {
            letterOpen = false;
            return false;
        }

        bool pressed = keyboard != null && keyboard.eKey.wasPressedThisFrame;
        if (riverRepair != null)
        {
            if (riverRepair.RepairsComplete && pressed && !readDistributionNotice)
            {
                readDistributionNotice = true;
                letterHint = "Go to purify center to start distribution water.";
                letterOpen = true;
                return true;
            }
            if (lastReadRiverStage != riverRepair.Stage)
            {
                lastReadRiverStage = riverRepair.Stage;
                letterOpen = true;
                return true;
            }

            if (pressed && letterOpen && !readRiverIntroduction)
            {
                readRiverIntroduction = true;
                letterHint = GetRiverLetter();
                return true;
            }
        }

        if (!pressed)
            return letterOpen;

        letterOpen = !letterOpen;
        return true;
    }

    private string GetRiverLetter() => riverRepair.RepairsComplete
        ? "Go to purify center to start distribution water."
        : riverRepair.Letter;

    private bool IsNearNoticeBoard(Vector3 position)
    {
        foreach (Renderer renderer in boardRenderers)
        {
            if (renderer != null && renderer.bounds.SqrDistance(position) <= BoardReach * BoardReach)
                return true;
        }
        return (noticeBoard.position - position).sqrMagnitude <= BoardReach * BoardReach;
    }

    private void OnGUI()
    {
        if (!noticeBoardNearby || Time.timeScale <= 0f || player == null || !player.isActiveAndEnabled)
            return;

        if (letterText == null)
        {
            letterText = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
                fontSize = 20
            };
            letterText.normal.textColor = new Color(0.16f, 0.11f, 0.07f);
            letterTitle = new GUIStyle(letterText) { fontSize = 24, fontStyle = FontStyle.Bold };
        }

        float width = Mathf.Min(520f, Screen.width - 32f);
        float left = (Screen.width - width) * 0.5f;
        if (!letterOpen)
        {
            GUI.Box(new Rect(left, Screen.height - 104f, width, 34f), "Press E to read the letter");
            return;
        }

        float height = riverRepair == null ? 200f : 260f;
        float top = (Screen.height - height) * 0.5f;
        if (riverRepair != null)
        {
            letterText.hover.textColor = letterText.normal.textColor;
            letterTitle.hover.textColor = letterTitle.normal.textColor;
        }
        Color color = GUI.color;
        GUI.color = riverRepair == null ? new Color(0.96f, 0.9f, 0.76f) : new Color(0.9f, 0.97f, 0.96f);
        GUI.DrawTexture(new Rect(left, top, width, height), Texture2D.whiteTexture);
        GUI.color = color;
        GUI.Label(new Rect(left, top + 16f, width, 35f), "Notice Board Letter", letterTitle);
        GUI.Label(new Rect(left + 24f, top + 53f, width - 48f, height - 108f), letterHint, letterText);
        GUI.Label(new Rect(left, top + height - 49f, width, 33f),
            riverRepair != null && !readRiverIntroduction ? "Press E to read the wrench letter" : "Press E to close", letterText);
    }

    private bool TickVillageSupply(Vector3 position, bool inside, bool supplyPressed, GameManager game)
    {
        if (!returnedToBank)
        {
            returnedToBank = true;
            villageConversation.ReturnPlayerToLevel3Bank();
            game.ShowMessage("Go to the notice board for your next instruction.", 5f);
            return true;
        }

        if (villageSupplyStarted || !inside || !IsNearSupplyPanel(position))
            return false;

        HasNearbyPrompt = true;
        if (supplyPressed && villageConversation.TryPlayLevel3Ending())
        {
            villageSupplyStarted = true;
            riverRepair.StartWaterSupply();
            return true;
        }

        Prompt(game, "Press Q to start supply water to village");
        return false;
    }

    private bool IsNearSupplyPanel(Vector3 position)
    {
        if (controlPanel == null)
            return false;
        Vector3 delta = controlPanel.position - position;
        if (Mathf.Abs(delta.y) <= 6f && new Vector2(delta.x, delta.z).sqrMagnitude <= Reach * Reach)
            return true;
        foreach (Renderer panel in controlPanel.GetComponentsInChildren<Renderer>())
            if (panel.bounds.SqrDistance(position) <= Reach * Reach)
                return true;
        return false;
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
        riverRepair?.Dispose();
        ClearMarkers();
        if (gold != null)
            Destroy(gold);
    }

    internal void RestartRiverObjectives()
    {
        riverRepair?.Reset();
        returnedToBank = false;
        readDistributionNotice = false;
        lastReadRiverStage = -1;
        readRiverIntroduction = true;
        noticeBoardNearby = false;
        letterOpen = false;
    }
}
