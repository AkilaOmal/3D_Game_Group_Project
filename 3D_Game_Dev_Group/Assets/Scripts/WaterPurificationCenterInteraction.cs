using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Cinemachine;

[DisallowMultipleComponent]
public sealed class WaterPurificationCenterInteraction : MonoBehaviour
{
    [SerializeField, Min(0f)] private float enterDistance = 4f;
    [SerializeField, Min(0f)] private float doorDistance = 3f;
    [SerializeField, Min(0f)] private float doorwayInset = 2f;
    [SerializeField, Min(0f)] private float promptRepeatDelay = 2f;
    [SerializeField, Min(0f)] private float mouseLookSensitivity = 0.12f;
    [SerializeField, Min(0f)] private float gamepadLookSpeed = 160f;

    private PlayerMovement player;
    private CharacterController playerController;
    private GameManager game;
    private CannotSwim waterRecovery;
    private Transform interactionAnchor;
    private Transform interiorPlatform;
    private BoxCollider structureBounds;
    private Vector3 outsideDoorPoint;
    private Vector3 doorForward;
    private bool insideCenter;
    private PurificationRepairMission repairMission;
    private bool repairSetupAttempted;
    private bool riverRepairSetupAttempted;
    private bool waterRecoverySuppressedForApproach;
    private bool reapplyEntryPositionNextLateUpdate;
    private Vector3 outsidePosition;
    private Quaternion outsideRotation;
    private Vector3 insideDoorPosition;
    private float nextPromptTime;
    private Camera viewCamera;
    private CinemachineBrain cameraBrain;
    private bool cameraBrainWasEnabled;
    private bool firstPersonViewActive;
    private bool structureCollisionWasIgnored;
    private bool structureCollisionOverrideActive;
    private float firstPersonEyeHeight;
    private float firstPersonYaw;
    private float firstPersonPitch;
    private Renderer[] playerRenderers;
    private bool[] rendererStates;
    private Material interiorWallMaterial;

    private void Start()
    {
        player = FindAnyObjectByType<VillageConversation>()?.MissionPlayer ?? FindAnyObjectByType<PlayerMovement>();
        playerController = player != null ? player.GetComponent<CharacterController>() : null;
        waterRecovery = player != null ? player.GetComponent<CannotSwim>() : null;
        game = GameManager.Instance;
        structureBounds = GetComponent<BoxCollider>();

        GameObject pipeObject = GameObject.Find("Large Broken Pipe 3D Model");
        interactionAnchor = pipeObject != null ? pipeObject.transform : transform;
        Transform building = transform.parent;
        if (building != null)
            ShowInteriorWalls(building);
        interiorPlatform = building != null ? building.Find("pur_Plane") : null;
        if (interiorPlatform != null && structureBounds != null)
            PlaceBuildingAndFloor(building);

        // The named pipe marks the fixed doorway interaction point. Aim inward
        // from that point toward this center so entering and exiting stay local.
        doorForward = transform.position - interactionAnchor.position;
        doorForward.y = 0f;
        doorForward = doorForward.sqrMagnitude > 0.01f ? doorForward.normalized : Vector3.forward;
        outsideDoorPoint = interactionAnchor.position;
    }

    private void ShowInteriorWalls(Transform building)
    {
        Renderer referenceWall = building.Find("wall1")?.GetComponent<Renderer>();
        Material source = referenceWall != null ? referenceWall.sharedMaterial : null;
        if (source == null || !source.HasProperty("_Cull"))
            return;

        // Level1's saved scene still uses the original names for these walls.
        Transform wall3 = building.Find("wall3") ?? building.Find("wall2");
        Transform wall4 = building.Find("wall4") ?? building.Find("wall2 (1)");
        Renderer first = wall3?.GetComponent<Renderer>();
        Renderer second = wall4?.GetComponent<Renderer>();
        Renderer fifthWall = building.Find("wall5")?.GetComponent<Renderer>();
        if (first == null && second == null && fifthWall == null)
            return;

        interiorWallMaterial = new Material(source);
        interiorWallMaterial.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
        if (first != null)
            first.sharedMaterial = interiorWallMaterial;
        if (second != null)
            second.sharedMaterial = interiorWallMaterial;
        if (fifthWall != null)
            fifthWall.sharedMaterial = interiorWallMaterial;
    }

    private void OnDestroy()
    {
        if (interiorWallMaterial != null)
            Destroy(interiorWallMaterial);
    }

    private void Update()
    {
        if (Time.timeScale <= 0f)
            return;

        if (player == null)
        {
            player = FindAnyObjectByType<VillageConversation>()?.MissionPlayer ?? FindAnyObjectByType<PlayerMovement>();
            playerController = player != null ? player.GetComponent<CharacterController>() : null;
            waterRecovery = player != null ? player.GetComponent<CannotSwim>() : null;
        }
        if (game == null)
            game = GameManager.Instance;
        if (player == null || game == null)
            return;

        if (!player.isActiveAndEnabled && (!insideCenter ||
            FindAnyObjectByType<VillageConversation>()?.IsPlayingLevel3Ending == true))
            return;

        UpdateWaterRecoveryForEntranceApproach();

        if (repairMission == null &&
            FindAnyObjectByType<VillageConversation>() is VillageConversation village &&
            (village.Level3OpeningCompleted
                ? !riverRepairSetupAttempted
                : !repairSetupAttempted && village.RepairOpeningCompleted))
        {
            if (village.Level3OpeningCompleted)
                riverRepairSetupAttempted = true;
            else
                repairSetupAttempted = true;
            repairMission = gameObject.AddComponent<PurificationRepairMission>();
            if (!repairMission.Initialize())
            {
                Destroy(repairMission);
                repairMission = null;
            }
        }

        if (repairMission != null &&
            repairMission.Tick(playerController != null ? playerController.bounds.center : player.transform.position,
                insideCenter, Keyboard.current, game))
            return;

        if (insideCenter)
        {
            if (repairMission == null || (!repairMission.HasNearbyPrompt && !repairMission.IsShowingResult))
                ShowPrompt("Exit Factory - Press E");
            if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            {
                MovePlayer(outsidePosition, outsideRotation);
                insideCenter = false;
                if (waterRecovery != null)
                    waterRecovery.SetPurificationCenterMode(false);
                waterRecoverySuppressedForApproach = false;
                SetStructureCollisionIgnored(false);
                RestoreThirdPersonView();
                nextPromptTime = Time.time + 2.5f;
                game.ShowMessage("You are outside the Water Purification Center.");
            }
            return;
        }

        if (!player.isActiveAndEnabled ||
            HorizontalDistance(player.transform.position, outsideDoorPoint) > enterDistance)
            return;

        bool centerUnlocked = PlayerPrefs.GetInt(VillageConversation.Level1EndingCompleteKey, 0) == 1;
#if UNITY_EDITOR
        centerUnlocked |= LevelManager.EditorTestLevel >= 2;
#endif
        if (!centerUnlocked)
        {
            ShowPrompt("Complete Level 1 to enter the purification center.");
            return;
        }

        ShowPrompt("Enter Factory - Press E");
        if (Keyboard.current == null || !Keyboard.current.eKey.wasPressedThisFrame)
            return;

        outsidePosition = player.transform.position;
        outsideRotation = player.transform.rotation;
        // The pipe marks the entrance and pur_Plane provides the interior floor.
        insideDoorPosition = GetInteriorDestination();
        Vector3 inwardDirection = insideDoorPosition - outsidePosition;
        inwardDirection.y = 0f;
        if (inwardDirection.sqrMagnitude > 0.01f)
            doorForward = inwardDirection.normalized;
        if (waterRecovery != null)
            waterRecovery.SetPurificationCenterMode(true);
        waterRecoverySuppressedForApproach = true;
        SetStructureCollisionIgnored(true);
        MovePlayer(insideDoorPosition, outsideRotation);
        insideCenter = true;
        VillageConversation leaderConversation = FindAnyObjectByType<VillageConversation>();
        bool needsDebrief = leaderConversation != null && !leaderConversation.RepairOpeningCompleted;
        if (needsDebrief)
            leaderConversation.QueueRepairOpening();
        reapplyEntryPositionNextLateUpdate = true;
        EnterFirstPersonView();
        nextPromptTime = Time.time + 2.5f;
        game.ShowMessage(needsDebrief
            ? "Return to the Village Leader to learn how to repair the center."
            : "You are inside the Water Purification Center.");
    }

    private void LateUpdate()
    {
        if (!insideCenter || player == null || !player.isActiveAndEnabled)
            return;

        // Reapply the entry position after PlayerMovement's Update has run so
        // its previous water/fall motion cannot move the player off the plane.
        if (reapplyEntryPositionNextLateUpdate)
        {
            MovePlayer(insideDoorPosition, outsideRotation);
            reapplyEntryPositionNextLateUpdate = false;
        }

        KeepPlayerInsideUntilExitPressed();
        if (!firstPersonViewActive || viewCamera == null)
            return;

        if (Mouse.current != null)
        {
            Vector2 look = Mouse.current.delta.ReadValue();
            firstPersonYaw += look.x * mouseLookSensitivity;
            firstPersonPitch = Mathf.Clamp(firstPersonPitch - look.y * mouseLookSensitivity, -75f, 75f);
        }

        if (Gamepad.current != null)
        {
            Vector2 look = Gamepad.current.rightStick.ReadValue();
            firstPersonYaw += look.x * gamepadLookSpeed * Time.unscaledDeltaTime;
            firstPersonPitch = Mathf.Clamp(firstPersonPitch - look.y * gamepadLookSpeed * Time.unscaledDeltaTime,
                -75f, 75f);
        }

        Quaternion lookRotation = Quaternion.Euler(firstPersonPitch, firstPersonYaw, 0f);
        Vector3 eyePosition = player.transform.position + Vector3.up * firstPersonEyeHeight;
        viewCamera.transform.SetPositionAndRotation(eyePosition, lookRotation);
    }

    private void KeepPlayerInsideUntilExitPressed()
    {
        Vector3 position = player.transform.position;
        Vector3 correctedPosition = position;

        Collider platformCollider = interiorPlatform != null
            ? interiorPlatform.GetComponent<Collider>()
            : null;
        if (platformCollider != null)
        {
            Vector3 local = interiorPlatform.InverseTransformPoint(position);
            Vector3 scale = interiorPlatform.lossyScale;
            float margin = GetPlayerRadius() * 2f;
            float limitX = Mathf.Max(0f, 5f - margin / Mathf.Abs(scale.x));
            float limitZ = Mathf.Max(0f, 5f - margin / Mathf.Abs(scale.z));
            local.x = Mathf.Clamp(local.x, -limitX, limitX);
            local.z = Mathf.Clamp(local.z, -limitZ, limitZ);
            correctedPosition = interiorPlatform.TransformPoint(local);
            correctedPosition.y = Mathf.Max(position.y, insideDoorPosition.y - 0.05f);
        }
        else
        {
            // If the named entrance is outside the collider footprint, keep the
            // player in a small interior area around the entry point.
            Vector3 offset = correctedPosition - insideDoorPosition;
            offset.y = 0f;
            const float fallbackInteriorRadius = 3f;
            if (offset.sqrMagnitude > fallbackInteriorRadius * fallbackInteriorRadius)
                correctedPosition = insideDoorPosition + offset.normalized * fallbackInteriorRadius;

            // Keep the fallback entry point one-way when no platform exists.
            float insideDepth = Vector3.Dot(correctedPosition - outsidePosition, doorForward);
            const float minimumInsideDepth = 0.65f;
            if (insideDepth < minimumInsideDepth)
                correctedPosition += doorForward * (minimumInsideDepth - insideDepth);
        }

        if ((correctedPosition - position).sqrMagnitude > 0.0001f)
            MovePlayer(correctedPosition, player.transform.rotation);
    }

    private void UpdateWaterRecoveryForEntranceApproach()
    {
        if (waterRecovery == null || insideCenter)
            return;

        float approachDistance = Mathf.Max(enterDistance, 12f);
        bool nearEntrance = HorizontalDistance(player.transform.position, outsideDoorPoint) <= approachDistance;
        if (nearEntrance == waterRecoverySuppressedForApproach)
            return;

        waterRecovery.SetPurificationCenterMode(nearEntrance);
        waterRecoverySuppressedForApproach = nearEntrance;
    }

    public bool ShouldSuppressWaterRecovery(Vector3 playerPosition)
    {
        return insideCenter ||
               HorizontalDistance(playerPosition, outsideDoorPoint) <= Mathf.Max(enterDistance, 12f);
    }

    private void PlaceBuildingAndFloor(Transform building)
    {
        building.rotation = Quaternion.Euler(0f, building.eulerAngles.y, 0f);

        // Structure_3's mesh uses local Z as its vertical axis.
        Vector3 baseCenter = structureBounds.center;
        baseCenter.z -= structureBounds.size.z * 0.5f;
        Vector3 basePoint = transform.TransformPoint(baseCenter);
        foreach (Terrain terrain in Terrain.activeTerrains)
        {
            Vector3 origin = terrain.transform.position;
            Vector3 size = terrain.terrainData.size;
            if (basePoint.x < origin.x || basePoint.x > origin.x + size.x ||
                basePoint.z < origin.z || basePoint.z > origin.z + size.z)
                continue;

            float groundHeight = terrain.SampleHeight(basePoint) + origin.y;
            Vector3 halfWidth = building.right * Mathf.Abs(interiorPlatform.lossyScale.x) * 5f;
            Vector3 halfDepth = building.forward * Mathf.Abs(interiorPlatform.lossyScale.z) * 5f;
            for (int x = -1; x <= 1; x++)
            {
                for (int z = -1; z <= 1; z++)
                {
                    Vector3 sample = basePoint + halfWidth * x + halfDepth * z;
                    if (sample.x >= origin.x && sample.x <= origin.x + size.x &&
                        sample.z >= origin.z && sample.z <= origin.z + size.z)
                        groundHeight = Mathf.Max(groundHeight, terrain.SampleHeight(sample) + origin.y);
                }
            }
            building.position += Vector3.up * (groundHeight - basePoint.y);
            basePoint.y = groundHeight;
            break;
        }

        interiorPlatform.SetPositionAndRotation(basePoint + Vector3.up * 0.4f, building.rotation);
        BoxCollider floor = interiorPlatform.GetComponent<BoxCollider>();
        if (floor == null)
            floor = interiorPlatform.gameObject.AddComponent<BoxCollider>();
        float thickness = 0.4f / Mathf.Abs(interiorPlatform.lossyScale.y);
        floor.size = new Vector3(10f, thickness, 10f);
        floor.center = Vector3.down * (thickness * 0.5f);
        Physics.SyncTransforms();
    }

    private Vector3 GetInteriorDestination()
    {
        if (interiorPlatform != null)
        {
            float feetOffset = playerController != null
                ? (playerController.height * 0.5f - playerController.center.y)
                    * Mathf.Abs(player.transform.lossyScale.y)
                : 0f;
            return interiorPlatform.position + Vector3.up * (feetOffset + 0.05f);
        }

        if (structureBounds == null)
            return transform.position + doorForward * Mathf.Max(doorwayInset, 3f);

        Bounds worldBounds = structureBounds.bounds;
        Vector3 destination = worldBounds.center;
        destination.y = worldBounds.min.y + 0.1f;
        return destination;
    }

    private float GetPlayerRadius()
    {
        CharacterController controller = player != null ? player.GetComponent<CharacterController>() : null;
        if (controller == null)
            return 0.35f;

        float scaleX = Mathf.Abs(player.transform.lossyScale.x);
        float scaleZ = Mathf.Abs(player.transform.lossyScale.z);
        return controller.radius * Mathf.Max(scaleX, scaleZ);
    }

    private void EnterFirstPersonView()
    {
        viewCamera = Camera.main;
        if (viewCamera == null)
            return;

        cameraBrain = viewCamera.GetComponent<CinemachineBrain>();
        cameraBrainWasEnabled = cameraBrain != null && cameraBrain.enabled;
        if (cameraBrainWasEnabled)
            cameraBrain.enabled = false;

        CharacterController controller = player.GetComponent<CharacterController>();
        float scaleY = Mathf.Abs(player.transform.lossyScale.y);
        float localEyeHeight = controller != null
            ? controller.center.y + controller.height * 0.15f
            : 1.7f;
        firstPersonEyeHeight = localEyeHeight * scaleY + 3.5f;
        firstPersonYaw = player.transform.eulerAngles.y;
        firstPersonPitch = 0f;

        playerRenderers = player.GetComponentsInChildren<Renderer>(true);
        rendererStates = new bool[playerRenderers.Length];
        for (int index = 0; index < playerRenderers.Length; index++)
        {
            rendererStates[index] = playerRenderers[index].enabled;
            playerRenderers[index].enabled = false;
        }

        firstPersonViewActive = true;
    }

    private void RestoreThirdPersonView()
    {
        firstPersonViewActive = false;
        if (playerRenderers != null && rendererStates != null)
        {
            for (int index = 0; index < playerRenderers.Length; index++)
            {
                if (playerRenderers[index] != null)
                    playerRenderers[index].enabled = rendererStates[index];
            }
        }

        if (cameraBrainWasEnabled && cameraBrain != null)
            cameraBrain.enabled = true;

        playerRenderers = null;
        rendererStates = null;
        cameraBrain = null;
        viewCamera = null;
    }

    internal void RespawnAfterRepairOpening(Pose spawn)
    {
        if (player == null)
            return;

        insideCenter = false;
        reapplyEntryPositionNextLateUpdate = false;
        waterRecoverySuppressedForApproach = false;
        SetStructureCollisionIgnored(false);
        RestoreThirdPersonView();
        player.gameObject.SetActive(true);
        // Cancel any pending water recovery before returning to the scene spawn.
        if (waterRecovery != null)
        {
            waterRecovery.SetPurificationCenterMode(true);
            waterRecovery.SetPurificationCenterMode(false);
        }
        if (playerController != null)
            playerController.enabled = true;
        MovePlayer(spawn.position, spawn.rotation);
        player.enabled = true;

        // Snap the existing rig to the spawn without overriding its scene settings.
        if (Camera.main != null && Camera.main.TryGetComponent(out CinemachineBrain brain))
            brain.enabled = true;
        foreach (var rig in FindObjectsByType<CinemachineCamera>())
            if (rig.Follow != null && rig.Follow.IsChildOf(player.transform))
                rig.PreviousStateIsValid = false;
    }

    private void OnDisable()
    {
        if (waterRecovery != null)
            waterRecovery.SetPurificationCenterMode(false);
        SetStructureCollisionIgnored(false);
        RestoreThirdPersonView();
    }

    private void SetStructureCollisionIgnored(bool ignore)
    {
        if (playerController == null || structureBounds == null)
            return;

        if (ignore)
        {
            if (structureCollisionOverrideActive)
                return;

            structureCollisionWasIgnored = Physics.GetIgnoreCollision(playerController, structureBounds);
            Physics.IgnoreCollision(playerController, structureBounds, true);
            structureCollisionOverrideActive = true;
            return;
        }

        if (!structureCollisionOverrideActive)
            return;

        Physics.IgnoreCollision(playerController, structureBounds, structureCollisionWasIgnored);
        structureCollisionOverrideActive = false;
    }

    private void ShowPrompt(string message)
    {
        if (Time.time < nextPromptTime)
            return;

        nextPromptTime = Time.time + promptRepeatDelay;
        game.ShowMessage(message);
    }

    private void MovePlayer(Vector3 position, Quaternion rotation)
    {
        CharacterController controller = player.GetComponent<CharacterController>();
        bool wasEnabled = controller != null && controller.enabled;
        if (wasEnabled)
            controller.enabled = false;

        player.ResetMotionForTeleport();
        player.transform.SetPositionAndRotation(position, rotation);
        Physics.SyncTransforms();

        if (wasEnabled)
            controller.enabled = true;

        Physics.SyncTransforms();
        if (wasEnabled)
            controller.Move(Vector3.zero);
    }

    private static float HorizontalDistance(Vector3 a, Vector3 b)
    {
        Vector2 offset = new Vector2(a.x - b.x, a.z - b.z);
        return offset.magnitude;
    }
}
