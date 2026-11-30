//using UnityEngine;
//using UnityEngine.InputSystem;
//using TMPro;

//public class BoatInteraction : MonoBehaviour
//{
//    public Transform player;
//    public BoatController boatController;
//    public TMP_Text messageText;

//    public float interactionDistance = 3f;

//    void Start()
//    {
//        if (player == null)
//        {
//            GameObject playerObject =
//                GameObject.FindGameObjectWithTag("Player");

//            if (playerObject != null)
//            {
//                player = playerObject.transform;
//            }
//        }

//        if (messageText != null)
//        {
//            messageText.gameObject.SetActive(false);
//        }
//    }

//    void Update()
//    {
//        if (player == null || boatController == null)
//        {
//            return;
//        }

//        float distance = Vector3.Distance(
//            player.position,
//            transform.position
//        );

//        if (distance <= interactionDistance)
//        {
//            if (messageText != null)
//            {
//                messageText.text = "Press E to Drive Boat";
//                messageText.gameObject.SetActive(true);
//            }

//            if (Keyboard.current != null &&
//                Keyboard.current.eKey.wasPressedThisFrame)
//            {
//                boatController.EnterBoat();

//                if (messageText != null)
//                {
//                    messageText.gameObject.SetActive(false);
//                }
//            }
//        }
//        else
//        {
//            if (messageText != null)
//            {
//                messageText.gameObject.SetActive(false);
//            }
//        }
//    }
//}

using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

public class BoatInteraction : MonoBehaviour
{
    [Header("Player")]
    public Transform player;

    [Header("Boat")]
    public BoatController boatController;

    [Header("UI")]
    public TMP_Text messageText;

    [Header("Interaction")]
    public float interactionDistance = 3f;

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
    }

    void Update()
    {
        if (player == null || boatController == null)
            return;

        float distance = Vector3.Distance(
            player.position,
            transform.position
        );

        if (distance <= interactionDistance)
        {
            if (messageText != null)
            {
                messageText.text = "Press E to Drive Boat";
                messageText.gameObject.SetActive(true);
            }

            if (Keyboard.current != null &&
                Keyboard.current.eKey.wasPressedThisFrame)
            {
                boatController.EnterBoat();

                if (messageText != null)
                    messageText.gameObject.SetActive(false);
            }
        }
        else
        {
            if (messageText != null)
                messageText.gameObject.SetActive(false);
        }
    }
}
