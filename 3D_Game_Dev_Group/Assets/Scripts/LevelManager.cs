
//using UnityEngine;
//using UnityEngine.SceneManagement;

//public class LevelManager : MonoBehaviour
//{
//    public void OpenLevel1()
//    {
//        SceneManager.LoadScene("Level1");
//    }

//    public void OpenLevel2()
//    {
//        SceneManager.LoadScene("Level2");
//    }

//    public void OpenLevel3()
//    {
//        SceneManager.LoadScene("Level3");
//    }
//}

//using UnityEngine;
//using UnityEngine.SceneManagement;

//public class LevelManager : MonoBehaviour
//{
//    public void CompleteLevel1()
//    {
//        PlayerPrefs.SetInt("Level2Unlocked", 1);
//        PlayerPrefs.Save();

//        SceneManager.LoadScene("Level2");
//    }

//    public void CompleteLevel2()
//    {
//        PlayerPrefs.SetInt("Level3Unlocked", 1);
//        PlayerPrefs.Save();

//        SceneManager.LoadScene("Level3");
//    }

//    public void CompleteLevel3()
//    {
//        PlayerPrefs.SetInt("GameCompleted", 1);
//        PlayerPrefs.Save();

//        SceneManager.LoadScene("Level3");
//    }
//}


using UnityEngine;
using UnityEngine.SceneManagement;

public class LevelManager : MonoBehaviour
{
    // Open Level 1
    public void OpenLevel1()
    {
#if UNITY_EDITOR
        if (TryStartEditorLevel(1)) return;
#endif
        SceneManager.LoadScene("Level1");
    }

    // Open Level 2 only if unlocked
    public void OpenLevel2()
    {
#if UNITY_EDITOR
        if (TryStartEditorLevel(2)) return;
#endif
        if (PlayerPrefs.GetInt(VillageConversation.Level1EndingCompleteKey, 0) == 1)
        {
            SceneManager.LoadScene("Level1");
        }
    }

    // Open Level 3 only if unlocked
    public void OpenLevel3()
    {
#if UNITY_EDITOR
        if (TryStartEditorLevel(3)) return;
#endif
        if (PlayerPrefs.GetInt("Level3Unlocked", 0) == 1)
        {
            SceneManager.LoadScene("Level3");
        }
    }

#if UNITY_EDITOR
    public static int EditorTestLevel => FindAnyObjectByType<LevelManager>()?.editorTestLevel ?? 0;
    private int editorTestLevel;

    private bool TryStartEditorLevel(int level)
    {
        if (SceneManager.GetActiveScene().name != "Level1" || GameManager.Instance == null)
            return false;

        var village = FindAnyObjectByType<VillageConversation>();
        if (level > 1 && village == null)
        {
            Debug.LogError("The level testing shortcut requires the Village Leader.", this);
            return true;
        }

        editorTestLevel = level;
        GameManager.Instance.StartGame();
        if (level > 1)
            village.StartEditorLevelIntro(level);
        return true;
    }
#endif

    // Complete Level 1 and unlock Level 2
    public void CompleteLevel1()
    {
        PlayerPrefs.SetInt("Level2Unlocked", 1);
        PlayerPrefs.Save();

        SceneManager.LoadScene("Level1");
    }

    // Complete Level 2 and unlock Level 3
    public void CompleteLevel2()
    {
        PlayerPrefs.SetInt("Level3Unlocked", 1);
        PlayerPrefs.Save();

        SceneManager.LoadScene("Level3");
    }

    // Complete Level 3
    public void CompleteLevel3()
    {
        PlayerPrefs.SetInt("GameCompleted", 1);
        PlayerPrefs.Save();

        SceneManager.LoadScene("LevelSelect");
    }
}
