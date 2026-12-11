using UnityEngine;
using TMPro;

public class AutomaticBoatCollector2 : MonoBehaviour
{
    [Header("Boat Settings")]
    public Transform boatTransform;
    public float moveSpeed = 5f;
    public float turnSpeed = 180f;

    [Header("Collection Points")]
    public Transform[] collectionPoints;

    [Header("Return Path - Optional")]
    public Transform[] returnPoints;

    [Header("Recycle Factory")]
    public Transform unloadingPoint;

    [Header("Trash Settings")]
    public GameObject[] trashObjects;
    public float collectionRadius = 5f;
    public int pointsPerTrash = 10;

    [Header("Unloading Settings")]
    public int unloadingReward = 100;

    [Header("UI Settings")]
    public TMP_Text scoreText;
    public TMP_Text statusText;
    public GameObject missionCompletePanel;

    [Header("Controllers")]
    public CharacterController boatController;
    public Behaviour manualBoatController;

    private int currentPoint = 0;
    private int currentReturnPoint = 0;

    private int totalScore = 0;
    private int totalCollected = 0;

    private bool isCollecting = false;
    private bool isReturning = false;
    private bool missionCompleted = false;

    private float boatHeight;

    private Transform currentTarget;

    public bool IsMissionActive =>
        isCollecting || isReturning;

    void Start()
    {
        if (boatTransform == null)
            boatTransform = transform;

        boatHeight = boatTransform.position.y;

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
    }

    public bool StartCollection()
    {
        if (IsMissionActive || missionCompleted)
            return false;

        if (collectionPoints == null ||
            collectionPoints.Length == 0)
        {
            Debug.LogError(
                "Collection points are not assigned!"
            );

            return false;
        }

        if (unloadingPoint == null)
        {
            Debug.LogError(
                "Recycle factory point is not assigned!"
            );

            return false;
        }

        if (boatTransform == null)
            boatTransform = transform;

        // Disable manual boat movement
        if (manualBoatController != null)
            manualBoatController.enabled = false;

        // Disable Character Controller
        if (boatController != null)
            boatController.enabled = false;

        boatHeight = boatTransform.position.y;

        currentPoint = 0;
        currentReturnPoint = 0;
        totalCollected = 0;

        isCollecting = true;
        isReturning = false;

        ShowStatus("Boat collection mission started!");

        SetNextCollectionPoint();

        return true;
    }

    void SetNextCollectionPoint()
    {
        // Skip missing collection points
        while (currentPoint < collectionPoints.Length &&
               collectionPoints[currentPoint] == null)
        {
            Debug.LogWarning(
                "Missing collection point: " +
                (currentPoint + 1)
            );

            currentPoint++;
        }

        // All collection points completed
        if (currentPoint >= collectionPoints.Length)
        {
            StartReturnToStation();
            return;
        }

        currentTarget = collectionPoints[currentPoint];

        ShowStatus(
            "Moving to collection point " +
            (currentPoint + 1)
        );
    }

    void MoveBoat()
    {
        if (currentTarget == null)
        {
            if (isCollecting)
            {
                currentPoint++;
                SetNextCollectionPoint();
            }
            else if (isReturning)
            {
                SetNextReturnPoint();
            }

            return;
        }

        // Keep boat at its original water height
        Vector3 targetPosition = new Vector3(
            currentTarget.position.x,
            boatHeight,
            currentTarget.position.z
        );

        Vector3 direction =
            targetPosition - boatTransform.position;

        direction.y = 0f;

        // Smooth boat rotation
        if (direction.sqrMagnitude > 0.001f)
        {
            Quaternion targetRotation =
                Quaternion.LookRotation(direction);

            boatTransform.rotation =
                Quaternion.RotateTowards(
                    boatTransform.rotation,
                    targetRotation,
                    turnSpeed * Time.deltaTime
                );
        }

        // Move directly towards the waypoint
        boatTransform.position = Vector3.MoveTowards(
            boatTransform.position,
            targetPosition,
            moveSpeed * Time.deltaTime
        );

        // Check if the waypoint has been reached
        if (Vector3.Distance(
                boatTransform.position,
                targetPosition
            ) <= 0.05f)
        {
            boatTransform.position = targetPosition;

            if (isCollecting)
            {
                ReachCollectionPoint();
            }
            else if (isReturning)
            {
                ReachReturnPoint();
            }
        }
    }

    void ReachCollectionPoint()
    {
        Debug.Log(
            "Reached collection point " +
            (currentPoint + 1)
        );

        CollectTrash();

        // Always move to next point,
        // even when no trash was collected
        currentPoint++;

        SetNextCollectionPoint();
    }

    void CollectTrash()
    {
        int collectedAtPoint = 0;

        if (trashObjects != null)
        {
            foreach (GameObject trash in trashObjects)
            {
                if (trash == null || !trash.activeInHierarchy)
                    continue;

                Vector3 boatPosition =
                    boatTransform.position;

                Vector3 trashPosition =
                    trash.transform.position;

                // Ignore height difference
                boatPosition.y = 0f;
                trashPosition.y = 0f;

                float distance = Vector3.Distance(
                    boatPosition,
                    trashPosition
                );

                if (distance <= collectionRadius)
                {
                    trash.SetActive(false);

                    totalScore += pointsPerTrash;
                    totalCollected++;
                    collectedAtPoint++;
                }
            }
        }

        UpdateScoreUI();

        Debug.Log(
            "Collected " + collectedAtPoint +
            " trash objects at Point " +
            (currentPoint + 1)
        );
    }

    void StartReturnToStation()
    {
        isCollecting = false;
        isReturning = true;

        currentReturnPoint = 0;

        ShowStatus(
            "All collection points completed. " +
            "Returning to recycling factory..."
        );

        SetNextReturnPoint();
    }

    void SetNextReturnPoint()
    {
        if (returnPoints != null)
        {
            while (currentReturnPoint < returnPoints.Length)
            {
                Transform point =
                    returnPoints[currentReturnPoint];

                currentReturnPoint++;

                if (point != null)
                {
                    currentTarget = point;

                    ShowStatus(
                        "Returning through point " +
                        currentReturnPoint
                    );

                    return;
                }
            }
        }

        // Move to final recycling factory point
        currentTarget = unloadingPoint;

        ShowStatus("Moving to recycling factory...");
    }

    void ReachReturnPoint()
    {
        if (currentTarget == unloadingPoint)
        {
            ArriveAtUnloadingStation();
        }
        else
        {
            SetNextReturnPoint();
        }
    }

    void ArriveAtUnloadingStation()
    {
        isReturning = false;
        currentTarget = null;

        ShowStatus("Arrived at recycling factory!");

        UnloadWaste();
    }

    void UnloadWaste()
    {
        totalScore += unloadingReward;

        UpdateScoreUI();

        Debug.Log(
            "Unloaded " + totalCollected +
            " trash objects."
        );

        CompleteMission();
    }

    void CompleteMission()
    {
        isCollecting = false;
        isReturning = false;
        missionCompleted = true;

        ShowStatus("Mission Completed!");

        if (missionCompletePanel != null)
            missionCompletePanel.SetActive(true);

        Debug.Log("Boat collection mission completed!");
    }

    void UpdateScoreUI()
    {
        if (scoreText != null)
        {
            scoreText.text = "Points: " + totalScore;
        }
    }

    void ShowStatus(string message)
    {
        if (statusText != null)
        {
            statusText.text = message;
        }

        Debug.Log(message);
    }
}