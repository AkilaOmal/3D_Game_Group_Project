using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CommunityNPCs;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.AI;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

public static class CommunityNpcDemoBuilder
{
    private const string Root = "Assets/CommunityNPCs";
    private const string ModelFolder = Root + "/Models";
    private const string PrefabFolder = Root + "/Prefabs";
    private const string SceneFolder = Root + "/Scenes/CommunityTest";
    private const string MaterialFolder = Root + "/Materials";
    private const string ControllerPath = Root + "/Controllers/CommunityAnimator.controller";
    private const string ScenePath = Root + "/Scenes/CommunityTest.unity";
    private const string NavMeshPath = SceneFolder + "/NavMesh-CommunityNPCs.asset";
    private const float PlazaHalfSize = 24f;
    private const float WanderRadius = 19f;

    private sealed class CharacterSpec
    {
        public readonly string Name;
        public readonly int Count;

        public CharacterSpec(string name, int count)
        {
            Name = name;
            Count = count;
        }
    }

    [MenuItem("Tools/Community NPCs/Rebuild Community Test Scene")]
    public static void Build()
    {
        EnsureFolder(PrefabFolder);
        EnsureFolder(SceneFolder);
        EnsureFolder(MaterialFolder);

        string[] characterNames = { "Beach", "Casual_2", "Casual_Hoodie", "Farmer", "Punk", "Worker" };
        ConfigureLoopingClips(characterNames);

        var characterClips = characterNames.ToDictionary(
            name => name,
            name => new CharacterAnimation(
                FindClip(name, "Idle"),
                FindClip(name, "Walk")));

        foreach (var pair in characterClips)
        {
            if (pair.Value.Idle == null || pair.Value.Walk == null)
                throw new InvalidOperationException($"{pair.Key}.fbx must contain both Idle and Walk clips.");
        }

        AnimatorController controller = BuildAnimatorController(characterClips["Casual_2"]);
        var overrideControllers = characterNames.ToDictionary(
            name => name,
            name => BuildOverrideController(name, controller, characterClips[name]));

        var characterPrefabs = characterNames.ToDictionary(
            name => name,
            name => BuildCharacterPrefab(name, overrideControllers[name]));
        AssetDatabase.SaveAssets();

        Scene scene = SceneManager.GetActiveScene();
        if (!string.Equals(scene.path, ScenePath, StringComparison.OrdinalIgnoreCase))
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        SceneManager.SetActiveScene(scene);
        CreateLightingAndCamera();
        CreatePlaza();

        NavMeshSurface surface = CreateAndBakeNavigation();
        CreateCrowd(scene, characterPrefabs, overrideControllers);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log($"Built {scene.name} with 16 animated community NPCs and a baked NavMesh at {ScenePath}.");
    }

    private sealed class CharacterAnimation
    {
        public readonly AnimationClip Idle;
        public readonly AnimationClip Walk;

        public CharacterAnimation(AnimationClip idle, AnimationClip walk)
        {
            Idle = idle;
            Walk = walk;
        }
    }

    private static void ConfigureLoopingClips(IEnumerable<string> characterNames)
    {
        foreach (string characterName in characterNames)
        {
            string modelPath = $"{ModelFolder}/{characterName}.fbx";
            var importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            if (importer == null)
                throw new FileNotFoundException($"Could not import community character model: {modelPath}");

            ModelImporterClipAnimation[] clips = importer.clipAnimations;
            if (clips == null || clips.Length == 0)
                clips = importer.defaultClipAnimations;

            bool changed = false;
            foreach (ModelImporterClipAnimation clip in clips)
            {
                if ((IsNamedClip(clip.name, "Idle") || IsNamedClip(clip.name, "Walk")) && !clip.loopTime)
                {
                    clip.loopTime = true;
                    changed = true;
                }
            }

            if (changed || importer.clipAnimations == null || importer.clipAnimations.Length == 0)
            {
                importer.clipAnimations = clips;
                importer.SaveAndReimport();
                Debug.Log($"Configured looping Idle/Walk clips for {characterName}.");
            }
        }
    }

    private static AnimationClip FindClip(string characterName, string clipName)
    {
        string modelPath = $"{ModelFolder}/{characterName}.fbx";
        AnimationClip[] clips = AssetDatabase.LoadAllAssetsAtPath(modelPath).OfType<AnimationClip>().ToArray();
        AnimationClip match = clips.FirstOrDefault(clip => IsNamedClip(clip.name, clipName));
        if (match == null)
        {
            string clipNames = clips.Length == 0 ? "<no AnimationClip subassets>" : string.Join(", ", clips.Select(clip => clip.name));
            Debug.LogWarning($"Could not match {clipName} clip for {characterName}. Imported clips: {clipNames}");
        }
        return match;
    }

    private static bool IsNamedClip(string importedName, string requestedName)
    {
        int separator = importedName.LastIndexOf('|');
        string shortName = separator >= 0 ? importedName.Substring(separator + 1) : importedName;
        return string.Equals(shortName, requestedName, StringComparison.OrdinalIgnoreCase);
    }

    private static AnimatorController BuildAnimatorController(CharacterAnimation clips)
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
            controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

        if (!controller.parameters.Any(parameter => parameter.name == "IsWalking"))
            controller.AddParameter("IsWalking", AnimatorControllerParameterType.Bool);

        AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
        AnimatorState idle = stateMachine.states.Select(child => child.state)
            .FirstOrDefault(state => state.name == "Idle");
        if (idle == null)
            idle = stateMachine.AddState("Idle");
        idle.motion = clips.Idle;
        stateMachine.defaultState = idle;

        AnimatorState walk = stateMachine.states.Select(child => child.state)
            .FirstOrDefault(state => state.name == "Walk");
        if (walk == null)
            walk = stateMachine.AddState("Walk");
        walk.motion = clips.Walk;

        AnimatorStateTransition startWalking = idle.transitions
            .FirstOrDefault(transition => transition.destinationState == walk);
        if (startWalking == null)
            startWalking = idle.AddTransition(walk);
        startWalking.hasExitTime = false;
        startWalking.duration = 0.18f;
        if (!startWalking.conditions.Any(condition =>
                condition.parameter == "IsWalking" && condition.mode == AnimatorConditionMode.If))
            startWalking.AddCondition(AnimatorConditionMode.If, 0f, "IsWalking");

        AnimatorStateTransition stopWalking = walk.transitions
            .FirstOrDefault(transition => transition.destinationState == idle);
        if (stopWalking == null)
            stopWalking = walk.AddTransition(idle);
        stopWalking.hasExitTime = false;
        stopWalking.duration = 0.2f;
        if (!stopWalking.conditions.Any(condition =>
                condition.parameter == "IsWalking" && condition.mode == AnimatorConditionMode.IfNot))
            stopWalking.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsWalking");

        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static AnimatorOverrideController BuildOverrideController(
        string characterName,
        AnimatorController controller,
        CharacterAnimation clips)
    {
        string path = $"{Root}/Controllers/{characterName}AnimatorOverride.overrideController";
        var existing = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(path);
        var overrideController = existing != null ? existing : new AnimatorOverrideController(controller);
        overrideController.name = $"{characterName}AnimatorOverride";
        overrideController.runtimeAnimatorController = controller;
        var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>();
        overrideController.GetOverrides(overrides);
        bool idleMapped = false;
        bool walkMapped = false;
        for (int i = 0; i < overrides.Count; i++)
        {
            AnimationClip baseClip = overrides[i].Key;
            if (IsNamedClip(baseClip.name, "Idle"))
            {
                overrides[i] = new KeyValuePair<AnimationClip, AnimationClip>(baseClip, clips.Idle);
                idleMapped = true;
            }
            else if (IsNamedClip(baseClip.name, "Walk"))
            {
                overrides[i] = new KeyValuePair<AnimationClip, AnimationClip>(baseClip, clips.Walk);
                walkMapped = true;
            }
        }

        if (!idleMapped || !walkMapped)
            throw new InvalidOperationException("The base animator must contain Idle and Walk source clips.");
        overrideController.ApplyOverrides(overrides);
        if (existing == null)
            AssetDatabase.CreateAsset(overrideController, path);
        else
            EditorUtility.SetDirty(overrideController);
        return overrideController;
    }

    private static GameObject BuildCharacterPrefab(string characterName, AnimatorOverrideController controller)
    {
        string modelPath = $"{ModelFolder}/{characterName}.fbx";
        GameObject sourceModel = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        if (sourceModel == null)
            throw new FileNotFoundException($"Could not load community model prefab: {modelPath}");

        string prefabPath = $"{PrefabFolder}/{characterName}CommunityNPC.prefab";
        var root = new GameObject($"{characterName}CommunityNPC");
        GameObject visual = PrefabUtility.InstantiatePrefab(sourceModel) as GameObject;
        if (visual == null)
        {
            UnityEngine.Object.DestroyImmediate(root);
            throw new InvalidOperationException($"Could not instantiate {characterName}.fbx.");
        }

        visual.name = $"{characterName}Visual";
        visual.transform.SetParent(root.transform, false);

        Animator animator = visual.GetComponentInChildren<Animator>(true);
        if (animator == null)
            animator = visual.AddComponent<Animator>();
        // The current FBXs import as Generic rigs (animationType 2), so their
        // embedded clips animate their own matching skeleton without a Humanoid Avatar.
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

        var agent = root.AddComponent<NavMeshAgent>();
        agent.radius = 0.38f;
        agent.height = 1.8f;
        agent.baseOffset = 0f;
        agent.speed = 1.25f;
        agent.acceleration = 5f;
        agent.angularSpeed = 540f;
        agent.stoppingDistance = 0.25f;
        agent.autoBraking = true;
        agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;

        var wander = root.AddComponent<CommunityNpcWander>();
        var serializedWander = new SerializedObject(wander);
        serializedWander.FindProperty("agent").objectReferenceValue = agent;
        serializedWander.FindProperty("characterAnimator").objectReferenceValue = animator;
        serializedWander.ApplyModifiedPropertiesWithoutUndo();

        Bounds bounds = GetCombinedBounds(visual.GetComponentsInChildren<Renderer>(true));
        Vector3 localPosition = visual.transform.localPosition;
        localPosition.y -= bounds.min.y;
        visual.transform.localPosition = localPosition;

        GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        if (savedPrefab == null)
            throw new InvalidOperationException($"Could not save character prefab: {prefabPath}");

        return savedPrefab;
    }

    private static Bounds GetCombinedBounds(Renderer[] renderers)
    {
        if (renderers.Length == 0)
            return new Bounds(Vector3.zero, Vector3.one * 1.8f);

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);
        return bounds;
    }

    private static void CreateLightingAndCamera()
    {
        Light light = UnityEngine.Object.FindObjectsByType<Light>().FirstOrDefault();
        if (light == null)
        {
            var lightObject = new GameObject("Community Plaza Light");
            light = lightObject.AddComponent<Light>();
        }

        light.type = LightType.Directional;
        light.intensity = 1.15f;
        light.color = new Color(1f, 0.94f, 0.82f);
        light.shadows = LightShadows.Soft;
        light.transform.rotation = Quaternion.Euler(48f, -32f, 0f);

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.56f, 0.68f, 0.76f);
        RenderSettings.ambientEquatorColor = new Color(0.43f, 0.48f, 0.39f);
        RenderSettings.ambientGroundColor = new Color(0.25f, 0.22f, 0.18f);

        Camera camera = Camera.main;
        if (camera == null)
        {
            camera = UnityEngine.Object.FindObjectsByType<Camera>().FirstOrDefault();
            if (camera == null)
            {
                var cameraObject = new GameObject("Community Plaza Camera");
                camera = cameraObject.AddComponent<Camera>();
            }
        }

        camera.tag = "MainCamera";
        camera.fieldOfView = 48f;
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 180f;
        camera.transform.position = new Vector3(0f, 36f, -45f);
        camera.transform.LookAt(new Vector3(0f, 0f, 2f));
    }

    private static void CreatePlaza()
    {
        Material grass = GetOrCreateMaterial("CommunityGround", new Color(0.39f, 0.51f, 0.32f));
        Material wood = GetOrCreateMaterial("CommunityWood", new Color(0.39f, 0.24f, 0.13f));
        Material cream = GetOrCreateMaterial("CommunityCream", new Color(0.84f, 0.72f, 0.53f));
        Material coral = GetOrCreateMaterial("CommunityCoral", new Color(0.72f, 0.27f, 0.19f));
        Material teal = GetOrCreateMaterial("CommunityTeal", new Color(0.16f, 0.40f, 0.39f));
        Material stone = GetOrCreateMaterial("CommunityStone", new Color(0.46f, 0.49f, 0.46f));
        Material water = GetOrCreateMaterial("CommunityWater", new Color(0.15f, 0.48f, 0.62f));

        GameObject ground = GameObject.Find("Community Plaza Ground");
        if (ground == null)
        {
            ground = GameObject.Find("Ground");
            if (ground != null)
                ground.name = "Community Plaza Ground";
        }

        if (ground == null)
        {
            ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Community Plaza Ground";
            ground.transform.localScale = new Vector3(PlazaHalfSize / 5f, 1f, PlazaHalfSize / 5f);
        }
        SetMaterial(ground, grass);

        if (GameObject.Find("North West Market Stall") == null)
            CreateKiosk("North West Market Stall", new Vector3(-10f, 0f, 10f), wood, cream, coral);
        if (GameObject.Find("North East Market Stall") == null)
            CreateKiosk("North East Market Stall", new Vector3(10f, 0f, 10f), wood, cream, teal);
        if (GameObject.Find("South West Market Stall") == null)
            CreateKiosk("South West Market Stall", new Vector3(-10f, 0f, -10f), wood, cream, teal);
        if (GameObject.Find("South East Market Stall") == null)
            CreateKiosk("South East Market Stall", new Vector3(10f, 0f, -10f), wood, cream, coral);

        if (GameObject.Find("Central stone fountain") == null)
        {
            GameObject fountain = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            fountain.name = "Central stone fountain";
            fountain.transform.position = new Vector3(0f, 0.55f, 0f);
            fountain.transform.localScale = new Vector3(2.4f, 0.55f, 2.4f);
            SetMaterial(fountain, stone);
            var fountainObstacle = fountain.AddComponent<NavMeshObstacle>();
            fountainObstacle.shape = NavMeshObstacleShape.Capsule;
            fountainObstacle.radius = 1.15f;
            fountainObstacle.height = 1.2f;
            fountainObstacle.carving = true;

            GameObject fountainWater = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            fountainWater.name = "Fountain water";
            fountainWater.transform.position = new Vector3(0f, 1.08f, 0f);
            fountainWater.transform.localScale = new Vector3(1.85f, 0.045f, 1.85f);
            SetMaterial(fountainWater, water);
            fountainWater.GetComponent<Collider>().enabled = false;
        }

        if (GameObject.Find("North garden planter") == null)
            CreatePlanter("North garden planter", new Vector3(0f, 0f, 17f), stone, teal);
        if (GameObject.Find("South garden planter") == null)
            CreatePlanter("South garden planter", new Vector3(0f, 0f, -17f), stone, teal);
        if (GameObject.Find("East garden planter") == null)
            CreatePlanter("East garden planter", new Vector3(17f, 0f, 0f), stone, coral);
        if (GameObject.Find("West garden planter") == null)
            CreatePlanter("West garden planter", new Vector3(-17f, 0f, 0f), stone, coral);
    }

    private static void CreateKiosk(string name, Vector3 position, Material wood, Material cream, Material canopy)
    {
        var root = new GameObject(name);
        root.transform.position = position;
        root.transform.rotation = Quaternion.Euler(0f, position.x < 0f ? 14f : -14f, 0f);

        GameObject counter = CreateBox("Counter", root.transform, new Vector3(0f, 0.6f, 0f),
            new Vector3(2.6f, 1.2f, 1.25f), wood);
        var obstacle = counter.AddComponent<NavMeshObstacle>();
        obstacle.shape = NavMeshObstacleShape.Box;
        obstacle.size = new Vector3(2.7f, 1.3f, 1.35f);
        obstacle.center = new Vector3(0f, 0.6f, 0f);
        obstacle.carving = true;
        obstacle.carveOnlyStationary = true;

        CreateBox("Canopy roof", root.transform, new Vector3(0f, 2.35f, 0f),
            new Vector3(3.2f, 0.2f, 2f), canopy);
        CreateBox("Canopy trim", root.transform, new Vector3(0f, 2.2f, -0.1f),
            new Vector3(3.15f, 0.12f, 0.12f), cream);

        for (int x = -1; x <= 1; x += 2)
        {
            for (int z = -1; z <= 1; z += 2)
            {
                CreateBox("Canopy post", root.transform,
                    new Vector3(x * 1.42f, 1.2f, z * 0.82f),
                    new Vector3(0.14f, 2.4f, 0.14f), cream);
            }
        }
    }

    private static void CreatePlanter(string name, Vector3 position, Material stone, Material foliage)
    {
        var root = new GameObject(name);
        root.transform.position = position;
        GameObject baseBox = CreateBox("Stone planter", root.transform, new Vector3(0f, 0.4f, 0f),
            new Vector3(2.4f, 0.8f, 2.4f), stone);
        var obstacle = baseBox.AddComponent<NavMeshObstacle>();
        obstacle.shape = NavMeshObstacleShape.Box;
        obstacle.size = new Vector3(2.5f, 0.8f, 2.5f);
        obstacle.center = new Vector3(0f, 0.4f, 0f);
        obstacle.carving = true;
        obstacle.carveOnlyStationary = true;

        GameObject shrub = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        shrub.name = "Garden shrub";
        shrub.transform.SetParent(root.transform, false);
        shrub.transform.localPosition = new Vector3(0f, 1.05f, 0f);
        shrub.transform.localScale = new Vector3(1.65f, 1.2f, 1.65f);
        SetMaterial(shrub, foliage);
    }

    private static GameObject CreateBox(string name, Transform parent, Vector3 localPosition,
        Vector3 localScale, Material material)
    {
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.SetParent(parent, false);
        box.transform.localPosition = localPosition;
        box.transform.localScale = localScale;
        SetMaterial(box, material);
        return box;
    }

    private static NavMeshSurface CreateAndBakeNavigation()
    {
        NavMeshSurface surface = UnityEngine.Object.FindObjectsByType<NavMeshSurface>(FindObjectsSortMode.None)
            .FirstOrDefault();
        if (surface == null)
        {
            GameObject navObject = GameObject.Find("CommunityNavigation");
            if (navObject == null)
                navObject = new GameObject("Community Navigation");
            surface = navObject.AddComponent<NavMeshSurface>();
        }

        surface.agentTypeID = 0;
        surface.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        surface.transform.localScale = Vector3.one;
        surface.collectObjects = CollectObjects.Volume;
        surface.center = Vector3.zero;
        surface.size = new Vector3(PlazaHalfSize * 2f, 8f, PlazaHalfSize * 2f);
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.layerMask = ~0;
        surface.defaultArea = NavMesh.GetAreaFromName("Walkable");
        surface.BuildNavMesh();

        if (surface.navMeshData == null)
            throw new InvalidOperationException("Unity could not bake a NavMesh for the community plaza.");

        NavMeshData existingData = AssetDatabase.LoadAssetAtPath<NavMeshData>(NavMeshPath);
        if (existingData == null)
        {
            AssetDatabase.CreateAsset(surface.navMeshData, NavMeshPath);
        }
        else
        {
            EditorUtility.CopySerialized(surface.navMeshData, existingData);
            surface.navMeshData = existingData;
            EditorUtility.SetDirty(existingData);
        }
        EditorUtility.SetDirty(surface);
        return surface;
    }

    private static void CreateCrowd(Scene scene, Dictionary<string, GameObject> prefabs,
        Dictionary<string, AnimatorOverrideController> overrideControllers)
    {
        GameObject centerObject = GameObject.Find("Community NPC Wander Bounds");
        if (centerObject == null)
            centerObject = new GameObject("Community NPC Wander Bounds");
        centerObject.transform.position = Vector3.zero;
        GameObject crowdRoot = GameObject.Find("Community NPCs");
        if (crowdRoot == null)
            crowdRoot = new GameObject("Community NPCs");

        GameObject existingNpc = GameObject.Find("CommunityNPC_01");
        if (existingNpc == null)
        {
            existingNpc = crowdRoot.transform.Cast<Transform>()
                .Select(child => child.gameObject)
                .FirstOrDefault(child => child.name.EndsWith("- Farmer", StringComparison.Ordinal));
        }

        // A previous interrupted build may have left some generated crowd members
        // under this dedicated root. Preserve its Farmer instance and rebuild the
        // other NPCs from the clean, committed prefabs.
        foreach (Transform child in crowdRoot.transform.Cast<Transform>().ToArray())
        {
            if (child.gameObject == existingNpc)
                continue;
            UnityEngine.Object.DestroyImmediate(child.gameObject);
        }
        if (existingNpc != null)
        {
            existingNpc.name = "CommunityNPC_01";
            existingNpc.transform.SetParent(null, true);
        }

        var specifications = new[]
        {
            new CharacterSpec("Beach", 3),
            new CharacterSpec("Casual_2", 3),
            new CharacterSpec("Casual_Hoodie", 3),
            new CharacterSpec("Farmer", 3),
            new CharacterSpec("Punk", 2),
            new CharacterSpec("Worker", 2)
        };

        var usedPositions = new List<Vector3>();
        int totalNpcCount = specifications.Sum(specification => specification.Count);
        for (int i = 0; i < totalNpcCount; i++)
            usedPositions.Add(FindSpawnPosition(usedPositions));

        Debug.Log($"Found {usedPositions.Count} separated community NPC positions on the baked NavMesh.");
        int index = 0;
        foreach (CharacterSpec specification in specifications)
        {
            for (int copy = 0; copy < specification.Count; copy++)
            {
                Vector3 spawn = usedPositions[index];

                bool useExistingNpc = existingNpc != null && specification.Name == "Farmer" && copy == 0;
                GameObject npc;
                if (useExistingNpc)
                {
                    npc = existingNpc;
                    ConfigureExistingNpc(npc, overrideControllers[specification.Name]);
                }
                else
                {
                    npc = PrefabUtility.InstantiatePrefab(prefabs[specification.Name], scene) as GameObject;
                }

                if (npc == null)
                    throw new InvalidOperationException($"Could not add {specification.Name} to the community scene.");

                npc.name = $"Community NPC {index + 1:00} - {specification.Name}";
                npc.transform.SetParent(crowdRoot.transform, true);
                npc.transform.SetPositionAndRotation(spawn, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
                CommunityNpcWander wander = npc.GetComponent<CommunityNpcWander>();
                if (wander == null)
                    wander = npc.AddComponent<CommunityNpcWander>();
                NavMeshAgent agent = npc.GetComponent<NavMeshAgent>();
                if (agent == null)
                    agent = npc.AddComponent<NavMeshAgent>();
                ConfigureWanderComponent(npc, wander, agent, centerObject.transform);
                wander.Configure(centerObject.transform, WanderRadius);
                PrefabUtility.RecordPrefabInstancePropertyModifications(wander);

                agent.speed = UnityEngine.Random.Range(1.0f, 1.55f);
                agent.avoidancePriority = UnityEngine.Random.Range(10, 90);
                PrefabUtility.RecordPrefabInstancePropertyModifications(agent);
                index++;
            }
        }
    }

    private static void ConfigureExistingNpc(GameObject npc, AnimatorOverrideController overrideController)
    {
        Animator animator = npc.GetComponentInChildren<Animator>(true);
        if (animator == null)
        {
            Transform visualRoot = npc.transform.childCount > 0 ? npc.transform.GetChild(0) : npc.transform;
            animator = visualRoot.gameObject.AddComponent<Animator>();
        }

        string modelPath = $"{ModelFolder}/Farmer.fbx";
        Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(modelPath)
            .OfType<Avatar>()
            .FirstOrDefault(candidate => candidate.isHuman);
        animator.avatar = avatar;
        animator.runtimeAnimatorController = overrideController;
        animator.applyRootMotion = false;

        NavMeshAgent agent = npc.GetComponent<NavMeshAgent>();
        if (agent == null)
            agent = npc.AddComponent<NavMeshAgent>();
        agent.radius = 0.38f;
        agent.height = 1.8f;
        agent.speed = 1.25f;
        agent.acceleration = 5f;
        agent.angularSpeed = 540f;
        agent.stoppingDistance = 0.25f;
        agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;

        CommunityNpcWander wander = npc.GetComponent<CommunityNpcWander>();
        if (wander == null)
            wander = npc.AddComponent<CommunityNpcWander>();
        ConfigureWanderComponent(npc, wander, agent, null);
    }

    private static void ConfigureWanderComponent(GameObject npc, CommunityNpcWander wander,
        NavMeshAgent agent, Transform center)
    {
        var serializedWander = new SerializedObject(wander);
        serializedWander.FindProperty("agent").objectReferenceValue = agent;
        Animator animator = npc.GetComponentInChildren<Animator>(true);
        serializedWander.FindProperty("characterAnimator").objectReferenceValue = animator;
        serializedWander.ApplyModifiedPropertiesWithoutUndo();
        if (center != null)
            wander.Configure(center, WanderRadius);
    }

    private static Vector3 FindSpawnPosition(List<Vector3> usedPositions)
    {
        for (int attempt = 0; attempt < 500; attempt++)
        {
            Vector2 point = UnityEngine.Random.insideUnitCircle * 20f;
            var candidate = new Vector3(point.x, 0f, point.y);
            if (!NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2.5f, NavMesh.AllAreas))
                continue;
            if (Vector3.Distance(Vector3.zero, hit.position) > 20.5f)
                continue;
            if (usedPositions.Any(existing => Vector3.Distance(existing, hit.position) < 2.5f))
                continue;

            return hit.position;
        }

        throw new InvalidOperationException("Could not find 16 separated walkable NPC spawn points.");
    }

    private static Material GetOrCreateMaterial(string name, Color color)
    {
        string path = $"{MaterialFolder}/{name}.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
                shader = Shader.Find("Standard");
            material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }

        if (material.HasProperty("_BaseColor"))
            material.SetColor("_BaseColor", color);
        else if (material.HasProperty("_Color"))
            material.SetColor("_Color", color);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static void SetMaterial(GameObject gameObject, Material material)
    {
        var renderer = gameObject.GetComponent<Renderer>();
        if (renderer != null)
            renderer.sharedMaterial = material;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;

        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        string folderName = Path.GetFileName(path);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, folderName);
    }
}
