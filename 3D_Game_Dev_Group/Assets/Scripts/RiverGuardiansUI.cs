using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using UnityEngine.InputSystem;

internal sealed class RiverGuardiansUI : MonoBehaviour
{
    private static readonly Color Ink = new(0.028f, 0.13f, 0.16f, 0.94f);
    private static readonly Color Rim = new(0.26f, 0.69f, 0.64f, 0.95f);
    private static readonly Color Mint = new(0.69f, 0.95f, 0.83f);
    private static readonly Color Paper = new(0.94f, 0.99f, 0.97f);
    private readonly List<(TMP_Text text, GameObject backdrop)> alerts = new();
    private TMP_FontAsset displayFont;
    private RenderTexture target;
    private Texture2D shade;
    private RawImage videoImage;
    private VideoPlayer video;
    private TMP_Text boatScore;
    private bool objectivesOpen;
    private Vector2 objectivesScroll;
    private int displayedObjectivesLevel;
    private bool controlsOpen;
    private RectTransform controlsButtonRect;
    private GameObject startMenu;
    private Button[] menuButtons = System.Array.Empty<Button>();

    private static readonly string[] Level1Objectives =
    {
        "Meet the village leader.",
        "Collect garbage along the riverbank and earn 500 points to unlock Mission 1.2.",
        "Locate the trash collection boat and activate the automatic trash collection process.",
        "Collect the remaining garbage along the riverbank while the boat travels to the recycling factory.",
        "Proceed to the boatyard at the recycling factory and initiate the recycling process.",
        "Return to the village leader and report your progress to complete Level 1."
    };

    private static readonly string[] Level2Objectives =
    {
        "Proceed to the water purification center.",
        "Search for the missing parts required to repair the water purification system.",
        "Check the notice board near the bridge for hints about the locations of the missing parts.",
        "Collect all the required parts and install them in their correct positions at the purification center.",
        "Once all the parts are installed, activate the water purification system using the control panel.",
        "Return to the village leader and report your progress to complete Level 2."
    };

    private static readonly string[] Level3Objectives =
    {
        "Visit the notice board to obtain mission details and instructions.",
        "Locate and collect the pipe wrench inside the large house.",
        "Repair all three water testing machines located in the river.",
        "Once the water testing machines are repaired, locate and repair the three damaged pipes in the underwater pipeline.",
        "Complete all repairs to successfully finish Level 3."
    };

    internal static void Attach(GameManager manager)
    {
        var ui = manager.gameObject.AddComponent<RiverGuardiansUI>();
        if (manager.startMenuPanel != null)
        {
            ui.startMenu = manager.startMenuPanel;
            ui.BuildMenu(manager.startMenuPanel.transform, manager);
            ui.BuildControlsButton(manager.startMenuPanel.transform);
            ui.menuButtons = manager.startMenuPanel.GetComponentsInChildren<Button>(true);
        }
        if (manager.hudPanel != null)
            ui.BuildHud(manager);
    }

    private void BuildMenu(Transform menu, GameManager manager)
    {
        // The former centered menu used a layout group that would override these responsive anchors.
        if (menu.TryGetComponent(out LayoutGroup layout))
            layout.enabled = false;
        Font font = Resources.Load<Font>("RiverGuardiansUI/MenuHeading");
        if (font != null)
            displayFont = TMP_FontAsset.CreateFontAsset(font);

        TMP_Text[] oldLabels = menu.GetComponentsInChildren<TMP_Text>(true);
        foreach (TMP_Text label in oldLabels)
            label.enabled = false;
        foreach (Text label in menu.GetComponentsInChildren<Text>(true))
            label.enabled = false;
        Button[] buttons = menu.GetComponentsInChildren<Button>(true);

        RectTransform background = Create("Menu backdrop", menu, Vector2.zero, Vector2.one);
        background.SetAsFirstSibling();
        Backdrop(background, new Color(0.04f, 0.17f, 0.19f));
        var footage = Create("Looping menu video", background, Vector2.zero, Vector2.one);
        videoImage = footage.gameObject.AddComponent<RawImage>();
        videoImage.raycastTarget = false;
        videoImage.enabled = false;

        VideoClip clip = Resources.Load<VideoClip>("RiverGuardiansUI/MenuBackground");
        if (clip != null)
        {
            float aspect = clip.height > 0 ? (float)clip.width / clip.height : 16f / 9f;
            int width = Mathf.Clamp((int)clip.width, 128, 1920);
            target = new RenderTexture(width, Mathf.Max(1, Mathf.RoundToInt(width / aspect)), 0)
            {
                name = "River Guardians menu video", filterMode = FilterMode.Bilinear
            };
            videoImage.texture = target;
            var fit = footage.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectRatio = aspect;
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;

            video = footage.gameObject.AddComponent<VideoPlayer>();
            video.playOnAwake = false;
            video.source = VideoSource.VideoClip;
            video.clip = clip;
            video.renderMode = VideoRenderMode.RenderTexture;
            video.targetTexture = target;
            video.isLooping = true;
            video.audioOutputMode = VideoAudioOutputMode.None;
            video.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
            video.waitForFirstFrame = true;
            video.sendFrameReadyEvents = true;
            video.prepareCompleted += OnVideoPrepared;
            video.frameReady += OnVideoFrame;
            video.Prepare();
        }

        shade = new Texture2D(64, 1);
        shade.wrapMode = TextureWrapMode.Clamp;
        for (int i = 0; i < 64; i++)
            shade.SetPixel(i, 0, new Color(0.017f, 0.085f, 0.11f,
                Mathf.Lerp(0.96f, 0.09f, Mathf.SmoothStep(0f, 1f, i / 63f))));
        shade.Apply();
        var gradient = Create("Menu contrast gradient", background, Vector2.zero, Vector2.one)
            .gameObject.AddComponent<RawImage>();
        gradient.texture = shade;
        gradient.raycastTarget = false;

        var title = Label(menu, "RIVER\nGUARDIANS", new Vector2(.065f, .58f), new Vector2(.49f, .87f),
            Paper, true, TextAlignmentOptions.BottomLeft, 120);
        title.lineSpacing = -12f;
        Label(menu, "RESTORE THE BLUE", new Vector2(.068f, .485f), new Vector2(.43f, .555f),
            Mint, true, TextAlignmentOptions.Left, 40);
        Backdrop(Create("Title accent", menu, new Vector2(.068f, .471f), new Vector2(.18f, .477f)), Rim);

        foreach (Button button in buttons)
        {
            switch (button.name)
            {
                case "Playbutton":
                    StyleButton(button, "PLAY", .34f, .435f, .068f, .34f, true);
                    button.onClick.RemoveAllListeners();
                    button.onClick.AddListener(manager.StartGame);
                    break;
                case "Quitbuttton":
                    StyleButton(button, "QUIT", .23f, .315f, .068f, .34f, false);
                    button.onClick.RemoveAllListeners();
                    button.onClick.AddListener(manager.QuitGame);
                    break;
                case "L1":
                    StyleButton(button, "LEVEL 1", .082f, .15f, .068f, .163f, false);
                    WireLevelButton(button, 1);
                    break;
                case "L2":
                    StyleButton(button, "LEVEL 2", .082f, .15f, .172f, .267f, false);
                    WireLevelButton(button, 2);
                    break;
                case "L3":
                    StyleButton(button, "LEVEL 3", .082f, .15f, .276f, .371f, false);
                    WireLevelButton(button, 3);
                    break;
            }
        }

        foreach (Image image in menu.GetComponentsInChildren<Image>(true))
            image.raycastTarget = false;
        foreach (Button button in buttons)
            if (button.targetGraphic != null)
                button.targetGraphic.raycastTarget = false;
    }

    private static void WireLevelButton(Button button, int level)
    {
        LevelManager levels = FindAnyObjectByType<LevelManager>();
        if (levels == null)
            return;
        button.onClick.RemoveAllListeners();
        if (level == 1)
            button.onClick.AddListener(levels.OpenLevel1);
        else if (level == 2)
            button.onClick.AddListener(levels.OpenLevel2);
        else
            button.onClick.AddListener(levels.OpenLevel3);
    }

    private void OnVideoPrepared(VideoPlayer player) => player.Play();

    private void OnVideoFrame(VideoPlayer player, long frame)
    {
        videoImage.enabled = true;
        player.sendFrameReadyEvents = false;
    }

    private void StyleButton(Button button, string caption, float bottom, float top, float left, float right,
        bool primary)
    {
        var rect = (RectTransform)button.transform;
        Place(rect, new Vector2(left, bottom), new Vector2(right, top));
        if (button.targetGraphic is Image image)
        {
            image.sprite = null;
            image.type = Image.Type.Simple;
            image.color = Color.white;
        }
        button.transition = Selectable.Transition.ColorTint;
        ColorBlock colors = button.colors;
        colors.normalColor = primary ? Mint : Ink;
        colors.highlightedColor = primary ? Color.white : new Color(.12f, .37f, .40f);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = Rim;
        button.colors = colors;
        Backdrop(Create("Button accent", rect, new Vector2(.04f, .21f), new Vector2(.052f, .79f)),
            primary ? Ink : Rim);
        Label(rect, caption, new Vector2(.08f, .08f), new Vector2(.95f, .92f),
            primary ? Ink : Paper, true, TextAlignmentOptions.Center, primary ? 42 : 24);
    }

    private void BuildHud(GameManager game)
    {
        Transform hud = game.hudPanel.transform;
        Plate(hud, "Player stats", new Vector2(.025f, .83f), new Vector2(.255f, .959f)).SetAsFirstSibling();
        Style(game.pointsText, new Vector2(.047f, .894f), new Vector2(.24f, .949f), 35, Mint, false);
        Style(game.garbageText, new Vector2(.047f, .848f), new Vector2(.24f, .893f), 24, Paper, false);
        if (game.depositedText != null)
            Alert(game.depositedText, "Deposited", new Vector2(.025f, .77f), new Vector2(.255f, .818f), 21, false);

        if (game.messageText != null)
            game.messageText.margin = Vector4.zero;
        Alert(game.messageText, "Mission notification", new Vector2(.27f, .805f), new Vector2(.75f, .91f), 34);
        foreach (TMP_Text label in hud.GetComponentsInChildren<TMP_Text>(true))
        {
            string name = label.name.Trim();
            if (name == "boatPointsText")
            {
                boatScore = label;
                Alert(label, "Boat score", new Vector2(.025f, .095f), new Vector2(.255f, .15f), 24, false);
            }
            else if (name == "boatstatus")
                Alert(label, "Boat status", new Vector2(.025f, .025f), new Vector2(.31f, .09f), 22, false);
            else if (name == "BoatMessage")
                Alert(label, "Boat prompt", new Vector2(.285f, .16f), new Vector2(.715f, .22f), 26);
            else if (name == "BoatMessage2")
                Alert(label, "Interaction prompt", new Vector2(.285f, .085f), new Vector2(.715f, .15f), 26);
        }
    }

    private void BuildControlsButton(Transform menu)
    {
        RectTransform controlsRect = Create("Controls button", menu,
            new Vector2(.82f, .045f), new Vector2(.965f, .12f));
        controlsButtonRect = controlsRect;
        Backdrop(controlsRect, Ink);
        RectTransform accent = Create("Controls button accent", controlsRect,
            new Vector2(0f, 0f), new Vector2(.025f, 1f));
        Backdrop(accent, Rim);
        accent.GetComponent<Image>().raycastTarget = false;
        Button controlsButton = controlsRect.gameObject.AddComponent<Button>();
        controlsButton.targetGraphic = controlsRect.GetComponent<Image>();
        controlsButton.targetGraphic.raycastTarget = false;
        controlsButton.onClick.AddListener(() => controlsOpen = !controlsOpen);
        Label(controlsRect, "CONTROLS", new Vector2(.08f, .08f), new Vector2(.96f, .92f),
            Paper, true, TextAlignmentOptions.Center, 22);
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.oKey.wasPressedThisFrame)
        {
            objectivesOpen = !objectivesOpen;
            objectivesScroll = Vector2.zero;
        }

        if (startMenu == null || !startMenu.activeInHierarchy || Mouse.current == null ||
            !Mouse.current.leftButton.wasPressedThisFrame)
            return;

        Vector2 pointer = Mouse.current.position.ReadValue();
        foreach (Button button in menuButtons)
        {
            if (button == null || !button.gameObject.activeInHierarchy ||
                !RectTransformUtility.RectangleContainsScreenPoint((RectTransform)button.transform, pointer))
                continue;

            button.onClick.Invoke();
            return;
        }
    }

    private void OnGUI()
    {
        if (!objectivesOpen && !controlsOpen)
            return;

        float width = Mathf.Min(760f, Screen.width - 48f);
        float height = Mathf.Min(480f, Screen.height - 48f);
        Rect panel = new Rect((Screen.width - width) * .5f, (Screen.height - height) * .5f, width, height);
        GUI.color = new Color(.015f, .07f, .08f, .94f);
        GUI.DrawTexture(panel, Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Box(panel, GUIContent.none);

        GUIStyle heading = new GUIStyle(GUI.skin.label)
        {
            fontSize = 28,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        GUIStyle body = new GUIStyle(GUI.skin.label)
        {
            fontSize = 18,
            wordWrap = true,
            richText = true,
            alignment = TextAnchor.UpperLeft
        };
        heading.normal.textColor = new Color(.69f, .95f, .83f);
        body.normal.textColor = Color.white;
        if (objectivesOpen)
        {
            int level = GetObjectivesLevel();
            if (displayedObjectivesLevel != level)
            {
                displayedObjectivesLevel = level;
                objectivesScroll = Vector2.zero;
            }
            string[] objectives = level == 3 ? Level3Objectives : level == 2 ? Level2Objectives : Level1Objectives;
            GUI.Label(new Rect(panel.x + 28f, panel.y + 18f, panel.width - 56f, 42f), $"Level {level} Objectives", heading);
            string content = string.Empty;
            for (int i = 0; i < objectives.Length; i++)
                content += $"{i + 1}.  {objectives[i]}\n\n";
            Rect viewport = new Rect(panel.x + 42f, panel.y + 76f, panel.width - 84f, panel.height - 110f);
            float contentWidth = viewport.width - 18f;
            GUIContent objectiveText = new GUIContent(content.TrimEnd());
            float contentHeight = body.CalcHeight(objectiveText, contentWidth);
            Rect contentRect = new Rect(0f, 0f, contentWidth, contentHeight);
            objectivesScroll = GUI.BeginScrollView(viewport, objectivesScroll, contentRect);
            GUI.Label(contentRect, objectiveText, body);
            GUI.EndScrollView();
        }
        else
        {
            GUI.Label(new Rect(panel.x + 28f, panel.y + 18f, panel.width - 56f, 42f), "Game Controls", heading);
            GUI.Label(new Rect(panel.x + 42f, panel.y + 94f, panel.width - 84f, panel.height - 140f),
                "W, A, S, D  — Move\n\nO  — Display objectives\n\nE  — Pick up items and talk", body);
        }
        GUI.Label(new Rect(panel.x + 28f, panel.yMax - 30f, panel.width - 56f, 22f),
            controlsOpen && !objectivesOpen ? "Click CONTROLS to close" : "Press O to close", body);
    }

    private int GetObjectivesLevel()
    {
        // The shared Level1 scene can also host Level 2 and Level 3 gameplay.
        VillageConversation conversation = FindAnyObjectByType<VillageConversation>();
        if (gameObject.scene.name == "Level3" || conversation?.Level3OpeningCompleted == true)
            return 3;

#if UNITY_EDITOR
        int selectedLevel = LevelManager.EditorTestLevel;
        if (selectedLevel == 3)
            return 3;
#endif

        if (gameObject.scene.name == "Level2" || conversation?.RepairOpeningCompleted == true)
            return 2;

#if UNITY_EDITOR
        if (selectedLevel == 2)
            return 2;
#endif

        return 1;
    }

    private void Alert(TMP_Text text, string title, Vector2 min, Vector2 max, float fontSize, bool center = true)
    {
        if (text == null)
            return;
        RectTransform plate = Plate(text.transform.parent, title, min, max);
        plate.SetSiblingIndex(text.transform.GetSiblingIndex());
        Vector2 inset = new(.012f, .005f);
        Style(text, min + inset, max - inset, fontSize, Paper, center);
        plate.gameObject.SetActive(false);
        alerts.Add((text, plate.gameObject));
    }

    private void LateUpdate()
    {
        if (boatScore != null && boatScore.text.StartsWith("Points:", System.StringComparison.Ordinal))
            boatScore.text = "Boat points:" + boatScore.text.Substring(7);
        foreach (var alert in alerts)
        {
            if (alert.text == null || alert.backdrop == null)
                continue;
            bool visible = alert.text.isActiveAndEnabled && !string.IsNullOrWhiteSpace(alert.text.text);
            if (alert.text == boatScore)
                visible &= boatScore.text != "Boat points: 0";
            if (alert.backdrop.activeSelf != visible)
                alert.backdrop.SetActive(visible);
            if (alert.text == boatScore)
                boatScore.alpha = visible ? 1f : 0f;
        }
    }

    private RectTransform Plate(Transform parent, string title, Vector2 min, Vector2 max)
    {
        var rect = Create(title, parent, min, max);
        Backdrop(rect, Ink);
        Backdrop(Create("Teal edge", rect, new Vector2(0f, 0f), new Vector2(.015f, 1f)), Rim);
        return rect;
    }

    private TMP_Text Label(Transform parent, string content, Vector2 min, Vector2 max, Color color,
        bool heading, TextAlignmentOptions alignment, float fontSize)
    {
        var text = Create(content.Replace('\n', ' '), parent, min, max).gameObject.AddComponent<TextMeshProUGUI>();
        text.text = content;
        if (heading && displayFont != null)
            text.font = displayFont;
        Style(text, min, max, fontSize, color, true);
        text.alignment = alignment;
        return text;
    }

    private static void Style(TMP_Text text, Vector2 min, Vector2 max, float maxSize, Color color, bool center)
    {
        if (text == null)
            return;
        Place(text.rectTransform, min, max);
        text.fontStyle = FontStyles.Bold;
        text.enableAutoSizing = true;
        text.fontSizeMin = 9;
        text.fontSizeMax = maxSize;
        text.color = color;
        text.alignment = center ? TextAlignmentOptions.Center : TextAlignmentOptions.Left;
        text.raycastTarget = false;
    }

    private static RectTransform Create(string name, Transform parent, Vector2 min, Vector2 max)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        Place(rect, min, max);
        return rect;
    }

    private static void Place(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;
    }

    private static void Backdrop(RectTransform rect, Color color)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
    }

    private void OnDestroy()
    {
        if (video != null)
        {
            video.prepareCompleted -= OnVideoPrepared;
            video.frameReady -= OnVideoFrame;
            video.Stop();
            video.targetTexture = null;
        }
        if (target != null)
        {
            target.Release();
            Destroy(target);
        }
        if (shade != null)
            Destroy(shade);
        if (displayFont != null)
            Destroy(displayFont);
    }
}
