//using UnityEngine;
//using TMPro;

//public class AutomaticBoatCollector : MonoBehaviour
//{
//    [Header("Waypoint Settings")]
//    public Transform[] collectionPoints;
//    public float moveSpeed = 5f;
//    public float turnSpeed = 60f;
//    public float stopDistance = 1.5f;

//    [Header("Movement Settings")]
//    public CharacterController boatController;
//    public Behaviour manualBoatController;

//    [Header("Trash Settings")]
//    public GameObject[] trashObjects;
//    public float collectionRadius = 5f;
//    public int pointsPerTrash = 10;

//    [Header("UI Settings")]
//    public TMP_Text scoreText;
//    public TMP_Text statusText;
//    public GameObject missionCompletePanel;

//    private int currentPoint;
//    private int totalScore;

//    private bool isCollecting;
//    private bool isReturning;
//    private bool missionCompleted;

//    private Vector3 startingPosition;
//    private Quaternion startingRotation;

//    void Start()
//    {
//        startingPosition = transform.position;
//        startingRotation = transform.rotation;

//        isCollecting = false;
//        isReturning = false;
//        missionCompleted = false;

//        if (missionCompletePanel != null)
//            missionCompletePanel.SetActive(false);

//        if (statusText != null)
//            statusText.gameObject.SetActive(false);

//        UpdateScoreUI();

//        Debug.Log("Boat ready. Waiting for player interaction.");
//    }

//    void Update()
//    {
//        // Boat moves ONLY after StartCollection is called.
//        if (isCollecting)
//        {
//            MoveBoatAutomatically();
//        }
//    }

//    // Called by BoatInteraction after E is pressed.
//    public bool StartCollection()
//    {
//        if (isCollecting || missionCompleted)
//            return false;

//        if (collectionPoints == null ||
//            collectionPoints.Length == 0)
//        {
//            Debug.LogError("No collection points assigned!");
//            return false;
//        }

//        if (boatController == null)
//        {
//            Debug.LogError("Boat CharacterController is missing!");
//            return false;
//        }

//        foreach (Transform point in collectionPoints)
//        {
//            if (point == null)
//            {
//                Debug.LogError("A collection waypoint is missing!");
//                return false;
//            }
//        }

//        boatController.enabled = true;

//        if (manualBoatController != null)
//            manualBoatController.enabled = false;

//        currentPoint = 0;
//        isCollecting = true;
//        isReturning = false;

//        if (statusText != null)
//        {
//            statusText.text = "Automatic collection started!";
//            statusText.gameObject.SetActive(true);
//        }

//        if (missionCompletePanel != null)
//            missionCompletePanel.SetActive(false);

//        Debug.Log("Boat collection started successfully!");

//        return true;
//    }

//    void MoveBoatAutomatically()
//    {
//        Vector3 targetPosition;

//        if (!isReturning)
//        {
//            targetPosition =
//                collectionPoints[currentPoint].position;
//        }
//        else
//        {
//            targetPosition = startingPosition;
//        }

//        Vector3 direction =
//            targetPosition - transform.position;

//        direction.y = 0f;

//        float distance = direction.magnitude;

//        if (distance > stopDistance)
//        {
//            if (direction.sqrMagnitude > 0.001f)
//            {
//                Quaternion targetRotation =
//                    Quaternion.LookRotation(direction);

//                transform.rotation =
//                    Quaternion.RotateTowards(
//                        transform.rotation,
//                        targetRotation,
//                        turnSpeed * Time.deltaTime
//                    );
//            }

//            Vector3 movement =
//                transform.forward * moveSpeed * Time.deltaTime;

//            boatController.Move(movement);
//        }
//        else
//        {
//            if (!isReturning)
//            {
//                CollectTrashAtPoint(currentPoint);

//                currentPoint++;

//                if (currentPoint >= collectionPoints.Length)
//                {
//                    isReturning = true;

//                    if (statusText != null)
//                        statusText.text =
//                            "Returning to starting point...";
//                }
//                else
//                {
//                    if (statusText != null)
//                        statusText.text =
//                            "Moving to Point " + (currentPoint + 1);
//                }
//            }
//            else
//            {
//                CompleteMission();
//            }
//        }
//    }

//    void CollectTrashAtPoint(int pointIndex)
//    {
//        int collectedCount = 0;

//        if (trashObjects == null)
//            return;

//        foreach (GameObject trash in trashObjects)
//        {
//            if (trash == null || !trash.activeInHierarchy)
//                continue;

//            float distance = Vector3.Distance(
//                trash.transform.position,
//                collectionPoints[pointIndex].position
//            );

//            if (distance <= collectionRadius)
//            {
//                trash.SetActive(false);

//                totalScore += pointsPerTrash;
//                collectedCount++;
//            }
//        }

//        UpdateScoreUI();

//        Debug.Log(
//            "Collected " + collectedCount +
//            " trash objects at Point " + (pointIndex + 1)
//        );
//    }

//    void UpdateScoreUI()
//    {
//        if (scoreText != null)
//            scoreText.text = "Points: " + totalScore;
//    }

//    void CompleteMission()
//    {
//        isCollecting = false;
//        isReturning = false;
//        missionCompleted = true;

//        transform.rotation = startingRotation;

//        if (manualBoatController != null)
//            manualBoatController.enabled = true;

//        if (missionCompletePanel != null)
//            missionCompletePanel.SetActive(true);

//        if (statusText != null)
//        {
//            statusText.text = "Mission Completed!";
//            statusText.gameObject.SetActive(true);
//        }

//        Debug.Log("Boat collection mission completed!");
//    }
//}

using UnityEngine;
using TMPro;

public class AutomaticBoatCollector : MonoBehaviour
{
    [Header("Waypoint Settings")]
    public Transform[] collectionPoints;
    public float moveSpeed = 5f;
    public float turnSpeed = 60f;
    public float stopDistance = 1.5f;

    [Header("Movement Settings")]
    public CharacterController boatController;
    public Behaviour manualBoatController;

    [Header("Trash Settings")]
    public GameObject[] trashObjects;
    public float collectionRadius = 5f;
    public int pointsPerTrash = 10;

    [Header("UI Settings")]
    public TMP_Text scoreText;
    public TMP_Text statusText;
    public GameObject missionCompletePanel;

    private int currentPoint;
    private int totalScore;

    private bool isCollecting = false;
    private bool isReturning = false;
    private bool missionCompleted = false;

    private Vector3 startingPosition;
    private Quaternion startingRotation;

    void Start()
    {
        startingPosition = transform.position;
        startingRotation = transform.rotation;

        isCollecting = false;
        isReturning = false;
        missionCompleted = false;

        if (missionCompletePanel != null)
            missionCompletePanel.SetActive(false);

        if (statusText != null)
            statusText.gameObject.SetActive(false);

        UpdateScoreUI();

        Debug.Log("Boat ready. Waiting for player interaction.");
    }

    void Update()
    {
        // Move only after interaction starts the mission.
        if (isCollecting)
        {
            MoveBoatAutomatically();
        }
    }

    // Called by BoatInteraction when player presses E.
    public bool StartCollection()
    {
        if (isCollecting || missionCompleted)
            return false;

        if (collectionPoints == null ||
            collectionPoints.Length == 0)
        {
            Debug.LogError("No collection points assigned!");
            return false;
        }

        if (boatController == null)
        {
            Debug.LogError("Boat CharacterController is missing!");
            return false;
        }

        foreach (Transform point in collectionPoints)
        {
            if (point == null)
            {
                Debug.LogError("A collection waypoint is missing!");
                return false;
            }
        }

        // Stop manual movement and start automatic movement.
        if (manualBoatController != null)
            manualBoatController.enabled = false;

        boatController.enabled = true;

        currentPoint = 0;
        isCollecting = true;
        isReturning = false;

        if (statusText != null)
        {
            statusText.text = "Boat collection started!";
            statusText.gameObject.SetActive(true);
        }

        if (missionCompletePanel != null)
            missionCompletePanel.SetActive(false);

        Debug.Log("Automatic boat movement STARTED!");

        return true;
    }

    void MoveBoatAutomatically()
    {
        Vector3 targetPosition = isReturning
            ? startingPosition
            : collectionPoints[currentPoint].position;

        Vector3 direction = targetPosition - transform.position;
        direction.y = 0f;

        float distance = direction.magnitude;

        if (distance > stopDistance)
        {
            if (direction.sqrMagnitude > 0.001f)
            {
                Quaternion targetRotation =
                    Quaternion.LookRotation(direction);

                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation,
                    targetRotation,
                    turnSpeed * Time.deltaTime
                );
            }

            Vector3 movement =
                transform.forward * moveSpeed * Time.deltaTime;

            boatController.Move(movement);
        }
        else
        {
            if (!isReturning)
            {
                CollectTrashAtPoint(currentPoint);

                currentPoint++;

                if (currentPoint >= collectionPoints.Length)
                {
                    isReturning = true;

                    if (statusText != null)
                        statusText.text =
                            "Returning to starting point...";
                }
                else
                {
                    if (statusText != null)
                        statusText.text =
                            "Moving to Point " + (currentPoint + 1);
                }
            }
            else
            {
                CompleteMission();
            }
        }
    }

    void CollectTrashAtPoint(int pointIndex)
    {
        int collectedCount = 0;

        if (trashObjects == null)
            return;

        foreach (GameObject trash in trashObjects)
        {
            if (trash == null || !trash.activeInHierarchy)
                continue;

            float distance = Vector3.Distance(
                trash.transform.position,
                collectionPoints[pointIndex].position
            );

            if (distance <= collectionRadius)
            {
                trash.SetActive(false);
                totalScore += pointsPerTrash;
                collectedCount++;
            }
        }

        UpdateScoreUI();

        Debug.Log("Collected " + collectedCount +
                  " trash objects at Point " + (pointIndex + 1));
    }

    void UpdateScoreUI()
    {
        if (scoreText != null)
            scoreText.text = "Points: " + totalScore;
    }

    void CompleteMission()
    {
        isCollecting = false;
        isReturning = false;
        missionCompleted = true;

        transform.rotation = startingRotation;

        if (manualBoatController != null)
            manualBoatController.enabled = true;

        if (missionCompletePanel != null)
            missionCompletePanel.SetActive(true);

        if (statusText != null)
        {
            statusText.text = "Mission Completed!";
            statusText.gameObject.SetActive(true);
        }

        Debug.Log("Boat collection mission completed!");
    }
}
