using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.InputSystem;
using UnityEngine.Playables;
using UnityEngine.UI;

public sealed class VillageConversation : MonoBehaviour
{
    public const string Level1EndingCompleteKey = "Level1EndingComplete";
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
    [SerializeField] private Line[] recyclingDebriefLines;
    [SerializeField] private Line[] repairOpeningLines;
    [SerializeField] private Line[] loadBlueLines;
    [SerializeField] private GameObject clearingGrass;
    [SerializeField] private GameObject clearingFlowers;
    [SerializeField] private Material clearingGrassColor;
    [SerializeField] private Material clearingFlowerColor;
    [SerializeField] private Material clearingFlowerAccent;
    [SerializeField] private Line[] purificationEndingLines;
    [SerializeField] private Line[] level3OpeningLines;
    private Line[] level3EndingLines;
    private const string GameCompletedKey = "RiverGuardiansCompleted";
    private bool level3EndingStarted;
    internal PlayerMovement MissionPlayer => player;
    internal bool IsPlayingLevel3Ending { get; private set; }
    [SerializeField] private AnimationClip level3ExitWalk;
    [SerializeField] private Transform waterTestingStation;
    [SerializeField] private Transform level3WaterSurface;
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
    private GameObject loadBlueLighting;
    private System.Action restoreLoadBluePose;
    private bool recyclingDebriefPending;
    private bool recyclingDebriefPlayed;
    private bool repairOpeningPending;
    private bool purificationEndingPending;
    private bool purificationEndingPlayed;
    private System.Action restoreLevel3Pose;

    public void QueuePurificationEnding()
    {
        if (!purificationEndingPlayed)
            purificationEndingPending = true;
    }
    public bool RepairOpeningCompleted { get; private set; }
    public bool Level3OpeningCompleted { get; private set; }
    internal Transform Level3River => level3WaterSurface;
    public float Level3RiverSurface => level3WaterSurface != null
        ? level3WaterSurface.position.y
        : FindAnyObjectByType<WaterZone>()?.SurfaceY ?? 0f;

    public void QueueRepairOpening()
    {
        if (!RepairOpeningCompleted)
            repairOpeningPending = true;
    }

    public IEnumerator PlayLoadBlue(GameObject loadBlue)
    {
        if (talking || loadBlue == null || loadBlueLines == null || loadBlueLines.Length == 0)
            yield break;

        talking = true;
        player.enabled = false;
        subtitlePanel.SetActive(true);
        Face(player.transform, loadBlue.transform.position);
        playerGraph = CreateAnimationGraph(playerAnimator, playerTalking,
            out playerOutput, out playerIdle, out playerSpeech);
        playerGraph.Play();

        Transform jaw = null;
        Transform neck = null;
        Transform loadBlueHead = null;
        foreach (Transform bone in loadBlue.GetComponentsInChildren<Transform>())
        {
            if (bone.name == "B_Jaw") jaw = bone;
            if (bone.name == "Bip001-Neck") neck = bone;
            if (bone.name == "Bip001-Head") loadBlueHead = bone;
        }
        Quaternion jawRest = jaw != null ? jaw.localRotation : Quaternion.identity;
        Quaternion neckRest = neck != null ? neck.localRotation : Quaternion.identity;
        restoreLoadBluePose = () =>
        {
            if (jaw != null) jaw.localRotation = jawRest;
            if (neck != null) neck.localRotation = neckRest;
        };
        Camera main = PrepareCamera();
        Vector3 front = loadBlue.transform.forward;
        front.y = 0f;
        front = front.sqrMagnitude > 0.01f ? front.normalized : -player.transform.forward;
        Vector3 side = Vector3.Cross(Vector3.up, front);
        if (main != null)
        {
            Vector3 focus = loadBlueHead != null ? loadBlueHead.position : loadBlue.transform.position + Vector3.up * 3f;
            AddClearingLights(focus, side);
        }

        foreach (Line line in loadBlueLines)
        {
            bool playerSpeaking = line.speaker == Speaker.Player;
            if (main != null)
                FrameLoadBlue(loadBlue.transform, loadBlueHead, front, side, playerSpeaking);
            string speaker = playerSpeaking ? "Player" : "Load Blue";
            subtitles.text = $"<b>{speaker}</b>\n{line.subtitle}";
            restoreLoadBluePose();
            AnimateSpeaker(playerSpeaking ? Speaker.Player : Speaker.PetCompanion);
            float duration = 4f;
            if (line.voice != null)
            {
                voice.clip = line.voice;
                voice.Play();
                duration = line.voice.length;
            }
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
            {
                if (!playerSpeaking)
                {
                    float syllable = Mathf.Abs(Mathf.Sin(elapsed * 16f) * Mathf.Sin(elapsed * 7f));
                    if (jaw != null) jaw.localRotation = jawRest * Quaternion.Euler(syllable * 9f, 0f, 0f);
                    if (neck != null) neck.localRotation = neckRest *
                        Quaternion.Euler(Mathf.Sin(elapsed * 2.5f) * 3f, Mathf.Sin(elapsed * 1.4f) * 4f, 0f);
                }
                yield return null;
            }
        }

        loadBlue.SetActive(false);
        EndConversation();
    }

    private void FrameLoadBlue(Transform actor, Transform head, Vector3 front, Vector3 side, bool playerSpeaking)
    {
        Vector3 face = head != null ? head.position : actor.position + Vector3.up * 3f;
        Vector3 playerFace = playerAnimator.GetBoneTransform(HumanBodyBones.Head)?.position
            ?? player.transform.position + Vector3.up * 2f;
        float height = Mathf.Max(1.5f, face.y - actor.position.y);
        Vector3 focus = playerSpeaking
            ? Vector3.Lerp(face, playerFace, 0.45f) - Vector3.up * height * 0.12f
            : face - Vector3.up * height * 0.12f;
        float distance = playerSpeaking ? Mathf.Max(height * 2.25f, Vector3.Distance(face, playerFace) * 1.7f)
            : height * 1.45f;
        Vector3 first = focus + (front * 0.9f + side * 0.44f) * distance + Vector3.up * height * 0.12f;
        Vector3 second = focus + (front * 0.9f - side * 0.44f) * distance + Vector3.up * height * 0.12f;
        Vector3 position = HasClearLoadBlueShot(actor, face, first) ? first : second;
        dialogueCamera.fieldOfView = playerSpeaking ? 44f : 37f;
        dialogueCamera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(focus - position));
        dialogueCamera.enabled = true;
    }

    private bool HasClearLoadBlueShot(Transform actor, Vector3 face, Vector3 cameraPosition)
    {
        Vector3 ray = face - cameraPosition;
        foreach (RaycastHit hit in Physics.RaycastAll(cameraPosition, ray.normalized,
            ray.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (!hit.transform.IsChildOf(actor) && !hit.transform.IsChildOf(player.transform))
                return false;
        }
        return true;
    }

    private void AddClearingLights(Vector3 focus, Vector3 side)
    {
        loadBlueLighting = new GameObject("Load Blue cutscene lighting");
        loadBlueLighting.transform.SetParent(transform, false);
        AddClearingLight(focus + side * 7f + Vector3.up * 4f, new Color(0.68f, 0.63f, 1f), 2.5f);
        AddClearingLight(focus - side * 6f + Vector3.up * 5f, new Color(0.30f, 0.86f, 0.86f), 2f);
        AddClearingLight(focus + Vector3.up * 9f, new Color(1f, 0.72f, 0.45f), 1.8f);
    }

    private void AddClearingLight(Vector3 position, Color color, float intensity)
    {
        var light = new GameObject("Clearing light").AddComponent<Light>();
        light.transform.SetParent(loadBlueLighting.transform, false);
        light.transform.position = position;
        light.type = LightType.Point;
        light.color = color;
        light.range = 25f;
        light.intensity = intensity;
    }

    private void DressOakClearing()
    {
        GameObject oak = GameObject.Find("oaktree");
        if (oak == null || clearingGrass == null || clearingFlowers == null)
            return;

        var clearing = new GameObject("Oak clearing flowers and grass").transform;
        clearing.SetParent(oak.transform, true);
        var random = new System.Random(421);
        Terrain[] terrains = Terrain.activeTerrains;
        GameObject loadBlue = GameObject.Find("god");
        Vector3 oakPosition = oak.transform.position;
        Vector3 speakerPosition = loadBlue != null ? loadBlue.transform.position : oakPosition;
        float clearingHeight = speakerPosition.y;
        speakerPosition.y = 0f;
        for (int patch = 0; patch < 48; patch++)
        {
            float angle = (float)random.NextDouble() * Mathf.PI * 2f;
            float radius = Mathf.Lerp(6f, 18f, (float)random.NextDouble());
            Vector3 center = oakPosition + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
            for (int i = 0; i < 7; i++)
            {
                Vector3 spot = center + new Vector3(
                    Mathf.Lerp(-1.6f, 1.6f, (float)random.NextDouble()), 0f,
                    Mathf.Lerp(-1.6f, 1.6f, (float)random.NextDouble()));
                if ((new Vector3(spot.x, 0f, spot.z) - speakerPosition).sqrMagnitude < 16f)
                    continue;
                foreach (Terrain terrain in terrains)
                {
                    Vector3 offset = spot - terrain.transform.position;
                    Vector3 size = terrain.terrainData.size;
                    if (offset.x < 0f || offset.z < 0f || offset.x > size.x || offset.z > size.z ||
                        terrain.terrainData.GetSteepness(offset.x / size.x, offset.z / size.z) > 30f)
                        continue;

                    spot.y = terrain.SampleHeight(spot) + terrain.transform.position.y;
                    if (spot.y < clearingHeight - 3f ||
                        !Physics.Raycast(spot + Vector3.up * 3f, Vector3.down, out RaycastHit ground,
                            3.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
                        ground.collider.GetComponent<TerrainCollider>() == null)
                        continue;

                    bool flower = i < 4;
                    GameObject plant = Instantiate(flower ? clearingFlowers : clearingGrass,
                        spot, Quaternion.Euler(0f, random.Next(360), 0f), clearing);
                    plant.transform.localScale *= Mathf.Lerp(0.75f, 1.35f, (float)random.NextDouble());
                    Material color = flower ? (patch % 2 == 0 ? clearingFlowerColor : clearingFlowerAccent) : clearingGrassColor;
                    if (color != null)
                        foreach (Renderer renderer in plant.GetComponentsInChildren<Renderer>())
                            renderer.sharedMaterial = color;
                    foreach (Collider collider in plant.GetComponentsInChildren<Collider>())
                        collider.enabled = false;
                    break;
                }
            }
        }
    }

    public void QueueRecyclingDebrief()
    {
        if (!recyclingDebriefPlayed)
            recyclingDebriefPending = true;
    }

    private Renderer riverRenderer;
    private RiverPollution riverPollution;
    private MaterialPropertyBlock originalRiverProperties;

    private void ApplyPollutedRiver()
    {
        if (level3WaterSurface == null ||
            !level3WaterSurface.TryGetComponent(out riverRenderer) ||
            riverRenderer.sharedMaterial == null || !riverRenderer.sharedMaterial.HasProperty("_Deep_Color"))
            return;

        originalRiverProperties = new MaterialPropertyBlock();
        riverRenderer.GetPropertyBlock(originalRiverProperties);
        var mud = new MaterialPropertyBlock();
        riverRenderer.GetPropertyBlock(mud);
        mud.SetColor("_Deep_Color", new Color(0.11f, 0.065f, 0.029f));
        mud.SetColor("_Water_Color", new Color(0.21f, 0.135f, 0.063f));
        mud.SetColor("_Water_Transmission", new Color(0.48f, 0.31f, 0.15f));
        mud.SetColor("_Foam_Color", new Color(0.46f, 0.36f, 0.22f));
        mud.SetFloat("_Water_Opacity", 0.93f);
        mud.SetFloat("_Depth_Density", 1.35f);
        mud.SetFloat("_Caustics_Strength", 0f);
        mud.SetFloat("_Contact_Intensity", 0.36f);
        mud.SetFloat("_Coastal_Intensity", 0.15f);
        riverRenderer.SetPropertyBlock(mud);
    }

    private void RestoreNormalRiver()
    {
        if (riverRenderer != null && originalRiverProperties != null)
            riverRenderer.SetPropertyBlock(originalRiverProperties);
        originalRiverProperties = null;
    }

    private Pose playerSpawn;

    private void Awake()
    {
        if (player != null)
            playerSpawn = new Pose(player.transform.position, player.transform.rotation);
    }

    private void Start()
    {
        ApplyPollutedRiver();
        if (player != null && level3WaterSurface != null)
            player.gameObject.AddComponent<RiverFlowAudio>().Configure(player, level3WaterSurface);
        riverPollution = RiverPollution.Spawn(level3WaterSurface);
        ForestWildlife.Spawn(level3WaterSurface, player != null ? player.transform : null);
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
        DressOakClearing();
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

        if (recyclingDebriefPending && recyclingDebriefLines != null && recyclingDebriefLines.Length > 0)
        {
            recyclingDebriefPending = false;
            recyclingDebriefPlayed = true;
            StartCoroutine(PlayConversation(recyclingDebriefLines, false, notifyOpening: false, levelEnding: true));
            return;
        }

        if (repairOpeningPending && repairOpeningLines != null && repairOpeningLines.Length > 0)
        {
            repairOpeningPending = false;
            StartCoroutine(PlayConversation(repairOpeningLines, false, notifyOpening: false, repairOpening: true));
            return;
        }

        if (purificationEndingPending && purificationEndingLines != null && purificationEndingLines.Length > 0)
        {
            purificationEndingPending = false;
            purificationEndingPlayed = true;
            StartCoroutine(PlayConversation(purificationEndingLines, false, notifyOpening: false,
                purificationEnding: true));
            return;
        }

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

#if UNITY_EDITOR
    public void StartEditorLevelIntro(int level)
    {
        if (level == 2)
            StartCoroutine(PlayConversation(repairOpeningLines, false, notifyOpening: false, repairOpening: true));
        else
            StartCoroutine(PlayConversation(System.Array.Empty<Line>(), false, notifyOpening: false,
                level3Opening: true));
    }

#endif

    private IEnumerator PlayConversation(Line[] dialogue, bool boatDiscovery,
        bool notifyOpening = true, bool levelEnding = false, bool repairOpening = false,
        bool purificationEnding = false, bool level3Opening = false)
    {
        // A second intro would overwrite playerGraph, leaving the first graph
        // driving the Animator after gameplay resumes.
        if ((repairOpening || level3Opening) && talking)
            yield break;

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

        if (repairOpening || purificationEnding)
            yield return ShowRepairCenter();

        if (levelEnding)
        {
            AutomaticBoatCollector boat = FindAnyObjectByType<AutomaticBoatCollector>();
            if (boat != null && boat.DisposalPoint != null && PrepareCamera() != null)
            {
                Transform dock = boat.DisposalPoint;
                dialogueCamera.transform.position = dock.position - dock.forward * 23f + Vector3.up * 13f;
                dialogueCamera.transform.LookAt(dock.position);
                dialogueCamera.enabled = true;
                subtitles.text = string.Empty;
                yield return new WaitForSecondsRealtime(2f);
            }
        }

        for (int index = 0; index < dialogue.Length; index++)
        {
            Line line = dialogue[index];
            AnimateSpeaker(line.speaker);
            if (boatDiscovery)
                SetUpDiscoveryCamera(line.speaker, index == 2);
            else
                SetUpCamera(line.speaker);
            yield return PlayLine(line, repairOpening);
        }

        if (levelEnding)
            yield return ShowLevelEnding();

        if (purificationEnding)
            yield return ShowPurificationEnding();

        if ((purificationEnding || level3Opening) && level3OpeningLines != null && level3OpeningLines.Length > 0)
            yield return PlayLevel3Opening();

        if (repairOpening)
        {
            subtitles.text = "<b>LEVEL 2 – REPAIR THE WATER PURIFICATION CENTER</b>";
            yield return new WaitForSecondsRealtime(3f);
            RepairOpeningCompleted = true;
        }

        EndConversation();
        if (repairOpening)
        {
            FindAnyObjectByType<WaterPurificationCenterInteraction>()?.RespawnAfterRepairOpening(playerSpawn);
            GameManager.Instance?.ShowMessage("Collect items to repair the purification center.");
        }
        if (!boatDiscovery && notifyOpening)
            Completed?.Invoke();
    }

    private IEnumerator PlayLine(Line line, bool extendedReadingTime)
    {
        string name = line.speaker == Speaker.VillageLeader ? "Village Leader" :
            line.speaker == Speaker.PetCompanion ? "Pet Companion" : "Player";
        subtitles.text = string.IsNullOrWhiteSpace(line.subtitle)
            ? $"<b>{name}</b>"
            : $"<b>{name}</b>\n{line.subtitle}";

        if (line.voice != null)
        {
            voice.clip = line.voice;
            voice.Play();
            yield return null;
            yield return new WaitWhile(() => voice.isPlaying);
        }
        else
        {
            float duration = extendedReadingTime ? Mathf.Max(3f, line.subtitle.Length / 18f) : 3f;
            yield return new WaitForSecondsRealtime(duration);
        }
    }

    private IEnumerator ShowPurificationEnding()
    {
        subtitles.text = "<b>LEVEL 2 COMPLETED</b>\n<b>LEVEL 3 UNLOCKED</b>";
        var boat = FindAnyObjectByType<AutomaticBoatCollector>();
        Transform dock = boat != null ? boat.DisposalPoint : null;
        if (dialogueCamera == null || dock == null)
        {
            yield return new WaitForSecondsRealtime(3f);
        }
        else
        {
            Vector3 start = dialogueCamera.transform.position;
            Quaternion rotation = dialogueCamera.transform.rotation;
            Vector3 end = dock.position - dock.forward * 25f + Vector3.up * 15f;
            Quaternion endRotation = Quaternion.LookRotation(dock.position - end);
            for (float elapsed = 0f; elapsed < 3f; elapsed += Time.unscaledDeltaTime)
            {
                float progress = Mathf.SmoothStep(0f, 1f, elapsed / 3f);
                dialogueCamera.transform.SetPositionAndRotation(Vector3.Lerp(start, end, progress),
                    Quaternion.Slerp(rotation, endRotation, progress));
                yield return null;
            }
        }
        PlayerPrefs.SetInt("Level3Unlocked", 1);
        PlayerPrefs.Save();
    }

    internal void ReturnPlayerToLevel3Bank()
    {
        Transform safePoint = player.GetComponent<CannotSwim>()?.safePoint;
        Vector3 origin = safePoint != null ? safePoint.position : leader.position;
        CharacterController controller = player.GetComponent<CharacterController>();
        if (controller != null)
        {
            float feetOffset = player.transform.position.y - controller.bounds.min.y;
            if (Physics.Raycast(origin + Vector3.up * 12f, Vector3.down, out RaycastHit floor,
                    24f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                origin.y = floor.point.y + feetOffset + 0.12f;
        }
        MoveLevel3Player(origin);
    }

    private void MoveLevel3Player(Vector3 position)
    {
        CharacterController controller = player.GetComponent<CharacterController>();
        if (controller != null)
        {
            bool wasEnabled = controller.enabled;
            controller.enabled = false;
            player.transform.position = position;
            controller.enabled = wasEnabled;
        }
        else
            player.transform.position = position;
        player.ResetMotionForTeleport();
    }

    internal bool TryPlayLevel3Ending()
    {
        if (!Level3OpeningCompleted || level3EndingStarted || talking || subtitlePanel == null ||
            PrepareCamera() == null)
            return false;

        level3EndingLines = BuildLevel3EndingLines();
        level3EndingStarted = true;
        IsPlayingLevel3Ending = true;
        StartCoroutine(PlayLevel3Ending());
        return true;
    }

    private static Line[] BuildLevel3EndingLines()
    {
        Line EndingLine(Speaker speaker, string subtitle, int clip) =>
            new Line { speaker = speaker, subtitle = subtitle,
                voice = Resources.Load<AudioClip>($"Level3Ending/{clip}") };

        return new[]
        {
            EndingLine(Speaker.Player, "We finally did it! The water quality has improved!", 47),
            EndingLine(Speaker.PetCompanion, "Look at the river! It's cleaner than ever!", 48),
            EndingLine(Speaker.Player, "Our Trash Collector Boat helped us collect so much waste.", 49),
            EndingLine(Speaker.PetCompanion, "Yes! We cleaned the river together!", 50),
            EndingLine(Speaker.VillageLeader, "You have given our village a new beginning. We can finally enjoy clean water again.", 51),
            EndingLine(Speaker.Player, "We all worked together to make this happen.", 52),
            EndingLine(Speaker.PetCompanion, "The river is alive again!", 53),
            EndingLine(Speaker.Player, "We must always protect it. A clean river needs everyone's help.", 54),
            EndingLine(Speaker.VillageLeader, "Today, we celebrate the return of our beautiful river. Thank you for becoming a true River Guardian!", 55),
            EndingLine(Speaker.Player, "This is only the beginning. We must protect our rivers for the future.", 56)
        };
    }

    private IEnumerator PlayLevel3Ending()
    {
        talking = true;
        player.enabled = false;
        GameManager.Instance?.ShowMessage("Water pumping started. Supplying clean water to the village.", 2.5f);
        yield return new WaitForSecondsRealtime(2.5f);
        dialogueCamera.depth = Mathf.Max(dialogueCamera.depth, 30f);
        dialogueCamera.enabled = true;
        subtitlePanel.SetActive(true);
        playerGraph = CreateAnimationGraph(playerAnimator, playerTalking,
            out playerOutput, out playerIdle, out playerSpeech);
        playerGraph.Play();

        Vector3 oldPosition = player.transform.position;
        Quaternion oldRotation = player.transform.rotation;
        restoreLevel3Pose = () =>
        {
            MoveLevel3Player(oldPosition);
            player.transform.rotation = oldRotation;
        };

        Transform bank = player.GetComponent<CannotSwim>()?.safePoint;
        Vector3 station = waterTestingStation != null ? waterTestingStation.position :
            bank != null ? bank.position : leader.position + leader.right * 3f;
        MoveLevel3Player(station);
        Vector3 water = level3WaterSurface != null ? level3WaterSurface.position : station;
        Vector3 towardWater = Vector3.ProjectOnPlane(water - station, Vector3.up).normalized;
        if (towardWater == Vector3.zero)
            towardWater = Vector3.forward;
        Face(player.transform, station + towardWater);
        var boat = FindAnyObjectByType<AutomaticBoatCollector>();
        Vector3 dock = boat != null && boat.DisposalPoint != null ? boat.DisposalPoint.position : station;
        Vector3 riverbank = Vector3.Lerp(station, dock, .38f);
        Vector3[] views = { station, dock, leader.position, riverbank, station };
        string[] titles = { "WATER QUALITY: SAFE", "TRASH COLLECTOR BOAT",
            "VILLAGE WATER SUPPLY", "NATURE RETURNS", "FINAL CELEBRATION" };

        if (boat != null && boat.boatTransform != null && boat.unloadingPoint != null)
        {
            Vector3 boatPosition = boat.boatTransform.position;
            Vector3 docked = boat.unloadingPoint.position;
            docked.y = boatPosition.y;
            boat.boatTransform.position = docked;
            System.Action restorePlayer = restoreLevel3Pose;
            restoreLevel3Pose = () =>
            {
                restorePlayer();
                if (boat != null && boat.boatTransform != null)
                    boat.boatTransform.position = boatPosition;
            };
        }

        for (int shot = 0; shot < views.Length; shot++)
        {
            if (shot == 2 || shot == 4)
            {
                MoveLevel3Player(leader.position + leader.right * 2.5f);
                Face(player.transform, leader.position);
            }
            subtitles.text = $"<b>{titles[shot]}</b>";
            Vector3 focus = views[shot] + Vector3.up * 1.4f;
            float distance = shot == 0 ? 12f : shot == 2 ? 16f : 24f;
            yield return MoveEndingCamera(focus, towardWater, distance, shot == 0 ? 5f : 13f, 2.6f);
            for (int line = shot * 2; line < shot * 2 + 2; line++)
            {
                Line entry = level3EndingLines[line];
                AnimateSpeaker(entry.speaker);
                yield return PlayLine(entry, true);
            }
        }

        subtitles.text = "<b>RIVER GUARDIANS – RESTORE THE BLUE</b>\n" +
            "Every action matters. Every river deserves protection.\n<b>GAME COMPLETED</b>";
        PlayerPrefs.SetInt(GameCompletedKey, 1);
        PlayerPrefs.Save();
        yield return MoveEndingCamera(Vector3.Lerp(station, dock, .5f) + Vector3.up * 3f,
            towardWater, 95f, 65f, 7f);
        EndConversation();
        GameManager.Instance?.ShowMessage("GAME COMPLETED", 6f);
    }

    private IEnumerator MoveEndingCamera(Vector3 focus, Vector3 forward, float distance, float height, float seconds)
    {
        Vector3 side = Vector3.Cross(Vector3.up, forward);
        Vector3 end = focus - forward * distance + side * (distance * .28f) + Vector3.up * height;
        Vector3 start = dialogueCamera.transform.position;
        if (height < 20f)
            start = end + side * 5f + Vector3.up * 3f;
        for (float elapsed = 0f; elapsed < seconds; elapsed += Time.unscaledDeltaTime)
        {
            dialogueCamera.transform.position = Vector3.Lerp(start, end, Mathf.SmoothStep(0f, 1f, elapsed / seconds));
            dialogueCamera.transform.LookAt(focus);
            yield return null;
        }
    }

    private IEnumerator PlayLevel3Opening()
    {
        RestoreNormalRiver();
        if (riverPollution != null)
            riverPollution.gameObject.SetActive(false);
        RiverPollution.ClearSceneTrash(gameObject.scene);
        RiverWildlife.Spawn(level3WaterSurface);
        subtitlePanel.SetActive(false);
        if (PrepareCamera() != null)
        {
            dialogueCamera.enabled = true;
            yield return ShowPlayerLeavingRepairCenter();
            yield return ShowLevel3River(false);
        }

        Transform stagedPet = null;
        if (petRenderer != null && petModel.activeInHierarchy)
        {
            Transform pet = petRenderer.transform;
            while (pet != petModel.transform && pet.parent != petModel.transform)
                pet = pet.parent;
            stagedPet = pet;
            Vector3 position = pet.position;
            Quaternion rotation = pet.rotation;
            restoreLevel3Pose = () => pet.SetPositionAndRotation(position, rotation);
            Bounds bounds = GetLevel3PetBounds();
            Vector3 groundOffset = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z) - position;
            Vector3 spot = Vector3.Lerp(player.transform.position, leader.position, 0.35f)
                + player.transform.right * 1.5f;
            spot.y = playerAnimator.GetBoneTransform(HumanBodyBones.LeftFoot).position.y;
            if (Physics.Raycast(spot + Vector3.up * 2f, Vector3.down, out RaycastHit ground,
                    3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                spot.y = ground.point.y;
            pet.position = spot - groundOffset + Vector3.up * 0.05f;
        }

        subtitlePanel.SetActive(true);
        foreach (Line line in level3OpeningLines)
        {
            AnimateSpeaker(line.speaker);
            SetUpCamera(line.speaker);
            if (line.speaker == Speaker.PetCompanion && stagedPet != null && dialogueCamera != null)
            {
                Bounds bounds = GetLevel3PetBounds();
                Vector3 angle = (stagedPet.forward + stagedPet.right * 0.35f).normalized;
                dialogueCamera.transform.position = bounds.center +
                    angle * Mathf.Max(1f, bounds.size.magnitude * 1.85f) + Vector3.up * bounds.size.magnitude * 0.75f;
                dialogueCamera.transform.LookAt(bounds.center - Vector3.up * bounds.size.y * 0.2f);
            }
            yield return PlayLine(line, true);
        }

        subtitles.text = "<b>LEVEL 3 – PURIFY WATER AND RESTORE NATURE</b>";
        yield return ShowLevel3River(true);
        Level3OpeningCompleted = true;
        player.EnableRiverDiving(Level3RiverSurface, level3WaterSurface);
    }

    private Bounds GetLevel3PetBounds()
    {
        Bounds bounds = petRenderer.bounds;
        foreach (Renderer part in petModel.GetComponentsInChildren<Renderer>())
        {
            if (part.enabled)
                bounds.Encapsulate(part.bounds);
        }
        return bounds;
    }

    private IEnumerator ShowPlayerLeavingRepairCenter()
    {
        var center = FindAnyObjectByType<WaterPurificationCenterInteraction>();
        Transform floor = center != null ? center.transform.parent?.Find("pur_Plane") : null;
        GameObject door = GameObject.Find("Large Broken Pipe 3D Model");
        if (floor == null || door == null)
            yield break;

        Transform actor = player.transform;
        Vector3 position = actor.position;
        Quaternion rotation = actor.rotation;
        Vector3 direction = Vector3.ProjectOnPlane(door.transform.position - floor.position, Vector3.up).normalized;
        if (direction == Vector3.zero)
            yield break;

        CharacterController controller = player.GetComponent<CharacterController>();
        bool controllerWasEnabled = controller != null && controller.enabled;
        if (controllerWasEnabled)
            controller.enabled = false;
        restoreLevel3Pose = () =>
        {
            actor.SetPositionAndRotation(position, rotation);
            if (controllerWasEnabled)
                controller.enabled = true;
        };
        float feetOffset = controller != null
            ? (controller.height * 0.5f - controller.center.y) * Mathf.Abs(actor.lossyScale.y)
            : 0f;
        Vector3 start = floor.position + Vector3.up * (feetOffset + 0.05f);
        Vector3 end = door.transform.position + direction * 2f;
        end.y = start.y;
        actor.SetPositionAndRotation(start, Quaternion.LookRotation(direction));
        dialogueCamera.transform.position = start + Vector3.up * 2f - direction * 2.5f;
        dialogueCamera.transform.LookAt(start + direction * 2f + Vector3.up);
        yield return new WaitForSecondsRealtime(1.5f);

        if (level3ExitWalk != null)
            playerOutput.SetSourcePlayable(AnimationClipPlayable.Create(playerGraph, level3ExitWalk));
        float duration = Mathf.Clamp(Vector3.Distance(start, end) / 3f, 2f, 5f);
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime)
        {
            actor.position = Vector3.Lerp(start, end, elapsed / duration);
            dialogueCamera.transform.position = actor.position + Vector3.up * 2f - direction * 2.5f;
            dialogueCamera.transform.LookAt(actor.position + direction * 2f + Vector3.up);
            yield return null;
        }
        playerOutput.SetSourcePlayable(playerIdle);
        restoreLevel3Pose.Invoke();
        restoreLevel3Pose = null;
    }

    private IEnumerator ShowLevel3River(bool closing)
    {
        var boat = FindAnyObjectByType<AutomaticBoatCollector>();
        Transform target = closing && waterTestingStation != null ? waterTestingStation : boat?.DisposalPoint;
        if (target == null || dialogueCamera == null)
        {
            yield return new WaitForSecondsRealtime(3f);
            yield break;
        }

        Vector3 focus = target.position;
        if (level3WaterSurface != null)
            focus.y = Mathf.Max(focus.y, level3WaterSurface.position.y);
        Vector3 direction = Vector3.ProjectOnPlane(target.forward, Vector3.up).normalized;
        if (direction == Vector3.zero)
            direction = Vector3.forward;
        Vector3 start = focus - direction * 36f + Vector3.up * 26f;
        Vector3 end = focus - direction * (closing ? 18f : 24f) + Vector3.up * (closing ? 15f : 19f);
        for (float elapsed = 0f; elapsed < 3f; elapsed += Time.unscaledDeltaTime)
        {
            dialogueCamera.transform.position = Vector3.Lerp(start, end, Mathf.SmoothStep(0f, 1f, elapsed / 3f));
            dialogueCamera.transform.LookAt(focus);
            yield return null;
        }
    }

    private IEnumerator ShowRepairCenter()
    {
        var center = FindAnyObjectByType<WaterPurificationCenterInteraction>();
        if (center == null || PrepareCamera() == null)
            yield break;

        GameObject pipe = GameObject.Find("Large Broken Pipe 3D Model");
        Vector3 focus = center.transform.position + Vector3.up * 10f;
        Vector3 entrance = pipe != null ? pipe.transform.position : center.transform.position;
        Vector3 approach = entrance - center.transform.position;
        approach.y = 0f;
        if (approach.sqrMagnitude < 0.01f)
            approach = -center.transform.forward;
        approach.Normalize();
        Vector3 start = entrance + approach * 27f + Vector3.up * 13f;
        Vector3 end = entrance + approach * 17f + Vector3.up * 8f;
        dialogueCamera.enabled = true;
        subtitles.text = string.Empty;
        for (float elapsed = 0f; elapsed < 3f; elapsed += Time.unscaledDeltaTime)
        {
            dialogueCamera.transform.position = Vector3.Lerp(start, end, elapsed / 3f);
            dialogueCamera.transform.LookAt(focus);
            yield return null;
        }
    }

    private IEnumerator ShowLevelEnding()
    {
        subtitles.text = "<b>LEVEL 1 COMPLETED</b>\n<b>LEVEL 2 UNLOCKED</b>";
        var center = FindAnyObjectByType<WaterPurificationCenterInteraction>();
        Vector3 start = dialogueCamera != null ? dialogueCamera.transform.position : Vector3.zero;
        Quaternion startRotation = dialogueCamera != null ? dialogueCamera.transform.rotation : Quaternion.identity;
        Vector3 focus = center != null ? center.transform.position + Vector3.up * 9f : start;
        Vector3 end = focus + new Vector3(-30f, 17f, -30f);
        for (float elapsed = 0f; elapsed < 3f; elapsed += Time.unscaledDeltaTime)
        {
            if (dialogueCamera != null && center != null)
            {
                float progress = Mathf.SmoothStep(0f, 1f, elapsed / 3f);
                dialogueCamera.transform.SetPositionAndRotation(Vector3.Lerp(start, end, progress),
                    Quaternion.Slerp(startRotation, Quaternion.LookRotation(focus - end), progress));
            }
            yield return null;
        }

        PlayerPrefs.SetInt(Level1EndingCompleteKey, 1);
        PlayerPrefs.SetInt("Level2Unlocked", 1);
        PlayerPrefs.Save();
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
        IsPlayingLevel3Ending = false;
        restoreLevel3Pose?.Invoke();
        restoreLevel3Pose = null;
        restoreLoadBluePose?.Invoke();
        restoreLoadBluePose = null;
        if (loadBlueLighting != null)
        {
            loadBlueLighting.SetActive(false);
            Destroy(loadBlueLighting);
            loadBlueLighting = null;
        }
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
