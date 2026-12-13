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

    private enum ShadowAttack
    {
        None,
        ShadowRush,
        DarkFlight,
        MirrorStrike,
        BlackNova,
        Predator
    }

    private enum AttackPhase
    {
        None,
        ShadowRushWarning,
        ShadowRush,
        DarkFlightWarning,
        DarkFlight,
        MirrorStrikeWarning,
        MirrorStrike,
        BlackNovaWarning,
        PredatorWarning,
        PredatorStrike,
        Recovery
    }

    [Serializable]
    public sealed class Tuning
    {
        [Header("Boss movement")]
        [Min(0.1f)] public float groundMoveSpeed = 3.4f;
        [Min(0.1f)] public float flightMoveSpeed = 6.2f;
        [Min(0.1f)] public float flightAltitude = 1.7f;
        [Min(0.1f)] public float flightVerticalSpeed = 3.2f;
        [Min(0.1f)] public float turnSpeed = 480f;
        [Min(0.1f)] public float gravity = 20f;
        [Min(0.5f)] public float preferredDistance = 2.2f;
        [Min(1f)] public float mirrorMaximumSpeed = 13f;
        [Min(0.05f)] public float mirrorSmoothTime = 0.16f;
        [Min(0.5f)] public float minimumMirrorSeparation = 2.1f;

        [Header("SHADOW RUSH")]
        [Min(0.5f)] public float shadowRushStartRange = 5.5f;
        [Min(0.1f)] public float shadowRushCooldown = 3.1f;
        [Min(0.1f)] public float shadowRushWarningDuration = 0.82f;
        [Min(0.05f)] public float shadowRushDuration = 0.42f;
        [Min(0.1f)] public float shadowRushSpeed = 15f;
        [Min(0f)] public float shadowRushDamage = 20f;
        [Min(0.1f)] public float shadowRushHitRadius = 1.25f;

        [Header("DARK FLIGHT")]
        [Min(1f)] public float darkFlightStartRange = 11f;
        [Min(0.1f)] public float darkFlightCooldown = 6.4f;
        [Min(0.1f)] public float darkFlightWarningDuration = 1.15f;
        [Min(0.05f)] public float darkFlightDiveDuration = 0.58f;
        [Min(0.1f)] public float darkFlightDiveSpeed = 18f;
        [Min(0f)] public float darkFlightDamage = 25f;
        [Min(0.1f)] public float darkFlightHitRadius = 1.65f;

        [Header("MIRROR STRIKE")]
        [Min(1f)] public float mirrorStrikeStartRange = 9.5f;
        [Min(0.1f)] public float mirrorStrikeCooldown = 5.4f;
        [Min(0.1f)] public float mirrorStrikeWarningDuration = 0.92f;
        [Min(0.05f)] public float mirrorStrikeDuration = 0.38f;
        [Min(0.1f)] public float mirrorStrikeSpeed = 17f;
        [Min(0f)] public float mirrorStrikeDamage = 19f;
        [Min(0.1f)] public float mirrorStrikeHitRadius = 1.15f;
        [Min(0f)] public float mirrorStrikePredictionLead = 0.48f;

        [Header("BLACK NOVA")]
        [Min(0.1f)] public float blackNovaCooldown = 8f;
        [Min(0.1f)] public float blackNovaStartRange = 7.5f;
        [Min(0.1f)] public float blackNovaWarningDuration = 1.25f;
        [Min(0.1f)] public float blackNovaImpactDuration = 0.48f;
        [Min(0.1f)] public float blackNovaRadius = 3.2f;
        [Min(0f)] public float blackNovaDamage = 32f;

        [Header("PREDATOR")]
        [Min(1f)] public float predatorStartRange = 10f;
        [Min(0.1f)] public float predatorCooldown = 7.1f;
        [Min(0.1f)] public float predatorWarningDuration = 1.25f;
        [Min(0.05f)] public float predatorStrikeDuration = 0.48f;
        [Min(0.1f)] public float predatorStrikeSpeed = 18f;
        [Min(0f)] public float predatorDamage = 23f;
        [Min(0.1f)] public float predatorHitRadius = 1.4f;
        [Min(0f)] public float predatorPredictionLead = 0.62f;
        [Min(0.1f)] public float predatorMarkTrackingSpeed = 2.8f;

        [Header("Adaptive behavior and phase two")]
        [Range(0f, 1f)] public float adaptationStrength = 0.48f;
        [Min(1f)] public float behaviorMemorySeconds = 14f;
        [Range(0f, 1f)] public float adaptationTrigger = 0.24f;
        [Range(0.1f, 1f)] public float phaseTwoHealthThreshold = 0.4f;
        [Min(1f)] public float phaseTwoSpeedMultiplier = 1.45f;
        [Min(1f)] public float phaseTwoDamageMultiplier = 1.2f;
        [Min(0f)] public float recoveryDuration = 0.72f;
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

    [Header("SHADOW RUSH")]
    [SerializeField, Min(0.5f)] private float shadowRushStartRange = 5.5f;
    [SerializeField, Min(0.1f)] private float shadowRushCooldown = 3.1f;
    [SerializeField, Min(0.1f)] private float shadowRushWarningDuration = 0.82f;
    [SerializeField, Min(0.05f)] private float shadowRushDuration = 0.42f;
    [SerializeField, Min(0.1f)] private float shadowRushSpeed = 15f;
    [SerializeField, Min(0f)] private float shadowRushDamage = 20f;
    [SerializeField, Min(0.1f)] private float shadowRushHitRadius = 1.25f;

    [Header("DARK FLIGHT")]
    [SerializeField, Min(1f)] private float darkFlightStartRange = 11f;
    [SerializeField, Min(0.1f)] private float darkFlightCooldown = 6.4f;
    [SerializeField, Min(0.1f)] private float darkFlightWarningDuration = 1.15f;
    [SerializeField, Min(0.05f)] private float darkFlightDiveDuration = 0.58f;
    [SerializeField, Min(0.1f)] private float darkFlightDiveSpeed = 18f;
    [SerializeField, Min(0f)] private float darkFlightDamage = 25f;
    [SerializeField, Min(0.1f)] private float darkFlightHitRadius = 1.65f;

    [Header("MIRROR STRIKE")]
    [SerializeField, Min(1f)] private float mirrorStrikeStartRange = 9.5f;
    [SerializeField, Min(0.1f)] private float mirrorStrikeCooldown = 5.4f;
    [SerializeField, Min(0.1f)] private float mirrorStrikeWarningDuration = 0.92f;
    [SerializeField, Min(0.05f)] private float mirrorStrikeDuration = 0.38f;
    [SerializeField, Min(0.1f)] private float mirrorStrikeSpeed = 17f;
    [SerializeField, Min(0f)] private float mirrorStrikeDamage = 19f;
    [SerializeField, Min(0.1f)] private float mirrorStrikeHitRadius = 1.15f;
    [SerializeField, Min(0f)] private float mirrorStrikePredictionLead = 0.48f;

    [Header("BLACK NOVA")]
    [SerializeField, Min(0.1f)] private float blackNovaCooldown = 8f;
    [SerializeField, Min(0.1f)] private float blackNovaStartRange = 7.5f;
    [SerializeField, Min(0.1f)] private float blackNovaWarningDuration = 1.25f;
    [SerializeField, Min(0.1f)] private float blackNovaImpactDuration = 0.48f;
    [SerializeField, Min(0.1f)] private float blackNovaRadius = 3.2f;
    [SerializeField, Min(0f)] private float blackNovaDamage = 32f;

    [Header("PREDATOR")]
    [SerializeField, Min(1f)] private float predatorStartRange = 10f;
    [SerializeField, Min(0.1f)] private float predatorCooldown = 7.1f;
    [SerializeField, Min(0.1f)] private float predatorWarningDuration = 1.25f;
    [SerializeField, Min(0.05f)] private float predatorStrikeDuration = 0.48f;
    [SerializeField, Min(0.1f)] private float predatorStrikeSpeed = 18f;
    [SerializeField, Min(0f)] private float predatorDamage = 23f;
    [SerializeField, Min(0.1f)] private float predatorHitRadius = 1.4f;
    [SerializeField, Min(0f)] private float predatorPredictionLead = 0.62f;
    [SerializeField, Min(0.1f)] private float predatorMarkTrackingSpeed = 2.8f;

    [Header("Adaptive behavior")]
    [SerializeField, Range(0f, 1f)] private float adaptationStrength = 0.48f;
    [SerializeField, Min(1f)] private float behaviorMemorySeconds = 14f;
    [SerializeField, Range(0f, 1f)] private float adaptationTrigger = 0.24f;

    [Header("Phase two")]
    [SerializeField, Range(0.1f, 1f)] private float phaseTwoHealthThreshold = 0.4f;
    [SerializeField, Min(1f)] private float phaseTwoSpeedMultiplier = 1.45f;
    [SerializeField, Min(1f)] private float phaseTwoDamageMultiplier = 1.2f;
    [SerializeField, Min(0f)] private float recoveryDuration = 0.72f;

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
    private Light storyChargeLight;
    private LineRenderer areaWarningRing;
    private Material areaWarningMaterial;
    private Material storyChargeMaterial;
    private Material rushWarningMaterial;
    private LineRenderer rushWarningLine;
    private readonly List<LineRenderer> storyChargeRings = new List<LineRenderer>();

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
    private Vector3 warningCenter;
    private Color ringWarningColor = new Color(0.92f, 0.03f, 0.45f, 0.82f);
    private Vector3 attackEndPosition;
    private Vector3 previousDashPosition;
    private Vector3 cutsceneLungeStart;
    private Vector3 cutsceneLungeEnd;
    private Player.MotionSnapshot mirrorSnapshot;
    private FairyMagic targetMagic;
    private CombatHealth targetHealth;
    private bool hasMirrorSnapshot;
    private bool isFlying;
    private bool phaseTwo;
    private bool attackHitApplied;
    private bool novaImpactActive;
    private bool introductionLungePrepared;
    private bool revealCutsceneActive;
    private bool wasTargetDodging;
    private bool targetHadShield;
    private float verticalVelocity;
    private float flightPoseBlend;
    private float wingRevealAmount;
    private float warningRadius;
    private float dodgeStyle;
    private float flightStyle;
    private float shieldStyle;
    private float magicStyle;
    private Vector3 mirrorOffset;
    private float nextFlightChangeAt;
    private float nextShadowRushAt;
    private float nextDarkFlightAt;
    private float nextMirrorStrikeAt;
    private float nextBlackNovaAt;
    private float nextPredatorAt;
    private float attackStartedAt;
    private float novaImpactStartedAt;
    private float revealStartedAt;
    private float revealDuration = 0.9f;
    private float freeWillStartedAt;
    private float freeWillDuration = 1.8f;
    private float deathReactionStartedAt = -1f;
    private float deathReactionStrength;
    private float warningStrength;
    private float cutscenePoseStrength;
    private ShadowAttack currentAttack;
    private ShadowAttack lastAttack;
    private AttackPhase attackPhase;
    private int attackPatternIndex;
    private StoryStage storyStage = StoryStage.Observing;
    private Color warningColor = new Color(0.62f, 0.08f, 0.88f, 1f);

    public event Action<DarkFayaAgent> Defeated;

    public CombatHealth Health => health;
    public bool IsCombatActive => storyStage == StoryStage.Boss && health != null && health.IsAlive;
    public bool IsPhaseTwo => phaseTwo;
    public bool IsAttackWarning => IsWarningPhase(attackPhase);
    public string AttackWarningName => GetAttackName(currentAttack);
    public float AttackWarningRemaining
    {
        get
        {
            float duration = GetWarningDuration(attackPhase);
            return duration > 0f ? Mathf.Max(0f, duration - (Time.time - attackStartedAt)) : 0f;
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

    public void Configure(Tuning tuning)
    {
        if (tuning == null)
        {
            return;
        }

        groundMoveSpeed = Mathf.Max(0.1f, tuning.groundMoveSpeed);
        flightMoveSpeed = Mathf.Max(0.1f, tuning.flightMoveSpeed);
        flightAltitude = Mathf.Max(0.1f, tuning.flightAltitude);
        flightVerticalSpeed = Mathf.Max(0.1f, tuning.flightVerticalSpeed);
        turnSpeed = Mathf.Max(0.1f, tuning.turnSpeed);
        gravity = Mathf.Max(0.1f, tuning.gravity);
        preferredDistance = Mathf.Max(0.5f, tuning.preferredDistance);
        mirrorMaximumSpeed = Mathf.Max(1f, tuning.mirrorMaximumSpeed);
        mirrorSmoothTime = Mathf.Max(0.05f, tuning.mirrorSmoothTime);
        minimumMirrorSeparation = Mathf.Max(0.5f, tuning.minimumMirrorSeparation);

        shadowRushStartRange = Mathf.Max(0.5f, tuning.shadowRushStartRange);
        shadowRushCooldown = Mathf.Max(0.1f, tuning.shadowRushCooldown);
        shadowRushWarningDuration = Mathf.Max(0.1f, tuning.shadowRushWarningDuration);
        shadowRushDuration = Mathf.Max(0.05f, tuning.shadowRushDuration);
        shadowRushSpeed = Mathf.Max(0.1f, tuning.shadowRushSpeed);
        shadowRushDamage = Mathf.Max(0f, tuning.shadowRushDamage);
        shadowRushHitRadius = Mathf.Max(0.1f, tuning.shadowRushHitRadius);

        darkFlightStartRange = Mathf.Max(1f, tuning.darkFlightStartRange);
        darkFlightCooldown = Mathf.Max(0.1f, tuning.darkFlightCooldown);
        darkFlightWarningDuration = Mathf.Max(0.1f, tuning.darkFlightWarningDuration);
        darkFlightDiveDuration = Mathf.Max(0.05f, tuning.darkFlightDiveDuration);
        darkFlightDiveSpeed = Mathf.Max(0.1f, tuning.darkFlightDiveSpeed);
        darkFlightDamage = Mathf.Max(0f, tuning.darkFlightDamage);
        darkFlightHitRadius = Mathf.Max(0.1f, tuning.darkFlightHitRadius);

        mirrorStrikeStartRange = Mathf.Max(1f, tuning.mirrorStrikeStartRange);
        mirrorStrikeCooldown = Mathf.Max(0.1f, tuning.mirrorStrikeCooldown);
        mirrorStrikeWarningDuration = Mathf.Max(0.1f, tuning.mirrorStrikeWarningDuration);
        mirrorStrikeDuration = Mathf.Max(0.05f, tuning.mirrorStrikeDuration);
        mirrorStrikeSpeed = Mathf.Max(0.1f, tuning.mirrorStrikeSpeed);
        mirrorStrikeDamage = Mathf.Max(0f, tuning.mirrorStrikeDamage);
        mirrorStrikeHitRadius = Mathf.Max(0.1f, tuning.mirrorStrikeHitRadius);
        mirrorStrikePredictionLead = Mathf.Max(0f, tuning.mirrorStrikePredictionLead);

        blackNovaCooldown = Mathf.Max(0.1f, tuning.blackNovaCooldown);
        blackNovaStartRange = Mathf.Max(0.1f, tuning.blackNovaStartRange);
        blackNovaWarningDuration = Mathf.Max(0.1f, tuning.blackNovaWarningDuration);
        blackNovaImpactDuration = Mathf.Max(0.1f, tuning.blackNovaImpactDuration);
        blackNovaRadius = Mathf.Max(0.1f, tuning.blackNovaRadius);
        blackNovaDamage = Mathf.Max(0f, tuning.blackNovaDamage);

        predatorStartRange = Mathf.Max(1f, tuning.predatorStartRange);
        predatorCooldown = Mathf.Max(0.1f, tuning.predatorCooldown);
        predatorWarningDuration = Mathf.Max(0.1f, tuning.predatorWarningDuration);
        predatorStrikeDuration = Mathf.Max(0.05f, tuning.predatorStrikeDuration);
        predatorStrikeSpeed = Mathf.Max(0.1f, tuning.predatorStrikeSpeed);
        predatorDamage = Mathf.Max(0f, tuning.predatorDamage);
        predatorHitRadius = Mathf.Max(0.1f, tuning.predatorHitRadius);
        predatorPredictionLead = Mathf.Max(0f, tuning.predatorPredictionLead);
        predatorMarkTrackingSpeed = Mathf.Max(0.1f, tuning.predatorMarkTrackingSpeed);

        adaptationStrength = Mathf.Clamp01(tuning.adaptationStrength);
        behaviorMemorySeconds = Mathf.Max(1f, tuning.behaviorMemorySeconds);
        adaptationTrigger = Mathf.Clamp01(tuning.adaptationTrigger);
        phaseTwoHealthThreshold = Mathf.Clamp(tuning.phaseTwoHealthThreshold, 0.1f, 1f);
        phaseTwoSpeedMultiplier = Mathf.Max(1f, tuning.phaseTwoSpeedMultiplier);
        phaseTwoDamageMultiplier = Mathf.Max(1f, tuning.phaseTwoDamageMultiplier);
        recoveryDuration = Mathf.Max(0f, tuning.recoveryDuration);
    }

    public void Initialize(Player player, Transform clonedVisualRoot, float maxHealth, float appearanceTime)
    {
        target = player;
        visualRoot = clonedVisualRoot;
        controller = GetComponent<CharacterController>();
        health = GetComponent<CombatHealth>();
        combatFeedback = GetComponent<CombatFeedback>();
        targetHealth = target != null ? target.GetComponent<CombatHealth>() : null;
        targetMagic = target != null ? target.GetComponent<FairyMagic>() : null;
        if (targetMagic != null)
        {
            targetMagic.AbilityUsed -= HandleTargetAbilityUsed;
            targetMagic.AbilityUsed += HandleTargetAbilityUsed;
        }
        wasTargetDodging = target != null && target.IsDodging;
        targetHadShield = targetHealth != null && targetHealth.HasShield;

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
        CreateRushWarningLine();
        CreateStoryChargeEffects();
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

            Material[] sourceMaterials = targetRenderer.sharedMaterials;
            if (sourceMaterials == null || sourceMaterials.Length == 0)
            {
                continue;
            }

            Material[] shadowMaterials = new Material[sourceMaterials.Length];
            for (int materialIndex = 0; materialIndex < sourceMaterials.Length; materialIndex++)
            {
                Material sourceMaterial = sourceMaterials[materialIndex];
                if (sourceMaterial == null)
                {
                    continue;
                }

                // Instantiate explicitly so no dark tint can ever reach the player's runtime palette.
                Material material = new Material(sourceMaterial)
                {
                    name = sourceMaterial.name + " (DARK FAYA instance)"
                };
                shadowMaterials[materialIndex] = material;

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
            targetRenderer.sharedMaterials = shadowMaterials;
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

    public void BeginRevealCutsceneLunge(float stopDistance)
    {
        revealCutsceneActive = true;
        if (target == null)
        {
            return;
        }

        Vector3 toPlayer = target.transform.position - transform.position;
        toPlayer.y = 0f;
        if (!IsUsableDirection(toPlayer))
        {
            toPlayer = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        }
        if (!IsUsableDirection(toPlayer))
        {
            toPlayer = Vector3.forward;
        }
        toPlayer.Normalize();

        cutsceneLungeStart = transform.position;
        cutsceneLungeEnd = target.transform.position - toPlayer * Mathf.Max(0.8f, stopDistance);
        cutsceneLungeEnd.y = target.transform.position.y;
        introductionLungePrepared = true;
        transform.rotation = Quaternion.LookRotation(toPlayer, Vector3.up);
    }

    public void SetRevealCutscenePose(float charge)
    {
        revealCutsceneActive = true;
        cutscenePoseStrength = Mathf.Clamp01(charge);
        UpdateStoryChargeVisual(cutscenePoseStrength, Time.unscaledTime);
        SetWarningGlow(cutscenePoseStrength * 0.46f, new Color(0.76f, 0.035f, 1f, 1f));
    }

    public void UpdateRevealCutsceneLunge(float progress)
    {
        if (!introductionLungePrepared)
        {
            return;
        }

        float normalizedProgress = Mathf.Clamp01(progress);
        float eased = 1f - Mathf.Pow(1f - normalizedProgress, 3f);
        Vector3 desiredPosition = Vector3.Lerp(cutsceneLungeStart, cutsceneLungeEnd, eased);
        MoveCharacter(desiredPosition - transform.position);
        if (target != null)
        {
            FaceTarget(Time.unscaledDeltaTime, turnSpeed * 2.5f);
        }
    }

    public void EndRevealCutscene()
    {
        introductionLungePrepared = false;
        revealCutsceneActive = false;
        cutscenePoseStrength = 0f;
        UpdateStoryChargeVisual(0f, Time.unscaledTime);
        SetWarningGlow(storyStage == StoryStage.FreeWill ? 0.2f : 0f,
            new Color(0.88f, 0.035f, 0.72f, 1f));
    }

    public void ActivateBossFight()
    {
        if (health == null || !health.IsAlive)
        {
            return;
        }
        EndRevealCutscene();
        storyStage = StoryStage.Boss;
        health.SetDamageEnabled(true);
        attackPhase = AttackPhase.None;
        currentAttack = ShadowAttack.None;
        lastAttack = ShadowAttack.None;
        attackPatternIndex = 0;
        nextShadowRushAt = Time.time + 1.1f;
        nextDarkFlightAt = Time.time + 3.8f;
        nextMirrorStrikeAt = Time.time + 2.6f;
        nextPredatorAt = Time.time + 6.2f;
        nextBlackNovaAt = Time.time + 7f;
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
        currentAttack = ShadowAttack.None;
        novaImpactActive = false;
        SetAreaWarningRing(false);
        SetRushWarningVisible(false);
        EndRevealCutscene();
        SetWarningGlow(0f);
        if (targetMagic != null)
        {
            targetMagic.AbilityUsed -= HandleTargetAbilityUsed;
            targetMagic = null;
        }
        target = null;
        enabled = false;
    }

    private void Update()
    {
        if (health == null || !health.IsAlive || storyStage == StoryStage.Defeated)
        {
            return;
        }

        float deltaTime = Time.deltaTime * FairyDomain.GetEnemyTimeMultiplier(transform.position, true);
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

        if (!isActiveAndEnabled)
        {
            return;
        }
        UpdateNovaImpact();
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
        UpdateCutscenePose();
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

    private void UpdateCutscenePose()
    {
        if (!revealCutsceneActive)
        {
            return;
        }

        float pose = Mathf.SmoothStep(0f, 1f, cutscenePoseStrength);
        float blend = Mathf.Clamp01(Time.unscaledDeltaTime * 12f);
        if (leftArm != null)
        {
            Quaternion raised = leftArmRest * Quaternion.Euler(-14f * pose, 0f, -72f * pose);
            leftArm.localRotation = Quaternion.Slerp(leftArm.localRotation, raised, blend);
        }
        if (rightArm != null)
        {
            Quaternion raised = rightArmRest * Quaternion.Euler(-14f * pose, 0f, 72f * pose);
            rightArm.localRotation = Quaternion.Slerp(rightArm.localRotation, raised, blend);
        }
        if (spine != null)
        {
            Quaternion tense = spineRest * Quaternion.Euler(-7f * pose, 0f, 0f);
            spine.localRotation = Quaternion.Slerp(spine.localRotation, tense, blend);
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

        UpdatePlayerBehavior(deltaTime);
        if (!phaseTwo && health.NormalizedHealth <= phaseTwoHealthThreshold)
        {
            phaseTwo = true;
            if (combatFeedback != null)
            {
                combatFeedback.PlayMagicBurst(32, true, 0.22f, 0.32f);
            }
            nextBlackNovaAt = Time.time + 1.8f;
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

        if (phaseTwo && distance <= blackNovaStartRange && Time.time >= nextBlackNovaAt)
        {
            BeginBlackNovaWarning();
            return;
        }

        ShadowAttack selectedAttack;
        if (TrySelectAttack(distance, out selectedAttack))
        {
            BeginAttack(selectedAttack);
            return;
        }

        MoveBossTowardTarget(toTarget, deltaTime);
        bool moving = planarToTarget.sqrMagnitude > preferredDistance * preferredDistance;
        SetLocomotion(moving && !isFlying, phaseTwo, 0f, phaseTwo ? 1.35f : 1f, isFlying);
        flightPoseBlend = Mathf.MoveTowards(flightPoseBlend, isFlying ? 1f : 0f, deltaTime * 3.5f);
        SetWarningGlow(phaseTwo ? 0.13f + 0.08f * Mathf.Sin(Time.unscaledTime * 5.8f) : 0.04f,
            phaseTwo ? new Color(1f, 0.025f, 0.38f, 1f) : new Color(0.62f, 0.04f, 0.82f, 1f));
    }

    private void UpdatePlayerBehavior(float deltaTime)
    {
        if (target == null)
        {
            return;
        }

        float decay = Mathf.Exp(-Mathf.Max(0f, deltaTime) / Mathf.Max(1f, behaviorMemorySeconds));
        dodgeStyle *= decay;
        flightStyle *= decay;
        shieldStyle *= decay;
        magicStyle *= decay;

        bool targetDodging = target.IsDodging;
        bool targetFlying = target.IsFlying;
        bool hasShield = targetHealth != null && targetHealth.HasShield;
        if (targetDodging && !wasTargetDodging)
        {
            dodgeStyle = Mathf.Clamp01(dodgeStyle + 0.62f);
        }
        if (targetFlying)
        {
            flightStyle = Mathf.MoveTowards(flightStyle, 1f, deltaTime * 0.12f);
        }
        if (hasShield && !targetHadShield)
        {
            shieldStyle = Mathf.Clamp01(shieldStyle + 0.58f);
        }

        wasTargetDodging = targetDodging;
        targetHadShield = hasShield;
    }

    private void HandleTargetAbilityUsed(FairyMagic source, string abilityName)
    {
        if (source != targetMagic || string.IsNullOrEmpty(abilityName))
        {
            return;
        }

        if (string.Equals(abilityName, "SHIELD", StringComparison.Ordinal))
        {
            shieldStyle = Mathf.Clamp01(shieldStyle + 0.58f);
        }
        else
        {
            magicStyle = Mathf.Clamp01(magicStyle + 0.42f);
        }
    }

    private bool TrySelectAttack(float distance, out ShadowAttack selectedAttack)
    {
        selectedAttack = ShadowAttack.None;
        ShadowAttack preferredAttack = ShadowAttack.None;
        float adaptedDodge = dodgeStyle * adaptationStrength;
        float adaptedFlight = flightStyle * adaptationStrength;
        float adaptedShield = shieldStyle * adaptationStrength;
        float adaptedMagic = magicStyle * adaptationStrength;

        if (target.IsFlying || adaptedFlight >= adaptationTrigger)
        {
            preferredAttack = ShadowAttack.DarkFlight;
        }
        else if (adaptedDodge >= adaptationTrigger)
        {
            preferredAttack = ShadowAttack.MirrorStrike;
        }
        else if (adaptedShield >= adaptationTrigger || adaptedMagic >= adaptationTrigger)
        {
            preferredAttack = ShadowAttack.Predator;
        }

        int patternStart = attackPatternIndex;
        attackPatternIndex = (attackPatternIndex + 1) % 4;
        if (preferredAttack != ShadowAttack.None && preferredAttack != lastAttack &&
            IsAttackReady(preferredAttack, distance))
        {
            selectedAttack = preferredAttack;
            return true;
        }

        for (int i = 0; i < 4; i++)
        {
            ShadowAttack candidate = GetPatternAttack((patternStart + i) % 4);
            if (candidate != lastAttack && IsAttackReady(candidate, distance))
            {
                selectedAttack = candidate;
                return true;
            }
        }

        if (preferredAttack != ShadowAttack.None && IsAttackReady(preferredAttack, distance))
        {
            selectedAttack = preferredAttack;
            return true;
        }
        return false;
    }

    private static ShadowAttack GetPatternAttack(int index)
    {
        switch (index)
        {
            case 0: return ShadowAttack.ShadowRush;
            case 1: return ShadowAttack.DarkFlight;
            case 2: return ShadowAttack.MirrorStrike;
            default: return ShadowAttack.Predator;
        }
    }

    private bool IsAttackReady(ShadowAttack attack, float distance)
    {
        switch (attack)
        {
            case ShadowAttack.ShadowRush:
                return distance <= shadowRushStartRange && Time.time >= nextShadowRushAt;
            case ShadowAttack.DarkFlight:
                return distance <= darkFlightStartRange && Time.time >= nextDarkFlightAt;
            case ShadowAttack.MirrorStrike:
                return distance <= mirrorStrikeStartRange && Time.time >= nextMirrorStrikeAt;
            case ShadowAttack.Predator:
                return distance <= predatorStartRange && Time.time >= nextPredatorAt;
            default:
                return false;
        }
    }

    private void BeginAttack(ShadowAttack attack)
    {
        switch (attack)
        {
            case ShadowAttack.ShadowRush:
                BeginShadowRushWarning();
                break;
            case ShadowAttack.DarkFlight:
                BeginDarkFlightWarning();
                break;
            case ShadowAttack.MirrorStrike:
                BeginMirrorStrikeWarning();
                break;
            case ShadowAttack.Predator:
                BeginPredatorWarning();
                break;
        }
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

    private void BeginAttackWarning(ShadowAttack attack, AttackPhase warningPhase,
        Vector3 center, float radius, Color color)
    {
        novaImpactActive = false;
        currentAttack = attack;
        lastAttack = attack;
        attackPhase = warningPhase;
        attackStartedAt = Time.time;
        attackHitApplied = false;
        warningCenter = center;
        warningRadius = radius;
        ringWarningColor = color;
        FreezeLocomotion();
        SetAreaWarningRing(true);
        SetWarningGlow(0.30f, color);
    }

    private void BeginShadowRushWarning()
    {
        nextShadowRushAt = Time.time + shadowRushCooldown * (phaseTwo ? 0.82f : 1f);
        Vector3 mark = target.transform.position;
        mark.y = target.transform.position.y + 0.04f;
        BeginAttackWarning(ShadowAttack.ShadowRush, AttackPhase.ShadowRushWarning,
            mark, shadowRushHitRadius * 0.70f,
            new Color(1f, 0.025f, 0.20f, 1f));
        SetRushWarningVisible(true);
    }

    private void BeginDarkFlightWarning()
    {
        nextDarkFlightAt = Time.time + darkFlightCooldown * (phaseTwo ? 0.84f : 1f);
        Vector3 mark = GetPredictedTargetPosition(0.18f);
        mark.y = target.transform.position.y + 0.045f;
        isFlying = true;
        verticalVelocity = 0f;
        BeginAttackWarning(ShadowAttack.DarkFlight, AttackPhase.DarkFlightWarning,
            mark, darkFlightHitRadius,
            new Color(0.66f, 0.08f, 1f, 1f));
    }

    private void BeginMirrorStrikeWarning()
    {
        nextMirrorStrikeAt = Time.time + mirrorStrikeCooldown * (phaseTwo ? 0.84f : 1f);
        Vector3 mark = GetPredictedTargetPosition(mirrorStrikePredictionLead);
        mark.y = target.transform.position.y + 0.045f;
        BeginAttackWarning(ShadowAttack.MirrorStrike, AttackPhase.MirrorStrikeWarning,
            mark, mirrorStrikeHitRadius * 1.35f,
            new Color(0.34f, 0.40f, 1f, 1f));
    }

    private void BeginBlackNovaWarning()
    {
        nextBlackNovaAt = Time.time + blackNovaCooldown * (phaseTwo ? 0.84f : 1f);
        Vector3 mark = target.transform.position;
        mark.y = target.transform.position.y + 0.045f;
        BeginAttackWarning(ShadowAttack.BlackNova, AttackPhase.BlackNovaWarning,
            mark, blackNovaRadius,
            new Color(1f, 0.025f, 0.48f, 1f));
    }

    private void BeginPredatorWarning()
    {
        nextPredatorAt = Time.time + predatorCooldown * (phaseTwo ? 0.84f : 1f);
        Vector3 mark = GetPredictedTargetPosition(predatorPredictionLead);
        mark.y = target.transform.position.y + 0.045f;
        BeginAttackWarning(ShadowAttack.Predator, AttackPhase.PredatorWarning,
            mark, predatorHitRadius * 1.5f,
            new Color(0.95f, 0.035f, 0.30f, 1f));
    }

    private Vector3 GetPredictedTargetPosition(float lead)
    {
        if (target == null)
        {
            return transform.position;
        }

        Vector3 velocity = target.CaptureMotionSnapshot().Velocity;
        float styleLead = 1f + adaptationStrength * Mathf.Clamp01(dodgeStyle + flightStyle) * 0.35f;
        Vector3 predicted = target.transform.position + Vector3.ClampMagnitude(velocity * Mathf.Max(0f, lead) * styleLead, 3.5f);
        predicted.y = target.transform.position.y;
        return predicted;
    }

    private void UpdateAttack(float deltaTime)
    {
        if (target == null || health == null || !health.IsAlive)
        {
            return;
        }

        if (IsWarningPhase(attackPhase) || attackPhase == AttackPhase.Recovery)
        {
            FaceTarget(deltaTime, turnSpeed * 1.5f);
        }
        float elapsed = Time.time - attackStartedAt;
        switch (attackPhase)
        {
            case AttackPhase.ShadowRushWarning:
                UpdateWarningVisual(elapsed, shadowRushWarningDuration, new Color(1f, 0.025f, 0.20f, 1f));
                UpdateRushWarningLine();
                MoveCharacter(GetVerticalMovement(deltaTime));
                if (elapsed >= shadowRushWarningDuration)
                {
                    StartDirectionalDash(AttackPhase.ShadowRush,
                        target.transform.position + Vector3.up * 0.85f, new Color(1f, 0.025f, 0.20f, 1f));
                }
                break;

            case AttackPhase.DarkFlightWarning:
                UpdateWarningVisual(elapsed, darkFlightWarningDuration, new Color(0.66f, 0.08f, 1f, 1f));
                MoveCharacter(GetVerticalMovement(deltaTime));
                if (elapsed >= darkFlightWarningDuration)
                {
                    StartDarkFlightDive();
                }
                break;

            case AttackPhase.MirrorStrikeWarning:
                warningCenter = GetPredictedTargetPosition(mirrorStrikePredictionLead);
                warningCenter.y = target.transform.position.y + 0.045f;
                UpdateWarningVisual(elapsed, mirrorStrikeWarningDuration, new Color(0.34f, 0.40f, 1f, 1f));
                MoveCharacter(GetVerticalMovement(deltaTime));
                if (elapsed >= mirrorStrikeWarningDuration)
                {
                    StartDirectionalDash(AttackPhase.MirrorStrike,
                        GetPredictedTargetPosition(mirrorStrikePredictionLead), new Color(0.34f, 0.40f, 1f, 1f));
                }
                break;

            case AttackPhase.BlackNovaWarning:
                UpdateWarningVisual(elapsed, blackNovaWarningDuration, new Color(1f, 0.025f, 0.48f, 1f));
                MoveCharacter(GetVerticalMovement(deltaTime));
                if (elapsed >= blackNovaWarningDuration)
                {
                    ResolveBlackNova();
                    if (!isActiveAndEnabled || storyStage != StoryStage.Boss)
                    {
                        return;
                    }
                    BeginAttackRecovery(false);
                }
                break;

            case AttackPhase.PredatorWarning:
                Vector3 desiredMark = GetPredictedTargetPosition(predatorPredictionLead);
                desiredMark.y = target.transform.position.y + 0.045f;
                warningCenter = Vector3.MoveTowards(warningCenter, desiredMark, predatorMarkTrackingSpeed * deltaTime);
                UpdateWarningVisual(elapsed, predatorWarningDuration, new Color(0.95f, 0.035f, 0.30f, 1f));
                MoveCharacter(GetVerticalMovement(deltaTime));
                if (elapsed >= predatorWarningDuration)
                {
                    StartDirectionalDash(AttackPhase.PredatorStrike, warningCenter + Vector3.up * 0.85f,
                        new Color(0.95f, 0.035f, 0.30f, 1f));
                }
                break;

            case AttackPhase.ShadowRush:
                UpdateDashAttack(elapsed, shadowRushDuration, shadowRushSpeed, shadowRushDamage,
                    shadowRushHitRadius, new Color(1f, 0.025f, 0.20f, 1f), deltaTime);
                break;

            case AttackPhase.MirrorStrike:
                UpdateDashAttack(elapsed, mirrorStrikeDuration, mirrorStrikeSpeed, mirrorStrikeDamage,
                    mirrorStrikeHitRadius, new Color(0.34f, 0.40f, 1f, 1f), deltaTime);
                break;

            case AttackPhase.PredatorStrike:
                UpdateDashAttack(elapsed, predatorStrikeDuration, predatorStrikeSpeed, predatorDamage,
                    predatorHitRadius, new Color(0.95f, 0.035f, 0.30f, 1f), deltaTime);
                break;

            case AttackPhase.DarkFlight:
                UpdateDarkFlightDive(elapsed, deltaTime);
                break;

            case AttackPhase.Recovery:
                MoveCharacter(GetVerticalMovement(deltaTime));
                SetWarningGlow(0.10f, new Color(0.70f, 0.03f, 0.60f, 1f));
                if (elapsed >= recoveryDuration * (phaseTwo ? 0.78f : 1f))
                {
                    attackPhase = AttackPhase.None;
                    currentAttack = ShadowAttack.None;
                    SetWarningGlow(0f);
                }
                break;
        }
    }

    private void UpdateWarningVisual(float elapsed, float duration, Color color)
    {
        float progress = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration));
        float pulse = 0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 14f);
        SetWarningGlow((0.28f + 0.72f * progress) * pulse, color);
        UpdateAreaWarningRing(progress);
    }

    private void StartDirectionalDash(AttackPhase activePhase, Vector3 aimPoint, Color color)
    {
        Vector3 aim = aimPoint - (transform.position + Vector3.up * 0.9f);
        if (!IsUsableDirection(aim))
        {
            aim = transform.forward;
        }
        dashDirection = aim.normalized;
        attackPhase = activePhase;
        attackStartedAt = Time.time;
        attackHitApplied = false;
        previousDashPosition = transform.position;
        SetAreaWarningRing(false);
        SetRushWarningVisible(false);
        SetWarningGlow(0.50f, color);
    }

    private void StartDarkFlightDive()
    {
        Vector3 away = Vector3.ProjectOnPlane(transform.position - warningCenter, Vector3.up);
        if (!IsUsableDirection(away))
        {
            away = -Vector3.ProjectOnPlane(target.transform.forward, Vector3.up);
        }
        if (!IsUsableDirection(away))
        {
            away = Vector3.back;
        }
        away.Normalize();
        attackEndPosition = warningCenter + away * Mathf.Clamp(darkFlightHitRadius * 0.42f, 0.55f, 1.1f);
        attackEndPosition.y = target.transform.position.y;
        attackPhase = AttackPhase.DarkFlight;
        attackStartedAt = Time.time;
        attackHitApplied = false;
        SetAreaWarningRing(false);
        SetWarningGlow(0.58f, new Color(0.72f, 0.12f, 1f, 1f));
    }

    private void UpdateDarkFlightDive(float elapsed, float deltaTime)
    {
        SetLocomotion(false, true, 0f, 1.5f, true);
        flightPoseBlend = Mathf.MoveTowards(flightPoseBlend, 1f, deltaTime * 5f);
        Vector3 nextPosition = Vector3.MoveTowards(transform.position, attackEndPosition, darkFlightDiveSpeed * deltaTime);
        MoveCharacter(nextPosition - transform.position);
        SetWarningGlow(0.58f, new Color(0.72f, 0.12f, 1f, 1f));

        bool reachedMark = Vector3.Distance(transform.position, attackEndPosition) <= 0.16f;
        if (reachedMark || elapsed >= darkFlightDiveDuration)
        {
            ResolveDamageAtPoint(warningCenter, darkFlightHitRadius, darkFlightDamage, true);
            if (!isActiveAndEnabled || storyStage != StoryStage.Boss)
            {
                return;
            }
            if (combatFeedback != null)
            {
                combatFeedback.PlayMagicBurst(24, true, 0.14f, 0.18f);
            }
            BeginAttackRecovery(false);
        }
    }

    private void UpdateDashAttack(float elapsed, float duration, float speed, float damage, float hitRadius,
        Color color, float deltaTime)
    {
        Vector3 planarDash = Vector3.ProjectOnPlane(dashDirection, Vector3.up);
        if (IsUsableDirection(planarDash))
        {
            Quaternion dashRotation = Quaternion.LookRotation(planarDash.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, dashRotation, turnSpeed * 2f * deltaTime);
        }
        SetLocomotion(!isFlying, true, 0f, phaseTwo ? 1.5f : 1.2f, isFlying);
        Vector3 displacement = dashDirection * speed * deltaTime;
        if (!isFlying)
        {
            if (controller != null && controller.isGrounded && verticalVelocity < 0f)
            {
                verticalVelocity = -2f;
            }
            verticalVelocity -= gravity * deltaTime;
            displacement += Vector3.up * (verticalVelocity * deltaTime);
        }
        else
        {
            displacement += GetVerticalMovement(deltaTime);
        }

        MoveCharacter(displacement);
        TryDealDashDamage(previousDashPosition, transform.position, damage, hitRadius);
        if (!isActiveAndEnabled || storyStage != StoryStage.Boss)
        {
            return;
        }
        previousDashPosition = transform.position;
        SetWarningGlow(0.52f, color);
        if (elapsed >= duration)
        {
            if (combatFeedback != null)
            {
                combatFeedback.PlayMagicBurst(16, true, 0.09f, 0.13f);
            }
            BeginAttackRecovery(false);
        }
    }

    private void TryDealDashDamage(Vector3 previousPosition, Vector3 currentPosition, float damage, float hitRadius)
    {
        if (attackHitApplied || target == null)
        {
            return;
        }

        Vector3 targetPosition = target.transform.position + Vector3.up * 0.9f;
        Vector3 segment = currentPosition - previousPosition;
        float segmentLength = segment.magnitude;
        float distance = segmentLength > 0.0001f
            ? Vector3.Distance(targetPosition, previousPosition + segment.normalized *
                Mathf.Clamp(Vector3.Dot(targetPosition - previousPosition, segment.normalized), 0f, segmentLength))
            : Vector3.Distance(targetPosition, currentPosition);
        if (distance <= hitRadius + 0.42f)
        {
            ApplyBossDamage(damage, true);
            attackHitApplied = true;
        }
    }

    private void ResolveDamageAtPoint(Vector3 point, float radius, float damage, bool parryable)
    {
        if (target == null)
        {
            return;
        }
        Vector3 targetPoint = target.transform.position + Vector3.up * 0.9f;
        Vector3 center = point + Vector3.up * 0.9f;
        if ((targetPoint - center).sqrMagnitude <= radius * radius)
        {
            ApplyBossDamage(damage, parryable);
        }
    }

    private void ResolveBlackNova()
    {
        ResolveDamageAtPoint(warningCenter, blackNovaRadius, blackNovaDamage, false);
        if (combatFeedback != null)
        {
            combatFeedback.PlayMagicBurst(36, true, 0.22f, 0.28f);
        }
        novaImpactActive = true;
        novaImpactStartedAt = Time.time;
    }

    private void ApplyBossDamage(float damage, bool parryable)
    {
        if (targetHealth == null && target != null)
        {
            targetHealth = target.GetComponent<CombatHealth>();
        }
        if (targetHealth != null)
        {
            targetHealth.TakeDamage(damage * (phaseTwo ? phaseTwoDamageMultiplier : 1f), this, parryable);
        }
    }

    public void ApplyParryStagger(float duration)
    {
        if (storyStage != StoryStage.Boss || health == null || !health.IsAlive || IsWarningPhase(attackPhase))
            return;

        attackPhase = AttackPhase.Recovery;
        attackStartedAt = Time.time - Mathf.Max(0f, recoveryDuration - Mathf.Max(0.1f, duration));
        attackHitApplied = true;
        SetWarningGlow(0.12f, new Color(0.35f, 0.85f, 1f, 1f));
        if (combatFeedback != null) combatFeedback.PlayMagicBurst(18, true, 0.07f, 0.11f);
    }

    private void BeginAttackRecovery(bool showImpact)
    {
        attackPhase = AttackPhase.Recovery;
        attackStartedAt = Time.time;
        SetAreaWarningRing(false);
        SetRushWarningVisible(false);
        SetWarningGlow(0.16f, new Color(0.86f, 0.02f, 0.58f, 1f));
        if (showImpact && combatFeedback != null)
        {
            combatFeedback.PlayMagicBurst(22, true, 0.16f, 0.20f);
        }
    }

    private static bool IsWarningPhase(AttackPhase phase)
    {
        return phase == AttackPhase.ShadowRushWarning ||
            phase == AttackPhase.DarkFlightWarning ||
            phase == AttackPhase.MirrorStrikeWarning ||
            phase == AttackPhase.BlackNovaWarning ||
            phase == AttackPhase.PredatorWarning;
    }

    private float GetWarningDuration(AttackPhase phase)
    {
        switch (phase)
        {
            case AttackPhase.ShadowRushWarning: return shadowRushWarningDuration;
            case AttackPhase.DarkFlightWarning: return darkFlightWarningDuration;
            case AttackPhase.MirrorStrikeWarning: return mirrorStrikeWarningDuration;
            case AttackPhase.BlackNovaWarning: return blackNovaWarningDuration;
            case AttackPhase.PredatorWarning: return predatorWarningDuration;
            default: return 0f;
        }
    }

    private static string GetAttackName(ShadowAttack attack)
    {
        switch (attack)
        {
            case ShadowAttack.ShadowRush: return "SHADOW RUSH";
            case ShadowAttack.DarkFlight: return "DARK FLIGHT";
            case ShadowAttack.MirrorStrike: return "MIRROR STRIKE";
            case ShadowAttack.BlackNova: return "BLACK NOVA";
            case ShadowAttack.Predator: return "PREDATOR";
            default: return "DARK FAYA";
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
        if (headBone == null) headBone = FindNamedTransform(bones, "Face");
        if (leftArm == null) leftArm = FindNamedTransform(bones, "Left arm rig");
        if (rightArm == null) rightArm = FindNamedTransform(bones, "Right arm rig");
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

    private static Transform FindNamedTransform(Transform[] transforms, string targetName)
    {
        for (int i = 0; i < transforms.Length; i++)
        {
            if (transforms[i] != null && string.Equals(transforms[i].name, targetName, StringComparison.OrdinalIgnoreCase))
            {
                return transforms[i];
            }
        }
        return null;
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

    private void SetWarningGlow(float strength)
    {
        SetWarningGlow(strength, warningColor);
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
        GameObject ringObject = new GameObject("DARK FAYA - attack ground warning");
        ringObject.transform.SetParent(transform, false);
        areaWarningRing = ringObject.AddComponent<LineRenderer>();
        areaWarningRing.useWorldSpace = true;
        areaWarningRing.loop = true;
        areaWarningRing.positionCount = 65;
        areaWarningRing.startWidth = 0.065f;
        areaWarningRing.endWidth = 0.045f;
        areaWarningRing.numCapVertices = 2;
        areaWarningRing.shadowCastingMode = ShadowCastingMode.Off;
        areaWarningRing.receiveShadows = false;
        areaWarningRing.enabled = false;
        areaWarningMaterial = CreateLineMaterial("DARK FAYA - attack warning material", ringWarningColor);
        if (areaWarningRing != null && areaWarningMaterial != null)
        {
            areaWarningRing.sharedMaterial = areaWarningMaterial;
        }
    }

    private void CreateRushWarningLine()
    {
        GameObject lineObject = new GameObject("DARK FAYA - rush trajectory warning");
        lineObject.transform.SetParent(transform, false);
        rushWarningLine = lineObject.AddComponent<LineRenderer>();
        rushWarningLine.useWorldSpace = true;
        rushWarningLine.positionCount = 2;
        rushWarningLine.startWidth = 0.12f;
        rushWarningLine.endWidth = 0.035f;
        rushWarningLine.numCapVertices = 3;
        rushWarningLine.shadowCastingMode = ShadowCastingMode.Off;
        rushWarningLine.receiveShadows = false;
        rushWarningLine.enabled = false;
        rushWarningMaterial = CreateLineMaterial("DARK FAYA - rush warning material", new Color(1f, 0.04f, 0.20f, 0.82f));
        if (rushWarningMaterial != null)
        {
            rushWarningLine.sharedMaterial = rushWarningMaterial;
        }
        rushWarningLine.startColor = new Color(1f, 0.12f, 0.26f, 0.92f);
        rushWarningLine.endColor = new Color(1f, 0.30f, 0.38f, 0.35f);
    }

    private void CreateStoryChargeEffects()
    {
        storyChargeMaterial = CreateLineMaterial("DARK FAYA - cutscene charge material", new Color(0.72f, 0.10f, 1f, 0.9f));
        for (int ringIndex = 0; ringIndex < 3; ringIndex++)
        {
            GameObject ringObject = new GameObject("DARK FAYA - gathering shadow ring " + (ringIndex + 1));
            ringObject.transform.SetParent(transform, false);
            LineRenderer ring = ringObject.AddComponent<LineRenderer>();
            ring.useWorldSpace = false;
            ring.loop = true;
            ring.positionCount = 49;
            ring.startWidth = 0.035f;
            ring.endWidth = 0.02f;
            ring.shadowCastingMode = ShadowCastingMode.Off;
            ring.receiveShadows = false;
            ring.enabled = false;
            if (storyChargeMaterial != null)
            {
                ring.sharedMaterial = storyChargeMaterial;
            }
            storyChargeRings.Add(ring);
        }

        GameObject glowObject = new GameObject("DARK FAYA - cutscene energy light");
        glowObject.transform.SetParent(transform, false);
        glowObject.transform.localPosition = new Vector3(0f, 1.0f, 0f);
        storyChargeLight = glowObject.AddComponent<Light>();
        storyChargeLight.type = LightType.Point;
        storyChargeLight.color = new Color(0.72f, 0.10f, 1f, 1f);
        storyChargeLight.intensity = 0f;
        storyChargeLight.range = 2.5f;
        storyChargeLight.shadows = LightShadows.None;
    }

    private Material CreateLineMaterial(string materialName, Color color)
    {
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null)
        {
            shader = Shader.Find("Particles/Standard Unlit");
        }
        if (shader == null)
        {
            return null;
        }

        Material material = new Material(shader)
        {
            name = materialName,
            color = color
        };
        return material;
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
        progress = Mathf.Clamp01(progress);
        float radius = Mathf.Lerp(warningRadius * 1.28f, warningRadius, progress);
        float rotation = Time.unscaledTime * 0.42f;
        for (int i = 0; i < areaWarningRing.positionCount; i++)
        {
            float angle = i * Mathf.PI * 2f / (areaWarningRing.positionCount - 1) + rotation;
            float ripple = Mathf.Sin(angle * 5f + Time.unscaledTime * 8f) * 0.035f;
            Vector3 point = warningCenter + new Vector3(Mathf.Cos(angle) * (radius + ripple), 0.035f, Mathf.Sin(angle) * (radius + ripple));
            areaWarningRing.SetPosition(i, point);
        }

        float alpha = 0.38f + 0.54f * progress;
        Color color = new Color(ringWarningColor.r, ringWarningColor.g, ringWarningColor.b, alpha);
        areaWarningRing.startColor = color;
        areaWarningRing.endColor = new Color(color.r, color.g, color.b, alpha * 0.38f);
        if (areaWarningMaterial != null)
        {
            areaWarningMaterial.color = color;
        }
    }

    private void UpdateNovaImpact()
    {
        if (!novaImpactActive || areaWarningRing == null)
        {
            return;
        }

        float progress = Mathf.Clamp01((Time.time - novaImpactStartedAt) / Mathf.Max(0.1f, blackNovaImpactDuration));
        if (progress >= 1f)
        {
            novaImpactActive = false;
            SetAreaWarningRing(false);
            return;
        }

        areaWarningRing.enabled = true;
        float radius = blackNovaRadius * Mathf.Lerp(1.05f, 2.35f, progress);
        float alpha = (1f - progress) * 0.92f;
        Color color = new Color(1f, 0.025f, 0.48f, alpha);
        areaWarningRing.startWidth = Mathf.Lerp(0.12f, 0.035f, progress);
        areaWarningRing.endWidth = Mathf.Lerp(0.08f, 0.02f, progress);
        areaWarningRing.startColor = color;
        areaWarningRing.endColor = new Color(0.56f, 0.08f, 1f, alpha * 0.42f);
        if (areaWarningMaterial != null)
        {
            areaWarningMaterial.color = color;
        }

        for (int i = 0; i < areaWarningRing.positionCount; i++)
        {
            float angle = i * Mathf.PI * 2f / (areaWarningRing.positionCount - 1);
            float ripple = Mathf.Sin(angle * 6f + Time.time * 10f) * 0.055f * (1f - progress);
            Vector3 offset = new Vector3(Mathf.Cos(angle) * (radius + ripple), 0.04f, Mathf.Sin(angle) * (radius + ripple));
            areaWarningRing.SetPosition(i, warningCenter + offset);
        }
    }

    private void SetRushWarningVisible(bool visible)
    {
        if (rushWarningLine != null)
        {
            rushWarningLine.enabled = visible;
        }
    }

    private void UpdateRushWarningLine()
    {
        if (rushWarningLine == null || target == null)
        {
            return;
        }
        rushWarningLine.SetPosition(0, transform.position + Vector3.up * 0.92f);
        rushWarningLine.SetPosition(1, target.transform.position + Vector3.up * 0.92f);
    }

    private void UpdateStoryChargeVisual(float charge, float time)
    {
        charge = Mathf.Clamp01(charge);
        for (int ringIndex = 0; ringIndex < storyChargeRings.Count; ringIndex++)
        {
            LineRenderer ring = storyChargeRings[ringIndex];
            if (ring == null)
            {
                continue;
            }
            ring.enabled = charge > 0.015f;
            if (!ring.enabled)
            {
                continue;
            }

            float direction = ringIndex == 1 ? -1f : 1f;
            float baseRadius = (0.38f + ringIndex * 0.11f) + charge * (0.34f + ringIndex * 0.12f);
            float height = 0.38f + ringIndex * 0.43f;
            ring.startWidth = 0.018f + charge * 0.045f;
            ring.endWidth = 0.012f + charge * 0.028f;
            Color start = new Color(0.45f + 0.35f * charge, 0.08f + 0.14f * charge, 1f, charge * 0.95f);
            Color end = new Color(0.90f, 0.18f + 0.20f * charge, 1f, charge * 0.55f);
            ring.startColor = start;
            ring.endColor = end;
            for (int pointIndex = 0; pointIndex < ring.positionCount; pointIndex++)
            {
                float progress = pointIndex / (float)(ring.positionCount - 1);
                float angle = progress * Mathf.PI * 2f + time * direction * (1.1f + charge * 2.8f) + ringIndex * 1.7f;
                float ripple = Mathf.Sin(angle * 3f + time * 4f) * 0.055f * charge;
                float radius = baseRadius + ripple;
                float y = height + Mathf.Sin(angle * 2f - time * 3f) * 0.08f * charge;
                ring.SetPosition(pointIndex, new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius));
            }
        }

        if (storyChargeLight != null)
        {
            storyChargeLight.intensity = charge * (1.2f + charge * 4.2f);
            storyChargeLight.range = 2.4f + charge * 3.8f;
            storyChargeLight.color = Color.Lerp(new Color(0.44f, 0.08f, 0.82f, 1f), new Color(0.94f, 0.12f, 1f, 1f), charge);
        }
        if (storyChargeMaterial != null)
        {
            storyChargeMaterial.color = new Color(0.72f, 0.10f, 1f, charge * 0.9f);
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
        currentAttack = ShadowAttack.None;
        novaImpactActive = false;
        hasMirrorSnapshot = false;
        SetAreaWarningRing(false);
        SetRushWarningVisible(false);
        EndRevealCutscene();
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
        if (targetMagic != null)
        {
            targetMagic.AbilityUsed -= HandleTargetAbilityUsed;
            targetMagic = null;
        }
        target = null;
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

    private void OnDisable()
    {
        attackPhase = AttackPhase.None;
        currentAttack = ShadowAttack.None;
        novaImpactActive = false;
        SetAreaWarningRing(false);
        SetRushWarningVisible(false);
        EndRevealCutscene();
        if (leftArm != null) leftArm.localRotation = leftArmRest;
        if (rightArm != null) rightArm.localRotation = rightArmRest;
        if (spine != null) spine.localRotation = spineRest;
        if (health != null && storyStage != StoryStage.Defeated)
        {
            health.SetDamageEnabled(false);
            storyStage = StoryStage.Observing;
        }
        SetWarningGlow(0f);
        if (warningLight != null)
        {
            warningLight.intensity = 0f;
        }
        if (targetMagic != null)
        {
            targetMagic.AbilityUsed -= HandleTargetAbilityUsed;
            targetMagic = null;
        }
        target = null;
    }

    private void OnDestroy()
    {
        if (health != null)
        {
            health.Depleted -= HandleDepleted;
            health.Damaged -= HandleDamaged;
        }
        if (targetMagic != null)
        {
            targetMagic.AbilityUsed -= HandleTargetAbilityUsed;
        }
        if (areaWarningMaterial != null)
        {
            Destroy(areaWarningMaterial);
        }
        if (rushWarningMaterial != null)
        {
            Destroy(rushWarningMaterial);
        }
        if (storyChargeMaterial != null)
        {
            Destroy(storyChargeMaterial);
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
