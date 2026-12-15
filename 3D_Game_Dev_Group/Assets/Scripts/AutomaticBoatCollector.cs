using System.Collections;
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
        Vector3 targetPosition = new Vector3(
            currentTarget.position.x,
            hullPosition.y,
            currentTarget.position.z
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

