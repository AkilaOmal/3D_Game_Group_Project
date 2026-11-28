
//using UnityEngine;
//using UnityEngine.InputSystem;
//using TMPro;

//public class BoatController : MonoBehaviour
//{
//    [Header("Boat Settings")]
//    public float moveSpeed = 8f;
//    public float turnSpeed = 60f;

//    [Header("Player References")]
//    public Transform player;
//    public CharacterController playerController;
//    public MonoBehaviour playerMovement;

//    [Header("Camera References")]
//    public Camera mainCamera;
//    public Camera boatCamera;

//    [Header("Exit Point")]
//    public Transform exitPoint;

//    [Header("UI")]
//    public TMP_Text boatMessage;

//    private bool playerInBoat = false;
//    private Renderer[] playerRenderers;

//    void Start()
//    {
//        if (player != null)
//        {
//            playerRenderers =
//                player.GetComponentsInChildren<Renderer>(true);
//        }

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

//        if (Keyboard.current != null &&
//            Keyboard.current.eKey.wasPressedThisFrame)
//        {
//            ExitBoat();
//        }
//    }


//    void FixedUpdate()
//    {
//        if (!playerInBoat)
//        {
//            return;
//        }

//        if (Keyboard.current == null)
//        {
//            return;
//        }

//        float move = 0f;
//        float turn = 0f;

//        if (Keyboard.current.wKey.isPressed)
//        {
//            move = 1f;
//        }

//        if (Keyboard.current.sKey.isPressed)
//        {
//            move = -1f;
//        }

//        if (Keyboard.current.aKey.isPressed)
//        {
//            turn = -1f;
//        }

//        if (Keyboard.current.dKey.isPressed)
//        {
//            turn = 1f;
//        }

//        // Boat eka world Z direction eken move karanna
//        transform.position +=
//            Vector3.forward * move * moveSpeed * Time.fixedDeltaTime;

//        // Boat eka world Y axis eka around turn karanna
//        transform.Rotate(
//            Vector3.up,
//            turn * turnSpeed * Time.fixedDeltaTime,
//            Space.World
//        );
//    }


//    public void EnterBoat()
//    {
//        if (player == null)
//        {
//            Debug.LogError("Player is not assigned!");
//            return;
//        }

//        playerInBoat = true;

//        if (playerController != null)
//        {
//            playerController.enabled = false;
//        }

//        if (playerMovement != null)
//        {
//            playerMovement.enabled = false;
//        }

//        // Hide player model
//        if (playerRenderers != null)
//        {
//            foreach (Renderer r in playerRenderers)
//            {
//                r.enabled = false;
//            }
//        }

//        // Keep player attached to boat
//        player.SetParent(transform);
//        player.localPosition = Vector3.zero;

//        // Switch camera
//        if (mainCamera != null)
//        {
//            mainCamera.enabled = false;
//        }

//        if (boatCamera != null)
//        {
//            boatCamera.enabled = true;
//        }

//        ShowBoatMessage("Press E to Exit Boat");
//    }

//    public void ExitBoat()
//    {
//        playerInBoat = false;

//        // Detach player from boat
//        player.SetParent(null);

//        if (exitPoint != null)
//        {
//            player.position = exitPoint.position;
//        }
//        else
//        {
//            player.position = transform.position + transform.right * 3f;
//        }

//        // Show player model
//        if (playerRenderers != null)
//        {
//            foreach (Renderer r in playerRenderers)
//            {
//                r.enabled = true;
//            }
//        }

//        // Enable player controller
//        if (playerController != null)
//        {
//            playerController.enabled = true;
//        }

//        if (playerMovement != null)
//        {
//            playerMovement.enabled = true;
//        }

//        // Switch camera back
//        if (boatCamera != null)
//        {
//            boatCamera.enabled = false;
//        }

//        if (mainCamera != null)
//        {
//            mainCamera.enabled = true;
//        }

//        ShowBoatMessage("");
//    }

//    void ShowBoatMessage(string message)
//    {
//        if (boatMessage != null)
//        {
//            if (message == "")
//            {
//                boatMessage.gameObject.SetActive(false);
//            }
//            else
//            {
//                boatMessage.text = message;
//                boatMessage.gameObject.SetActive(true);
//            }
//        }
//    }
//}

using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

public class BoatController : MonoBehaviour
{
    public float moveSpeed = 8f;
    public float turnSpeed = 60f;

    public Transform player;
    public CharacterController playerController;
    public MonoBehaviour playerMovement;

    public Camera mainCamera;
    public Camera boatCamera;

    public Transform exitPoint;
    public TMP_Text boatMessage;

    private bool playerInBoat = false;
    private Renderer[] playerRenderers;

    private float boatYaw;

    void Start()
    {
        boatYaw = transform.eulerAngles.y;

        if (player != null)
        {
            playerRenderers =
                player.GetComponentsInChildren<Renderer>(true);
        }

        if (boatCamera != null)
        {
            boatCamera.enabled = false;
        }

        if (boatMessage != null)
        {
            boatMessage.gameObject.SetActive(false);
        }
    }

    void Update()
    {
        if (!playerInBoat)
        {
            return;
        }

        if (Keyboard.current != null &&
            Keyboard.current.eKey.wasPressedThisFrame)
        {
            ExitBoat();
        }
    }

    void FixedUpdate()
    {
        if (!playerInBoat)
        {
            return;
        }

        if (Keyboard.current == null)
        {
            return;
        }

        float move = 0f;

        if (Keyboard.current.wKey.isPressed)
        {
            move = 1f;
        }

        if (Keyboard.current.sKey.isPressed)
        {
            move = -1f;
        }

        Vector3 direction = Quaternion.Euler(0f, boatYaw, 0f) * Vector3.forward;

        transform.position += direction * move * moveSpeed * Time.fixedDeltaTime;
    }
    public void EnterBoat()
    {
        if (player == null)
        {
            Debug.LogError("BoatController: Player is not assigned!");
            return;
        }

        playerInBoat = true;

        if (playerController != null)
        {
            playerController.enabled = false;
        }

        if (playerMovement != null)
        {
            playerMovement.enabled = false;
        }

        if (playerRenderers != null)
        {
            foreach (Renderer r in playerRenderers)
            {
                r.enabled = false;
            }
        }

        if (mainCamera != null)
        {
            mainCamera.enabled = false;
        }

        if (boatCamera != null)
        {
            boatCamera.enabled = true;
        }

        if (boatMessage != null)
        {
            boatMessage.text = "Press E to Exit Boat";
            boatMessage.gameObject.SetActive(true);
        }

        Debug.Log("Player entered boat!");
    }

    public void ExitBoat()
    {
        playerInBoat = false;

        if (exitPoint != null)
        {
            player.position = exitPoint.position;
        }

        if (playerRenderers != null)
        {
            foreach (Renderer r in playerRenderers)
            {
                r.enabled = true;
            }
        }

        if (playerController != null)
        {
            playerController.enabled = true;
        }

        if (playerMovement != null)
        {
            playerMovement.enabled = true;
        }

        if (boatCamera != null)
        {
            boatCamera.enabled = false;
        }

        if (mainCamera != null)
        {
            mainCamera.enabled = true;
        }

        if (boatMessage != null)
        {
            boatMessage.gameObject.SetActive(false);
        }

        Debug.Log("Player exited boat!");
    }
}
