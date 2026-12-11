using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.InputSystem;
using UnityEngine.Playables;
using UnityEngine.UI;

public sealed class VillageConversation : MonoBehaviour
{
    public event System.Action Completed;

    private enum Speaker { VillageLeader, Player, PetCompanion }

    [System.Serializable]
    private struct Line
    {
        public Speaker speaker;
        [TextArea] public string subtitle;
        public AudioClip voice;
    }

    [SerializeField] private PlayerMovement player;
    [SerializeField] private GameObject leaderModel;
    [SerializeField] private GameObject petModel;
    [SerializeField] private AnimationClip idle;
    [SerializeField] private AnimationClip leaderTalking;
    [SerializeField] private AnimationClip playerTalking;
    [SerializeField] private TMP_FontAsset subtitleFont;
    [SerializeField] private Line[] lines;
    [SerializeField] private Line[] boatDiscoveryLines;
    [SerializeField] private Transform discoveryBoat;
    [SerializeField, Min(0f)] private float talkDistance = 8f;

    private Transform leader;
    private Animator leaderAnimator;
    private Animator playerAnimator;
    private Renderer petRenderer;
    private AudioSource voice;
    private GameObject subtitlePanel;
    private TextMeshProUGUI subtitles;
    private Camera dialogueCamera;
    private PlayableGraph leaderGraph;
    private PlayableGraph playerGraph;
    private AnimationPlayableOutput leaderOutput;
    private AnimationPlayableOutput playerOutput;
    private AnimationClipPlayable leaderIdle;
    private AnimationClipPlayable leaderSpeech;
    private AnimationClipPlayable playerIdle;
    private AnimationClipPlayable playerSpeech;
    private bool talking;

    private void Start()
    {
        if (player == null || leaderModel == null || idle == null || leaderTalking == null ||
            playerTalking == null || lines == null || lines.Length == 0)
        {
            Debug.LogError("Village conversation is missing a character, clip, or dialogue lines.", this);
            enabled = false;
            return;
        }

        playerAnimator = player.GetComponentInChildren<Animator>();
        leaderAnimator = leaderModel.GetComponentInChildren<Animator>();
        if (playerAnimator == null || leaderAnimator == null)
        {
            Debug.LogError("The village conversation requires two character animators.", this);
            enabled = false;
            return;
        }

        // Placed NPCs can sit under a container whose pivot is away from the character.
        leader = leaderAnimator.transform;
        leaderAnimator.applyRootMotion = false;
        leaderGraph = CreateAnimationGraph(leaderAnimator, leaderTalking,
            out leaderOutput, out leaderIdle, out leaderSpeech);
        leaderGraph.Play();

        if (petModel != null)
            petRenderer = petModel.GetComponentInChildren<Renderer>();

        voice = gameObject.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        MakeSubtitles();
    }

    private void Update()
    {
        if (talking)
            return;

        Vector3 offset = player.transform.position - leader.position;
        bool nearby = Time.timeScale > 0f && player.isActiveAndEnabled &&
            offset.sqrMagnitude <= talkDistance * talkDistance;
        subtitlePanel.SetActive(nearby);
        if (!nearby)
            return;

        subtitles.text = "Press E to talk to the Village Leader";
        if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            StartCoroutine(PlayConversation(lines, false));
    }

    public IEnumerator PlayBoatDiscovery(Transform boatPort)
    {
        if (!isActiveAndEnabled || talking || boatDiscoveryLines == null || boatDiscoveryLines.Length == 0)
            yield break;

        Face(player.transform, boatPort.position);
        yield return PlayConversation(boatDiscoveryLines, true);
    }

    private IEnumerator PlayConversation(Line[] dialogue, bool boatDiscovery)
    {
        talking = true;
        player.enabled = false;
        subtitlePanel.SetActive(true);
        if (!boatDiscovery)
        {
            Face(player.transform, leader.position);
            Face(leader, player.transform.position);
        }
        playerGraph = CreateAnimationGraph(playerAnimator, playerTalking,
            out playerOutput, out playerIdle, out playerSpeech);
        playerGraph.Play();

        for (int index = 0; index < dialogue.Length; index++)
        {
            Line line = dialogue[index];
            AnimateSpeaker(line.speaker);
            if (boatDiscovery)
                SetUpDiscoveryCamera(line.speaker, index == 2);
            else
                SetUpCamera(line.speaker);
            string name = line.speaker == Speaker.VillageLeader ? "Village Leader" :
                line.speaker == Speaker.PetCompanion ? "Pet Companion" : "Player";
            subtitles.text = $"<b>{name}</b>\n{line.subtitle}";

            if (line.voice != null)
            {
                voice.clip = line.voice;
                voice.Play();
                yield return null;
                yield return new WaitWhile(() => voice.isPlaying);
            }
            else
            {
                yield return new WaitForSecondsRealtime(3f);
            }
        }

        EndConversation();
        if (!boatDiscovery)
            Completed?.Invoke();
    }

    private PlayableGraph CreateAnimationGraph(Animator animator, AnimationClip speech,
        out AnimationPlayableOutput output, out AnimationClipPlayable rest, out AnimationClipPlayable talk)
    {
        PlayableGraph graph = PlayableGraph.Create("Village Conversation");
        output = AnimationPlayableOutput.Create(graph, "Character", animator);
        rest = AnimationClipPlayable.Create(graph, idle);
        talk = AnimationClipPlayable.Create(graph, speech);
        output.SetSourcePlayable(rest);
        return graph;
    }

    private void AnimateSpeaker(Speaker speaker)
    {
        if (speaker == Speaker.VillageLeader)
            leaderSpeech.SetTime(0);
        if (speaker == Speaker.Player)
            playerSpeech.SetTime(0);
        leaderOutput.SetSourcePlayable(speaker == Speaker.VillageLeader ? leaderSpeech : leaderIdle);
        playerOutput.SetSourcePlayable(speaker == Speaker.Player ? playerSpeech : playerIdle);
    }

    private void EndConversation()
    {
        if (!talking)
            return;

        talking = false;
        voice.Stop();
        if (playerGraph.IsValid())
            playerGraph.Destroy();
        if (leaderGraph.IsValid())
            leaderOutput.SetSourcePlayable(leaderIdle);
        if (dialogueCamera != null)
            dialogueCamera.enabled = false;
        player.enabled = true;
        subtitlePanel.SetActive(false);
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        EndConversation();
        if (subtitlePanel != null)
            subtitlePanel.SetActive(false);
    }

    private void OnDestroy()
    {
        if (leaderGraph.IsValid())
            leaderGraph.Destroy();
    }

    private Camera PrepareCamera()
    {
        Camera mainCamera = Camera.main;
        if (mainCamera == null)
            return null;

        if (dialogueCamera == null)
        {
            dialogueCamera = new GameObject("Village Dialogue Camera").AddComponent<Camera>();
            dialogueCamera.transform.SetParent(transform, false);
        }
        dialogueCamera.CopyFrom(mainCamera);
        dialogueCamera.depth = mainCamera.depth + 1f;
        dialogueCamera.fieldOfView = 42f;
        return mainCamera;
    }

    private void SetUpCamera(Speaker speaker)
    {
        Camera mainCamera = PrepareCamera();
        if (mainCamera == null)
            return;

        Vector3 leaderHead = leaderAnimator.GetBoneTransform(HumanBodyBones.Head).position;
        Vector3 playerHead = playerAnimator.GetBoneTransform(HumanBodyBones.Head).position;
        Vector3 focus = (leaderHead + playerHead) * 0.5f - Vector3.up * 1.4f;
        Vector3 side = Vector3.Cross(Vector3.up, leader.forward);
        if (Vector3.Dot(mainCamera.transform.position - focus, side) < 0f)
            side = -side;
        float distance = Mathf.Max(9f, Vector3.Distance(leader.position, player.transform.position) * 1.6f);
        if (speaker == Speaker.PetCompanion && petRenderer != null)
        {
            Bounds petBounds = petRenderer.bounds;
            focus = petBounds.center;
            distance = Mathf.Max(4f, petBounds.size.magnitude * 2f);
        }
        dialogueCamera.transform.position = focus + side * distance + Vector3.up * 1.6f;
        dialogueCamera.transform.LookAt(focus);
        dialogueCamera.enabled = true;
    }

    private void SetUpDiscoveryCamera(Speaker speaker, bool revealBoat)
    {
        Camera mainCamera = PrepareCamera();
        if (mainCamera == null)
            return;

        Vector3 focus = playerAnimator.GetBoneTransform(HumanBodyBones.Head).position - Vector3.up * 0.9f;
        float distance = 8f;
        float elevation = 1.4f;
        if (revealBoat && discoveryBoat != null && discoveryBoat.TryGetComponent(out Renderer hull))
        {
            focus = hull.bounds.center;
            distance = Mathf.Max(18f, hull.bounds.size.magnitude * 1.35f);
            elevation = 7f;
        }
        else if (speaker == Speaker.PetCompanion && petRenderer != null)
        {
            focus = petRenderer.bounds.center;
            distance = Mathf.Max(4f, petRenderer.bounds.size.magnitude * 2f);
        }

        Vector3 view = mainCamera.transform.position - player.transform.position;
        view.y = 0f;
        if (view.sqrMagnitude < 0.01f)
            view = -player.transform.forward;
        dialogueCamera.transform.position = focus + view.normalized * distance + Vector3.up * elevation;
        dialogueCamera.transform.LookAt(focus);
        dialogueCamera.enabled = true;
    }

    private static void Face(Transform character, Vector3 target)
    {
        Vector3 direction = target - character.position;
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.01f)
            character.rotation = Quaternion.LookRotation(direction);
    }

    private void MakeSubtitles()
    {
        var screen = new GameObject("Village Dialogue Subtitles", typeof(Canvas), typeof(CanvasScaler));
        screen.transform.SetParent(transform, false);
        Canvas canvas = screen.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30;

        CanvasScaler scaler = screen.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.matchWidthOrHeight = 0.5f;

        subtitlePanel = new GameObject("Subtitle Panel", typeof(RectTransform), typeof(Image));
        RectTransform panel = subtitlePanel.GetComponent<RectTransform>();
        panel.SetParent(screen.transform, false);
        panel.anchorMin = new Vector2(0.12f, 0.045f);
        panel.anchorMax = new Vector2(0.88f, 0.045f);
        panel.pivot = new Vector2(0.5f, 0f);
        panel.sizeDelta = new Vector2(0f, 132f);
        Image background = subtitlePanel.GetComponent<Image>();
        background.color = new Color(0.025f, 0.04f, 0.05f, 0.9f);
        background.raycastTarget = false;

        subtitles = new GameObject("Subtitle", typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        RectTransform text = subtitles.rectTransform;
        text.SetParent(panel, false);
        text.anchorMin = Vector2.zero;
        text.anchorMax = Vector2.one;
        text.offsetMin = new Vector2(20f, 8f);
        text.offsetMax = new Vector2(-20f, -8f);
        subtitles.font = subtitleFont;
        subtitles.fontSize = 30f;
        subtitles.enableAutoSizing = true;
        subtitles.fontSizeMin = 20f;
        subtitles.fontSizeMax = 30f;
        subtitles.alignment = TextAlignmentOptions.Center;
        subtitles.raycastTarget = false;
        subtitlePanel.SetActive(false);
    }
}
