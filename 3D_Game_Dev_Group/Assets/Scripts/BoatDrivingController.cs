
using UnityEngine;
using TMPro;

public class BoatDrivingController : MonoBehaviour
{
    [Header("Boat")]
    public Transform boatTransform;
    public Rigidbody boatRigidbody;

    [Header("Player")]
    public Transform player;
    public CharacterController playerCharacterController;
    public MonoBehaviour[] playerMovementScripts;
    public Renderer[] playerRenderers;
    public Transform exitPoint;

    [Header("Boat Movement")]
    public float moveSpeed = 12f;
    public float reverseSpeed = 5f;
    public float turnSpeed = 75f;

    [Header("Interaction")]
    public float interactionDistance = 4f;
    public float collectionRadius = 5f;

    [Header("Trash")]
    public GameObject[] trashObjects;
    public int pointsPerTrash = 10;

    [Header("Camera")]
    public BoatThirdPersonCamera boatCamera;
    public Behaviour cinemachineBrain;

    [Header("UI")]
    public TMP_Text interactionText;
    public TMP_Text scoreText;

    private bool isDriving = false;
    private int totalPoints = 0;
    private int totalCollected = 0;

    private bool playerControllerWasEnabled;
    private bool[] movementWasEnabled;
    private bool[] rendererWasEnabled;

    void Awake()
    {
        if (boatTransform == null)
            boatTransform = transform;

        if (boatRigidbody == null)
            boatRigidbody = GetComponent<Rigidbody>();

        if (playerRenderers == null || playerRenderers.Length == 0)
        {
            if (player != null)
                playerRenderers =
                    player.GetComponentsInChildren<Renderer>(true);
        }

        if (boatCamera != null)
            boatCamera.enabled = false;

        if (interactionText != null)
            interactionText.text = "";

        if (boatRigidbody != null)
        {
            boatRigidbody.useGravity = false;
            boatRigidbody.isKinematic = true;
            boatRigidbody.interpolation =
                RigidbodyInterpolation.Interpolate;

            boatRigidbody.constraints =
                RigidbodyConstraints.FreezeRotationX |
                RigidbodyConstraints.FreezeRotationZ;
        }

        UpdateScore();
    }

    void Update()
    {
        if (player == null)
            return;

        if (!isDriving)
        {
            CheckBoatInteraction();
        }
        else
        {
            if (Input.GetKeyDown(KeyCode.E))
            {
                CollectNearbyTrash();
            }

            if (Input.GetKeyDown(KeyCode.F))
            {
                ExitBoat();
            }
        }
    }

    void FixedUpdate()
    {
        if (isDriving)
        {
            DriveBoat();
        }
    }

    void CheckBoatInteraction()
    {
        float distance = Vector3.Distance(
            player.position,
            boatTransform.position
        );

        if (distance <= interactionDistance)
        {
            ShowInteraction("Press E to drive boat");

            if (Input.GetKeyDown(KeyCode.E))
            {
                EnterBoat();
            }
        }
        else
        {
            ShowInteraction("");
        }
    }

    void EnterBoat()
    {
        if (boatRigidbody == null)
        {
            Debug.LogError("Boat Rigidbody is missing!");
            return;
        }

        isDriving = true;

        // Save and disable player movement
        if (playerCharacterController != null)
        {
            playerControllerWasEnabled =
                playerCharacterController.enabled;

            playerCharacterController.enabled = false;
        }

        movementWasEnabled =
            new bool[playerMovementScripts.Length];

        for (int i = 0; i < playerMovementScripts.Length; i++)
        {
            if (playerMovementScripts[i] != null)
            {
                movementWasEnabled[i] =
                    playerMovementScripts[i].enabled;

                playerMovementScripts[i].enabled = false;
            }
        }

        // Hide player model
        rendererWasEnabled = new bool[playerRenderers.Length];

        for (int i = 0; i < playerRenderers.Length; i++)
        {
            if (playerRenderers[i] != null)
            {
                rendererWasEnabled[i] =
                    playerRenderers[i].enabled;

                playerRenderers[i].enabled = false;
            }
        }

        // Switch camera
        if (cinemachineBrain != null)
            cinemachineBrain.enabled = false;

        if (boatCamera != null)
        {
            boatCamera.target = boatTransform;
            boatCamera.enabled = true;
        }

        ShowInteraction(
            "WASD - Drive | E - Collect Waste | F - Exit"
        );

        Debug.Log("Entered Boat!");
    }

    void DriveBoat()
    {
        float vertical = 0f;
        float horizontal = 0f;

        if (Input.GetKey(KeyCode.W))
            vertical = 1f;

        if (Input.GetKey(KeyCode.S))
            vertical = -1f;

        if (Input.GetKey(KeyCode.A))
            horizontal = -1f;

        if (Input.GetKey(KeyCode.D))
            horizontal = 1f;

        // Forward / Reverse movement
        float currentSpeed =
            vertical >= 0 ? moveSpeed : reverseSpeed;

        Vector3 movement =
            boatTransform.forward *
            vertical *
            currentSpeed *
            Time.fixedDeltaTime;

        boatRigidbody.MovePosition(
            boatRigidbody.position + movement
        );

        // Turning
        if (Mathf.Abs(vertical) > 0.01f)
        {
            float turnAmount =
                horizontal * turnSpeed * Time.fixedDeltaTime;

            if (vertical < 0)
                turnAmount *= -1f;

            Quaternion turnRotation =
                Quaternion.Euler(0f, turnAmount, 0f);

            boatRigidbody.MoveRotation(
                boatRigidbody.rotation * turnRotation
            );
        }
    }

    void CollectNearbyTrash()
    {
        int collected = 0;

        if (trashObjects == null)
            return;

        foreach (GameObject trash in trashObjects)
        {
            if (trash == null || !trash.activeInHierarchy)
                continue;

            Vector3 boatPosition = boatTransform.position;
            Vector3 trashPosition = trash.transform.position;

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

                totalPoints += pointsPerTrash;
                totalCollected++;

                collected++;
            }
        }

        UpdateScore();

        if (collected > 0)
        {
            ShowInteraction(
                "Collected " + collected + " waste!"
            );

            Debug.Log("Collected " + collected + " trash objects.");
        }
        else
        {
            ShowInteraction("No waste nearby!");
        }
    }

    void ExitBoat()
    {
        isDriving = false;

        // Stop boat movement
        if (boatRigidbody != null)
        {
            boatRigidbody.linearVelocity = Vector3.zero;
            boatRigidbody.angularVelocity = Vector3.zero;
        }

        // Position player at exit point
        if (exitPoint != null)
        {
            player.SetPositionAndRotation(
                exitPoint.position,
                exitPoint.rotation
            );
        }
        else
        {
            player.position =
                boatTransform.position -
                boatTransform.forward * 3f;
        }

        // Restore player movement
        if (playerCharacterController != null)
            playerCharacterController.enabled =
                playerControllerWasEnabled;

        for (int i = 0; i < playerMovementScripts.Length; i++)
        {
            if (playerMovementScripts[i] != null)
            {
                playerMovementScripts[i].enabled =
                    movementWasEnabled[i];
            }
        }

        // Show player model again
        for (int i = 0; i < playerRenderers.Length; i++)
        {
            if (playerRenderers[i] != null)
            {
                playerRenderers[i].enabled =
                    rendererWasEnabled[i];
            }
        }

        // Restore player camera
        if (boatCamera != null)
            boatCamera.enabled = false;

        if (cinemachineBrain != null)
            cinemachineBrain.enabled = true;

        ShowInteraction("");

        Debug.Log("Exited Boat!");
    }

    void UpdateScore()
    {
        if (scoreText != null)
        {
            scoreText.text =
                "Points: " + totalPoints;
        }
    }

    void ShowInteraction(string message)
    {
        if (interactionText != null)
            interactionText.text = message;
    }
}
