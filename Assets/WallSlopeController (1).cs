using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
public class WallSlopeController : MonoBehaviour
{
    [SerializeField] private float timeToApex = 0.35f;
    [SerializeField] private float timeToFall = 0.25f;
    [SerializeField] private float jumpHeight = 3f;

    [SerializeField] private float maxSpeed = 8f;
    [SerializeField] private float maxSpeedOnAir = 4f;
    [SerializeField] private float timeToReachMax = 0.3f;
    [SerializeField] private float timeToStop = 0.1f;
    [SerializeField] private float turnSpeed = 0.5f;
    [SerializeField] private float turnSpeedScalar = 2f;


    [SerializeField] private float walkableSlopeAngle = 45f;
    [SerializeField] private float wallMinAngle = 80f;
    [SerializeField] private float wallMaxAngle = 100f;


    [SerializeField] private float wallSlideSpeed = 2f;


    [Range(0.1f, 1f)] [SerializeField] private float slopeClimbSpeedMultiplier = 0.6f;
    [SerializeField] private float steepSlideSpeed = 12f;
    [SerializeField] private float steepSlideAcceleration = 30f;
    [SerializeField] private float slideSpeedMultiplier = 1.75f;
    [SerializeField] private float slideAcceleration = 25f;

    private float Acceleration(bool grounded) => (grounded ? maxSpeed : maxSpeedOnAir) / timeToReachMax;
    private float Deceleration(bool grounded) => (grounded ? maxSpeed : maxSpeedOnAir) / timeToStop;
    private float TurnRate => (maxSpeed * turnSpeedScalar) / turnSpeed;
    private float RiseG => 2f * jumpHeight / (timeToApex * timeToApex);
    private float FallG => 2f * jumpHeight / (timeToFall * timeToFall);
    private float JumpVelocity => 2f * jumpHeight / timeToApex;

    private Rigidbody rb;

    private float input;
    private bool jumpQueued;
    private bool slideHeld;

    private bool hasGround, hasSteep, hasWall;
    private Vector3 groundNormal, steepNormal, wallNormal;
    private float groundAngle;

    private string stateLabel = "Air";

    private void OnValidate()
    {
        slideSpeedMultiplier = Mathf.Max(1.1f, slideSpeedMultiplier);
        wallMinAngle = Mathf.Max(walkableSlopeAngle + 1f, wallMinAngle);
        wallMaxAngle = Mathf.Max(wallMinAngle, wallMaxAngle);
    }

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.useGravity = false;
        rb.constraints = RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotation;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.sleepThreshold = 0f;

        var mat = new PhysicsMaterial("Frictionless")
        {
            dynamicFriction = 0f,
            staticFriction = 0f,
            bounciness = 0f,
            frictionCombine = PhysicsMaterialCombine.Minimum,
            bounceCombine = PhysicsMaterialCombine.Minimum
        };
        GetComponent<CapsuleCollider>().sharedMaterial = mat;
    }

    private void Update()
    {
        var kb = Keyboard.current;
        if (kb == null) return;

        input = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1f : 0f)
              - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1f : 0f);
        if (kb.spaceKey.wasPressedThisFrame) jumpQueued = true;
        slideHeld = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
    }


    private void OnCollisionEnter(Collision collision) => CollectContacts(collision);
    private void OnCollisionStay(Collision collision) => CollectContacts(collision);

    private void CollectContacts(Collision collision)
    {
        for (int i = 0; i < collision.contactCount; i++)
        {
            Vector3 n = collision.GetContact(i).normal;
            float angle = Vector3.Angle(n, Vector3.up);

            if (angle <= walkableSlopeAngle + 0.01f)
            {
                if (!hasGround || angle < groundAngle)
                {
                    hasGround = true;
                    groundNormal = n;
                    groundAngle = angle;
                }
            }
            else if (angle < wallMinAngle)
            {
                hasSteep = true;
                steepNormal = n;
            }
            else if (angle <= wallMaxAngle)
            {
                hasWall = true;
                wallNormal = n;
            }
        }
    }


    private void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        Vector3 v = rb.linearVelocity;

        bool grounded = hasGround && Vector3.Dot(v, groundNormal) <= 0.1f;

        if (grounded && jumpQueued)
        {
            v.y = JumpVelocity;
            grounded = false;
        }
        jumpQueued = false;

        bool onSteep = hasSteep && !hasGround;

        stateLabel = "Air";

        if (onSteep)
        {
            Vector3 down = Vector3.ProjectOnPlane(Vector3.down, steepNormal).normalized;
            v = Vector3.MoveTowards(v, down * steepSlideSpeed, steepSlideAcceleration * dt);
            stateLabel = "Steep Slide";
        }
        else if (grounded)
        {
            v = GroundMove(v, dt);
        }
        else
        {
            v = AirMove(v, dt);
        }

        if (hasSteep && hasGround && v.x * steepNormal.x < 0f)
            v.x = 0f;

        if (hasWall && !onSteep)
        {
            if (v.x * wallNormal.x < -0.001f)
            {
                v.x = 0f;
                stateLabel = "Wall Stop";
            }

            bool holdingTowardWall = input * wallNormal.x < 0f;
            if (!hasGround && !grounded && holdingTowardWall && v.y < -wallSlideSpeed)
            {
                v.y = -wallSlideSpeed;
                stateLabel = "Wall Slide";
            }
        }

        rb.linearVelocity = v;

        hasGround = hasSteep = hasWall = false;
    }

    private Vector3 GroundMove(Vector3 v, float dt)
    {
        bool onSlope = groundAngle > 0.5f;

        float into = Vector3.Dot(v, groundNormal);
        if (into < 0f) v -= groundNormal * into;

        if (!onSlope)
        {
            stateLabel = "Ground";
            v.x = Mathf.MoveTowards(v.x, maxSpeed * input, ChooseAccel(input, v.x, true) * dt);
            return v;
        }

        if (slideHeld)
        {
            Vector3 down = Vector3.ProjectOnPlane(Vector3.down, groundNormal).normalized;
            v = Vector3.MoveTowards(v, down * (maxSpeed * slideSpeedMultiplier), slideAcceleration * dt);
            stateLabel = "Slope Slide (shift)";
            return v;
        }

        Vector3 dir = Vector3.ProjectOnPlane(Vector3.right, groundNormal).normalized;
        float speedScale = 1f;
        bool climbing = Mathf.Abs(input) > 0f && dir.y * input > 0f;
        if (climbing)
        {
            speedScale = Mathf.Lerp(1f, slopeClimbSpeedMultiplier, groundAngle / walkableSlopeAngle);
        }

        Vector3 target = dir * (maxSpeed * input * speedScale);
        float along = Vector3.Dot(v, dir);
        v = Vector3.MoveTowards(v, target, ChooseAccel(input, along, true) * dt);
        stateLabel = climbing ? "Slope Climb" : "Slope Walk";
        return v;
    }

    private Vector3 AirMove(Vector3 v, float dt)
    {
        v.x = Mathf.MoveTowards(v.x, maxSpeedOnAir * input, ChooseAccel(input, v.x, false) * dt);
        v.y -= (v.y < 0f ? FallG : RiseG) * dt;
        return v;
    }

    private float ChooseAccel(float inputValue, float alongVelocity, bool grounded)
    {
        if (Mathf.Abs(inputValue) > 0f)
        {
            bool isTurning = inputValue * alongVelocity < -0.01f;
            return isTurning ? TurnRate : Acceleration(grounded);
        }
        return Deceleration(grounded);
    }

    private void OnGUI()
    {
        GUI.Label(new Rect(10, 10, 400, 24), $"State: {stateLabel}   v = {rb.linearVelocity}");
    }
}
