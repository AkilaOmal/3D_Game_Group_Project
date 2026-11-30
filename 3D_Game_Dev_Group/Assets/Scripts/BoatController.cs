//using UnityEngine;
//using UnityEngine.InputSystem;
//using TMPro;

//public class BoatController : MonoBehaviour
//{
//    [Header("Boat Settings")]
//    public float moveSpeed = 8f;
//    public float turnSpeed = 60f;

//    [Header("Smooth Movement")]
//    public float acceleration = 6f;
//    public float turnSmoothTime = 0.25f;

//    [Header("Boat Collision")]
//    public CharacterController boatCharacterController;

//    [Header("Boat Model")]
//    public GameObject boatModel;

//    [Header("Player Settings")]
//    public Transform player;
//    public CharacterController playerController;
//    public MonoBehaviour playerMovement;

//    [Header("Camera Settings")]
//    public Camera mainCamera;
//    public Camera boatCamera;

//    [Header("Exit Settings")]
//    public Transform exitPoint;

//    [Header("UI Settings")]
//    public TMP_Text boatMessage;

//    private bool playerInBoat = false;

//    private Renderer[] playerRenderers;

//    private float boatYaw;
//    private float currentSpeed;
//    private float currentTurn;
//    private float turnVelocity;

//    void Start()
//    {
//        boatYaw = transform.eulerAngles.y;

//        // Get player renderers
//        if (player != null)
//        {
//            playerRenderers =
//                player.GetComponentsInChildren<Renderer>(true);
//        }

//        // Keep boat active
//        if (boatModel != null)
//        {
//            boatModel.SetActive(true);
//        }

//        // Enable boat collision controller
//        if (boatCharacterController != null)
//        {
//            boatCharacterController.enabled = true;
//        }

//        // Start with boat camera disabled
//        if (boatCamera != null)
//        {
//            boatCamera.enabled = false;
//        }

//        if (boatMessage != null)
//        {
//            boatMessage.gameObject.SetActive(false);
//        }
//    }

//    void Update()
//    {
//        if (!playerInBoat)
//        {
//            return;
//        }

//        if (Keyboard.current == null)
//        {
//            return;
//        }

//        // Exit boat using Q
//        if (Keyboard.current.qKey.wasPressedThisFrame)
//        {
//            ExitBoat();
//            return;
//        }

//        MoveBoat();
//    }

//    void MoveBoat()
//    {
//        float moveInput = 0f;
//        float turnInput = 0f;

//        // Forward
//        if (Keyboard.current.wKey.isPressed)
//        {
//            moveInput = 1f;
//        }

//        // Reverse
//        if (Keyboard.current.sKey.isPressed)
//        {
//            moveInput = -1f;
//        }

//        // Turn left
//        if (Keyboard.current.aKey.isPressed)
//        {
//            turnInput = -1f;
//        }

//        // Turn right
//        if (Keyboard.current.dKey.isPressed)
//        {
//            turnInput = 1f;
//        }

//        // Smooth acceleration
//        float targetSpeed = moveInput * moveSpeed;

//        currentSpeed = Mathf.MoveTowards(
//            currentSpeed,
//            targetSpeed,
//            acceleration * Time.deltaTime
//        );

//        // Smooth turning
//        currentTurn = Mathf.SmoothDamp(
//            currentTurn,
//            turnInput,
//            ref turnVelocity,
//            turnSmoothTime
//        );

//        // Rotate boat root
//        boatYaw += currentTurn * turnSpeed * Time.deltaTime;

//        transform.rotation = Quaternion.Euler(
//            0f,
//            boatYaw,
//            0f
//        );

//        // Boat movement
//        Vector3 movement =
//            transform.forward * currentSpeed * Time.deltaTime;

//        // Move using CharacterController
//        if (boatCharacterController != null)
//        {
//            if (boatCharacterController.enabled &&
//                boatCharacterController.gameObject.activeInHierarchy)
//            {
//                boatCharacterController.Move(movement);
//            }
//            else
//            {
//                Debug.LogError(
//                    "Boat CharacterController is disabled!"
//                );
//            }
//        }
//        else
//        {
//            Debug.LogError(
//                "Boat CharacterController is not assigned!"
//            );
//        }
//    }

//    public void EnterBoat()
//    {
//        if (player == null)
//        {
//            Debug.LogError(
//                "BoatController: Player is not assigned!"
//            );
//            return;
//        }

//        if (playerInBoat)
//        {
//            return;
//        }

//        playerInBoat = true;

//        currentSpeed = 0f;
//        currentTurn = 0f;
//        turnVelocity = 0f;

//        boatYaw = transform.eulerAngles.y;

//        // Keep boat model visible
//        if (boatModel != null)
//        {
//            boatModel.SetActive(true);
//        }

//        // Enable boat CharacterController
//        if (boatCharacterController != null)
//        {
//            boatCharacterController.enabled = true;
//        }

//        // Disable player movement
//        if (playerController != null)
//        {
//            playerController.enabled = false;
//        }

//        if (playerMovement != null)
//        {
//            playerMovement.enabled = false;
//        }

//        // Hide player renderers only
//        if (playerRenderers != null)
//        {
//            foreach (Renderer r in playerRenderers)
//            {
//                if (r != null)
//                {
//                    r.enabled = false;
//                }
//            }
//        }

//        // Switch cameras
//        if (mainCamera != null)
//        {
//            mainCamera.enabled = false;
//        }

//        if (boatCamera != null)
//        {
//            boatCamera.enabled = true;
//        }

//        // Show message
//        if (boatMessage != null)
//        {
//            boatMessage.text = "WASD - Move | Q - Exit Boat";
//            boatMessage.gameObject.SetActive(true);
//        }

//        Debug.Log("Player entered boat!");
//    }

//    public void ExitBoat()
//    {
//        if (!playerInBoat)
//        {
//            return;
//        }

//        playerInBoat = false;

//        // Stop boat
//        currentSpeed = 0f;
//        currentTurn = 0f;
//        turnVelocity = 0f;

//        // Move player to exit point
//        if (exitPoint != null && player != null)
//        {
//            player.position = exitPoint.position;
//        }

//        // Show player renderers
//        if (playerRenderers != null)
//        {
//            foreach (Renderer r in playerRenderers)
//            {
//                if (r != null)
//                {
//                    r.enabled = true;
//                }
//            }
//        }

//        // Enable player movement
//        if (playerController != null)
//        {
//            playerController.enabled = true;
//        }

//        if (playerMovement != null)
//        {
//            playerMovement.enabled = true;
//        }

//        // Switch cameras
//        if (boatCamera != null)
//        {
//            boatCamera.enabled = false;
//        }

//        if (mainCamera != null)
//        {
//            mainCamera.enabled = true;
//        }

//        // Hide message
//        if (boatMessage != null)
//        {
//            boatMessage.gameObject.SetActive(false);
//        }

//        Debug.Log("Player exited boat!");
//    }
//}

using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

public class BoatController : MonoBehaviour
{
    [Header("Boat Settings")]
    public float moveSpeed = 8f;
    public float turnSpeed = 60f;

    [Header("Smooth Movement")]
    public float acceleration = 6f;
    public float turnSmoothTime = 0.25f;

    [Header("Boat Collision")]
    public CharacterController boatCharacterController;

    [Header("Boat Model")]
    public GameObject boatModel;

    [Header("Player Settings")]
    public Transform player;
    public CharacterController playerController;
    public MonoBehaviour playerMovement;

    [Header("Cinemachine Camera Settings")]
    public GameObject playerCinemachineCamera;
    public GameObject boatCinemachineCamera;

    [Header("Exit Settings")]
    public Transform exitPoint;

    [Header("UI Settings")]
    public TMP_Text boatMessage;

    private bool playerInBoat = false;
    private Renderer[] playerRenderers;

    private float boatYaw;
    private float currentSpeed;
    private float currentTurn;
    private float turnVelocity;

    void Start()
    {
        boatYaw = transform.eulerAngles.y;

        if (player != null)
        {
            playerRenderers =
                player.GetComponentsInChildren<Renderer>(true);
        }

        if (boatModel != null)
        {
            boatModel.SetActive(true);
        }

        if (boatCharacterController != null)
        {
            boatCharacterController.enabled = true;
        }

        // Start with Player Camera active
        if (playerCinemachineCamera != null)
        {
            playerCinemachineCamera.SetActive(true);
        }

        // Start with Boat Camera disabled
        if (boatCinemachineCamera != null)
        {
            boatCinemachineCamera.SetActive(false);
        }

        if (boatMessage != null)
        {
            boatMessage.gameObject.SetActive(false);
        }
    }

    void Update()
    {
        if (!playerInBoat)
            return;

        if (Keyboard.current == null)
            return;

        // Press Q to exit
        if (Keyboard.current.qKey.wasPressedThisFrame)
        {
            ExitBoat();
            return;
        }

        MoveBoat();
    }

    void MoveBoat()
    {
        float moveInput = 0f;
        float turnInput = 0f;

        if (Keyboard.current.wKey.isPressed)
            moveInput = 1f;

        if (Keyboard.current.sKey.isPressed)
            moveInput = -1f;

        if (Keyboard.current.aKey.isPressed)
            turnInput = 1f;

        if (Keyboard.current.dKey.isPressed)
            turnInput = -1f;

        // Smooth acceleration
        float targetSpeed = moveInput * moveSpeed;

        currentSpeed = Mathf.MoveTowards(
            currentSpeed,
            targetSpeed,
            acceleration * Time.deltaTime
        );

        // Smooth turning
        currentTurn = Mathf.SmoothDamp(
            currentTurn,
            turnInput,
            ref turnVelocity,
            turnSmoothTime
        );

        // Rotate Boat Root
        boatYaw += currentTurn * turnSpeed * Time.deltaTime;

        transform.rotation = Quaternion.Euler(
            0f,
            boatYaw,
            0f
        );

        // Move Boat
        Vector3 movement =
            transform.forward * currentSpeed * Time.deltaTime;

        if (boatCharacterController != null &&
            boatCharacterController.enabled)
        {
            boatCharacterController.Move(movement);
        }
    }

    public void EnterBoat()
    {
        if (player == null)
        {
            Debug.LogError("Player is not assigned!");
            return;
        }

        if (playerInBoat)
            return;

        playerInBoat = true;

        currentSpeed = 0f;
        currentTurn = 0f;
        turnVelocity = 0f;

        boatYaw = transform.eulerAngles.y;

        if (boatModel != null)
            boatModel.SetActive(true);

        // Disable Player Controller
        if (playerController != null)
            playerController.enabled = false;

        if (playerMovement != null)
            playerMovement.enabled = false;

        // Hide Player Model
        if (playerRenderers != null)
        {
            foreach (Renderer r in playerRenderers)
            {
                if (r != null)
                    r.enabled = false;
            }
        }

        // Switch to Boat Cinemachine Camera
        if (playerCinemachineCamera != null)
            playerCinemachineCamera.SetActive(false);

        if (boatCinemachineCamera != null)
            boatCinemachineCamera.SetActive(true);

        if (boatMessage != null)
        {
            boatMessage.text = "WASD - Move | Q - Exit Boat";
            boatMessage.gameObject.SetActive(true);
        }

        Debug.Log("Player entered boat!");
    }

    public void ExitBoat()
    {
        if (!playerInBoat)
            return;

        playerInBoat = false;

        currentSpeed = 0f;
        currentTurn = 0f;
        turnVelocity = 0f;

        // Move Player to Exit Point
        if (exitPoint != null && player != null)
        {
            player.position = exitPoint.position;
            player.rotation = exitPoint.rotation;
        }

        // Show Player Model
        if (playerRenderers != null)
        {
            foreach (Renderer r in playerRenderers)
            {
                if (r != null)
                    r.enabled = true;
            }
        }

        // Enable Player Controller
        if (playerController != null)
            playerController.enabled = true;

        if (playerMovement != null)
            playerMovement.enabled = true;

        // Switch back to Player Camera
        if (boatCinemachineCamera != null)
            boatCinemachineCamera.SetActive(false);

        if (playerCinemachineCamera != null)
            playerCinemachineCamera.SetActive(true);

        if (boatMessage != null)
            boatMessage.gameObject.SetActive(false);

        Debug.Log("Player exited boat!");
    }
}
