using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public sealed class BuddyMissionGuide : MonoBehaviour
{
    [SerializeField] private VillageConversation opening;
    [SerializeField] private PlayerMovement player;
    [SerializeField] private Transform buddy;
    [SerializeField] private RuntimeAnimatorController buddyController;
    [SerializeField] private GarbageBin[] trashBins;
    [SerializeField] private Transform boatPort;
    [SerializeField] private Transform waterSurface;
    [SerializeField] private AudioClip followMe;

    private enum Stage { Waiting, Riverbank, Collect, Deposit, BoatDiscovery, BoatPort, Follow, FactoryRoute, FactoryReady }
    private const int RequiredPiles = 5;
    private readonly List<TrashCollect> requiredPiles = new();
    public bool BoatMissionAvailable => stage >= Stage.BoatPort;
    private const float WalkSpeed = 12f;
    private const float CellSize = 5f;
    private static readonly int IsWalking = Animator.StringToHash("IsWalking");
    private static readonly Vector2Int[] Neighbors =
        { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };

    private Stage stage;
    private Animator animator;
    private AudioSource voice;
    private GameManager game;
    private AutomaticBoatCollector boatCollector;
    private TrashCollect[] litter;
    private Terrain[] terrains;
    private Transform target;
    private float nextReminder;
    private float nextRoute;
    private float footOffset;
    private Vector3 plannedDestination;
    private readonly Queue<Vector3> path = new();

    private void OnEnable() => opening.Completed += Begin;
    private void OnDisable()
    {
        opening.Completed -= Begin;
        if (game != null)
            game.GarbageDepositCompleted -= OnGarbageDepositCompleted;
    }

    private void Begin()
    {
        if (stage != Stage.Waiting)
            return;

        game = GameManager.Instance;
        game.GarbageDepositCompleted += OnGarbageDepositCompleted;
        boatCollector = FindAnyObjectByType<AutomaticBoatCollector>();
        terrains = Terrain.activeTerrains;
        litter = FindObjectsByType<TrashCollect>();
        AddRiverbankLitter();
        animator = buddy.GetComponent<Animator>();
        if (animator == null)
            animator = buddy.gameObject.AddComponent<Animator>();
        animator.runtimeAnimatorController = buddyController;
        animator.applyRootMotion = false;

        float floor = buddy.position.y;
        foreach (Renderer part in buddy.GetComponentsInChildren<Renderer>())
            floor = Mathf.Min(floor, part.bounds.min.y);
        footOffset = buddy.position.y - floor;

        voice = buddy.gameObject.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.clip = followMe;
        stage = Stage.Riverbank;
        SetTarget(FindRiverbankTrash());
        game.ShowMessage("Mission 1.1: Follow Buddy to the riverbank.");
    }

    private void Update()
    {
        bool playerCanInteract = Time.timeScale > 0f && player != null && player.isActiveAndEnabled;
        if (playerCanInteract && stage != Stage.Waiting && stage != Stage.BoatDiscovery)
            UpdateMission();

        if (stage == Stage.Waiting || stage == Stage.BoatDiscovery || !playerCanInteract)
        {
            if (animator != null)
                animator.SetBool(IsWalking, false);
            return;
        }

        if (stage != Stage.BoatDiscovery)
            GuidePlayer();
    }

    private void UpdateMission()
    {
        if (stage == Stage.Follow && boatCollector != null && boatCollector.IsWaitingForUnload)
        {
            Transform factoryPoint = boatCollector.DisposalPoint;
            if (factoryPoint == null)
                factoryPoint = boatCollector.transform;
            stage = Stage.FactoryRoute;
            SetTarget(factoryPoint);
            game.ShowMessage("Follow Buddy across the bridge and road to the factory station.");
        }

        if (stage == Stage.FactoryRoute && target != null &&
            Distance(player.transform.position, target.position) <= 7f)
        {
            stage = Stage.FactoryReady;
            SetTarget(null);
            game.ShowMessage("Factory station reached. Press E to dispose of the collected trash.");
        }

        switch (stage)
        {
            case Stage.Riverbank:
                if (target == null)
                    SetTarget(FindRiverbankTrash() ?? NearestBin());
                if (target != null && Distance(player.transform.position, target.position) <= 9f)
                {
                    stage = Stage.Collect;
                    game.ShowMessage("Collect the five large riverbank trash piles. Press E near each pile.");
                }
                break;
            case Stage.Collect:
                if (game.Points >= 500 || game.GarbageCollected >= game.maxGarbage)
                {
                    stage = Stage.Deposit;
                    SetTarget(NearestBin());
                    game.ShowMessage("Follow Buddy to the trash bin and press F to deposit.");
                }
                else if (target == null || !target.gameObject.activeInHierarchy)
                    SetTarget(FindRiverbankTrash());
                break;
            case Stage.Deposit:
                if (game.GarbageCollected == 0)
                {
                    stage = Stage.Collect;
                    SetTarget(FindRiverbankTrash());
                }
                break;
            case Stage.BoatPort:
                if (Distance(player.transform.position, boatPort.position) <= 8f)
                {
                    stage = Stage.Follow;
                    SetTarget(null);
                    game.ShowMessage("Mission 1.2: Discover the Trash Collector Boat. Press E at the boat port.");
                }
                break;
        }
    }

    private void OnGarbageDepositCompleted()
    {
        if ((stage != Stage.Riverbank && stage != Stage.Collect && stage != Stage.Deposit) ||
            game.Points < 500)
            return;

        stage = Stage.BoatDiscovery;
        SetTarget(null);
        animator.SetBool(IsWalking, false);
        voice.Stop();
        game.ShowMessage("Mission 1.1 complete!");
        StartCoroutine(DiscoverBoat());
    }

    private IEnumerator DiscoverBoat()
    {
        yield return opening.PlayBoatDiscovery(boatPort);
        stage = Stage.BoatPort;
        SetTarget(boatPort);
        game.ShowMessage("Mission 1.2: Follow Buddy to the Trash Collector Boat.");
    }

    private Transform FindRiverbankTrash()
    {
        Transform nearest = null;
        float best = float.PositiveInfinity;
        foreach (TrashCollect item in requiredPiles)
        {
            if (item == null || !item.isActiveAndEnabled)
                continue;
            Vector3 position = item.transform.position;
            if (!TryGround(position, out float ground) || Mathf.Abs(position.y - ground) > 5f)
                continue;
            float score = Distance(position, buddy.position);
            if (score < best)
            {
                best = score;
                nearest = item.transform;
            }
        }
        return nearest;
    }

    private void AddRiverbankLitter()
    {
        if (waterSurface == null || litter.Length == 0)
            return;

        var templates = new List<TrashCollect>();
        foreach (TrashCollect item in litter)
            if (TryGround(item.transform.position, out float ground) &&
                Mathf.Abs(item.transform.position.y - ground) < 2f)
                templates.Add(item);
        if (templates.Count == 0)
            return;

        var all = new List<TrashCollect>();
        float water = waterSurface.position.y;
        var random = new System.Random();
        foreach (Terrain terrain in terrains)
        {
            Vector3 origin = terrain.transform.position;
            Vector3 size = terrain.terrainData.size;
            for (float x = 12f; x < size.x - 12f; x += 13f)
            for (float z = 12f; z < size.z - 12f; z += 13f)
            {
                Vector3 cell = origin + new Vector3(x, 0f, z);
                for (int attempt = 0; attempt < 8; attempt++)
                {
                    Vector3 point = cell + new Vector3((float)random.NextDouble() * 16f - 8f,
                        0f, (float)random.NextDouble() * 16f - 8f);
                    Vector3 uv = point - origin;
                    float height = terrain.SampleHeight(point) + origin.y;
                    if (height < water + 0.35f || height > water + 4f ||
                        terrain.terrainData.GetSteepness(uv.x / size.x, uv.z / size.z) > 24f)
                        continue;

                    bool besideWater = false;
                    foreach (Vector2Int direction in Neighbors)
                    {
                        Vector3 neighbor = point + new Vector3(direction.x, 0f, direction.y) * 10f;
                        Vector3 local = neighbor - origin;
                        if (local.x >= 0f && local.z >= 0f && local.x <= size.x && local.z <= size.z &&
                            terrain.SampleHeight(neighbor) + origin.y < water - 0.15f)
                            besideWater = true;
                    }
                    if (!besideWater)
                        continue;

                    TrashCollect source = templates[random.Next(templates.Count)];
                    TryGround(source.transform.position, out float sourceGround);
                    point.y = height + Mathf.Clamp(source.transform.position.y - sourceGround, 0.05f, 0.6f);
                    TrashCollect pile = Instantiate(source, point,
                        Quaternion.AngleAxis(random.Next(360), Vector3.up) * source.transform.rotation);
                    pile.pointsValue = 1;
                    pile.garbageAmount = 1;
                    SphereCollider pickup = pile.gameObject.AddComponent<SphereCollider>();
                    pickup.isTrigger = true;
                    pickup.radius = 2.5f / Mathf.Max(0.001f,
                        Mathf.Max(Mathf.Abs(pile.transform.lossyScale.x),
                        Mathf.Abs(pile.transform.lossyScale.y), Mathf.Abs(pile.transform.lossyScale.z)));
                    all.Add(pile);
                    break;
                }
            }
        }
        if (all.Count < RequiredPiles)
        {
            foreach (TrashCollect existing in templates)
                if (all.Count < RequiredPiles)
                    all.Add(existing);
        }
        for (int i = 0; i < RequiredPiles && all.Count > 0; i++)
        {
            int index = random.Next(all.Count);
            TrashCollect pile = all[index];
            all.RemoveAt(index);
            pile.pointsValue = 100;
            pile.missionPile = true;
            pile.transform.localScale *= 1.5f;
            requiredPiles.Add(pile);
        }
    }

    private Transform NearestBin()
    {
        Transform nearest = trashBins[0].transform;
        foreach (GarbageBin bin in trashBins)
        {
            if (Distance(player.transform.position, bin.transform.position) <
                Distance(player.transform.position, nearest.position))
                nearest = bin.transform;
        }
        return nearest;
    }

    private void SetTarget(Transform next)
    {
        if (target == next)
            return;
        target = next;
        path.Clear();
        nextRoute = 0f;
    }

    private void GuidePlayer()
    {
        Vector3 playerPosition = player.transform.position;
        bool leading = target != null && stage != Stage.Follow;
        Vector3 destination = leading ? target.position : playerPosition;
        float playerGap = Distance(buddy.position, playerPosition);
        if (leading && playerGap > 23f)
        {
            if (Time.time >= nextReminder)
            {
                nextReminder = Time.time + 9f;
                voice.Play();
                game.ShowMessage("Buddy: Follow me, my friend.");
            }
            // Walk back toward the player if they fall too far behind.
            if (playerGap <= 36f)
            {
                animator.SetBool(IsWalking, false);
                return;
            }
            destination = playerPosition;
        }

        float stoppingDistance = leading && playerGap <= 36f ? 3f : 5f;
        if (Distance(buddy.position, destination) <= stoppingDistance)
        {
            animator.SetBool(IsWalking, false);
            return;
        }

        if (Time.time >= nextRoute && (path.Count == 0 || Distance(destination, plannedDestination) > CellSize))
        {
            plannedDestination = destination;
            nextRoute = Time.time + 0.7f;
            PlanPath(destination);
        }

        while (path.Count > 0 && Distance(buddy.position, path.Peek()) < 0.3f)
            path.Dequeue();
        if (path.Count == 0)
        {
            animator.SetBool(IsWalking, false);
            return;
        }

        Vector3 direction = path.Peek() - buddy.position;
        direction.y = 0f;
        Vector3 next = buddy.position + Vector3.ClampMagnitude(direction, WalkSpeed * Time.deltaTime);
        if (TryGround(next, out float surface))
        {
            next.y = surface + footOffset;
            buddy.position = next;
            buddy.rotation = Quaternion.RotateTowards(buddy.rotation, Quaternion.LookRotation(direction), 540f * Time.deltaTime);
            animator.SetBool(IsWalking, true);
        }
        else
        {
            path.Clear();
            animator.SetBool(IsWalking, false);
        }
    }

    private void PlanPath(Vector3 destination)
    {
        path.Clear();
        Vector2Int start = ToCell(buddy.position);
        Vector2Int end = ToCell(destination);
        Vector2Int min = Vector2Int.Min(start, end) - new Vector2Int(24, 24);
        Vector2Int max = Vector2Int.Max(start, end) + new Vector2Int(24, 24);
        var frontier = new SortedSet<(int priority, int sequence, Vector2Int cell)>(
            Comparer<(int priority, int sequence, Vector2Int cell)>.Create((a, b) =>
                a.priority != b.priority ? a.priority.CompareTo(b.priority) : a.sequence.CompareTo(b.sequence)));
        var previous = new Dictionary<Vector2Int, Vector2Int>();
        var cost = new Dictionary<Vector2Int, int> { [start] = 0 };
        int sequence = 0;
        frontier.Add((0, sequence++, start));
        Vector2Int closest = start;

        while (frontier.Count > 0)
        {
            var current = frontier.Min;
            frontier.Remove(current);
            Vector2Int cell = current.cell;
            if (Heuristic(cell, end) < Heuristic(closest, end))
                closest = cell;
            if (cell == end)
                break;

            if (!TryGround(CellPosition(cell), out float currentHeight) && cell != start)
                continue;
            foreach (Vector2Int offset in Neighbors)
            {
                Vector2Int neighbor = cell + offset;
                if (neighbor.x < min.x || neighbor.x > max.x || neighbor.y < min.y || neighbor.y > max.y)
                    continue;
                int nextCost = cost[cell] + 1;
                if (cost.TryGetValue(neighbor, out int known) && nextCost >= known)
                    continue;
                if (!TryGround(CellPosition(neighbor), out float height) ||
                    Mathf.Abs(height - currentHeight) > CellSize)
                    continue;
                previous[neighbor] = cell;
                cost[neighbor] = nextCost;
                frontier.Add((nextCost + Heuristic(neighbor, end), sequence++, neighbor));
            }
        }

        var reversed = new Stack<Vector3>();
        for (Vector2Int cell = closest; cell != start; cell = previous[cell])
            reversed.Push(CellPosition(cell));
        foreach (Vector3 position in reversed)
            path.Enqueue(position);
        if (closest == end && TryGround(destination, out _))
            path.Enqueue(destination);
    }

    private bool TryGround(Vector3 position, out float height)
    {
        foreach (Terrain terrain in terrains)
        {
            Vector3 origin = terrain.GetPosition();
            Vector3 size = terrain.terrainData.size;
            Vector3 local = position - origin;
            if (local.x >= 0 && local.z >= 0 && local.x <= size.x && local.z <= size.z)
            {
                height = terrain.SampleHeight(position) + origin.y;
                if (height > waterSurface.position.y + 0.12f)
                    return true;
                break;
            }
        }

        // A bridge can be walkable while the terrain below it is under the river.
        // Sample solid scene colliders so the route can cross bridge decks and roads.
        Vector3 rayOrigin = new Vector3(position.x, position.y + 1000f, position.z);
        RaycastHit[] hits = Physics.RaycastAll(rayOrigin, Vector3.down, 2000f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float waterHeight = waterSurface.position.y + 0.12f;
        float highestWalkable = float.NegativeInfinity;
        foreach (RaycastHit hit in hits)
        {
            if (hit.normal.y < 0.5f || hit.point.y <= waterHeight)
                continue;
            if (hit.point.y > highestWalkable)
                highestWalkable = hit.point.y;
        }
        if (!float.IsNegativeInfinity(highestWalkable))
        {
            height = highestWalkable;
            return true;
        }

        height = 0f;
        return false;
    }

    private static Vector2Int ToCell(Vector3 point) =>
        new(Mathf.RoundToInt(point.x / CellSize), Mathf.RoundToInt(point.z / CellSize));
    private static Vector3 CellPosition(Vector2Int cell) => new(cell.x * CellSize, 0f, cell.y * CellSize);
    private static int Heuristic(Vector2Int from, Vector2Int to) =>
        Mathf.Abs(from.x - to.x) + Mathf.Abs(from.y - to.y);
    private static float Distance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
}
