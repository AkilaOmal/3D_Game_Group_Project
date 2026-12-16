
//using UnityEngine;
//using UnityEngine.InputSystem;
//using TMPro;

//public class GarbageBin : MonoBehaviour
//{
//    private bool playerNearby = false;

//    [Header("Bin UI")]
//    public TextMeshProUGUI depositPrompt;
//    public TextMeshProUGUI binCountText;

//    void Start()
//    {
//        if (depositPrompt != null)
//        {
//            depositPrompt.gameObject.SetActive(false);
//        }

//        UpdateBinCount();
//    }

//    void OnTriggerEnter(Collider other)
//    {
//        CharacterController player =
//            other.GetComponentInParent<CharacterController>();

//        if (player != null)
//        {
//            playerNearby = true;

//            if (depositPrompt != null)
//            {
//                depositPrompt.gameObject.SetActive(true);
//                depositPrompt.text = "Press F to Deposit Garbage";
//            }
//        }
//    }

//    void OnTriggerExit(Collider other)
//    {
//        CharacterController player =
//            other.GetComponentInParent<CharacterController>();

//        if (player != null)
//        {
//            playerNearby = false;

//            if (depositPrompt != null)
//            {
//                depositPrompt.gameObject.SetActive(false);
//            }
//        }
//    }

//    void Update()
//    {
//        if (playerNearby &&
//            Keyboard.current != null &&
//            Keyboard.current.fKey.wasPressedThisFrame)
//        {
//            if (GameManager.Instance != null)
//            {
//                GameManager.Instance.DepositGarbage();
//                UpdateBinCount();
//            }
//        }
//    }

//    void UpdateBinCount()
//    {
//        if (binCountText != null &&
//            GameManager.Instance != null)
//        {
//            binCountText.text =
//                "Garbage in Bin: " +
//                GameManager.Instance.GarbageDeposited;
//        }
//    }
//}

using UnityEngine;
using UnityEngine.InputSystem;
using TMPro;

public class GarbageBin : MonoBehaviour
{
    private bool playerNearby = false;

    [Header("Bin UI")]
    public TextMeshProUGUI depositPrompt;
    public TextMeshProUGUI binCountText;

    [Header("Garbage Display")]
    public GameObject garbagePrefab;
    public Transform garbageDisplayArea;

    public int garbagePerDisplayObject = 5;
    public float displayRadius = 2f;

    private int displayedGarbageObjects = 0;

    void Start()
    {
        if (depositPrompt != null)
        {
            depositPrompt.gameObject.SetActive(false);
        }

        UpdateBinCount();
    }

    void OnTriggerEnter(Collider other)
    {
        CharacterController player =
            other.GetComponentInParent<CharacterController>();

        if (player != null)
        {
            playerNearby = true;

            if (depositPrompt != null)
            {
                depositPrompt.gameObject.SetActive(true);
                depositPrompt.text = "Press F to Deposit Garbage";
            }
        }
    }

    void OnTriggerExit(Collider other)
    {
        CharacterController player =
            other.GetComponentInParent<CharacterController>();

        if (player != null)
        {
            playerNearby = false;

            if (depositPrompt != null)
            {
                depositPrompt.gameObject.SetActive(false);
            }
        }
    }

    void Update()
    {
        if (playerNearby &&
            Keyboard.current != null &&
            Keyboard.current.fKey.wasPressedThisFrame)
        {
            if (GameManager.Instance != null)
            {
                int depositedAmount =
                    GameManager.Instance.DepositGarbage();

                if (depositedAmount > 0)
                {
                    DisplayGarbage();
                    UpdateBinCount();
                }
            }
        }
    }

    void DisplayGarbage()
    {
        if (garbagePrefab == null || garbageDisplayArea == null)
        {
            Debug.LogWarning("Garbage Prefab or Display Area is not assigned!");
            return;
        }

        int totalDeposited =
            GameManager.Instance.GarbageDeposited;

        int targetObjects = Mathf.CeilToInt(
            (float)totalDeposited / garbagePerDisplayObject
        );

        int newObjects = targetObjects - displayedGarbageObjects;

        for (int i = 0; i < newObjects; i++)
        {
            Vector2 randomPosition = Random.insideUnitCircle
                * displayRadius;

            Vector3 spawnPosition =
                garbageDisplayArea.position +
                new Vector3(randomPosition.x, 0f, randomPosition.y);

            GameObject garbage = Instantiate(
                garbagePrefab,
                spawnPosition,
                Quaternion.Euler(0f, Random.Range(0f, 360f), 0f),
                garbageDisplayArea
            );

            displayedGarbageObjects++;
        }
    }

    void UpdateBinCount()
    {
        if (binCountText != null &&
            GameManager.Instance != null)
        {
            binCountText.text = "Garbage in Bin: " +
                GameManager.Instance.GarbageDeposited;
        }
    }
}
