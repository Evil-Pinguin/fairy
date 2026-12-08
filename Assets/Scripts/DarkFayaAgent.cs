using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Independent shadow-double controller. Its visual hierarchy is a runtime clone of FAYA's
/// existing VisualRoot; this component never creates or loads a replacement character model.
/// </summary>
public sealed class DarkFayaAgent : MonoBehaviour
{
    private enum StoryStage
    {
        Observing,
        Mirroring,
        FreeWill,
        Boss,
        Defeated
    }

    private enum AttackPhase
    {
        None,
        LungeWarning,
        Lunge,
        Recovery,
        WaveWarning
    }

    [Header("Boss movement")]
    [SerializeField, Min(0.1f)] private float groundMoveSpeed = 3.4f;
    [SerializeField, Min(0.1f)] private float flightMoveSpeed = 6.2f;
    [SerializeField, Min(0.1f)] private float flightAltitude = 1.7f;
    [SerializeField, Min(0.1f)] private float flightVerticalSpeed = 3.2f;
    [SerializeField, Min(0.1f)] private float turnSpeed = 480f;
    [SerializeField, Min(0.1f)] private float gravity = 20f;
    [SerializeField, Min(0.5f)] private float preferredDistance = 2.2f;
    [SerializeField, Min(1f)] private float mirrorMaximumSpeed = 13f;
    [SerializeField, Min(0.05f)] private float mirrorSmoothTime = 0.16f;
    [SerializeField, Min(0.5f)] private float minimumMirrorSeparation = 2.1f;

    [Header("Shadow attacks")]
    [SerializeField, Min(0.5f)] private float lungeStartRange = 5.5f;
    [SerializeField, Min(0.1f)] private float lungeCooldown = 2.35f;
    [SerializeField, Min(0.1f)] private float lungeWarningDuration = 0.72f;
    [SerializeField, Min(0.05f)] private float lungeDuration = 0.34f;
    [SerializeField, Min(0.1f)] private float lungeSpeed = 15f;
    [SerializeField, Min(0f)] private float lungeDamage = 20f;
    [SerializeField, Min(0.1f)] private float lungeHitRadius = 1.25f;
    [SerializeField, Min(0.1f)] private float areaAttackCooldown = 7f;
    [SerializeField, Min(0.1f)] private float areaAttackRange = 7.5f;
    [SerializeField, Min(0.1f)] private float areaWarningDuration = 1.05f;
    [SerializeField, Min(0.1f)] private float areaAttackRadius = 3.2f;
    [SerializeField, Min(0f)] private float areaAttackDamage = 32f;
    [SerializeField, Range(0.1f, 1f)] private float phaseTwoHealthThreshold = 0.4f;
    [SerializeField, Min(1f)] private float phaseTwoSpeedMultiplier = 1.45f;

    private readonly List<Material> ownedShadowMaterials = new List<Material>();
    private Renderer[] modelRenderers = new Renderer[0];
    private readonly List<LineRenderer> leftWingLines = new List<LineRenderer>();
    private readonly List<LineRenderer> rightWingLines = new List<LineRenderer>();

    private Player target;
    private CharacterController controller;
    private CombatHealth health;
    private CombatFeedback combatFeedback;
    private Transform visualRoot;
    private Animation legacyAnimation;
    private AnimationState locomotionState;
    private Animator animator;
    private Transform headBone;
    private Transform leftUpperLeg;
    private Transform rightUpperLeg;
    private Transform leftLowerLeg;
    private Transform rightLowerLeg;
    private Transform leftArm;
    private Transform rightArm;
    private Transform leftForeArm;
    private Transform rightForeArm;
    private Transform spine;
    private Transform leftWing;
    private Transform rightWing;
    private Light warningLight;
    private LineRenderer areaWarningRing;
    private Material areaWarningMaterial;

    private Quaternion headRestRotation;
    private Quaternion leftUpperLegRest;
    private Quaternion rightUpperLegRest;
    private Quaternion leftLowerLegRest;
    private Quaternion rightLowerLegRest;
    private Quaternion leftArmRest;
    private Quaternion rightArmRest;
    private Quaternion leftForeArmRest;
    private Quaternion rightForeArmRest;
    private Quaternion spineRest;
    private Quaternion leftWingRest;
    private Quaternion rightWingRest;
    private Vector3 visualRestPosition;
    private Vector3 visualBaseScale = Vector3.one;
    private Quaternion visualRestRotation;
    private Vector3 mirrorVelocity;
    private Vector3 dashDirection;
    private Vector3 areaAttackCenter;
    private Vector3 previousDashPosition;
    private Player.MotionSnapshot mirrorSnapshot;
    private bool hasMirrorSnapshot;
    private bool isFlying;
    private bool phaseTwo;
    private bool attackHitApplied;
    private float verticalVelocity;
    private float flightPoseBlend;
    private float wingRevealAmount;
    private Vector3 mirrorOffset;
    private float nextFlightChangeAt;
    private float nextLungeAt;
    private float nextAreaAttackAt;
    private float attackStartedAt;
    private float revealStartedAt;
    private float revealDuration = 0.9f;
    private float freeWillStartedAt;
    private float freeWillDuration = 1.8f;
    private float deathReactionStartedAt = -1f;
    private float deathReactionStrength;
    private float warningStrength;
    private AttackPhase attackPhase;
    private StoryStage storyStage = StoryStage.Observing;
    private Color warningColor = new Color(0.62f, 0.08f, 0.88f, 1f);

    public event Action<DarkFayaAgent> Defeated;

    public CombatHealth Health => health;
    public bool IsCombatActive => storyStage == StoryStage.Boss && health != null && health.IsAlive;
    public bool IsPhaseTwo => phaseTwo;
    public bool IsAttackWarning => attackPhase == AttackPhase.LungeWarning || attackPhase == AttackPhase.WaveWarning;
    public float AttackWarningRemaining
    {
        get
        {
            if (attackPhase == AttackPhase.LungeWarning)
            {
                return Mathf.Max(0f, lungeWarningDuration - (Time.time - attackStartedAt));
            }
            if (attackPhase == AttackPhase.WaveWarning)
            {
                return Mathf.Max(0f, areaWarningDuration - (Time.time - attackStartedAt));
            }
            return 0f;
        }
    }
    public Vector3 FocusPoint => headBone != null ? headBone.position : transform.position + Vector3.up * 1.5f;

    public Vector3 HealthBarAnchor
    {
        get
        {
            float highestPoint = transform.position.y + 1.85f;
            for (int i = 0; i < modelRenderers.Length; i++)
            {
                Renderer candidate = modelRenderers[i];
                if (candidate != null && !(candidate is ParticleSystemRenderer) && candidate.enabled)
                {
                    highestPoint = Mathf.Max(highestPoint, candidate.bounds.max.y);
                }
            }
            return new Vector3(transform.position.x, highestPoint + 0.16f, transform.position.z);
        }
    }

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        health = GetComponent<CombatHealth>();
        combatFeedback = GetComponent<CombatFeedback>();
    }

    public void Initialize(Player player, Transform clonedVisualRoot, float maxHealth, float appearanceTime)
    {
        target = player;
        visualRoot = clonedVisualRoot;
        controller = GetComponent<CharacterController>();
        health = GetComponent<CombatHealth>();
        combatFeedback = GetComponent<CombatFeedback>();

        if (health != null)
        {
            health.SetDamageEnabled(false);
            health.Depleted -= HandleDepleted;
            health.Depleted += HandleDepleted;
            health.Damaged -= HandleDamaged;
            health.Damaged += HandleDamaged;
            health.SetMaxHealth(maxHealth, true);
        }
        if (combatFeedback != null)
        {
            combatFeedback.ConfigureDeathEffect(true);
        }

        CacheOwnedShadowMaterials();
        CacheModelParts();
        PrepareDarkWings();
        if (combatFeedback != null)
        {
            combatFeedback.RefreshRendererCache();
        }
        CreateWarningLight();
        CreateAreaWarningRing();
        revealDuration = Mathf.Max(0.1f, appearanceTime);
        revealStartedAt = Time.time;
        storyStage = StoryStage.Observing;
    }

    public static void ApplyShadowAppearance(Transform clonedVisualRoot)
    {
        if (clonedVisualRoot == null)
        {
            return;
        }

        Renderer[] renderers = clonedVisualRoot.GetComponentsInChildren<Renderer>(true);
        for (int rendererIndex = 0; rendererIndex < renderers.Length; rendererIndex++)
        {
            Renderer targetRenderer = renderers[rendererIndex];
            if (targetRenderer == null || targetRenderer is ParticleSystemRenderer)
            {
                continue;
            }

            Material[] materials = targetRenderer.materials;
            for (int materialIndex = 0; materialIndex < materials.Length; materialIndex++)
            {
                Material material = materials[materialIndex];
                if (material == null)
                {
                    continue;
                }

                Color baseColor = material.HasProperty("_BaseColor")
                    ? material.GetColor("_BaseColor")
                    : material.color;
                Color shadowColor = new Color(
                    baseColor.r * 0.25f + 0.012f,
                    baseColor.g * 0.12f + 0.006f,
                    baseColor.b * 0.34f + 0.035f,
                    baseColor.a);
                if (material.HasProperty("_BaseColor"))
                {
                    material.SetColor("_BaseColor", shadowColor);
                }
                if (material.HasProperty("_Color"))
                {
                    material.SetColor("_Color", shadowColor);
                }
                if (material.HasProperty("_EmissionColor"))
                {
                    Color originalEmission = material.GetColor("_EmissionColor");
                    Color shadowEmission = Color.Lerp(originalEmission, new Color(0.22f, 0.012f, 0.42f, 1f), 0.78f);
                    material.EnableKeyword("_EMISSION");
                    material.SetColor("_EmissionColor", shadowEmission);
                }
            }
        }
    }

    public void BeginMirroring()
    {
        if (health == null || !health.IsAlive)
        {
            return;
        }
        storyStage = StoryStage.Mirroring;
        attackPhase = AttackPhase.None;
        SetWarningGlow(0.10f, new Color(0.46f, 0.06f, 0.72f, 1f));
    }

    public void SetMirroredMotion(Player.MotionSnapshot snapshot)
    {
        if (storyStage != StoryStage.Mirroring || !health.IsAlive)
        {
            return;
        }
        mirrorSnapshot = snapshot;
        hasMirrorSnapshot = true;
    }

    public void BeginFreeWill(float revealDuration)
    {
        if (storyStage != StoryStage.Mirroring || !health.IsAlive)
        {
            return;
        }
        storyStage = StoryStage.FreeWill;
        freeWillStartedAt = Time.time;
        freeWillDuration = Mathf.Max(0.1f, revealDuration);
        hasMirrorSnapshot = false;
        FreezeLocomotion();
        SetWarningGlow(0.24f, new Color(0.90f, 0.06f, 0.65f, 1f));
    }

    public void ActivateBossFight()
    {
        if (health == null || !health.IsAlive)
        {
            return;
        }
        storyStage = StoryStage.Boss;
        health.SetDamageEnabled(true);
        attackPhase = AttackPhase.None;
        nextLungeAt = Time.time + 1.1f;
        nextAreaAttackAt = Time.time + 5f;
        nextFlightChangeAt = Time.time + 3.7f;
        SetWarningGlow(0f, new Color(0.92f, 0.05f, 0.48f, 1f));
        if (legacyAnimation != null && locomotionState != null)
        {
            locomotionState.speed = 1f;
        }
    }

    public void CancelStoryMotion()
    {
        if (storyStage == StoryStage.Defeated)
        {
            return;
        }
        storyStage = StoryStage.Observing;
        if (health != null)
        {
            health.SetDamageEnabled(false);
        }
        hasMirrorSnapshot = false;
        attackPhase = AttackPhase.None;
        SetWarningGlow(0f);
    }

    private void Update()
    {
        if (health == null || !health.IsAlive || storyStage == StoryStage.Defeated)
        {
            return;
        }

        float deltaTime = Time.deltaTime;
        UpdateReveal(deltaTime);

        switch (storyStage)
        {
            case StoryStage.Observing:
                UpdateObserving(deltaTime);
                break;
            case StoryStage.Mirroring:
                UpdateMirroring(deltaTime);
                break;
            case StoryStage.FreeWill:
                UpdateFreeWill(deltaTime);
                break;
            case StoryStage.Boss:
                UpdateBoss(deltaTime);
                break;
        }

        UpdateWarningLight();
    }

    private void LateUpdate()
    {
        if (visualRoot == null)
        {
            return;
        }

        if (storyStage == StoryStage.Mirroring && hasMirrorSnapshot)
        {
            visualRoot.localPosition = mirrorSnapshot.VisualLocalPosition;
            visualRoot.localRotation = mirrorSnapshot.VisualLocalRotation;
            ApplyFlightPose(mirrorSnapshot.FlightPoseBlend, mirrorSnapshot.Velocity);
            if (mirrorSnapshot.IsSprinting && mirrorSnapshot.IsWalking && legacyAnimation != null &&
                locomotionState != null && legacyAnimation.isPlaying)
            {
                ApplyRunPose(mirrorSnapshot.LocomotionCycle);
            }
            UpdateShadowWings();
        }
        else
        {
            float bobAmount = isFlying ? 0.07f : 0.025f;
            float bobFrequency = isFlying ? 3.7f : 1.9f;
            visualRoot.localPosition = visualRestPosition + Vector3.up * (Mathf.Sin(Time.time * bobFrequency) * bobAmount);
            ApplyFlightPose(flightPoseBlend, controller != null ? controller.velocity : Vector3.zero);
            UpdateShadowWings();
        }

        UpdateHeadAim();
        UpdateDamageReaction();
    }

    private void UpdateReveal(float deltaTime)
    {
        if (visualRoot == null)
        {
            return;
        }

        float progress = Mathf.Clamp01((Time.time - revealStartedAt) / revealDuration);
        float eased = Mathf.SmoothStep(0f, 1f, progress);
        visualRoot.localScale = visualBaseScale * Mathf.Lerp(0.55f, 1f, eased);
        float revealGlow = (1f - eased) * 0.65f + (storyStage == StoryStage.Observing ? 0.08f : 0f);
        if (warningLight != null && storyStage == StoryStage.Observing)
        {
            warningLight.intensity = Mathf.Max(warningLight.intensity, revealGlow * 1.35f);
        }
    }

    private void UpdateObserving(float deltaTime)
    {
        if (target == null)
        {
            return;
        }
        FaceTarget(deltaTime, 72f);
        Vector3 safePosition = KeepAwayFromPlayer(transform.position, target.transform.position, minimumMirrorSeparation);
        Vector3 retreat = safePosition - transform.position;
        if (retreat.sqrMagnitude > 0.0001f)
        {
            MoveCharacter(Vector3.ClampMagnitude(retreat, 5.5f * deltaTime));
        }
        isFlying = false;
        flightPoseBlend = Mathf.MoveTowards(flightPoseBlend, 0f, deltaTime * 2f);
        SetLocomotion(false, false, 0f, 1f, false);
        SetWarningGlow(0.08f + 0.045f * Mathf.Sin(Time.unscaledTime * 2.1f), new Color(0.52f, 0.04f, 0.80f, 1f));
    }

    private void UpdateMirroring(float deltaTime)
    {
        if (target == null || !hasMirrorSnapshot)
        {
            return;
        }

        Vector3 desiredPosition = mirrorSnapshot.Position + GetMirrorOffset();
        desiredPosition = KeepAwayFromPlayer(desiredPosition, target.transform.position, minimumMirrorSeparation);
        Vector3 smoothedPosition = Vector3.SmoothDamp(
            transform.position,
            desiredPosition,
            ref mirrorVelocity,
            mirrorSmoothTime,
            mirrorMaximumSpeed,
            deltaTime);
        MoveCharacter(smoothedPosition - transform.position);

        Quaternion desiredRotation = mirrorSnapshot.Rotation;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, desiredRotation, turnSpeed * deltaTime);
        isFlying = mirrorSnapshot.IsFlying;
        flightPoseBlend = mirrorSnapshot.FlightPoseBlend;
        SetLocomotion(
            mirrorSnapshot.IsWalking,
            mirrorSnapshot.IsSprinting,
            mirrorSnapshot.LocomotionCycle,
            mirrorSnapshot.LocomotionSpeed,
            mirrorSnapshot.IsFlying);
    }

    public void SetMirrorOffset(Vector3 offset)
    {
        mirrorOffset = offset;
    }

    private Vector3 GetMirrorOffset()
    {
        return mirrorOffset;
    }

    private void UpdateFreeWill(float deltaTime)
    {
        if (target != null)
        {
            FaceTarget(deltaTime, 78f);
        }

        isFlying = false;
        flightPoseBlend = Mathf.MoveTowards(flightPoseBlend, 0f, deltaTime * 1.5f);
        SetWarningGlow(0.20f + 0.16f * Mathf.Sin(Time.unscaledTime * 6.5f), new Color(1f, 0.025f, 0.48f, 1f));
    }

    private void UpdateBoss(float deltaTime)
    {
        if (target == null || !target.isActiveAndEnabled || health == null || !health.IsAlive)
        {
            return;
        }

        if (!phaseTwo && health.NormalizedHealth <= phaseTwoHealthThreshold)
        {
            phaseTwo = true;
            if (combatFeedback != null)
            {
                combatFeedback.PlayMagicBurst(28, true, 0.18f, 0.25f);
            }
            nextAreaAttackAt = Time.time + 1.2f;
        }

        if (attackPhase != AttackPhase.None)
        {
            UpdateAttack(deltaTime);
            return;
        }

        if (Time.time >= nextFlightChangeAt)
        {
            isFlying = !isFlying;
            nextFlightChangeAt = Time.time + (isFlying ? 4.0f : 5.4f);
            if (!isFlying && controller != null && controller.isGrounded)
            {
                verticalVelocity = -2f;
            }
        }

        Vector3 toTarget = target.transform.position - transform.position;
        float distance = toTarget.magnitude;
        Vector3 planarToTarget = toTarget;
        planarToTarget.y = 0f;
        if (IsUsableDirection(planarToTarget))
        {
            Vector3 facing = planarToTarget.normalized;
            transform.rotation = Quaternion.RotateTowards(transform.rotation,
                Quaternion.LookRotation(facing, Vector3.up), turnSpeed * (phaseTwo ? 1.25f : 1f) * deltaTime);
        }

        if (phaseTwo && distance <= areaAttackRange && Time.time >= nextAreaAttackAt)
        {
            BeginWaveAttack();
            return;
        }

        if (distance <= lungeStartRange && Time.time >= nextLungeAt)
        {
            BeginLungeWarning();
            return;
        }

        MoveBossTowardTarget(toTarget, deltaTime);
        bool moving = planarToTarget.sqrMagnitude > preferredDistance * preferredDistance;
        SetLocomotion(moving && !isFlying, phaseTwo, 0f, phaseTwo ? 1.35f : 1f, isFlying);
        flightPoseBlend = Mathf.MoveTowards(flightPoseBlend, isFlying ? 1f : 0f, deltaTime * 3.5f);
        SetWarningGlow(phaseTwo ? 0.13f + 0.08f * Mathf.Sin(Time.unscaledTime * 5.8f) : 0.04f,
            phaseTwo ? new Color(1f, 0.025f, 0.38f, 1f) : new Color(0.62f, 0.04f, 0.82f, 1f));
    }

    private void MoveBossTowardTarget(Vector3 toTarget, float deltaTime)
    {
        Vector3 planarDirection = toTarget;
        planarDirection.y = 0f;
        if (IsUsableDirection(planarDirection))
        {
            float distance = planarDirection.magnitude;
            if (distance > preferredDistance)
            {
                float speed = (isFlying ? flightMoveSpeed : groundMoveSpeed) * (phaseTwo ? phaseTwoSpeedMultiplier : 1f);
                float travel = Mathf.Min(speed * deltaTime, distance - preferredDistance);
                Vector3 horizontal = planarDirection / distance * travel;
                Vector3 vertical = GetVerticalMovement(deltaTime);
                MoveCharacter(horizontal + vertical);
            }
            else
            {
                MoveCharacter(GetVerticalMovement(deltaTime));
            }
        }
        else
        {
            MoveCharacter(GetVerticalMovement(deltaTime));
        }
    }

    private Vector3 GetVerticalMovement(float deltaTime)
    {
        if (controller == null)
        {
            return Vector3.zero;
        }

        if (isFlying)
        {
            float targetHeight = (target != null ? target.transform.position.y : 0f) + flightAltitude;
            float desiredVelocity = Mathf.Clamp((targetHeight - transform.position.y) * 2.1f, -flightVerticalSpeed, flightVerticalSpeed);
            verticalVelocity = Mathf.MoveTowards(verticalVelocity, desiredVelocity, flightVerticalSpeed * 2f * deltaTime);
            return Vector3.up * (verticalVelocity * deltaTime);
        }

        if (controller.isGrounded && verticalVelocity < 0f)
        {
            verticalVelocity = -2f;
        }
        verticalVelocity -= gravity * deltaTime;
        return Vector3.up * (verticalVelocity * deltaTime);
    }

    private void BeginLungeWarning()
    {
        attackPhase = AttackPhase.LungeWarning;
        attackStartedAt = Time.time;
        attackHitApplied = false;
        nextLungeAt = Time.time + lungeCooldown * (phaseTwo ? 0.72f : 1f);
        FaceTarget(0.2f, turnSpeed);
        FreezeLocomotion();
        SetWarningGlow(0.28f, new Color(1f, 0.018f, 0.20f, 1f));
        if (combatFeedback != null)
        {
            combatFeedback.PlayMagicBurst(9, false);
        }
    }

    private void BeginWaveAttack()
    {
        attackPhase = AttackPhase.WaveWarning;
        attackStartedAt = Time.time;
        nextAreaAttackAt = Time.time + areaAttackCooldown * (phaseTwo ? 0.78f : 1f);
        areaAttackCenter = target.transform.position;
        areaAttackCenter.y = target.transform.position.y + 0.055f;
        SetAreaWarningRing(true);
        FreezeLocomotion();
        SetWarningGlow(0.32f, new Color(1f, 0.035f, 0.46f, 1f));
    }

    private void UpdateAttack(float deltaTime)
    {
        if (target == null || health == null || !health.IsAlive)
        {
            return;
        }

        FaceTarget(deltaTime, turnSpeed * 1.5f);
        float elapsed = Time.time - attackStartedAt;
        switch (attackPhase)
        {
            case AttackPhase.LungeWarning:
            {
                float progress = Mathf.Clamp01(elapsed / lungeWarningDuration);
                float pulse = 0.32f + 0.68f * progress;
                SetWarningGlow(pulse * (0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 15f)),
                    new Color(1f, 0.018f, 0.20f, 1f));
                MoveCharacter(GetVerticalMovement(deltaTime));
                if (progress >= 1f)
                {
                    Vector3 aim = target.transform.position + Vector3.up * 0.85f - (transform.position + Vector3.up * 0.9f);
                    dashDirection = IsUsableDirection(aim) ? aim.normalized : transform.forward;
                    attackPhase = AttackPhase.Lunge;
                    attackStartedAt = Time.time;
                    previousDashPosition = transform.position;
                }
                break;
            }

            case AttackPhase.Lunge:
            {
                SetLocomotion(!isFlying, true, 0f, phaseTwo ? 1.5f : 1.2f, isFlying);
                float speed = lungeSpeed * (phaseTwo ? phaseTwoSpeedMultiplier : 1f);
                Vector3 delta = dashDirection * speed * deltaTime;
                if (!isFlying)
                {
                    if (controller != null && controller.isGrounded && verticalVelocity < 0f)
                    {
                        verticalVelocity = -2f;
                    }
                    verticalVelocity -= gravity * deltaTime;
                    delta += Vector3.up * (verticalVelocity * deltaTime);
                }
                else
                {
                    delta += GetVerticalMovement(deltaTime);
                }
                MoveCharacter(delta);
                TryDealLungeDamage(previousDashPosition, transform.position);
                previousDashPosition = transform.position;
                SetWarningGlow(0.52f, new Color(1f, 0.025f, 0.34f, 1f));
                if (elapsed >= lungeDuration)
                {
                    attackPhase = AttackPhase.Recovery;
                    attackStartedAt = Time.time;
                    SetWarningGlow(0.16f, new Color(0.86f, 0.02f, 0.58f, 1f));
                    if (combatFeedback != null)
                    {
                        combatFeedback.PlayMagicBurst(15, true, 0.08f, 0.12f);
                    }
                }
                break;
            }

            case AttackPhase.WaveWarning:
            {
                float progress = Mathf.Clamp01(elapsed / areaWarningDuration);
                UpdateAreaWarningRing(progress);
                SetWarningGlow((0.28f + 0.72f * progress) * (0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 14f)),
                    new Color(1f, 0.035f, 0.46f, 1f));
                MoveCharacter(GetVerticalMovement(deltaTime));
                if (progress >= 1f)
                {
                    ResolveWaveAttack();
                    attackPhase = AttackPhase.Recovery;
                    attackStartedAt = Time.time;
                    SetAreaWarningRing(false);
                }
                break;
            }

            case AttackPhase.Recovery:
                MoveCharacter(GetVerticalMovement(deltaTime));
                SetWarningGlow(0.10f, new Color(0.70f, 0.03f, 0.60f, 1f));
                if (elapsed >= (phaseTwo ? 0.5f : 0.72f))
                {
                    attackPhase = AttackPhase.None;
                    SetWarningGlow(0f);
                }
                break;
        }
    }

    private void TryDealLungeDamage(Vector3 previousPosition, Vector3 currentPosition)
    {
        if (attackHitApplied || target == null)
        {
            return;
        }
        Vector3 targetPosition = target.transform.position + Vector3.up * 0.9f;
        Vector3 segment = currentPosition - previousPosition;
        float segmentLength = segment.magnitude;
        float distance = segmentLength > 0.0001f
            ? Vector3.Distance(targetPosition, previousPosition + segment.normalized * Mathf.Clamp(Vector3.Dot(targetPosition - previousPosition, segment.normalized), 0f, segmentLength))
            : Vector3.Distance(targetPosition, currentPosition);
        if (distance <= lungeHitRadius + 0.42f)
        {
            CombatHealth targetHealth = target.GetComponent<CombatHealth>();
            if (targetHealth != null)
            {
                targetHealth.TakeDamage(lungeDamage * (phaseTwo ? 1.35f : 1f));
            }
            attackHitApplied = true;
        }
    }

    private void ResolveWaveAttack()
    {
        if (target == null)
        {
            return;
        }
        Vector3 targetPoint = target.transform.position + Vector3.up * 0.9f;
        Vector3 center = areaAttackCenter + Vector3.up * 0.9f;
        if ((targetPoint - center).sqrMagnitude <= areaAttackRadius * areaAttackRadius)
        {
            CombatHealth targetHealth = target.GetComponent<CombatHealth>();
            if (targetHealth != null)
            {
                targetHealth.TakeDamage(areaAttackDamage * (phaseTwo ? 1.35f : 1f));
            }
        }
        if (combatFeedback != null)
        {
            combatFeedback.PlayMagicBurst(22, true, 0.18f, 0.22f);
        }
    }

    private void UpdateFreeWillHead(float deltaTime)
    {
        if (headBone == null || target == null)
        {
            return;
        }
        Vector3 worldDirection = target.transform.position + Vector3.up * 1.3f - headBone.position;
        if (!IsUsableDirection(worldDirection))
        {
            return;
        }
        Transform parent = headBone.parent;
        Vector3 localDirection = parent != null ? parent.InverseTransformDirection(worldDirection.normalized) : worldDirection.normalized;
        float yaw = Mathf.Clamp(Mathf.Atan2(localDirection.x, localDirection.z) * Mathf.Rad2Deg, -38f, 38f);
        float pitch = Mathf.Clamp(-Mathf.Atan2(localDirection.y, Mathf.Sqrt(localDirection.x * localDirection.x + localDirection.z * localDirection.z)) * Mathf.Rad2Deg, -18f, 18f);
        Quaternion targetRotation = headRestRotation * Quaternion.Euler(pitch, yaw, 0f);
        headBone.localRotation = Quaternion.Slerp(headBone.localRotation, targetRotation, Mathf.Clamp01(deltaTime * 1.8f));
    }

    private void UpdateHeadAim()
    {
        if (storyStage == StoryStage.FreeWill)
        {
            UpdateFreeWillHead(Time.deltaTime);
            return;
        }
        if (storyStage == StoryStage.Boss && target != null && headBone != null)
        {
            Vector3 worldDirection = target.transform.position + Vector3.up * 1.25f - headBone.position;
            if (IsUsableDirection(worldDirection))
            {
                Vector3 localDirection = headBone.parent != null
                    ? headBone.parent.InverseTransformDirection(worldDirection.normalized)
                    : worldDirection.normalized;
                float yaw = Mathf.Clamp(Mathf.Atan2(localDirection.x, localDirection.z) * Mathf.Rad2Deg, -28f, 28f);
                Quaternion desired = headRestRotation * Quaternion.Euler(0f, yaw, 0f);
                headBone.localRotation = Quaternion.Slerp(headBone.localRotation, desired, Time.deltaTime * 2.5f);
            }
        }
    }

    private void ApplyFlightPose(float blend, Vector3 velocity)
    {
        if (visualRoot == null)
        {
            return;
        }
        Vector3 horizontalVelocity = velocity;
        horizontalVelocity.y = 0f;
        float forwardMotion = Mathf.Clamp01(horizontalVelocity.magnitude / Mathf.Max(0.01f, flightMoveSpeed));
        float sway = Mathf.Sin(Time.time * 2.1f);
        float breathing = Mathf.Sin(Time.time * 1.65f);
        float lean = 8f + forwardMotion * 5f;
        SetFlightBone(leftArm, leftArmRest, new Vector3(-10f + sway * 2f, 0f, -28f), blend);
        SetFlightBone(rightArm, rightArmRest, new Vector3(-10f - sway * 2f, 0f, 28f), blend);
        SetFlightBone(leftForeArm, leftForeArmRest, new Vector3(-16f + breathing * 3f, 0f, -7f), blend);
        SetFlightBone(rightForeArm, rightForeArmRest, new Vector3(-16f + breathing * 3f, 0f, 7f), blend);
        SetFlightBone(leftUpperLeg, leftUpperLegRest, new Vector3(-10f + sway * 1.5f, 0f, -2f), blend);
        SetFlightBone(rightUpperLeg, rightUpperLegRest, new Vector3(-10f - sway * 1.5f, 0f, 2f), blend);
        SetFlightBone(leftLowerLeg, leftLowerLegRest, new Vector3(17f, 0f, 0f), blend);
        SetFlightBone(rightLowerLeg, rightLowerLegRest, new Vector3(19f, 0f, 0f), blend);
        SetFlightBone(spine, spineRest, new Vector3(-lean + breathing * 1.5f, 0f, sway * 1.2f), blend);
    }

    private void ApplyRunPose(float cycle)
    {
        float legSwing = Mathf.Sin(cycle * Mathf.PI * 2f);
        float leftKneeBend = Mathf.Max(0f, -legSwing) * 16f;
        float rightKneeBend = Mathf.Max(0f, legSwing) * 16f;
        AddRunOffset(leftUpperLeg, legSwing * 11f);
        AddRunOffset(rightUpperLeg, -legSwing * 11f);
        AddRunOffset(leftLowerLeg, leftKneeBend);
        AddRunOffset(rightLowerLeg, rightKneeBend);
        AddRunOffset(leftArm, -legSwing * 7f);
        AddRunOffset(rightArm, legSwing * 7f);
        AddRunOffset(leftForeArm, 4f + leftKneeBend * 0.18f);
        AddRunOffset(rightForeArm, 4f + rightKneeBend * 0.18f);
        AddRunOffset(spine, 2f);
    }

    private static void AddRunOffset(Transform bone, float x)
    {
        if (bone != null)
        {
            bone.localRotation *= Quaternion.Euler(x, 0f, 0f);
        }
    }

    private static void SetFlightBone(Transform bone, Quaternion rest, Vector3 offsetEuler, float blend)
    {
        if (bone != null)
        {
            bone.localRotation = Quaternion.Slerp(rest, rest * Quaternion.Euler(offsetEuler), Mathf.Clamp01(blend));
        }
    }

    private void UpdateShadowWings()
    {
        float revealTarget = 0f;
        if (storyStage == StoryStage.Mirroring && hasMirrorSnapshot)
        {
            revealTarget = mirrorSnapshot.IsFairyFormActive ? 1f : 0f;
        }
        else if (storyStage == StoryStage.Observing)
        {
            revealTarget = target != null && target.IsFairyFormActive ? 1f : 0f;
        }
        else if (storyStage == StoryStage.FreeWill)
        {
            float wingRevealDuration = Mathf.Max(0.2f, Mathf.Min(0.85f, freeWillDuration * 0.45f));
            revealTarget = Mathf.SmoothStep(0f, 1f, (Time.time - freeWillStartedAt) / wingRevealDuration);
        }
        else if (storyStage == StoryStage.Boss)
        {
            revealTarget = 1f;
        }

        wingRevealAmount = Mathf.MoveTowards(wingRevealAmount, revealTarget, Time.deltaTime * 2.4f);
        float wingScale = Mathf.Lerp(0.002f, 1f, Mathf.SmoothStep(0f, 1f, wingRevealAmount));
        float wind = isFlying ? 1f : 0.08f;
        float time = Time.time;
        if (leftWing != null)
        {
            leftWing.localScale = Vector3.one * wingScale;
            leftWing.localRotation = leftWingRest * Quaternion.Euler(0f, Mathf.Sin(time * 2f) * 7f * wind, -4f - 8f * wind);
        }
        if (rightWing != null)
        {
            rightWing.localScale = Vector3.one * wingScale;
            rightWing.localRotation = rightWingRest * Quaternion.Euler(0f, Mathf.Sin(time * 2f + 0.7f) * 7f * wind, 4f + 8f * wind);
        }
        UpdateWingLines(leftWingLines, wingRevealAmount);
        UpdateWingLines(rightWingLines, wingRevealAmount);
    }

    private void UpdateWingLines(List<LineRenderer> wingLines, float reveal)
    {
        Color startColor = new Color(0.62f, 0.15f, 0.92f, 0.92f * reveal);
        Color endColor = new Color(0.20f, 0.035f, 0.38f, 0.16f * reveal);
        for (int i = 0; i < wingLines.Count; i++)
        {
            LineRenderer line = wingLines[i];
            if (line == null)
            {
                continue;
            }
            line.enabled = reveal > 0.008f;
            line.startColor = startColor;
            line.endColor = endColor;
        }
    }

    private void PrepareDarkWings()
    {
        PrepareWing(leftWing, leftWingLines);
        PrepareWing(rightWing, rightWingLines);
    }

    private void PrepareWing(Transform wingRoot, List<LineRenderer> wingLines)
    {
        if (wingRoot == null)
        {
            return;
        }
        LineRenderer[] lines = wingRoot.GetComponentsInChildren<LineRenderer>(true);
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i] != null && !wingLines.Contains(lines[i]))
            {
                wingLines.Add(lines[i]);
                lines[i].enabled = false;
            }
        }

        Renderer[] renderers = wingRoot.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null)
            {
                continue;
            }
            Material[] materials = renderers[i].sharedMaterials;
            for (int materialIndex = 0; materialIndex < materials.Length; materialIndex++)
            {
                Material material = materials[materialIndex];
                if (material == null)
                {
                    continue;
                }
                if (material.HasProperty("_BaseColor"))
                {
                    Color color = material.GetColor("_BaseColor");
                    color.a = Mathf.Max(color.a, 0.48f);
                    material.SetColor("_BaseColor", color);
                }
                if (material.HasProperty("_Color"))
                {
                    Color color = material.GetColor("_Color");
                    color.a = Mathf.Max(color.a, 0.48f);
                    material.SetColor("_Color", color);
                }
            }
        }
    }

    private void SetLocomotion(bool walking, bool sprinting, float cycle, float speed, bool flying)
    {
        if (legacyAnimation != null && locomotionState != null)
        {
            if (walking && !flying)
            {
                locomotionState.wrapMode = WrapMode.Loop;
                if (!legacyAnimation.IsPlaying(locomotionState.name))
                {
                    legacyAnimation.Play(locomotionState.name, PlayMode.StopAll);
                }

                if (storyStage == StoryStage.Mirroring)
                {
                    locomotionState.speed = 0f;
                    locomotionState.normalizedTime = Mathf.Repeat(cycle, 1f);
                    legacyAnimation.Sample();
                }
                else
                {
                    locomotionState.speed = Mathf.Max(0.1f, sprinting ? speed : 1f);
                }
            }
            else
            {
                legacyAnimation.Stop();
            }
        }

        if (animator != null && animator.runtimeAnimatorController != null)
        {
            animator.speed = flying ? 0.9f : (walking ? (sprinting ? speed : 1f) : 0f);
        }
    }

    private void FreezeLocomotion()
    {
        if (legacyAnimation != null && locomotionState != null && legacyAnimation.isPlaying)
        {
            locomotionState.speed = 0f;
        }
        else if (legacyAnimation != null)
        {
            legacyAnimation.Stop();
        }
        if (animator != null)
        {
            animator.speed = 0f;
        }
    }

    private void CacheOwnedShadowMaterials()
    {
        if (visualRoot == null)
        {
            return;
        }
        Renderer[] renderers = visualRoot.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null || renderers[i] is ParticleSystemRenderer)
            {
                continue;
            }
            Material[] materials = renderers[i].sharedMaterials;
            for (int materialIndex = 0; materialIndex < materials.Length; materialIndex++)
            {
                if (materials[materialIndex] != null && !ownedShadowMaterials.Contains(materials[materialIndex]))
                {
                    ownedShadowMaterials.Add(materials[materialIndex]);
                }
            }
        }
    }

    private void CacheModelParts()
    {
        if (visualRoot == null)
        {
            return;
        }

        modelRenderers = visualRoot.GetComponentsInChildren<Renderer>(true);
        visualRestPosition = visualRoot.localPosition;
        visualRestRotation = visualRoot.localRotation;
        visualBaseScale = visualRoot.localScale;
        visualRoot.localScale = visualBaseScale * 0.55f;
        Transform[] bones = visualRoot.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < bones.Length; i++)
        {
            Transform bone = bones[i];
            string name = ShortBoneName(bone.name);
            switch (name)
            {
                case "Head": headBone = bone; break;
                case "LeftUpLeg": leftUpperLeg = bone; break;
                case "RightUpLeg": rightUpperLeg = bone; break;
                case "LeftLeg": leftLowerLeg = bone; break;
                case "RightLeg": rightLowerLeg = bone; break;
                case "LeftArm": leftArm = bone; break;
                case "RightArm": rightArm = bone; break;
                case "LeftForeArm": leftForeArm = bone; break;
                case "RightForeArm": rightForeArm = bone; break;
                case "Spine": spine = bone; break;
                case "Left ether wing": leftWing = bone; break;
                case "Right ether wing": rightWing = bone; break;
            }
        }
        headRestRotation = GetRestRotation(headBone);
        leftUpperLegRest = GetRestRotation(leftUpperLeg);
        rightUpperLegRest = GetRestRotation(rightUpperLeg);
        leftLowerLegRest = GetRestRotation(leftLowerLeg);
        rightLowerLegRest = GetRestRotation(rightLowerLeg);
        leftArmRest = GetRestRotation(leftArm);
        rightArmRest = GetRestRotation(rightArm);
        leftForeArmRest = GetRestRotation(leftForeArm);
        rightForeArmRest = GetRestRotation(rightForeArm);
        spineRest = GetRestRotation(spine);
        leftWingRest = GetRestRotation(leftWing);
        rightWingRest = GetRestRotation(rightWing);

        legacyAnimation = visualRoot.GetComponentInChildren<Animation>(true);
        animator = visualRoot.GetComponentInChildren<Animator>(true);
        if (legacyAnimation != null)
        {
            legacyAnimation.playAutomatically = false;
            foreach (AnimationState state in legacyAnimation)
            {
                state.wrapMode = WrapMode.Loop;
                if (locomotionState == null)
                {
                    locomotionState = state;
                }
            }
            if (legacyAnimation.clip != null && legacyAnimation[legacyAnimation.clip.name] != null)
            {
                locomotionState = legacyAnimation[legacyAnimation.clip.name];
            }
            legacyAnimation.Stop();
        }
        if (animator != null)
        {
            animator.applyRootMotion = false;
            if (animator.runtimeAnimatorController == null)
            {
                animator.enabled = false;
            }
        }
    }

    private static string ShortBoneName(string name)
    {
        int separator = Mathf.Max(name.LastIndexOf(':'), name.LastIndexOf('_'));
        return separator >= 0 ? name.Substring(separator + 1) : name;
    }

    private static Quaternion GetRestRotation(Transform bone)
    {
        return bone != null ? bone.localRotation : Quaternion.identity;
    }

    private void FaceTarget(float deltaTime, float degreesPerSecond)
    {
        if (target == null)
        {
            return;
        }
        Vector3 direction = target.transform.position - transform.position;
        direction.y = 0f;
        if (!IsUsableDirection(direction))
        {
            return;
        }
        Quaternion desired = Quaternion.LookRotation(direction.normalized, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, desired, degreesPerSecond * Mathf.Max(0f, deltaTime));
    }

    private void MoveCharacter(Vector3 displacement)
    {
        if (controller != null && controller.enabled && IsFinite(displacement))
        {
            controller.Move(displacement);
        }
    }

    private Vector3 KeepAwayFromPlayer(Vector3 desired, Vector3 playerPosition, float minimumDistance)
    {
        Vector3 horizontal = desired - playerPosition;
        horizontal.y = 0f;
        float minimumSquared = minimumDistance * minimumDistance;
        if (horizontal.sqrMagnitude >= minimumSquared)
        {
            return desired;
        }

        Vector3 fallback = transform.position - playerPosition;
        fallback.y = 0f;
        if (!IsUsableDirection(fallback))
        {
            fallback = target != null ? -Vector3.ProjectOnPlane(target.transform.forward, Vector3.up) : Vector3.right;
        }
        if (!IsUsableDirection(fallback))
        {
            fallback = Vector3.right;
        }
        fallback.Normalize();
        desired.x = playerPosition.x + fallback.x * minimumDistance;
        desired.z = playerPosition.z + fallback.z * minimumDistance;
        return desired;
    }

    private void UpdateWarningLight()
    {
        if (warningLight == null)
        {
            return;
        }
        float pulse = 0.82f + 0.18f * Mathf.Sin(Time.unscaledTime * (phaseTwo ? 12f : 7f));
        float baseline = storyStage == StoryStage.Observing ? 0.16f : (storyStage == StoryStage.FreeWill ? 0.9f : (storyStage == StoryStage.Boss ? 0.48f : 0f));
        float targetIntensity = baseline * pulse + warningStrength * 2.1f;
        warningLight.intensity = Mathf.Lerp(warningLight.intensity, targetIntensity, Time.deltaTime * 3.5f);
        warningLight.color = warningColor;
        warningLight.range = storyStage == StoryStage.Observing ? 3.8f : 4.7f;
    }

    private void SetWarningGlow(float strength, Color color)
    {
        warningStrength = Mathf.Clamp01(strength);
        warningColor = color;
        if (combatFeedback != null)
        {
            combatFeedback.SetWarningGlow(warningStrength, color);
        }
        if (warningLight != null)
        {
            warningLight.color = color;
        }
    }

    private void CreateWarningLight()
    {
        GameObject lightObject = new GameObject("DARK FAYA - shadow aura");
        lightObject.transform.SetParent(transform, false);
        lightObject.transform.localPosition = new Vector3(0f, 1.1f, 0f);
        warningLight = lightObject.AddComponent<Light>();
        warningLight.type = LightType.Point;
        warningLight.color = warningColor;
        warningLight.intensity = 0.08f;
        warningLight.range = 3.8f;
        warningLight.shadows = LightShadows.None;
    }

    private void CreateAreaWarningRing()
    {
        GameObject ringObject = new GameObject("DARK FAYA - shadow wave warning");
        ringObject.transform.SetParent(transform, false);
        areaWarningRing = ringObject.AddComponent<LineRenderer>();
        areaWarningRing.useWorldSpace = true;
        areaWarningRing.loop = true;
        areaWarningRing.positionCount = 65;
        areaWarningRing.startWidth = 0.065f;
        areaWarningRing.endWidth = 0.045f;
        areaWarningRing.shadowCastingMode = ShadowCastingMode.Off;
        areaWarningRing.receiveShadows = false;
        areaWarningRing.enabled = false;
        Shader shader = Shader.Find("Sprites/Default");
        if (shader != null)
        {
            areaWarningMaterial = new Material(shader);
            areaWarningMaterial.name = "DARK FAYA - warning ring material";
            areaWarningMaterial.color = new Color(0.92f, 0.03f, 0.45f, 0.82f);
            areaWarningRing.sharedMaterial = areaWarningMaterial;
        }
    }

    private void SetAreaWarningRing(bool visible)
    {
        if (areaWarningRing != null)
        {
            areaWarningRing.enabled = visible;
        }
    }

    private void UpdateAreaWarningRing(float progress)
    {
        if (areaWarningRing == null)
        {
            return;
        }
        areaWarningRing.enabled = true;
        float radius = Mathf.Lerp(areaAttackRadius * 1.35f, areaAttackRadius, Mathf.Clamp01(progress));
        for (int i = 0; i < areaWarningRing.positionCount; i++)
        {
            float angle = i * Mathf.PI * 2f / (areaWarningRing.positionCount - 1);
            areaWarningRing.SetPosition(i, areaAttackCenter + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius));
        }
        float alpha = 0.35f + 0.55f * Mathf.Clamp01(progress);
        if (areaWarningMaterial != null)
        {
            areaWarningMaterial.color = new Color(0.92f, 0.03f, 0.45f, alpha);
        }
    }

    private void HandleDamaged(CombatHealth damagedHealth, float amount)
    {
        deathReactionStartedAt = Time.unscaledTime;
        deathReactionStrength = Mathf.Clamp(amount / 30f, 0.35f, 1f);
    }

    private void UpdateDamageReaction()
    {
        if (visualRoot == null || deathReactionStartedAt < 0f || storyStage == StoryStage.Mirroring)
        {
            return;
        }
        const float duration = 0.24f;
        float progress = Mathf.Clamp01((Time.unscaledTime - deathReactionStartedAt) / duration);
        float recoil = Mathf.Sin(progress * Mathf.PI) * deathReactionStrength;
        Quaternion reaction = visualRestRotation * Quaternion.Euler(-7f * recoil, 0f, 7f * recoil);
        visualRoot.localRotation = Quaternion.Slerp(visualRoot.localRotation, reaction, Time.unscaledDeltaTime * 14f);
        if (progress >= 1f)
        {
            visualRoot.localRotation = visualRestRotation;
            deathReactionStartedAt = -1f;
            deathReactionStrength = 0f;
        }
    }

    private void HandleDepleted(CombatHealth depletedHealth)
    {
        storyStage = StoryStage.Defeated;
        if (health != null)
        {
            health.SetDamageEnabled(false);
        }
        attackPhase = AttackPhase.None;
        hasMirrorSnapshot = false;
        SetAreaWarningRing(false);
        FreezeLocomotion();
        SetWarningGlow(0f);
        if (warningLight != null)
        {
            warningLight.intensity = 0f;
        }
        if (controller != null)
        {
            controller.enabled = false;
        }
        Action<DarkFayaAgent> defeated = Defeated;
        if (defeated != null)
        {
            defeated(this);
        }
    }

    private static bool IsUsableDirection(Vector3 direction)
    {
        float magnitudeSquared = direction.sqrMagnitude;
        return magnitudeSquared > 0.000001f && !float.IsNaN(magnitudeSquared) && !float.IsInfinity(magnitudeSquared);
    }

    private static bool IsFinite(Vector3 value)
    {
        return !float.IsNaN(value.x) && !float.IsInfinity(value.x) &&
            !float.IsNaN(value.y) && !float.IsInfinity(value.y) &&
            !float.IsNaN(value.z) && !float.IsInfinity(value.z);
    }

    private void OnDestroy()
    {
        if (health != null)
        {
            health.Depleted -= HandleDepleted;
            health.Damaged -= HandleDamaged;
        }
        if (areaWarningMaterial != null)
        {
            Destroy(areaWarningMaterial);
        }
        for (int i = 0; i < ownedShadowMaterials.Count; i++)
        {
            if (ownedShadowMaterials[i] != null)
            {
                Destroy(ownedShadowMaterials[i]);
            }
        }
    }
}
