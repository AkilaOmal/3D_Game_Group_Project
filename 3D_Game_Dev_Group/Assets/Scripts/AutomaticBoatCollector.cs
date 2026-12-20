using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

public class AutomaticBoatCollector : MonoBehaviour
{
    public bool IsWaitingForUnload => waitingForUnload;
    public bool MissionCompleted => missionCompleted;
    public Transform DisposalPoint => boatDisposalPoint;

    [Header("Boat")]
    public Transform boatTransform;
    public float moveSpeed = 4f;
    public float turnSpeed = 120f;
    [SerializeField] private BoxCollider hullCollider;

    [Header("Waypoints")]
    public Transform[] collectionPoints;
    public Transform unloadingPoint;

    [Header("Trash")]
    public GameObject[] trashObjects;
    [Min(0f)] public float collectionRadius = 5f;
    public int pointsPerTrash = 10;

    [Header("Unloading")]
    public int unloadingReward = 100;
    [SerializeField] private Transform boatDisposalPoint;
    [SerializeField] private Transform disposalPlayer;
    [SerializeField] private GameObject disposalTrashPrefab;
    [SerializeField] private Vector3 riverbankTrashOffset = new Vector3(-3f, 0f, 0f);
    [SerializeField] private Vector3 disposalDockOffset = new Vector3(12f, 0f, 0f);
    [SerializeField, Min(0f)] private float disposalInteractionDistance = 5f;
    private const float NotificationDuration = 3f;

    [Header("UI")]
    public TMP_Text scoreText;
    public TMP_Text statusText;
    public GameObject missionCompletePanel;

    [Header("Controllers")]
    public CharacterController boatController;
    public Behaviour manualBoatController;

    private int currentPoint = 0;
    private int totalScore = 0;
    private int totalCollected = 0;

    private bool isCollecting = false;
    private bool isReturning = false;
    private bool waitingForUnload = false;
    private bool showingFactoryDirections;
    private bool showingDisposalPrompt;
    private bool missionCompleted = false;

    private Transform currentTarget;
    private Vector3 hullCenterOffset;
    [SerializeField] private Transform riverSurface;
    private readonly Queue<(Vector3 position, GameObject litter, bool originalPickup)> riverRoute = new();

    private bool BuildRiverRoute()
    {
        Renderer water = riverSurface.GetComponent<Renderer>();
        if (water == null)
            return false;

        Bounds bounds = water.bounds;
        Terrain[] terrains = Terrain.activeTerrains;
        const int step = 5;
        const int pickupSpacing = 45;
        float surface = riverSurface.position.y;
        bool InWater(Vector3 point)
        {
            foreach (Terrain terrain in terrains)
            {
                Vector3 local = point - terrain.GetPosition();
                Vector3 size = terrain.terrainData.size;
                if (local.x >= 0 && local.z >= 0 && local.x <= size.x && local.z <= size.z)
                    return terrain.SampleHeight(point) + terrain.GetPosition().y < surface - 0.15f;
            }
            return false;
        }

        float clearance = 1.5f;
        if (hullCollider != null)
            clearance = Mathf.Max(clearance, Mathf.Min(hullCollider.bounds.extents.x, hullCollider.bounds.extents.z));
        bool Clear(Vector3 point) =>
            point.x >= bounds.min.x && point.x <= bounds.max.x &&
            point.z >= bounds.min.z && point.z <= bounds.max.z &&
            InWater(point) && InWater(point + Vector3.right * clearance) &&
            InWater(point - Vector3.right * clearance) && InWater(point + Vector3.forward * clearance) &&
            InWater(point - Vector3.forward * clearance);
        bool Connected(Vector3 from, Vector3 to, bool dock = false)
        {
            from.y = to.y;
            int samples = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(from, to)));
            for (int i = 1; i <= samples; i++)
                if (!(dock ? InWater(Vector3.Lerp(from, to, (float)i / samples)) :
                    Clear(Vector3.Lerp(from, to, (float)i / samples))))
                    return false;
            return true;
        }

        Vector3 Position(Vector2Int cell) => new Vector3(cell.x * step, surface, cell.y * step);
        Vector2Int Cell(Vector3 point) => new Vector2Int(Mathf.RoundToInt(point.x / step), Mathf.RoundToInt(point.z / step));
        Vector2Int[] directions = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };
        Vector3 start = boatTransform.TransformPoint(hullCenterOffset);
        Vector2Int seed = Cell(start);
        bool foundSeed = false;
        float bestSeed = float.PositiveInfinity;
        for (int x = -3; x <= 3; x++)
        for (int z = -3; z <= 3; z++)
        {
            Vector2Int candidate = Cell(start) + new Vector2Int(x, z);
            Vector3 point = Position(candidate);
            float distance = (point - start).sqrMagnitude;
            if (distance < bestSeed && Clear(point) && Connected(start, point, true))
            {
                bestSeed = distance;
                seed = candidate;
                foundSeed = true;
            }
        }
        if (!foundSeed)
            return false;

        var graph = new Dictionary<Vector2Int, List<Vector2Int>> { [seed] = new List<Vector2Int>() };
        var frontier = new Queue<Vector2Int>();
        frontier.Enqueue(seed);
        while (frontier.Count > 0)
        {
            Vector2Int cell = frontier.Dequeue();
            foreach (Vector2Int direction in directions)
            {
                Vector2Int next = cell + direction;
                if (!Connected(Position(cell), Position(next)))
                    continue;
                graph[cell].Add(next);
                if (graph.ContainsKey(next))
                    continue;
                graph.Add(next, new List<Vector2Int>());
                frontier.Enqueue(next);
            }
        }

        Vector2Int Nearest(Vector3 position, bool dock, out bool found)
        {
            Vector2Int best = seed;
            float distance = float.PositiveInfinity;
            found = false;
            foreach (Vector2Int cell in graph.Keys)
            {
                Vector3 point = Position(cell);
                float delta = (position - point).sqrMagnitude;
                if (delta >= distance || (dock && !Connected(point, position, true)))
                    continue;
                distance = delta;
                best = cell;
                found = true;
            }
            return best;
        }

        Vector2Int factory = Nearest(unloadingPoint.position, true, out bool factoryReachable);
        if (!factoryReachable)
            return false;

        var pending = new List<(Vector3 position, GameObject litter, bool originalPickup)>();
        pending.Add((Position(seed), null, false));
        Vector2Int current = seed;
        Vector2Int AppendPath(HashSet<Vector2Int> destinations)
        {
            var previous = new Dictionary<Vector2Int, Vector2Int> { [current] = current };
            frontier.Enqueue(current);
            Vector2Int end = current;
            while (frontier.Count > 0)
            {
                end = frontier.Dequeue();
                if (destinations.Contains(end))
                    break;
                foreach (Vector2Int next in graph[end])
                    if (previous.TryAdd(next, end))
                        frontier.Enqueue(next);
            }
            frontier.Clear();
            var path = new Stack<Vector2Int>();
            for (Vector2Int node = end; node != current; node = previous[node])
                path.Push(node);
            while (path.Count > 0)
                pending.Add((Position(path.Pop()), null, false));
            current = end;
            return end;
        }

        void AddOriginal(Transform point)
        {
            AppendPath(new HashSet<Vector2Int> { Nearest(point.position, false, out _) });
            Vector3 anchor = Position(current);
            if (Connected(anchor, point.position))
            {
                pending.Add((point.position, null, true));
                pending.Add((anchor, null, false));
            }
            else
            {
                pending.Add((anchor, null, true));
            }
        }

        for (int i = 0; i < collectionPoints.Length - 1; i++)
            AddOriginal(collectionPoints[i]);

        var sites = new Dictionary<Vector2Int, Vector2Int>();
        foreach (Vector2Int cell in graph.Keys)
        {
            Vector3 position = Position(cell);
            var region = new Vector2Int(Mathf.FloorToInt(position.x / pickupSpacing),
                Mathf.FloorToInt(position.z / pickupSpacing));
            sites.TryAdd(region, cell);
        }
        GameObject template = GameObject.Find("FlotingTrash 1 (25)");
        if (template != null)
        {
            var destinations = new HashSet<Vector2Int>(sites.Values);
            while (destinations.Count > 0)
            {
                Vector2Int site = AppendPath(destinations);
                destinations.Remove(site);
                Vector3 position = Position(site);
                GameObject pile = CreateRiverPile(template, position);
                pending.Add((position, pile, false));
            }
        }

        AddOriginal(collectionPoints[collectionPoints.Length - 1]);
        AppendPath(new HashSet<Vector2Int> { factory });
        pending.Add((unloadingPoint.position, null, false));
        foreach (var stop in pending)
            riverRoute.Enqueue(stop);
        return true;
    }

    private GameObject CreateRiverPile(GameObject template, Vector3 center)
    {
        var pile = new GameObject("Boat Trash Pickup");
        pile.transform.SetParent(transform.parent);
        pile.transform.position = center;
        int index = 0;
        foreach (MeshRenderer source in template.GetComponentsInChildren<MeshRenderer>())
        {
            if (!source.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null)
                continue;
            var piece = new GameObject(source.name, typeof(MeshFilter), typeof(MeshRenderer));
            piece.transform.SetParent(pile.transform, false);
            piece.GetComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            piece.GetComponent<MeshRenderer>().sharedMaterials = source.sharedMaterials;
            piece.transform.localScale = source.transform.lossyScale;
            piece.transform.rotation = Quaternion.Euler(0, index * 137.5f, 0) * source.transform.rotation;
            Vector3 offset = Quaternion.Euler(0, index++ * 137.5f, 0) * Vector3.forward * 0.85f;
            piece.transform.position = center + offset - piece.transform.TransformVector(filter.sharedMesh.bounds.center);
        }
        return pile;
    }


    void Start()
    {
        UpdateScoreUI();

        if (missionCompletePanel != null)
            missionCompletePanel.SetActive(false);
    }

    void Update()
    {
        if (isCollecting || isReturning)
        {
            MoveBoat();
        }

        if (waitingForUnload && !showingFactoryDirections && Time.timeScale > 0f)
            CheckDisposalInteraction();
    }

    //public void StartCollection()
    //{
    //    if (collectionPoints == null || collectionPoints.Length == 0)
    //    {
    //        Debug.LogError("Collection points are not assigned!");
    //        return;
    //    }

    //    if (boatTransform == null)
    //        boatTransform = transform;

    //    if (manualBoatController != null)
    //        manualBoatController.enabled = false;

    //    if (boatController != null)
    //        boatController.enabled = true;

    //    currentPoint = 0;
    //    totalCollected = 0;

    //    isCollecting = true;
    //    isReturning = false;
    //    waitingForUnload = false;
    //    missionCompleted = false;

    //    currentTarget = collectionPoints[currentPoint];

    //    ShowStatus("Boat is collecting trash...");
    //}
    public bool StartCollection()
    {
        if (Time.timeScale <= 0f || isCollecting || isReturning || waitingForUnload || missionCompleted)
            return false;

        BuddyMissionGuide guide = FindAnyObjectByType<BuddyMissionGuide>();
        if (guide != null && !guide.BoatMissionAvailable)
        {
            GameManager.Instance?.ShowMessage("Finish the riverbank cleanup first.");
            return false;
        }

        if (collectionPoints == null || collectionPoints.Length == 0)
        {
            Debug.LogError("Collection points are not assigned!");
            return false;
        }

        if (unloadingPoint == null || System.Array.Exists(collectionPoints, point => point == null))
        {
            Debug.LogError("Assign every boat collection point and the factory point.", this);
            return false;
        }

        if (boatTransform == null)
            boatTransform = transform;

        if (hullCollider != null)
        {
            Vector3 hullCenter = hullCollider.transform.TransformPoint(hullCollider.center);
            hullCenterOffset = boatTransform.InverseTransformPoint(hullCenter);
            hullCenterOffset.y = 0f;
        }

        if (riverSurface != null && !BuildRiverRoute())
        {
            ShowStatus("The boat could not find a water route to the factory.");
            return false;
        }

        if (manualBoatController != null)
            manualBoatController.enabled = false;

        if (boatController != null)
            boatController.enabled = false;

        currentPoint = 0;
        totalCollected = 0;

        isCollecting = true;
        isReturning = false;
        waitingForUnload = false;
        missionCompleted = false;

        currentTarget = collectionPoints[currentPoint];

        ShowStatus("Boat is collecting trash...");

        return true;
    }

    //void MoveBoat()
    //{
    //    if (currentTarget == null)
    //        return;

    //    // Keep boat on its current Y level
    //    Vector3 targetPosition = new Vector3(
    //        currentTarget.position.x,
    //        boatTransform.position.y,
    //        currentTarget.position.z
    //    );

    //    // Calculate movement direction
    //    Vector3 direction = targetPosition - boatTransform.position;

    //    // Rotate boat towards target
    //    if (direction != Vector3.zero)
    //    {
    //        Quaternion targetRotation =
    //            Quaternion.LookRotation(direction);

    //        boatTransform.rotation = Quaternion.RotateTowards(
    //            boatTransform.rotation,
    //            targetRotation,
    //            turnSpeed * Time.deltaTime
    //        );
    //    }

    //    // Move boat directly towards waypoint
    //    Vector3 nextPosition = Vector3.MoveTowards(
    //        boatTransform.position,
    //        targetPosition,
    //        moveSpeed * Time.deltaTime
    //    );

    //    if (boatController != null && boatController.enabled)
    //    {
    //        boatController.Move(nextPosition - boatTransform.position);
    //    }
    //    else
    //    {
    //        boatTransform.position = nextPosition;
    //    }

    //    // Waypoint reached
    //    if (Vector3.Distance(boatTransform.position, targetPosition) < 0.15f)
    //    {
    //        if (isCollecting)
    //        {
    //            ReachCollectionPoint();
    //        }
    //        else if (isReturning)
    //        {
    //            ArriveAtUnloadingStation();
    //        }
    //    }
    //}

    void MoveBoat()
    {
        if (currentTarget == null)
            return;

        Vector3 hullPosition = boatTransform.TransformPoint(hullCenterOffset);
        Vector3 destination = riverRoute.Count > 0 ? riverRoute.Peek().position : currentTarget.position;
        Vector3 targetPosition = new Vector3(
            destination.x,
            hullPosition.y,
            destination.z
        );

        // Rotate towards waypoint
        Vector3 direction = targetPosition - hullPosition;

        if (direction.sqrMagnitude > 0.001f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(direction);

            boatTransform.rotation = Quaternion.RotateTowards(
                boatTransform.rotation,
                targetRotation,
                turnSpeed * Time.deltaTime
            );
        }

        // Steer the hull center while keeping the imported model's vertical offset.
        Vector3 nextPosition = Vector3.MoveTowards(
            hullPosition,
            targetPosition,
            moveSpeed * Time.deltaTime
        );
        boatTransform.position = nextPosition - boatTransform.TransformVector(hullCenterOffset);

        // Check whether boat reached waypoint
        if (nextPosition == targetPosition)
        {
            if (riverRoute.Count > 0)
            {
                var stop = riverRoute.Dequeue();
                if (stop.originalPickup)
                {
                    CollectTrash();
                    currentPoint++;
                }
                if (stop.litter != null)
                {
                    stop.litter.SetActive(false);
                    totalScore += pointsPerTrash;
                    totalCollected++;
                    UpdateScoreUI();
                    ShowStatus("Trash collected: " + totalCollected);
                }
                if (riverRoute.Count == 0)
                {
                    isCollecting = false;
                    ArriveAtUnloadingStation();
                }
                return;
            }

            if (isCollecting)
            {
                ReachCollectionPoint();
            }
            else if (isReturning)
            {
                ArriveAtUnloadingStation();
            }
        }
    }

    void ReachCollectionPoint()
    {
        Debug.Log("Reached boat collection point " + (currentPoint + 1), this);
        CollectTrash();

        currentPoint++;

        if (currentPoint < collectionPoints.Length)
        {
            currentTarget = collectionPoints[currentPoint];

            ShowStatus("Moving to collection point " + (currentPoint + 1));
        }
        else
        {
            StartReturnToStation();
        }
    }

    void CollectTrash()
    {
        int collectedAtPoint = 0;

        foreach (GameObject trash in trashObjects)
        {
            if (trash != null && trash.activeInHierarchy)
            {
                Vector3 offset = trash.transform.position - boatTransform.TransformPoint(hullCenterOffset);
                offset.y = 0f;
                if (offset.sqrMagnitude <= collectionRadius * collectionRadius)
                {
                    trash.SetActive(false);

                    totalScore += pointsPerTrash;
                    totalCollected++;
                    collectedAtPoint++;
                }
            }
        }

        UpdateScoreUI();

        Debug.Log("Collected " + collectedAtPoint +
                  " trash objects at Point " + (currentPoint + 1));

        ShowStatus("Trash collected: " + totalCollected);
    }

    void StartReturnToStation()
    {
        isCollecting = false;

        if (unloadingPoint == null)
        {
            Debug.LogError("Unloading point is not assigned!");
            return;
        }

        isReturning = true;
        currentTarget = unloadingPoint;

        ShowStatus("Returning to recycling station...");
    }

    void ArriveAtUnloadingStation()
    {
        isReturning = false;
        waitingForUnload = true;
        showingFactoryDirections = true;
        StartCoroutine(ShowFactoryDirections());
    }

    private IEnumerator ShowFactoryDirections()
    {
        ShowStatus("Go to the factory station near the recycling factory.");
        yield return new WaitForSecondsRealtime(NotificationDuration);

        ShowStatus(string.Empty);
        showingFactoryDirections = false;
    }

    private void CheckDisposalInteraction()
    {
        bool playerNearby = IsPlayerAtDisposalPoint();

        if (playerNearby != showingDisposalPrompt)
        {
            showingDisposalPrompt = playerNearby;
            ShowStatus(playerNearby ? "Press E to dispose of trash" : string.Empty);
        }

        if (playerNearby && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            UnloadWaste();
    }

    private bool IsPlayerAtDisposalPoint()
    {
        if (boatDisposalPoint == null || disposalPlayer == null)
            return false;

        // Cover the walk between the riverbank marker and the original dock entrance.
        Vector3 playerOffset = disposalPlayer.position - boatDisposalPoint.position;
        Vector2 playerOnGround = new Vector2(playerOffset.x, playerOffset.z);
        Vector2 dockOnGround = new Vector2(disposalDockOffset.x, disposalDockOffset.z);
        float dockLengthSquared = dockOnGround.sqrMagnitude;
        float alongDock = dockLengthSquared > 0f
            ? Mathf.Clamp01(Vector2.Dot(playerOnGround, dockOnGround) / dockLengthSquared)
            : 0f;
        return (playerOnGround - alongDock * dockOnGround).sqrMagnitude <=
            disposalInteractionDistance * disposalInteractionDistance;
    }

    void UnloadWaste()
    {
        waitingForUnload = false;

        if (disposalTrashPrefab != null)
        {
            Vector3 bankPosition = boatDisposalPoint.position + riverbankTrashOffset;
            var trashPile = Instantiate(disposalTrashPrefab, bankPosition, Quaternion.identity);
            trashPile.name = "Disposed Boat Trash";
            GameObject belt = GameObject.Find("FactoryBelt");
            if (belt != null && belt.GetComponent<FactoryBeltTrashProcessing>() == null)
                belt.AddComponent<FactoryBeltTrashProcessing>().Prepare(trashPile, disposalPlayer);
        }

        totalScore += unloadingReward;

        UpdateScoreUI();

        CompleteMission();
    }

    void CompleteMission()
    {
        missionCompleted = true;

        ShowStatus(missionCompletePanel != null ? string.Empty : "Mission Complete");

        if (missionCompletePanel != null)
            missionCompletePanel.SetActive(true);
        StartCoroutine(HideMissionComplete());

        Debug.Log("Mission 1.4 Completed!");
    }

    private IEnumerator HideMissionComplete()
    {
        yield return new WaitForSecondsRealtime(NotificationDuration);
        if (missionCompletePanel != null)
            missionCompletePanel.SetActive(false);
        ShowStatus(string.Empty);
    }

    void UpdateScoreUI()
    {
        if (scoreText != null)
            scoreText.text = "Points: " + totalScore;
    }

    void ShowStatus(string message)
    {
        if (statusText != null)
            statusText.text = message;

        if (!string.IsNullOrEmpty(message))
            Debug.Log(message);
    }
}

