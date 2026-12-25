//using UnityEngine;
//using TMPro;

//public class GameManager : MonoBehaviour
//{
//    public static GameManager Instance;

//    [Header("UI References")]
//    public GameObject startMenuPanel;
//    public GameObject hudPanel;

//    public TextMeshProUGUI pointsText;
//    public TextMeshProUGUI garbageText;
//    public TextMeshProUGUI depositedText;
//    public TextMeshProUGUI messageText;

//    [Header("Garbage Settings")]
//    public int maxGarbage = 100;

//    private int points = 0;
//    private int garbageCollected = 0;
//    private int garbageDeposited = 0;
//    private float messageTimer = 0f;

//    public int GarbageCollected
//    {
//        get { return garbageCollected; }
//    }

//    public int GarbageDeposited
//    {
//        get { return garbageDeposited; }
//    }

//    void Awake()
//    {
//        Instance = this;
//    }

//    void Start()
//    {
//        points = 0;
//        garbageCollected = 0;
//        garbageDeposited = 0;

//        UpdateUI();

//        if (startMenuPanel != null)
//        {
//            startMenuPanel.SetActive(true);
//        }

//        if (hudPanel != null)
//        {
//            hudPanel.SetActive(false);
//        }

//        Time.timeScale = 0f;
//    }

//    public void StartGame()
//    {
//        points = 0;
//        garbageCollected = 0;
//        garbageDeposited = 0;

//        UpdateUI();

//        if (startMenuPanel != null)
//        {
//            startMenuPanel.SetActive(false);
//        }

//        if (hudPanel != null)
//        {
//            hudPanel.SetActive(true);
//        }

//        Time.timeScale = 1f;
//    }

//    public bool TryCollectGarbage(int pointsAmount, int garbageAmount)
//    {
//        if (garbageCollected + garbageAmount > maxGarbage)
//        {
//            ShowMessage("MAX GARBAGE LIMIT REACHED!");
//            return false;
//        }

//        garbageCollected += garbageAmount;
//        points += pointsAmount;

//        UpdateUI();

//        Debug.Log("Garbage Collected: " + garbageCollected);
//        Debug.Log("Points: " + points);

//        if (garbageCollected >= maxGarbage)
//        {
//            ShowMessage("MAX GARBAGE LIMIT REACHED! GO TO THE BIN!");
//        }

//        return true;
//    }

//    public void DepositGarbage()
//    {
//        if (garbageCollected <= 0)
//        {
//            ShowMessage("YOU HAVE NO GARBAGE TO DEPOSIT!");
//            return;
//        }

//        int amount = garbageCollected;

//        garbageDeposited += amount;
//        garbageCollected = 0;

//        UpdateUI();

//        ShowMessage("GARBAGE DEPOSITED!");

//        Debug.Log("Garbage Deposited: " + garbageDeposited);
//    }

//    public void ShowMessage(string message)
//    {
//        if (messageText != null)
//        {
//            messageText.text = message;
//        }

//        Debug.Log(message);
//    }

//    void UpdateUI()
//    {
//        if (pointsText != null)
//        {
//            pointsText.text = "Points: " + points;
//        }

//        if (garbageText != null)
//        {
//            garbageText.text = "Garbage: " + garbageCollected
//                + " / " + maxGarbage;
//        }

//        if (depositedText != null)
//        {
//            depositedText.text = "Bin Garbage: " + garbageDeposited;
//        }
//    }

//    public void QuitGame()
//    {
//        Time.timeScale = 1f;
//        Application.Quit();
//    }
//}

using UnityEngine;
using TMPro;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance;

    [Header("UI References")]
    public GameObject startMenuPanel;
    public GameObject hudPanel;

    public TextMeshProUGUI pointsText;
    public TextMeshProUGUI garbageText;
    public TextMeshProUGUI depositedText;
    public TextMeshProUGUI messageText;

    [Header("Garbage Settings")]
    public int maxGarbage = 100;

    private int points = 0;
    private int garbageCollected = 0;
    private int garbageDeposited = 0;

    private float messageTimer = 0f;
    public float messageDuration = 3f;
    private bool gameplayStarted;
    private AudioSource villageAmbience;
    private PlayerMovement ambiencePlayer;

    public int GarbageCollected
    {
        get { return garbageCollected; }
    }

    public int GarbageDeposited
    {
        get { return garbageDeposited; }
    }

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        points = 0;
        garbageCollected = 0;
        garbageDeposited = 0;

        UpdateUI();

        // Hide notification at the beginning
        if (messageText != null)
        {
            messageText.gameObject.SetActive(false);
        }

        if (startMenuPanel != null)
        {
            startMenuPanel.SetActive(true);
        }

        if (hudPanel != null)
        {
            hudPanel.SetActive(false);
        }

        RiverGuardiansUI.Attach(this);
        AudioClip outdoors = Resources.Load<AudioClip>("VillageAmbience");
        if (outdoors != null)
        {
            ambiencePlayer = FindAnyObjectByType<VillageConversation>()?.MissionPlayer;
            villageAmbience = gameObject.AddComponent<AudioSource>();
            villageAmbience.playOnAwake = false;
            villageAmbience.loop = true;
            villageAmbience.volume = 0f;
            villageAmbience.clip = outdoors;
        }
        Time.timeScale = 0f;
    }

    void Update()
    {
        if (gameplayStarted && UnityEngine.InputSystem.Keyboard.current != null &&
            UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame && startMenuPanel != null)
        {
            bool showMenu = !startMenuPanel.activeSelf;
            startMenuPanel.SetActive(showMenu);
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
        }

        UpdateAmbience();

        // Notification timer
        if (messageTimer > 0f)
        {
            messageTimer -= Time.deltaTime;

            if (messageTimer <= 0f)
            {
                if (messageText != null)
                {
                    messageText.gameObject.SetActive(false);
                }
            }
        }
    }

    private void UpdateAmbience()
    {
        if (villageAmbience == null || !gameplayStarted)
            return;

        bool muted = Time.timeScale == 0f || (startMenuPanel != null && startMenuPanel.activeInHierarchy)
            || (ambiencePlayer != null && ambiencePlayer.IsDiving);
        bool inDialogue = ambiencePlayer != null && !ambiencePlayer.isActiveAndEnabled;
        float target = muted ? 0f : inDialogue ? 0.08f : 0.28f;
        villageAmbience.volume = Mathf.MoveTowards(villageAmbience.volume, target, 0.5f * Time.unscaledDeltaTime);
        if (villageAmbience.volume > 0f && !villageAmbience.isPlaying)
            villageAmbience.Play();
        else if (villageAmbience.volume == 0f && villageAmbience.isPlaying)
            villageAmbience.Stop();
    }

    public void StartGame()
    {
        gameplayStarted = true;
        points = 0;
        garbageCollected = 0;
        garbageDeposited = 0;

        messageTimer = 0f;

        if (messageText != null)
        {
            messageText.gameObject.SetActive(false);
        }

        UpdateUI();

        if (startMenuPanel != null)
        {
            startMenuPanel.SetActive(false);
        }

        if (hudPanel != null)
        {
            hudPanel.SetActive(true);
        }

        Time.timeScale = 1f;
    }

    public bool TryCollectGarbage(int pointsAmount, int garbageAmount)
    {
        if (garbageCollected + garbageAmount > maxGarbage)
        {
            ShowMessage("MAX GARBAGE LIMIT REACHED! GO TO THE BIN!");
            return false;
        }

        garbageCollected += garbageAmount;
        points += pointsAmount;

        UpdateUI();

        Debug.Log("Garbage Collected: " + garbageCollected);
        Debug.Log("Points: " + points);

        if (garbageCollected >= maxGarbage)
        {
            ShowMessage("MAX GARBAGE LIMIT REACHED! GO TO THE BIN!");
        }

        return true;
    }

    //public void DepositGarbage()
    //{
    //    if (garbageCollected <= 0)
    //    {
    //        ShowMessage("YOU HAVE NO GARBAGE TO DEPOSIT!");
    //        return;
    //    }

    //    int amount = garbageCollected;

    //    garbageDeposited += amount;
    //    garbageCollected = 0;

    //    UpdateUI();

    //    ShowMessage("GARBAGE DEPOSITED!");

    //    Debug.Log("Garbage Deposited: " + garbageDeposited);
    //}

    public int DepositGarbage()
    {
        if (garbageCollected <= 0)
        {
            ShowMessage("YOU HAVE NO GARBAGE TO DEPOSIT!");
            return 0;
        }

        int amount = garbageCollected;

        garbageDeposited += amount;
        garbageCollected = 0;

        UpdateUI();

        ShowMessage("GARBAGE DEPOSITED!");

        Debug.Log("Garbage Deposited: " + garbageDeposited);

        GarbageDepositCompleted?.Invoke();
        return amount;
    }

    public int Points => points;
    public event System.Action GarbageDepositCompleted;

    public void AwardPoints(int amount)
    {
        points += amount;
        UpdateUI();
    }


    public void ShowMessage(string message)
    {
        ShowMessage(message, messageDuration);
    }

    public void ShowMessage(string message, float duration)
    {
        if (messageText != null)
        {
            messageText.text = message;
            messageText.gameObject.SetActive(true);

            // Reset timer whenever a new message appears
            messageTimer = duration;
        }

        Debug.Log(message);
    }

    void UpdateUI()
    {
        if (pointsText != null)
        {
            pointsText.text = "Points: " + points;
        }

        if (garbageText != null)
        {
            garbageText.text = "Garbage: " + garbageCollected
                + " / " + maxGarbage;
        }

        if (depositedText != null)
        {
            depositedText.text = "Bin Garbage: " + garbageDeposited;
        }
    }

    public void QuitGame()
    {
        Time.timeScale = 1f;
        Application.Quit();
    }
}
