using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Small third-person controller for the fairy-world prototype.
/// WASD moves, Shift sprints with the imported run clip, Space jumps or climbs while flying, and Tab toggles flight. Q dodges in either form; an attack evaded at the start of the dodge opens a brief perfect-dodge counter.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public sealed class Player : MonoBehaviour
{
    private const string RunAnimationClipName = "Armature|running|baselayer";

    public struct MotionSnapshot
    {
        public Vector3 Position;
        public Quaternion Rotation;
        public Vector3 Velocity;
        public Vector3 VisualLocalPosition;
        public Quaternion VisualLocalRotation;
        public bool IsFlying;
        public bool IsFairyFormActive;
        public bool IsGrounded;
        public bool IsWalking;
        public bool IsSprinting;
        public bool IsJumping;
        public bool IsDodging;
        public float LocomotionCycle;
        public float LocomotionSpeed;
        public float FlightPoseBlend;
    }

    [Header("Movement")]
    [SerializeField] private float walkSpeed = 4.8f;
    [SerializeField] private float sprintSpeed = 7.4f;
    [SerializeField, Min(0.1f)] private float flightSpeed = 8.2f;
    [SerializeField, Min(0.1f)] private float flightVerticalSpeed = 4.6f;
    [SerializeField, Min(0.1f)] private float flightAcceleration = 18f;
    [SerializeField, Min(0.1f)] private float flightDeceleration = 24f;
    [SerializeField, Min(0.1f)] private float flightVerticalAcceleration = 13f;
    [SerializeField] private float jumpHeight = 1.15f;
    [SerializeField] private float gravity = 22f;
    [SerializeField] private float turnSpeed = 720f;
    [Range(1f, 1.75f)] [SerializeField] private float sprintAnimationMultiplier = 1.35f;

    [Header("Ground Surface")]
    [SerializeField, Range(35f, 70f)] private float maxWalkableSlope = 58f;
    [SerializeField, Min(0.05f)] private float groundProbeExtraDistance = 0.25f;
    [SerializeField] private LayerMask groundMask = ~0;

    [Header("Human Dodge")]
    [SerializeField, Min(0.1f)] private float humanDodgeSpeed = 8.5f;
    [SerializeField, Min(0.05f)] private float humanDodgeDuration = 0.20f;
    [SerializeField, Min(0f)] private float humanDodgeInvulnerabilityDuration = 0.16f;
    [SerializeField, Min(0f)] private float humanDodgeCooldown = 1.10f;

    [Header("Fairy Dodge")]
    [SerializeField, Min(0.1f)] private float fairyDodgeSpeed = 19f;
    [SerializeField, Min(0.05f)] private float fairyDodgeDuration = 0.30f;
    [SerializeField, Min(0f)] private float fairyDodgeInvulnerabilityDuration = 0.48f;
    [SerializeField, Min(0f)] private float fairyDodgeCooldown = 0.82f;

    [Header("Perfect Dodge")]
    [SerializeField, Range(0.18f, 0.25f)] private float perfectDodgeWindow = 0.22f;
    [SerializeField, Min(0.1f)] private float perfectDodgeCounterWindow = 1.15f;
    [SerializeField, Range(0.05f, 0.8f)] private float perfectDodgeSlowMotionScale = 0.28f;
    [SerializeField, Min(0.05f)] private float perfectDodgeSlowMotionDuration = 0.72f;
    [SerializeField, Min(0f)] private float perfectDodgeSlowMotionFadeIn = 0.06f;
    [SerializeField, Min(0f)] private float perfectDodgeSlowMotionFadeOut = 0.18f;
    [SerializeField, Min(0.1f)] private float perfectDodgeFeedbackDuration = 0.78f;

    [Header("Perfect Parry")]
    [SerializeField, Min(0.05f)] private float parryWindowDuration = 0.20f;
    [SerializeField, Min(0.1f)] private float parryCooldown = 0.65f;
    [SerializeField, Min(0.1f)] private float parryCounterWindow = 1.0f;
    [SerializeField, Range(0.05f, 0.8f)] private float parrySlowMotionScale = 0.22f;
    [SerializeField, Min(0.03f)] private float parryHitStopDuration = 0.10f;

    [Header("Ground Jump Aerial Combat")]
    [SerializeField, Min(0.1f)] private float aerialDashSpeed = 15f;
    [SerializeField, Min(0.05f)] private float aerialDashDuration = 0.18f;
    [SerializeField, Min(0.1f)] private float aerialDashCooldown = 0.75f;
    [SerializeField, Min(0.1f)] private float diveStrikeSpeed = 19f;
    [SerializeField, Min(0.1f)] private float diveStrikeDamage = 28f;
    [SerializeField, Min(0.1f)] private float diveStrikeRadius = 3.2f;
    [SerializeField, Min(0f)] private float diveStrikeMinHeight = 1.0f;

    [Header("Visual")]
    [SerializeField] private Transform visualRoot;
    [SerializeField] private string characterName = "Фая";

    [Header("Flight Pose")]
    [SerializeField, Range(0.5f, 8f)] private float flightPoseBlendSpeed = 3.5f;
    [SerializeField, Range(0f, 50f)] private float hoverArmSpread = 28f;
    [SerializeField, Range(0f, 35f)] private float hoverKneeBend = 17f;
    [SerializeField, Range(0f, 25f)] private float hoverForwardLean = 8f;
    [SerializeField, Range(0f, 1f)] private float flightWingMotion = 0.72f;

    private CharacterController controller;
    private Camera mainCamera;
    private CombatHealth combatHealth;
    private CombatFeedback combatFeedback;
    private FairyMagic fairyMagic;
    private TrueAwakening trueAwakening;
    private ClimbingSystem climbingSystem;
    private StarRiftAbility starRiftAbility;
    private DialogueManager dialogueManager;
    private BattleDirector battleDirector;
    private DarkFayaEncounter darkFayaEncounter;
    private TrailRenderer dodgeTrail;
    private Material dodgeTrailMaterial;
    private ProceduralHeroine heroine;
    private Material runtimeMaterial;
    private Animation walkAnimation;
    private AnimationClip runAnimationClip;
    private AnimationState locomotionState;
    private AnimationState walkLocomotionState;
    private AnimationState runLocomotionState;
    private Transform leftUpperLeg;
    private Transform rightUpperLeg;
    private Transform leftLowerLeg;
    private Transform rightLowerLeg;
    private Transform leftArm;
    private Transform rightArm;
    private Transform leftForeArm;
    private Transform rightForeArm;
    private Transform spine;

    private Quaternion leftUpperLegRest;
    private Quaternion rightUpperLegRest;
    private Quaternion leftLowerLegRest;
    private Quaternion rightLowerLegRest;
    private Quaternion leftArmRest;
    private Quaternion rightArmRest;
    private Quaternion leftForeArmRest;
    private Quaternion rightForeArmRest;
    private Quaternion spineRest;
    private float flightPoseBlend;
    private float magicCastCharge;
    private float magicCastStrike;
    private bool magicCastPoseResetPending;
    private Vector3 visualRestPosition;
    private Quaternion visualRestRotation;
    private float damageReactionStartedAt = -1f;
    private float damageReactionStrength;
    private float verticalVelocity;
    private Vector3 flightPlanarVelocity;
    private float flightVerticalVelocity;
    private float locomotionAnimationSpeed = 1f;
    private bool isFlying;
    private bool isFairyFormActive;
    private bool isAnnaFormActive;
    private bool isJogging;
    private bool isDodging;
    private Vector3 dodgeDirection;
    private float activeDodgeSpeed;
    private float dodgeEndsAt;
    private float nextDodgeTime;
    private float perfectDodgeWindowEndsAt;
    private float perfectDodgeCounterExpiresAt;
    private float perfectDodgeFeedbackStartedAt = -1f;
    private float perfectDodgeTrailEmissionEndsAt;
    private bool perfectDodgeTriggeredThisDodge;
    private bool perfectDodgeTrailActive;
    private CombatTimeEffects.Handle perfectDodgeTimeHandle;
    private float parryWindowEndsAt;
    private float nextParryTime;
    private float parryCounterExpiresAt;
    private bool parryTriggered;
    private bool isAerialDashing;
    private Vector3 aerialDashDirection;
    private float aerialDashEndsAt;
    private float nextAerialDashTime;
    private bool isDiveStriking;
    private float diveStartHeight;
    private bool aerialActionUsedSinceGrounded;
    private bool ultimateCinematicLock;

    public bool IsFlying => isFlying;
    public bool IsClimbing => climbingSystem != null && climbingSystem.IsClimbing;
    public bool IsParrying => parryWindowEndsAt > 0f && Time.time <= parryWindowEndsAt && !parryTriggered;
    public bool IsAerialDashing => isAerialDashing;
    public bool IsDiveStriking => isDiveStriking;
    public bool IsDodging => isDodging;
    public bool IsDodgeReady => Time.time >= nextDodgeTime;
    public float DodgeCooldownRemaining => Mathf.Max(0f, nextDodgeTime - Time.time);
    public bool IsParryReady => Time.time >= nextParryTime;
    public float ParryCooldownRemaining => Mathf.Max(0f, nextParryTime - Time.time);
    public bool IsPerfectDodgeCounterActive => Time.unscaledTime < perfectDodgeCounterExpiresAt;
    public float PerfectDodgeCounterRemaining => Mathf.Max(0f, perfectDodgeCounterExpiresAt - Time.unscaledTime);
    public bool IsPerfectDodgeWindowActive => perfectDodgeWindowEndsAt > 0f &&
        !perfectDodgeTriggeredThisDodge && Time.time <= perfectDodgeWindowEndsAt;
    public float PerfectDodgeFeedbackStrength
    {
        get
        {
            if (perfectDodgeFeedbackStartedAt < 0f)
            {
                return 0f;
            }
            float elapsed = Time.unscaledTime - perfectDodgeFeedbackStartedAt;
            return elapsed < perfectDodgeFeedbackDuration
                ? Mathf.Clamp01(1f - elapsed / Mathf.Max(0.01f, perfectDodgeFeedbackDuration))
                : 0f;
        }
    }
    public bool IsFairyFormActive => isFairyFormActive;
    public bool IsAnnaFormActive => isAnnaFormActive;
    public string CharacterName => characterName;
    public bool IsGrounded => controller != null && controller.isGrounded;
    public Transform VisualRoot => visualRoot;

    public void SetCinematicInvulnerable(bool enabled)
    {
        if (combatHealth == null) combatHealth = GetComponent<CombatHealth>();
        if (combatHealth != null) combatHealth.SetCinematicInvulnerable(enabled);
    }

    public void SetUltimateCinematicLock(bool locked)
    {
        ultimateCinematicLock = locked;
        if (locked)
        {
            if (isDodging) EndDodge();
            isAerialDashing = false;
            isDiveStriking = false;
            parryWindowEndsAt = 0f;
        }
    }

    public void SetMagicCastPose(float charge, float strike)
    {
        float nextCharge = Mathf.Clamp01(charge);
        float nextStrike = Mathf.Clamp01(strike);
        bool wasActive = magicCastCharge > 0.001f || magicCastStrike > 0.001f;
        bool isActive = nextCharge > 0.001f || nextStrike > 0.001f;
        if (wasActive && !isActive)
        {
            magicCastPoseResetPending = true;
        }
        else if (isActive)
        {
            magicCastPoseResetPending = false;
        }

        magicCastCharge = nextCharge;
        magicCastStrike = nextStrike;
    }

    public MotionSnapshot CaptureMotionSnapshot()
    {
        Vector3 velocity = controller != null ? controller.velocity : Vector3.zero;
        Vector3 planarVelocity = velocity;
        planarVelocity.y = 0f;
        bool grounded = controller != null && controller.isGrounded;
        bool walking = !isFlying && grounded && planarVelocity.sqrMagnitude > 0.04f;
        float animationCycle = locomotionState != null
            ? Mathf.Repeat(locomotionState.normalizedTime, 1f)
            : Mathf.Repeat(Time.time, 1f);

        return new MotionSnapshot
        {
            Position = transform.position,
            Rotation = transform.rotation,
            Velocity = velocity,
            VisualLocalPosition = visualRoot != null ? visualRoot.localPosition : Vector3.zero,
            VisualLocalRotation = visualRoot != null ? visualRoot.localRotation : Quaternion.identity,
            IsFlying = isFlying,
            IsFairyFormActive = isFairyFormActive,
            IsGrounded = grounded,
            IsWalking = walking,
            IsSprinting = walking && IsSprintKeyHeld(),
            IsJumping = !isFlying && !grounded && velocity.y > 0.05f,
            IsDodging = isDodging,
            LocomotionCycle = animationCycle,
            LocomotionSpeed = locomotionAnimationSpeed,
            FlightPoseBlend = flightPoseBlend
        };
    }

    public void SetVisualRoot(Transform root)
    {
        if (root == null)
        {
            return;
        }

        if (visualRoot != null && visualRoot != root)
        {
            if (walkAnimation != null)
            {
                walkAnimation.Stop();
            }
            visualRoot.gameObject.SetActive(false);
        }

        visualRoot = root;
        if (!visualRoot.gameObject.activeSelf)
        {
            visualRoot.gameObject.SetActive(true);
        }
        visualRestPosition = visualRoot.localPosition;
        visualRestRotation = visualRoot.localRotation;
        CacheWalkAnimation();
    }

    public void SetCharacterForm(string displayName, bool annaFormActive)
    {
        if (!string.IsNullOrWhiteSpace(displayName))
        {
            characterName = displayName;
        }
        isAnnaFormActive = annaFormActive;
    }

    public bool TryConsumePerfectDodgeCounter()
    {
        if ((!IsPerfectDodgeCounterActive && Time.unscaledTime >= parryCounterExpiresAt) || IsGameplayControlBlocked() ||
            (combatHealth != null && !combatHealth.IsAlive))
        {
            return false;
        }

        perfectDodgeCounterExpiresAt = 0f;
        parryCounterExpiresAt = 0f;
        return true;
    }

    public void SetFairyFormActive(bool active)
    {
        isFairyFormActive = active;
        if (!isFairyFormActive)
        {
            if (dodgeTrail != null)
            {
                dodgeTrail.emitting = false;
                dodgeTrail.Clear();
            }
            if (isFlying)
            {
                isFlying = false;
                verticalVelocity = -2f;
                flightPlanarVelocity = Vector3.zero;
                flightVerticalVelocity = 0f;
            }
        }
    }

    public void ReactToDamage(float amount)
    {
        damageReactionStartedAt = Time.unscaledTime;
        damageReactionStrength = Mathf.Clamp(amount / 25f, 0.4f, 1f);
    }

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        if (controller != null) controller.slopeLimit = Mathf.Max(controller.slopeLimit, maxWalkableSlope);
        mainCamera = Camera.main;
        combatHealth = GetComponent<CombatHealth>();
        combatFeedback = GetComponent<CombatFeedback>();
        fairyMagic = GetComponent<FairyMagic>();
        trueAwakening = GetComponent<TrueAwakening>();
        climbingSystem = GetComponent<ClimbingSystem>();
        if (climbingSystem == null) climbingSystem = gameObject.AddComponent<ClimbingSystem>();
        starRiftAbility = GetComponent<StarRiftAbility>();
        if (starRiftAbility == null) starRiftAbility = gameObject.AddComponent<StarRiftAbility>();
        heroine = GetComponent<ProceduralHeroine>();
        dialogueManager = DialogueManager.Instance;
        battleDirector = FindObjectOfType<BattleDirector>();
        darkFayaEncounter = FindObjectOfType<DarkFayaEncounter>();
        CacheRunAnimationClip();

        if (GetComponent<UltimateEnergy>() == null) gameObject.AddComponent<UltimateEnergy>();
        if (GetComponent<UltimateController>() == null) gameObject.AddComponent<UltimateController>();

        if (visualRoot == null && transform.childCount > 0)
        {
            visualRoot = transform.GetChild(0);
        }

        if (visualRoot != null)
        {
            visualRestPosition = visualRoot.localPosition;
            visualRestRotation = visualRoot.localRotation;
            if (visualRoot.GetComponentInChildren<SkinnedMeshRenderer>(true) == null)
            {
                ApplyFairyMaterial();
            }
            CacheWalkAnimation();
        }
    }

    private void OnEnable()
    {
        if (combatHealth == null)
        {
            combatHealth = GetComponent<CombatHealth>();
        }
        if (combatHealth != null)
        {
            combatHealth.DamageAvoided -= HandleDamageAvoided;
            combatHealth.DamageAvoided += HandleDamageAvoided;
        }
    }

    private void Start()
    {
        if (combatHealth == null)
        {
            combatHealth = GetComponent<CombatHealth>();
        }
        if (combatHealth == null)
        {
            combatHealth = gameObject.AddComponent<CombatHealth>();
        }
        if (combatHealth != null)
        {
            combatHealth.DamageAvoided -= HandleDamageAvoided;
            combatHealth.DamageAvoided += HandleDamageAvoided;
        }
    }

    private void Update()
    {
        if (trueAwakening == null) trueAwakening = GetComponent<TrueAwakening>();
        if (IsGameplayControlBlocked())
        {
            if (isDodging) EndDodge();
            isAerialDashing = false;
            isDiveStriking = false;
            parryWindowEndsAt = 0f;
            UpdatePerfectDodgeTrail();
            return;
        }

        if (mainCamera == null)
        {
            mainCamera = Camera.main;
        }

        if (Input.GetKeyDown(KeyCode.Tab) && !IsClimbing)
        {
            ToggleFlight();
        }

        Vector2 input = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        input = Vector2.ClampMagnitude(input, 1f);
        Vector3 moveDirection = GetCameraRelativeDirection(input);

        bool startedClimbing = !isFlying && Input.GetKeyDown(KeyCode.Space) &&
            climbingSystem != null && climbingSystem.TryBeginClimb();
        if (IsClimbing)
        {
            if (!startedClimbing)
                climbingSystem.Tick(input);
            UpdateLocomotionAnimation();
            AnimateVisual();
            UpdatePerfectDodgeTrail();
            return;
        }
        if (climbingSystem != null && !startedClimbing)
            climbingSystem.Tick(input);

        if (Input.GetKeyDown(KeyCode.Q))
        {
            BeginDodge(moveDirection);
        }
        if (Input.GetKeyDown(KeyCode.F))
        {
            BeginParry();
        }
        if (Input.GetKeyDown(KeyCode.E) && starRiftAbility != null)
        {
            starRiftAbility.TryActivate(moveDirection);
        }
        if (!isFlying && !controller.isGrounded && Input.GetKeyDown(KeyCode.LeftAlt))
        {
            BeginAerialDash(moveDirection);
        }
        if (!isFlying && !controller.isGrounded && (Input.GetKeyDown(KeyCode.LeftControl) || Input.GetKeyDown(KeyCode.RightControl)))
        {
            BeginDiveStrike();
        }

        if (IsUsableDirection(moveDirection) && !isDodging)
        {
            Quaternion targetRotation = Quaternion.LookRotation(moveDirection.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation,
                targetRotation,
                turnSpeed * Time.deltaTime);
        }

        if (isDodging)
        {
            UpdateDodge();
        }
        else if (isDiveStriking)
        {
            UpdateDiveStrike();
        }
        else if (isAerialDashing)
        {
            UpdateAerialDash();
        }
        else if (isFlying)
        {
            MoveInFlight(moveDirection);
        }
        else
        {
            MoveOnGround(moveDirection);
        }

        UpdateLocomotionAnimation();
        AnimateVisual();
        UpdatePerfectDodgeTrail();
        if (controller != null && controller.isGrounded)
        {
            aerialActionUsedSinceGrounded = false;
            isDiveStriking = false;
        }
    }


    private void BeginParry()
    {
        if (Time.time < nextParryTime || IsGameplayControlBlocked() || isDodging ||
            (combatHealth != null && !combatHealth.IsAlive))
            return;

        parryTriggered = false;
        parryWindowEndsAt = Time.time + Mathf.Max(0.05f, parryWindowDuration);
        nextParryTime = Time.time + Mathf.Max(0.1f, parryCooldown);
        if (combatFeedback == null) combatFeedback = GetComponent<CombatFeedback>();
        if (combatFeedback != null) combatFeedback.PlayMagicBurst(8, true, 0.025f, 0.045f);
    }

    public bool TryHandleParry(Component attacker, bool parryable)
    {
        if (!parryable || !IsParrying || parryTriggered || !isActiveAndEnabled ||
            IsGameplayControlBlocked() || (combatHealth != null && !combatHealth.IsAlive))
            return false;

        parryTriggered = true;
        parryWindowEndsAt = 0f;
        parryCounterExpiresAt = Time.unscaledTime + Mathf.Max(0.1f, parryCounterWindow);

        if (attacker != null)
        {
            EnemyAgent enemy = attacker.GetComponentInParent<EnemyAgent>();
            if (enemy != null) enemy.ApplyParryStagger(0.75f);
            DarkFayaAgent darkBoss = attacker.GetComponentInParent<DarkFayaAgent>();
            if (darkBoss != null) darkBoss.ApplyParryStagger(0.45f);
        }

        CombatTimeEffects.RequestHitStop(this, parryHitStopDuration, 0.08f, 0.06f);
        CombatTimeEffects.RequestSlowMotion(this, parrySlowMotionScale, 0.28f, 0.025f, 0.12f);
        if (combatFeedback == null) combatFeedback = GetComponent<CombatFeedback>();
        if (combatFeedback != null)
        {
            combatFeedback.PlayPerfectCounterImpact();
            combatFeedback.PlayMagicBurst(24, true, 0.10f, 0.16f);
        }
        if (fairyMagic == null) fairyMagic = GetComponent<FairyMagic>();
        if (fairyMagic != null) fairyMagic.PlayPerfectParryCue();
        UltimateEnergy ultimateEnergy = GetComponent<UltimateEnergy>();
        if (ultimateEnergy != null) ultimateEnergy.AddEnergy(15f);
        FairyDomain.TriggerParryPulse(transform.position);
        return true;
    }


    private void BeginAerialDash(Vector3 requestedDirection)
    {
        if (isDodging || isAerialDashing || isDiveStriking || aerialActionUsedSinceGrounded ||
            Time.time < nextAerialDashTime || controller == null)
            return;

        Vector3 direction = requestedDirection;
        if (!IsUsableDirection(direction))
            direction = mainCamera != null ? mainCamera.transform.forward : transform.forward;
        direction = Vector3.ProjectOnPlane(direction, Vector3.up);
        if (!IsUsableDirection(direction)) direction = transform.forward;

        aerialDashDirection = direction.normalized;
        isAerialDashing = true;
        aerialActionUsedSinceGrounded = true;
        aerialDashEndsAt = Time.time + Mathf.Max(0.05f, aerialDashDuration);
        nextAerialDashTime = Time.time + Mathf.Max(0.1f, aerialDashCooldown);
        verticalVelocity = Mathf.Max(0f, verticalVelocity);
        if (combatFeedback == null) combatFeedback = GetComponent<CombatFeedback>();
        if (combatFeedback != null) combatFeedback.PlayMagicBurst(12, true, 0.035f, 0.06f);
    }

    private void UpdateAerialDash()
    {
        if (controller == null || !controller.enabled)
        {
            isAerialDashing = false;
            return;
        }

        verticalVelocity -= gravity * Time.deltaTime;
        Vector3 dashVelocity = aerialDashDirection * aerialDashSpeed + Vector3.up * verticalVelocity;
        controller.Move(dashVelocity * Time.deltaTime);
        if (Time.time >= aerialDashEndsAt || controller.isGrounded)
            isAerialDashing = false;
    }

    private void BeginDiveStrike()
    {
        if (isDodging || isDiveStriking || isAerialDashing || controller == null || controller.isGrounded)
            return;

        RaycastHit groundHit;
        if (!Physics.Raycast(transform.position + Vector3.up * 0.2f, Vector3.down, out groundHit,
            100f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ||
            transform.position.y - groundHit.point.y < diveStrikeMinHeight)
            return;

        isDiveStriking = true;
        isAerialDashing = false;
        aerialActionUsedSinceGrounded = true;
        diveStartHeight = transform.position.y;
        verticalVelocity = -Mathf.Max(6f, diveStrikeSpeed);
        if (combatFeedback == null) combatFeedback = GetComponent<CombatFeedback>();
        if (combatFeedback != null) combatFeedback.PlayMagicBurst(14, true, 0.045f, 0.07f);
    }

    private void UpdateDiveStrike()
    {
        if (controller == null || !controller.enabled)
        {
            isDiveStriking = false;
            return;
        }

        verticalVelocity = -Mathf.Max(6f, diveStrikeSpeed);
        CollisionFlags flags = controller.Move(Vector3.down * diveStrikeSpeed * Time.deltaTime);
        if ((flags & CollisionFlags.Below) != 0 || controller.isGrounded)
        {
            ResolveDiveStrikeImpact();
            isDiveStriking = false;
            verticalVelocity = -2f;
        }
    }

    private void ResolveDiveStrikeImpact()
    {
        float height = Mathf.Max(0f, diveStartHeight - transform.position.y);
        float damage = diveStrikeDamage * Mathf.Lerp(1f, 1.35f, Mathf.Clamp01(height / 10f));
        Collider[] hits = Physics.OverlapSphere(transform.position + Vector3.up * 0.35f,
            diveStrikeRadius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        HashSet<CombatHealth> damagedTargets = new HashSet<CombatHealth>();

        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i] == null) continue;
            EnemyAgent enemy = hits[i].GetComponentInParent<EnemyAgent>();
            DarkFayaAgent darkBoss = hits[i].GetComponentInParent<DarkFayaAgent>();
            CombatHealth targetHealth = enemy != null ? enemy.Health : (darkBoss != null ? darkBoss.Health : null);
            if (targetHealth != null && targetHealth != combatHealth && damagedTargets.Add(targetHealth))
                targetHealth.TakeDamage(damage, this, false);
        }

        if (damagedTargets.Count > 0)
            FairyDomain.AddResonance(20f, transform.position);
        if (combatFeedback == null) combatFeedback = GetComponent<CombatFeedback>();
        if (combatFeedback != null) combatFeedback.PlayMagicBurst(30, true, 0.14f, 0.20f);
        CombatTimeEffects.RequestHitStop(this, 0.07f, 0.12f, 0.08f);
    }

    private void BeginDodge(Vector3 requestedDirection)
    {
        if (controller == null || isDodging || isAerialDashing || isDiveStriking || Time.time < nextDodgeTime ||
            (combatHealth != null && !combatHealth.IsAlive))
        {
            return;
        }

        dodgeDirection = Vector3.ProjectOnPlane(requestedDirection, Vector3.up);
        if (!IsUsableDirection(dodgeDirection))
        {
            dodgeDirection = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        }
        if (!IsUsableDirection(dodgeDirection))
        {
            dodgeDirection = Vector3.forward;
        }
        dodgeDirection.Normalize();

        bool fairyDodge = isFairyFormActive;
        activeDodgeSpeed = fairyDodge ? fairyDodgeSpeed : humanDodgeSpeed;
        if (trueAwakening != null && trueAwakening.IsAwakened) activeDodgeSpeed *= 1.28f;
        float duration = fairyDodge ? fairyDodgeDuration : humanDodgeDuration;
        float invulnerabilityDuration = fairyDodge
            ? fairyDodgeInvulnerabilityDuration
            : humanDodgeInvulnerabilityDuration;
        float cooldown = fairyDodge ? fairyDodgeCooldown : humanDodgeCooldown;

        isDodging = true;
        dodgeEndsAt = Time.time + duration;
        perfectDodgeWindowEndsAt = Time.time + Mathf.Clamp(perfectDodgeWindow, 0.18f, 0.25f);
        perfectDodgeTriggeredThisDodge = false;
        perfectDodgeCounterExpiresAt = 0f;
        nextDodgeTime = Time.time + cooldown;
        if (combatHealth == null)
        {
            combatHealth = GetComponent<CombatHealth>();
        }
        float activeInvulnerabilityDuration = Mathf.Max(
            invulnerabilityDuration,
            Mathf.Clamp(perfectDodgeWindow, 0.18f, 0.25f));
        if (combatHealth != null && activeInvulnerabilityDuration > 0f)
        {
            combatHealth.GrantTemporaryInvulnerability(activeInvulnerabilityDuration);
        }

        transform.rotation = Quaternion.LookRotation(dodgeDirection, Vector3.up);
        if (fairyDodge)
        {
            CreateDodgeTrail();
            SetDodgeTrailAppearance(false);
            if (dodgeTrail != null)
            {
                dodgeTrail.Clear();
                dodgeTrail.emitting = true;
            }

            if (combatFeedback == null)
            {
                combatFeedback = GetComponent<CombatFeedback>();
            }
            if (combatFeedback != null)
            {
                combatFeedback.PlayMagicBurst(14, true);
            }
        }
        else if (dodgeTrail != null)
        {
            dodgeTrail.emitting = false;
            dodgeTrail.Clear();
        }
    }

    private void UpdateDodge()
    {
        if (controller == null)
        {
            EndDodge();
            return;
        }

        float deltaTime = Time.deltaTime;
        if (isFlying)
        {
            controller.Move(dodgeDirection * activeDodgeSpeed * deltaTime);
            verticalVelocity = 0f;
        }
        else
        {
            if (controller.isGrounded && verticalVelocity < 0f)
            {
                verticalVelocity = -2f;
            }
            verticalVelocity -= gravity * deltaTime;
            Vector3 velocity = dodgeDirection * activeDodgeSpeed + Vector3.up * verticalVelocity;
            controller.Move(velocity * deltaTime);
        }

        if (Time.time >= dodgeEndsAt)
        {
            EndDodge();
        }
    }

    private void EndDodge()
    {
        isDodging = false;
        if (dodgeTrail != null && !perfectDodgeTrailActive)
        {
            dodgeTrail.emitting = false;
        }
    }

    private void HandleDamageAvoided(CombatHealth source, float amount)
    {
        if (source != combatHealth || !isActiveAndEnabled || perfectDodgeTriggeredThisDodge ||
            perfectDodgeWindowEndsAt <= 0f || Time.time > perfectDodgeWindowEndsAt ||
            (combatHealth != null && !combatHealth.IsAlive))
        {
            return;
        }

        perfectDodgeTriggeredThisDodge = true;
        perfectDodgeCounterExpiresAt = Time.unscaledTime + Mathf.Max(0.1f, perfectDodgeCounterWindow);
        perfectDodgeFeedbackStartedAt = Time.unscaledTime;
        CombatTimeEffects.Release(perfectDodgeTimeHandle);
        perfectDodgeTimeHandle = CombatTimeEffects.RequestSlowMotion(
            this,
            perfectDodgeSlowMotionScale,
            perfectDodgeSlowMotionDuration,
            perfectDodgeSlowMotionFadeIn,
            perfectDodgeSlowMotionFadeOut);

        if (combatFeedback == null)
        {
            combatFeedback = GetComponent<CombatFeedback>();
        }
        if (combatFeedback != null)
        {
            combatFeedback.PlayPerfectDodge(0.055f, 0.18f);
        }

        if (fairyMagic == null)
        {
            fairyMagic = GetComponent<FairyMagic>();
        }
        if (fairyMagic != null)
        {
            fairyMagic.PlayPerfectDodgeCue();
        }

        TriggerPerfectDodgeTrail();
    }

    private void TriggerPerfectDodgeTrail()
    {
        CreateDodgeTrail();
        if (dodgeTrail == null)
        {
            return;
        }

        SetDodgeTrailAppearance(true);
        dodgeTrail.Clear();
        dodgeTrail.emitting = true;
        perfectDodgeTrailActive = true;
        perfectDodgeTrailEmissionEndsAt = Time.unscaledTime + 0.24f;
    }

    private void SetDodgeTrailAppearance(bool perfectDodge)
    {
        if (dodgeTrail == null)
        {
            return;
        }

        dodgeTrail.startWidth = perfectDodge ? 0.62f : 0.54f;
        dodgeTrail.startColor = perfectDodge
            ? new Color(0.78f, 0.50f, 1f, 0.98f)
            : new Color(0.24f, 1f, 0.92f, 0.98f);
        dodgeTrail.endColor = perfectDodge
            ? new Color(0.46f, 0.16f, 0.92f, 0f)
            : new Color(0.54f, 0.42f, 1f, 0f);
        if (dodgeTrailMaterial != null)
        {
            dodgeTrailMaterial.color = perfectDodge
                ? new Color(0.70f, 0.28f, 1f, 0.92f)
                : new Color(0.32f, 0.92f, 1f, 0.86f);
        }
    }

    private void UpdatePerfectDodgeTrail()
    {
        if (perfectDodgeTrailActive && Time.unscaledTime >= perfectDodgeTrailEmissionEndsAt)
        {
            perfectDodgeTrailActive = false;
            if (dodgeTrail != null)
            {
                dodgeTrail.emitting = false;
            }
        }
    }

    private bool IsGameplayControlBlocked()
    {
        if (ultimateCinematicLock)
        {
            return true;
        }
        if (Time.timeScale <= 0.001f)
        {
            return true;
        }

        if (dialogueManager == null)
        {
            dialogueManager = DialogueManager.Instance;
        }
        if (dialogueManager != null && dialogueManager.IsDialogueActive)
        {
            return true;
        }

        if (battleDirector == null)
        {
            battleDirector = FindObjectOfType<BattleDirector>();
        }
        if (battleDirector != null && battleDirector.IsCutscenePlaying)
        {
            return true;
        }

        if (darkFayaEncounter == null)
        {
            darkFayaEncounter = FindObjectOfType<DarkFayaEncounter>();
        }
        return darkFayaEncounter != null && darkFayaEncounter.IsCutscenePlaying;
    }

    private static bool IsUsableDirection(Vector3 direction)
    {
        float magnitudeSquared = direction.sqrMagnitude;
        return magnitudeSquared > 0.000001f &&
            !float.IsNaN(magnitudeSquared) && !float.IsInfinity(magnitudeSquared);
    }

    private Vector3 GetCameraRelativeDirection(Vector2 input)
    {
        Vector3 forward = mainCamera != null ? mainCamera.transform.forward : transform.forward;
        forward = Vector3.ProjectOnPlane(forward, Vector3.up);

        if (!IsUsableDirection(forward))
        {
            forward = Vector3.forward;
        }

        forward.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        if (!IsUsableDirection(right))
        {
            right = Vector3.right;
        }
        else
        {
            right.Normalize();
        }
        return Vector3.ClampMagnitude(forward * input.y + right * input.x, 1f);
    }

    private bool TryGetGroundSurface(out RaycastHit hit)
    {
        Vector3 origin = transform.TransformPoint(controller.center);
        float radius = Mathf.Max(0.08f, controller.radius * 0.78f);
        float castDistance = controller.height * 0.5f + groundProbeExtraDistance;
        return Physics.SphereCast(origin, radius, Vector3.down, out hit, castDistance,
            groundMask, QueryTriggerInteraction.Ignore);
    }

    private void MoveOnGround(Vector3 moveDirection)
    {
        RaycastHit groundHit;
        bool hasGround = TryGetGroundSurface(out groundHit);
        float contactDistance = controller.height * 0.5f - controller.radius * 0.72f + groundProbeExtraDistance;
        bool grounded = controller.isGrounded ||
            (hasGround && groundHit.distance <= contactDistance && verticalVelocity <= 0.1f);

        if (grounded && verticalVelocity < 0f)
        {
            // Keep a light downward bias so the capsule follows the terrain instead of bouncing over small seams.
            verticalVelocity = -2.5f;
        }

        if (grounded && Input.GetKeyDown(KeyCode.Space))
        {
            verticalVelocity = Mathf.Sqrt(jumpHeight * 2f * gravity);
            grounded = false;
        }

        Vector3 groundDirection = moveDirection;
        if (grounded && hasGround &&
            Vector3.Angle(groundHit.normal, Vector3.up) <= maxWalkableSlope &&
            moveDirection.sqrMagnitude > 0.0001f)
        {
            Vector3 projected = Vector3.ProjectOnPlane(moveDirection, groundHit.normal);
            if (projected.sqrMagnitude > 0.0001f)
                groundDirection = projected.normalized * moveDirection.magnitude;
        }

        verticalVelocity -= gravity * Time.deltaTime;
        float speed = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)
            ? sprintSpeed
            : walkSpeed;
        if (trueAwakening != null && trueAwakening.IsAwakened) speed *= 1.18f;

        Vector3 velocity = groundDirection * speed + Vector3.up * verticalVelocity;
        controller.Move(velocity * Time.deltaTime);
    }

    private void MoveInFlight(Vector3 moveDirection)
    {
        float deltaTime = Time.deltaTime;
        float awakeningFlightMultiplier = trueAwakening != null && trueAwakening.IsAwakened ? 1.22f : 1f;
        Vector3 targetPlanarVelocity = IsUsableDirection(moveDirection)
            ? moveDirection.normalized * flightSpeed * awakeningFlightMultiplier
            : Vector3.zero;
        float planarResponse = targetPlanarVelocity.sqrMagnitude > 0.001f
            ? flightAcceleration
            : flightDeceleration;
        flightPlanarVelocity = Vector3.MoveTowards(
            flightPlanarVelocity,
            targetPlanarVelocity,
            planarResponse * deltaTime);

        float verticalInput = 0f;
        if (Input.GetKey(KeyCode.Space)) verticalInput += 1f;
        if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)) verticalInput -= 1f;

        float targetVerticalVelocity = verticalInput * flightVerticalSpeed;
        flightVerticalVelocity = Mathf.MoveTowards(
            flightVerticalVelocity,
            targetVerticalVelocity,
            flightVerticalAcceleration * deltaTime);

        Vector3 velocity = flightPlanarVelocity + Vector3.up * flightVerticalVelocity;
        controller.Move(velocity * deltaTime);
        verticalVelocity = 0f;
    }

    private void ToggleFlight()
    {
        if (!isFairyFormActive)
        {
            isFlying = false;
            flightPlanarVelocity = Vector3.zero;
            flightVerticalVelocity = 0f;
            return;
        }

        isFlying = !isFlying;
        verticalVelocity = isFlying ? 0f : -2f;
        if (!isFlying)
        {
            flightPlanarVelocity = Vector3.zero;
            flightVerticalVelocity = 0f;
        }
    }

    private void AnimateVisual()
    {
        if (visualRoot == null)
        {
            return;
        }

        bool awakened = trueAwakening != null && trueAwakening.IsAwakened;
        float bobAmount = (isFlying ? 0.09f : (isJogging ? 0.045f : 0.025f)) * (awakened ? 1.38f : 1f);
        float bobFrequency = (isFlying ? 4.2f : (isJogging ? 3.5f : 2.1f)) * (awakened ? 1.24f : 1f);
        float bob = Mathf.Sin(Time.time * bobFrequency) * bobAmount;
        visualRoot.localPosition = visualRestPosition + Vector3.up * bob;
    }

    private void CacheRunAnimationClip()
    {
        Animation[] sceneAnimations = FindObjectsOfType<Animation>(true);
        for (int i = 0; i < sceneAnimations.Length; i++)
        {
            Animation source = sceneAnimations[i];
            if (source == null)
            {
                continue;
            }

            AnimationClip clip = source.GetClip(RunAnimationClipName);
            if (clip == null)
            {
                clip = source.clip;
            }
            if (clip == null ||
                !string.Equals(clip.name, RunAnimationClipName, System.StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            if (!clip.legacy)
            {
                Debug.LogWarning("The running animation must be imported as a Legacy Animation clip.", source);
                continue;
            }

            runAnimationClip = clip;
            // Keep the source rig hidden; only the imported clip is used on the active hero.
            source.transform.root.gameObject.SetActive(false);
            return;
        }
    }

    private void CacheWalkAnimation()
    {
        Animation candidate = visualRoot != null
            ? visualRoot.GetComponentInChildren<Animation>(true)
            : null;

        if (walkAnimation != candidate && walkAnimation != null)
        {
            walkAnimation.Stop();
        }

        walkAnimation = candidate;
        locomotionState = null;
        walkLocomotionState = null;
        runLocomotionState = null;
        locomotionAnimationSpeed = 1f;
        CacheRunRig();
        if (walkAnimation == null)
        {
            return;
        }

        walkAnimation.playAutomatically = false;
        foreach (AnimationState state in walkAnimation)
        {
            state.wrapMode = WrapMode.Loop;
            if (walkLocomotionState == null)
            {
                walkLocomotionState = state;
            }
        }

        if (walkAnimation.clip != null)
        {
            AnimationState defaultState = walkAnimation[walkAnimation.clip.name];
            if (defaultState != null)
            {
                walkLocomotionState = defaultState;
            }
        }

        if (runAnimationClip != null)
        {
            if (walkAnimation.GetClip(RunAnimationClipName) == null)
            {
                walkAnimation.AddClip(runAnimationClip, RunAnimationClipName);
            }
            runLocomotionState = walkAnimation[RunAnimationClipName];
            if (runLocomotionState != null)
            {
                runLocomotionState.wrapMode = WrapMode.Loop;
                runLocomotionState.speed = 1f;
            }
        }

        locomotionState = walkLocomotionState;
        if (locomotionState != null)
        {
            locomotionState.speed = 1f;
        }
        walkAnimation.Stop();
    }

    private void CacheRunRig()
    {
        leftUpperLeg = null;
        rightUpperLeg = null;
        leftLowerLeg = null;
        rightLowerLeg = null;
        leftArm = null;
        rightArm = null;
        leftForeArm = null;
        rightForeArm = null;
        spine = null;

        if (visualRoot == null)
        {
            return;
        }

        Transform[] rigTransforms = visualRoot.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < rigTransforms.Length; i++)
        {
            Transform bone = rigTransforms[i];
            switch (bone.name)
            {
                case "LeftUpLeg": leftUpperLeg = bone; break;
                case "RightUpLeg": rightUpperLeg = bone; break;
                case "LeftLeg": leftLowerLeg = bone; break;
                case "RightLeg": rightLowerLeg = bone; break;
                case "LeftArm": leftArm = bone; break;
                case "RightArm": rightArm = bone; break;
                case "LeftForeArm": leftForeArm = bone; break;
                case "RightForeArm": rightForeArm = bone; break;
                case "Spine": spine = bone; break;
            }
        }
        CacheFlightPoseRest();
    }

    private void UpdateLocomotionAnimation()
    {
        Vector3 horizontalVelocity = controller.velocity;
        horizontalVelocity.y = 0f;
        bool shouldWalk = !isFlying && controller.isGrounded && horizontalVelocity.sqrMagnitude > 0.04f;
        bool shouldJog = shouldWalk && IsSprintKeyHeld();
        isJogging = shouldJog;
        float targetAnimationSpeed = shouldJog ? sprintAnimationMultiplier : 1f;
        if (trueAwakening != null && trueAwakening.IsAwakened) targetAnimationSpeed *= 1.18f;
        locomotionAnimationSpeed = Mathf.MoveTowards(
            locomotionAnimationSpeed,
            targetAnimationSpeed,
            Time.deltaTime * 2.5f);

        if (walkAnimation == null)
        {
            locomotionState = walkLocomotionState;
            return;
        }

        if (!shouldWalk)
        {
            locomotionState = walkLocomotionState;
            if (walkAnimation.isPlaying)
            {
                walkAnimation.Stop();
            }
            return;
        }

        AnimationState desiredState = shouldJog && runLocomotionState != null
            ? runLocomotionState
            : walkLocomotionState;
        if (desiredState == null)
        {
            return;
        }

        locomotionState = desiredState;
        locomotionState.speed = locomotionAnimationSpeed;
        if (!walkAnimation.IsPlaying(desiredState.name))
        {
            walkAnimation.CrossFade(desiredState.name, 0.12f, PlayMode.StopAll);
        }
    }

    private void LateUpdate()
    {
        flightPoseBlend = Mathf.MoveTowards(
            flightPoseBlend,
            isFlying ? 1f : 0f,
            Time.deltaTime * flightPoseBlendSpeed);

        bool hasLocomotionClip = walkAnimation != null && walkAnimation.isPlaying;
        if (isFlying || flightPoseBlend > 0.001f || !hasLocomotionClip)
        {
            ApplyFlightPose(flightPoseBlend);
        }

        if (heroine != null)
        {
            bool awakened = trueAwakening != null && trueAwakening.IsAwakened;
            heroine.SetWindIntensity(isFlying ? (awakened ? 1.35f : flightWingMotion) : (awakened ? 0.32f : 0f),
                Time.time * (awakened ? 1.45f : 1f));
        }

        UpdateDamageReaction();

        if (climbingSystem != null && climbingSystem.IsClimbing)
        {
            float climbPhase = Time.time * 5.4f;
            float reach = Mathf.Sin(climbPhase);
            if (leftArm != null) leftArm.localRotation = leftArmRest * Quaternion.Euler(-48f + reach * 17f, 0f, -22f);
            if (rightArm != null) rightArm.localRotation = rightArmRest * Quaternion.Euler(-48f - reach * 17f, 0f, 22f);
            if (leftForeArm != null) leftForeArm.localRotation = leftForeArmRest * Quaternion.Euler(-18f, 0f, -8f);
            if (rightForeArm != null) rightForeArm.localRotation = rightForeArmRest * Quaternion.Euler(-18f, 0f, 8f);
            if (leftUpperLeg != null) leftUpperLeg.localRotation = leftUpperLegRest * Quaternion.Euler(Mathf.Max(0f, reach) * 24f, 0f, 0f);
            if (rightUpperLeg != null) rightUpperLeg.localRotation = rightUpperLegRest * Quaternion.Euler(Mathf.Max(0f, -reach) * 24f, 0f, 0f);
            if (spine != null) spine.localRotation = spineRest * Quaternion.Euler(-9f, 0f, 0f);
            ApplyMagicCastPose();
            return;
        }

        bool runningClipPlaying = walkAnimation != null && runLocomotionState != null &&
            walkAnimation.IsPlaying(runLocomotionState.name);
        if (isFlying || !isJogging || runningClipPlaying || walkAnimation == null || !walkAnimation.isPlaying)
        {
            ApplyMagicCastPose();
            return;
        }

        float normalizedCycle = locomotionState != null ? locomotionState.normalizedTime : Time.time;
        float phase = normalizedCycle * Mathf.PI * 2f;
        bool awakenedRun = trueAwakening != null && trueAwakening.IsAwakened;
        float runStyle = awakenedRun ? 1.42f : 1f;
        float legSwing = Mathf.Sin(phase);
        float leftKneeBend = Mathf.Max(0f, -legSwing) * 16f * runStyle;
        float rightKneeBend = Mathf.Max(0f, legSwing) * 16f * runStyle;

        // The legacy Animation component evaluates its clip before LateUpdate, so these offsets
        // are applied to the freshly evaluated pose rather than accumulating from the previous frame.
        AddRunRotationOffset(leftUpperLeg, legSwing * 11f * runStyle, 0f, 0f);
        AddRunRotationOffset(rightUpperLeg, -legSwing * 11f * runStyle, 0f, 0f);
        AddRunRotationOffset(leftLowerLeg, leftKneeBend, 0f, 0f);
        AddRunRotationOffset(rightLowerLeg, rightKneeBend, 0f, 0f);
        AddRunRotationOffset(leftArm, -legSwing * 7f * runStyle, 0f, 0f);
        AddRunRotationOffset(rightArm, legSwing * 7f * runStyle, 0f, 0f);
        AddRunRotationOffset(leftForeArm, 4f + leftKneeBend * 0.18f, 0f, 0f);
        AddRunRotationOffset(rightForeArm, 4f + rightKneeBend * 0.18f, 0f, 0f);
        AddRunRotationOffset(spine, awakenedRun ? 5f : 2f, 0f, 0f);
        ApplyMagicCastPose();
    }

    private void ApplyMagicCastPose()
    {
        float charge = Mathf.Clamp01(magicCastCharge);
        float strike = Mathf.Clamp01(magicCastStrike);
        if (charge <= 0.001f && strike <= 0.001f)
        {
            if (magicCastPoseResetPending)
            {
                if (rightArm != null)
                {
                    Quaternion flightBase = rightArmRest * Quaternion.Euler(-10f, 0f, hoverArmSpread);
                    rightArm.localRotation = Quaternion.Slerp(rightArmRest, flightBase, flightPoseBlend);
                }
                if (rightForeArm != null)
                {
                    Quaternion flightBase = rightForeArmRest * Quaternion.Euler(-16f, 0f, 7f);
                    rightForeArm.localRotation = Quaternion.Slerp(rightForeArmRest, flightBase, flightPoseBlend);
                }
                if (spine != null)
                {
                    Quaternion flightBase = spineRest * Quaternion.Euler(-hoverForwardLean, 0f, 0f);
                    spine.localRotation = Quaternion.Slerp(spineRest, flightBase, flightPoseBlend);
                }
                magicCastPoseResetPending = false;
            }
            return;
        }

        if (rightArm != null)
        {
            Quaternion flightBase = rightArmRest * Quaternion.Euler(-10f, 0f, hoverArmSpread);
            Quaternion baseRotation = Quaternion.Slerp(rightArmRest, flightBase, flightPoseBlend);
            Quaternion castOffset = Quaternion.Euler(-7f * charge + 12f * strike, 0f,
                7f * charge - 9f * strike);
            rightArm.localRotation = baseRotation * castOffset;
        }
        if (rightForeArm != null)
        {
            Quaternion flightBase = rightForeArmRest * Quaternion.Euler(-16f, 0f, 7f);
            Quaternion baseRotation = Quaternion.Slerp(rightForeArmRest, flightBase, flightPoseBlend);
            Quaternion castOffset = Quaternion.Euler(-5f * charge + 16f * strike, 0f,
                -4f * charge - 8f * strike);
            rightForeArm.localRotation = baseRotation * castOffset;
        }
        if (spine != null)
        {
            Quaternion flightBase = spineRest * Quaternion.Euler(-hoverForwardLean, 0f, 0f);
            Quaternion baseRotation = Quaternion.Slerp(spineRest, flightBase, flightPoseBlend);
            Quaternion castOffset = Quaternion.Euler(-1.5f * charge - 2f * strike, 0f,
                -1.2f * charge + 1.5f * strike);
            spine.localRotation = baseRotation * castOffset;
        }
    }

    private void UpdateDamageReaction()
    {
        if (visualRoot == null || damageReactionStartedAt < 0f)
        {
            return;
        }

        const float reactionDuration = 0.24f;
        float progress = Mathf.Clamp01((Time.unscaledTime - damageReactionStartedAt) / reactionDuration);
        float recoil = Mathf.Sin(progress * Mathf.PI) * damageReactionStrength;
        Quaternion reactionRotation = visualRestRotation * Quaternion.Euler(-8f * recoil, 0f, 6f * recoil);
        visualRoot.localRotation = Quaternion.Slerp(
            visualRoot.localRotation,
            reactionRotation,
            Mathf.Clamp01(Time.unscaledDeltaTime * 16f));

        if (progress >= 1f)
        {
            visualRoot.localRotation = visualRestRotation;
            damageReactionStartedAt = -1f;
            damageReactionStrength = 0f;
        }
    }

    private void CacheFlightPoseRest()
    {
        leftUpperLegRest = GetRestRotation(leftUpperLeg);
        rightUpperLegRest = GetRestRotation(rightUpperLeg);
        leftLowerLegRest = GetRestRotation(leftLowerLeg);
        rightLowerLegRest = GetRestRotation(rightLowerLeg);
        leftArmRest = GetRestRotation(leftArm);
        rightArmRest = GetRestRotation(rightArm);
        leftForeArmRest = GetRestRotation(leftForeArm);
        rightForeArmRest = GetRestRotation(rightForeArm);
        spineRest = GetRestRotation(spine);
    }

    private static Quaternion GetRestRotation(Transform bone)
    {
        return bone != null ? bone.localRotation : Quaternion.identity;
    }

    private void ApplyFlightPose(float blend)
    {
        float sway = Mathf.Sin(Time.time * 2.1f);
        float breathing = Mathf.Sin(Time.time * 1.65f);
        Vector3 horizontalVelocity = controller != null ? controller.velocity : Vector3.zero;
        horizontalVelocity.y = 0f;
        float forwardMotion = Mathf.Clamp01(horizontalVelocity.magnitude / Mathf.Max(0.01f, flightSpeed));
        float lean = hoverForwardLean + forwardMotion * 5f;

        // Open the arms into a relaxed, weightless pose. Small offsets keep the silhouette alive.
        SetFlightBone(leftArm, leftArmRest, new Vector3(-10f + sway * 2f, 0f, -hoverArmSpread), blend);
        SetFlightBone(rightArm, rightArmRest, new Vector3(-10f - sway * 2f, 0f, hoverArmSpread), blend);
        SetFlightBone(leftForeArm, leftForeArmRest, new Vector3(-16f + breathing * 3f, 0f, -7f), blend);
        SetFlightBone(rightForeArm, rightForeArmRest, new Vector3(-16f + breathing * 3f, 0f, 7f), blend);

        // Legs trail gently behind the body instead of continuing the walk cycle in mid-air.
        SetFlightBone(leftUpperLeg, leftUpperLegRest, new Vector3(-10f + sway * 1.5f, 0f, -2f), blend);
        SetFlightBone(rightUpperLeg, rightUpperLegRest, new Vector3(-10f - sway * 1.5f, 0f, 2f), blend);
        SetFlightBone(leftLowerLeg, leftLowerLegRest, new Vector3(hoverKneeBend, 0f, 0f), blend);
        SetFlightBone(rightLowerLeg, rightLowerLegRest, new Vector3(hoverKneeBend + 2f, 0f, 0f), blend);
        SetFlightBone(spine, spineRest, new Vector3(-lean + breathing * 1.5f, 0f, sway * 1.2f), blend);
    }

    private static void SetFlightBone(Transform bone, Quaternion rest, Vector3 offsetEuler, float blend)
    {
        if (bone == null)
        {
            return;
        }

        Quaternion target = rest * Quaternion.Euler(offsetEuler);
        bone.localRotation = Quaternion.Slerp(rest, target, blend);
    }

    private static void AddRunRotationOffset(Transform bone, float x, float y, float z)
    {
        if (bone != null)
        {
            bone.localRotation *= Quaternion.Euler(x, y, z);
        }
    }

    private bool IsSprintKeyHeld()
    {
        return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
    }

    private void CreateDodgeTrail()
    {
        if (dodgeTrail != null)
        {
            return;
        }

        GameObject trailObject = new GameObject("Fairy Dodge Magic Trail");
        trailObject.transform.SetParent(transform, false);
        trailObject.transform.localPosition = new Vector3(0f, 0.95f, 0f);

        dodgeTrail = trailObject.AddComponent<TrailRenderer>();
        dodgeTrail.time = 0.44f;
        dodgeTrail.minVertexDistance = 0.045f;
        dodgeTrail.startWidth = 0.54f;
        dodgeTrail.endWidth = 0.015f;
        dodgeTrail.startColor = new Color(0.24f, 1f, 0.92f, 0.98f);
        dodgeTrail.endColor = new Color(0.54f, 0.42f, 1f, 0f);
        dodgeTrail.alignment = LineAlignment.View;
        dodgeTrail.textureMode = LineTextureMode.Stretch;
        dodgeTrail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        dodgeTrail.receiveShadows = false;
        dodgeTrail.emitting = false;

        Shader trailShader = Shader.Find("Sprites/Default");
        if (trailShader == null)
        {
            trailShader = Shader.Find("Legacy Shaders/Particles/Alpha Blended Premultiply");
        }
        if (trailShader != null)
        {
            dodgeTrailMaterial = new Material(trailShader)
            {
                name = "Fairy Dodge Trail Material",
                color = new Color(0.32f, 0.92f, 1f, 0.86f)
            };
            dodgeTrail.sharedMaterial = dodgeTrailMaterial;
        }
    }

    private void ApplyFairyMaterial()
    {
        if (visualRoot == null || visualRoot.GetComponentInChildren<SkinnedMeshRenderer>(true) != null)
        {
            return;
        }

        Renderer bodyRenderer = visualRoot.GetComponentInChildren<Renderer>();
        if (bodyRenderer == null)
        {
            return;
        }

        Shader shader = Shader.Find("Standard");
        if (shader == null)
        {
            return;
        }

        runtimeMaterial = new Material(shader)
        {
            name = "Fairy Core (runtime)",
            color = new Color(0.53f, 0.96f, 0.89f, 1f)
        };
        runtimeMaterial.SetFloat("_Metallic", 0.12f);
        runtimeMaterial.SetFloat("_Glossiness", 0.72f);
        runtimeMaterial.EnableKeyword("_EMISSION");
        runtimeMaterial.SetColor("_EmissionColor", new Color(0.08f, 0.62f, 0.52f, 1f));
        bodyRenderer.sharedMaterial = runtimeMaterial;
    }

    private void OnDisable()
    {
        if (combatHealth != null)
        {
            combatHealth.DamageAvoided -= HandleDamageAvoided;
        }
        CombatTimeEffects.Release(perfectDodgeTimeHandle);
        perfectDodgeTimeHandle = new CombatTimeEffects.Handle();
        perfectDodgeCounterExpiresAt = 0f;
        perfectDodgeWindowEndsAt = 0f;
        perfectDodgeFeedbackStartedAt = -1f;
        perfectDodgeTrailActive = false;
        EndDodge();
        if (dodgeTrail != null)
        {
            dodgeTrail.emitting = false;
            dodgeTrail.Clear();
        }
        if (walkAnimation != null)
        {
            walkAnimation.Stop();
        }

        locomotionAnimationSpeed = 1f;
        isJogging = false;
        if (locomotionState != null)
        {
            locomotionState.speed = 1f;
        }
    }

    private void OnDestroy()
    {
        if (runtimeMaterial != null)
        {
            Destroy(runtimeMaterial);
        }
        if (dodgeTrailMaterial != null)
        {
            Destroy(dodgeTrailMaterial);
        }
    }
}
