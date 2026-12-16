using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Ground")]
    public float walkSpeed = 3f;
    public float runSpeed = 6f;
    public float acceleration = 10f;
    public float turnSpeed = 720f;
    public float jumpHeight = 1.2f;
    public float gravity = -20f;

    [Header("Water")]
    public float swimSpeed = 2f;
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

    private const float Level3SwimDepth = 0.45f;
    private float riverSurface;
    private Bounds riverBounds;
    private Quaternion uprightModelRotation;
    private float waterPitch;
    private float waterPitchVelocity;
    private float targetWaterPitch;
    public bool RiverDivingUnlocked { get; private set; }
    public bool IsDiving => RiverDivingUnlocked && IsInRiver(transform.position, 0.85f);

    public void EnableRiverDiving(float surface)
    {
        foreach (WaterZone water in FindObjectsByType<WaterZone>())
        {
            Collider volume = water.GetComponent<Collider>();
            if (volume == null)
                continue;
            riverSurface = surface;
            riverBounds = volume.bounds;
            RiverDivingUnlocked = true;
            if (GetComponent<RiverUnderwaterView>() == null)
                gameObject.AddComponent<RiverUnderwaterView>().Configure(this, riverSurface, riverBounds);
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

    void Start()
    {
        cc = GetComponent<CharacterController>();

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
        targetWaterPitch = diving ? 42f : rising && depth > floatDepth ? -18f : 0f;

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
                targetSpeed = swimSpeed;
            }
            else if (k.leftShiftKey.isPressed)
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
            float targetY = diving ? -sinkSpeed : rising && depth > floatDepth ? swimUpSpeed : 0f;

            velocity.y = Mathf.MoveTowards(
                velocity.y,
                targetY,
                8f * Time.deltaTime
            );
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

        // Animation
        if (anim != null)
        {
            float groundAnimationSpeed = 0f;

            if (!swimming)
            {
                groundAnimationSpeed = Mathf.Clamp01(
                    currentSpeed / runSpeed
                );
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
                float stroke = swimming && (hasInput || rising && depth > floatDepth) ? 1f : 0f;
                anim.SetFloat("SwimSpeed", stroke, 0.18f, Time.deltaTime);
            }
        }
    }

    private void LateUpdate()
    {
        if (!RiverDivingUnlocked || anim == null || anim.transform == transform)
            return;

        waterPitch = Mathf.SmoothDampAngle(waterPitch, targetWaterPitch, ref waterPitchVelocity, 0.2f);
        anim.transform.localRotation = uprightModelRotation * Quaternion.Euler(waterPitch, 0f, 0f);
    }

    private void OnDisable()
    {
        if (!RiverDivingUnlocked || anim == null)
            return;
        if (hasSwimming) anim.SetBool("Swimming", false);
        if (hasDiving) anim.SetBool("Diving", false);
        if (hasInWater) anim.SetBool("InWater", false);
        if (hasSwimSpeed) anim.SetFloat("SwimSpeed", 0f);
        if (anim.transform != transform)
            anim.transform.localRotation = uprightModelRotation;
        waterPitch = targetWaterPitch = waterPitchVelocity = 0f;
    }

    public void ResetMotionForTeleport()
    {
        velocity = Vector3.zero;
        moveDir = Vector3.zero;
        currentSpeed = 0f;
    }
}

