//using UnityEngine;
//using TMPro;
//using System.Collections;
//public class BoatController : MonoBehaviour
//{
//    [Header("Boat Settings")]
//    public float moveSpeed = 8f;
//    public float turnSpeed = 60f;

//    [Header("Boat Collision")]
//    public CharacterController boatCharacterController;

//    [Header("Boat Model")]
//    public GameObject boatModel;

//    [Header("Player Settings")]
//    public Transform player;

//    [Header("UI Settings")]
//    public TMP_Text boatMessage;

//    private bool missionReady = false;
//    private Coroutine messageCoroutine;
//    IEnumerator HideMessageAfterDelay(float delay)
//    {
//        yield return new WaitForSeconds(delay);

//        if (boatMessage != null)
//        {
//            boatMessage.gameObject.SetActive(false);
//        }

//        messageCoroutine = null;
//    }
//    void Start()
//    {
//        if (boatModel != null)
//        {
//            boatModel.SetActive(true);
//        }

//        if (boatCharacterController != null)
//        {
//            boatCharacterController.enabled = true;
//        }

//        if (boatMessage != null)
//        {
//            boatMessage.gameObject.SetActive(false);
//        }

//        Debug.Log("Boat ready. Player camera remains active.");
//    }

//    // Called when player presses E near the boat.
//    // Player does NOT enter the boat.
//    //public void EnterBoat()
//    //{
//    //    if (missionReady)
//    //        return;

//    //    missionReady = true;

//    //    if (boatMessage != null)
//    //    {
//    //        boatMessage.text = "Boat mission started!";
//    //        boatMessage.gameObject.SetActive(true);
//    //    }

//    //    Debug.Log("Boat mission ready. Player stays on river bank.");
//    //}
//    public void EnterBoat()
//    {
//        if (missionReady)
//            return;

//        missionReady = true;

//        if (boatMessage != null)
//        {
//            boatMessage.text = "Boat mission started!";
//            boatMessage.gameObject.SetActive(true);

//            if (messageCoroutine != null)
//            {
//                StopCoroutine(messageCoroutine);
//            }

//            messageCoroutine = StartCoroutine(
//                HideMessageAfterDelay(3f)
//            );
//        }

//        Debug.Log("Boat mission ready.");
//    }

//    // Called when automatic boat mission starts.
//    public void StartAutomaticMission()
//    {
//        if (boatCharacterController != null)
//        {
//            boatCharacterController.enabled = false;
//        }

//        missionReady = true;

//        if (boatMessage != null)
//        {
//            boatMessage.text = "Boat is collecting trash...";
//            boatMessage.gameObject.SetActive(true);
//        }

//        Debug.Log("Automatic boat movement started.");
//    }

//    // Called when automatic boat mission finishes.
//    public void CompleteAutomaticMission()
//    {
//        if (boatMessage != null)
//        {
//            boatMessage.text = "Boat mission completed!";
//            boatMessage.gameObject.SetActive(true);
//        }

//        Debug.Log("Boat mission completed.");
//    }

//    public bool IsMissionReady()
//    {
//        return missionReady;
//    }
//}

using UnityEngine;
using TMPro;
using System.Collections;

public class BoatController : MonoBehaviour
{
    [Header("Boat Settings")]
    public float moveSpeed = 8f;
    public float turnSpeed = 60f;

    [Header("Boat Collision")]
    public CharacterController boatCharacterController;

    [Header("Boat Model")]
    public GameObject boatModel;

    [Header("Player Settings")]
    public Transform player;

    [Header("UI Settings")]
    public TMP_Text boatMessage;

    private bool missionReady = false;
    private Coroutine messageCoroutine;

    //void Start()
    //{
    //    if (boatModel != null)
    //    {
    //        boatModel.SetActive(true);
    //    }

    //    if (boatCharacterController != null)
    //    {
    //        boatCharacterController.enabled = true;
    //    }

    //    // Hide message when game starts
    //    HideMessage();

    //    Debug.Log("Boat ready. Player camera remains active.");
    //}
    void Start()
    {
        if (boatModel != null)
            boatModel.SetActive(true);

        if (boatCharacterController != null)
            boatCharacterController.enabled = true;

        if (boatMessage != null)
            boatMessage.gameObject.SetActive(false);
    }

    // Show message for a limited time
    private void ShowMessage(string message, float duration)
    {
        if (boatMessage == null)
            return;

        if (messageCoroutine != null)
        {
            StopCoroutine(messageCoroutine);
            messageCoroutine = null;
        }

        boatMessage.text = message;
        boatMessage.gameObject.SetActive(true);

        if (duration > 0f)
        {
            messageCoroutine = StartCoroutine(
                HideMessageAfterDelay(duration)
            );
        }
    }

    // Hide message
    public void HideMessage()
    {
        if (messageCoroutine != null)
        {
            StopCoroutine(messageCoroutine);
            messageCoroutine = null;
        }

        if (boatMessage != null)
        {
            boatMessage.gameObject.SetActive(false);
        }
    }

    // Hide message after delay
    private IEnumerator HideMessageAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);

        if (boatMessage != null)
        {
            boatMessage.gameObject.SetActive(false);
        }

        messageCoroutine = null;
    }

    // Called when player presses E
    public void EnterBoat()
    {
        if (missionReady)
            return;

        missionReady = true;

        ShowMessage("Boat mission started!", 3f);

        Debug.Log("Boat mission ready. Player stays on river bank.");
    }

    // Called when automatic boat mission starts
    public void StartAutomaticMission()
    {
        if (boatCharacterController != null)
        {
            boatCharacterController.enabled = false;
        }

        missionReady = true;

        ShowMessage("Boat is collecting trash...", 0f);

        Debug.Log("Automatic boat movement started.");
    }

    // Called when automatic boat mission finishes
    public void CompleteAutomaticMission()
    {
        ShowMessage("Boat mission completed!", 3f);

        Debug.Log("Boat mission completed.");
    }

    // Called when player moves away from boat
    public void CancelMission()
    {
        if (!missionReady)
        {
            HideMessage();
        }
    }

    public bool IsMissionReady()
    {
        return missionReady;
    }
}
