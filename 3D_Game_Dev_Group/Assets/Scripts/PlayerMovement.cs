using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Ground")]
    public float walkSpeed = 2.5f;
    public float runSpeed = 6f;
    public float acceleration = 10f;
    public float turnSpeed = 720f;
    public float jumpHeight = 1.2f;
    public float gravity = -9.81f;

    [Header("Water")]
    public float swimSpeed = 2f;
    [SerializeField, Min(1f)] private float swimSprintMultiplier = 1.75f;
    public float sinkSpeed = 1.5f;
    public float swimUpSpeed = 2.5f;
    public float swimDepth = 0.6f;
    public float floatDepth = 1.0f;

    CharacterController cc;
    Animator anim;
    Transform cam;

    Vector3 velocity;
    Vector3 moveDir;

    float currentSpeed;
    private AudioSource footsteps;
    private float walkCycle;
    private bool alternateStep;

    private const float Level3SwimDepth = 0.45f;
    private float riverSurface;
    private Bounds riverBounds;
    private Quaternion uprightModelRotation;
    private float waterPitch;
    private float waterPitchVelocity;
    private float targetWaterPitch;
    private Transform leftSwimArm;
    private Transform rightSwimArm;
    private float swimStrokeWeight;
    private float swimStrokePhase;
    private bool forwardSwimming;
    private float swimStrokeRate = 1f;
    public bool RiverDivingUnlocked { get; private set; }
    public bool IsDiving => RiverDivingUnlocked && IsInRiver(transform.position, 0.85f);
    internal bool IsHoldingBreath => RiverDivingUnlocked &&
        IsInRiver(transform.position, Mathf.Max(floatDepth, Level3SwimDepth + 0.15f) + 0.25f);

    public void EnableRiverDiving(float surface, Transform surfaceObject = null)
    {
        foreach (WaterZone water in FindObjectsByType<WaterZone>())
        {
            Collider volume = water.GetComponent<Collider>();
            if (volume == null)
                continue;
            riverSurface = surface;
            riverBounds = volume.bounds;
            RiverDivingUnlocked = true;
            if (surfaceObject != null && cc != null)
            {
                foreach (Collider surfaceCollider in surfaceObject.GetComponents<Collider>())
                    if (surfaceCollider.enabled && !surfaceCollider.isTrigger)
                        Physics.IgnoreCollision(cc, surfaceCollider);
            }
            if (GetComponent<RiverUnderwaterView>() == null)
                gameObject.AddComponent<RiverUnderwaterView>().Configure(this, riverSurface, riverBounds);
            if (GetComponent<RiverBreath>() == null)
                gameObject.AddComponent<RiverBreath>().Configure(this, surfaceObject);
            break;
        }
    }

    private bool IsInRiver(Vector3 position, float depth)
    {
        return position.y <= riverSurface - depth &&
            position.x >= riverBounds.min.x && position.x <= riverBounds.max.x &&
            position.z >= riverBounds.min.z && position.z <= riverBounds.max.z;
    }

    // Animator parameter checks
    bool hasSpeed;
    bool hasMotion;
    bool hasGrounded;
    bool hasJump;
    bool hasFreeFall;
    bool hasInWater;
    bool hasSwimSpeed;
    bool hasSwimming;
    bool hasDiving;
    bool hasSwimStrokeRate;

    void Start()
    {
        cc = GetComponent<CharacterController>();
        AudioClip step = Resources.Load<AudioClip>("GroundFootstep");
        if (step != null)
        {
            footsteps = gameObject.AddComponent<AudioSource>();
            footsteps.playOnAwake = false;
            footsteps.clip = step;
            footsteps.volume = 0.8f;
        }

        if (Camera.main != null)
        {
            cam = Camera.main.transform;
        }
        else
        {
            Debug.LogError("Main Camera not found!");
        }

        anim = GetComponentInChildren<Animator>();

        if (anim != null)
        {
            anim.applyRootMotion = false;
            uprightModelRotation = anim.transform.localRotation;
            if (anim.isHuman)
            {
                leftSwimArm = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                rightSwimArm = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
            }

            foreach (AnimatorControllerParameter p in anim.parameters)
            {
                if (p.name == "Speed") hasSpeed = true;
                if (p.name == "MotionSpeed") hasMotion = true;
                if (p.name == "Grounded") hasGrounded = true;
                if (p.name == "Jump") hasJump = true;
                if (p.name == "FreeFall") hasFreeFall = true;
                if (p.name == "InWater") hasInWater = true;
                if (p.name == "SwimSpeed") hasSwimSpeed = true;
                if (p.name == "Swimming") hasSwimming = true;
                if (p.name == "Diving") hasDiving = true;
                if (p.name == "SwimStrokeRate") hasSwimStrokeRate = true;
            }
        }
        else
        {
            Debug.LogError("Animator not found on Player!");
        }
    }

    void Update()
    {
        Keyboard k = Keyboard.current;

        if (k == null || cam == null)
        {
            return;
        }

        float depth = riverSurface - transform.position.y;
        bool swimming = RiverDivingUnlocked && IsInRiver(transform.position, Level3SwimDepth);
        bool rising = swimming && k.spaceKey.isPressed;
        bool diving = swimming && !rising && (k.leftCtrlKey.isPressed || k.rightCtrlKey.isPressed);
        float treadDepth = Mathf.Max(floatDepth, Level3SwimDepth + 0.15f);
        targetWaterPitch = diving ? 42f : rising && depth > treadDepth ? -18f : 0f;

        // Keyboard input
        float x = (k.dKey.isPressed ? 1 : 0)
                - (k.aKey.isPressed ? 1 : 0);

        float z = (k.wKey.isPressed ? 1 : 0)
                - (k.sKey.isPressed ? 1 : 0);

        Vector3 camF = cam.forward;
        camF.y = 0;
        camF.Normalize();

        Vector3 camR = cam.right;
        camR.y = 0;
        camR.Normalize();

        Vector3 input = camF * z + camR * x;

        bool hasInput = input.sqrMagnitude > 0.01f;
        forwardSwimming = swimming && !rising && !diving && z > 0f;
        bool fastSwimming = swimming && z > 0f &&
            (k.leftShiftKey.isPressed || k.rightShiftKey.isPressed);
        swimStrokeRate = fastSwimming ? 1.45f : 1f;

        if (hasInput)
        {
            moveDir = input.normalized;

            transform.rotation = Quaternion.RotateTowards(
                transform.rotation,
                Quaternion.LookRotation(moveDir),
                turnSpeed * Time.deltaTime
            );
        }

        // Horizontal movement
        float targetSpeed = 0f;

        if (hasInput)
        {
            if (swimming)
            {
                targetSpeed = swimSpeed * 2f * (fastSwimming ? swimSprintMultiplier : 1f);
            }
            else if (k.leftShiftKey.isPressed || k.rightShiftKey.isPressed)
            {
                targetSpeed = runSpeed;
            }
            else
            {
                targetSpeed = walkSpeed;
            }
        }

        currentSpeed = Mathf.Lerp(
            currentSpeed,
            targetSpeed,
            acceleration * Time.deltaTime
        );

        if (currentSpeed < 0.05f)
        {
            currentSpeed = 0f;
        }

        // Vertical movement
        bool grounded = cc.isGrounded;
        bool jumped = false;

        if (swimming)
        {
            float targetY = diving ? -sinkSpeed : rising && depth > treadDepth ? swimUpSpeed : 0f;

            velocity.y = Mathf.MoveTowards(
                velocity.y,
                targetY,
                8f * Time.deltaTime
            );
            if (velocity.y > 0f && Time.deltaTime > 0f)
                velocity.y = Mathf.Min(velocity.y, Mathf.Max(0f, depth - treadDepth) / Time.deltaTime);
        }
        else
        {
            if (grounded && velocity.y < 0f)
            {
                velocity.y = -2f;
            }

            if (grounded && k.spaceKey.wasPressedThisFrame)
            {
                velocity.y = Mathf.Sqrt(
                    jumpHeight * -2f * gravity
                );

                jumped = true;
            }

            velocity.y += gravity * Time.deltaTime;
        }

        // Move player
        cc.Move(
            (moveDir * currentSpeed + Vector3.up * velocity.y)
            * Time.deltaTime
        );
        grounded = cc.isGrounded && !jumped;
        UpdateFootsteps(grounded && !swimming && hasInput &&
            !k.leftShiftKey.isPressed && !k.rightShiftKey.isPressed);

        // Animation
        if (anim != null)
        {
            float groundAnimationSpeed = 0f;

            if (!swimming)
            {
                groundAnimationSpeed = currentSpeed <= walkSpeed
                    ? 0.5f * Mathf.InverseLerp(0f, walkSpeed, currentSpeed)
                    : 0.5f + 0.5f * Mathf.InverseLerp(walkSpeed, runSpeed, currentSpeed);
            }

            if (hasSpeed)
            {
                anim.SetFloat("Speed", groundAnimationSpeed);
            }

            if (hasMotion)
            {
                anim.SetFloat("MotionSpeed", hasInput ? 1f : 0f);
            }

            if (hasGrounded)
            {
                anim.SetBool("Grounded", swimming || grounded);
            }

            if (hasJump)
            {
                anim.SetBool("Jump", !swimming && jumped);
            }

            if (hasFreeFall)
            {
                anim.SetBool(
                    "FreeFall",
                    !swimming && !grounded && velocity.y < 0f
                );
            }

            if (hasInWater)
            {
                anim.SetBool("InWater", swimming);
            }

            if (hasSwimming)
                anim.SetBool("Swimming", swimming);
            if (hasDiving)
                anim.SetBool("Diving", diving);

            if (hasSwimSpeed)
            {
                float stroke = swimming && (rising ? depth > treadDepth + 0.05f : hasInput) ? 1f : 0f;
                anim.SetFloat("SwimSpeed", stroke);
            }
            if (hasSwimStrokeRate)
                anim.SetFloat("SwimStrokeRate", swimStrokeRate, 0.15f, Time.deltaTime);
        }
    }

    private void UpdateFootsteps(bool walking)
    {
        if (footsteps == null)
            return;

        if (!walking || Time.deltaTime <= 0f || walkSpeed <= 0f)
        {
            walkCycle = 0f;
            return;
        }

        // Count distance actually covered, with two footfalls per second at full walk.
        Vector3 motion = cc.velocity;
        motion.y = 0f;
        walkCycle += Mathf.Clamp01(motion.magnitude / walkSpeed) * Time.deltaTime * 2f;
        if (walkCycle < 0.25f)
            return;

        walkCycle -= 1f;
        alternateStep = !alternateStep;
        footsteps.pitch = alternateStep ? 0.96f : 1.04f;
        footsteps.Play();
    }

    private void LateUpdate()
    {
        if (!RiverDivingUnlocked || anim == null || anim.transform == transform)
            return;

        waterPitch = Mathf.SmoothDampAngle(waterPitch, targetWaterPitch, ref waterPitchVelocity, 0.2f);
        anim.transform.localRotation = uprightModelRotation * Quaternion.Euler(waterPitch, 0f, 0f);

        // Add a continuous, alternating pull over the imported swim clip.
        // Animate the model bones only, leaving movement and collisions untouched.
        swimStrokeWeight = Mathf.MoveTowards(swimStrokeWeight, forwardSwimming ? 1f : 0f, 5f * Time.deltaTime);
        if (swimStrokeWeight <= 0f || leftSwimArm == null || rightSwimArm == null)
            return;

        swimStrokePhase += Time.deltaTime * 6f * swimStrokeRate;
        Vector3 strokeAxis = transform.right;
        float pull = Mathf.Sin(swimStrokePhase) * 28f * swimStrokeWeight;
        leftSwimArm.rotation = Quaternion.AngleAxis(pull, strokeAxis) * leftSwimArm.rotation;
        rightSwimArm.rotation = Quaternion.AngleAxis(-pull, strokeAxis) * rightSwimArm.rotation;
    }

    private void OnDisable()
    {
        walkCycle = 0f;
        if (footsteps != null)
            footsteps.Stop();

        if (!RiverDivingUnlocked || anim == null)
            return;
        if (hasSwimming) anim.SetBool("Swimming", false);
        if (hasDiving) anim.SetBool("Diving", false);
        if (hasInWater) anim.SetBool("InWater", false);
        if (hasSwimSpeed) anim.SetFloat("SwimSpeed", 0f);
        if (anim.transform != transform)
            anim.transform.localRotation = uprightModelRotation;
        waterPitch = targetWaterPitch = waterPitchVelocity = 0f;
        forwardSwimming = false;
        swimStrokeWeight = swimStrokePhase = 0f;
    }

    public void ResetMotionForTeleport()
    {
        velocity = Vector3.zero;
        moveDir = Vector3.zero;
        currentSpeed = 0f;
    }
}

