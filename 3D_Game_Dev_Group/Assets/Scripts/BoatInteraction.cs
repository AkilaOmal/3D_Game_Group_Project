using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

public class BoatInteraction : MonoBehaviour
{
    [Header("Player")]
    public Transform player;

    [Header("Automatic Boat Collector")]
    public AutomaticBoatCollector automaticBoatCollector;

    [Header("UI")]
    public TMP_Text messageText;

    [Header("Interaction")]
    public float interactionDistance = 3f;

    private bool playerNearby = false;
    private bool interactionUsed = false;

    void Start()
    {
        if (player == null)
        {
            GameObject playerObject =
                GameObject.FindGameObjectWithTag("Player");

            if (playerObject != null)
                player = playerObject.transform;
        }

        if (messageText != null)
            messageText.gameObject.SetActive(false);

        Debug.Log("Boat Interaction Ready!");
    }

    void Update()
    {
        if (player == null || automaticBoatCollector == null)
        {
            if (player == null)
                Debug.LogWarning("Player is not assigned!");

            if (automaticBoatCollector == null)
                Debug.LogWarning("AutomaticBoatCollector is not assigned!");

            return;
        }

        // Calculate horizontal distance
        Vector3 playerPosition = player.position;
        Vector3 interactionPosition = transform.position;

        playerPosition.y = 0f;
        interactionPosition.y = 0f;

        float distance = Vector3.Distance(
            playerPosition,
            interactionPosition
        );

        playerNearby = distance <= interactionDistance;

        // Hide message when player is far away
        if (!playerNearby || interactionUsed)
        {
            if (messageText != null)
                messageText.gameObject.SetActive(false);

            return;
        }

        // Show message only when player is nearby
        if (messageText != null)
        {
            messageText.text = "Press E to Start Collection";
            messageText.gameObject.SetActive(true);
        }

        // Detect E key only inside interaction distance
        if (Keyboard.current != null &&
            Keyboard.current.eKey.wasPressedThisFrame)
        {
            Debug.Log("E pressed at Boat Interaction Point!");

            bool started =
                automaticBoatCollector.StartCollection();

            if (started)
            {
                interactionUsed = true;

                if (messageText != null)
                    messageText.gameObject.SetActive(false);
            }
        }
    }
}
