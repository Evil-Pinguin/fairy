using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Rendering;
using UnityEngine.Playables;

/// <summary>
/// Miss Galaxy pursues the player with a telegraphed lunge, a teleport, a magic projectile, and a phase-two area strike.
/// </summary>
public sealed class EnemyAgent : MonoBehaviour
{
    private enum AttackPhase
    {
        None,
        Warning,
        Lunge,
        Recovery,
        TeleportWarning,
        TeleportHidden,
        TeleportRecovery,
        ProjectileWarning,
        ProjectileRecovery,
        AreaWarning,
        AreaRecovery
    }

    [Header("Pursuit")]
    [SerializeField, Min(0f)] private float walkSpeed = 2.45f;
    [SerializeField, Min(0f)] private float turnSpeed = 540f;
    [SerializeField, Min(0f)] private float stoppingDistance = 0.82f;

    [Header("Telegraphed lunge")]
    [SerializeField, Min(0.1f)] private float attackStartRange = 2.55f;
    [SerializeField, Min(0.1f)] private float warningDuration = 0.78f;
    [SerializeField, Min(0.05f)] private float lungeDuration = 0.24f;
    [SerializeField, Min(0f)] private float lungeDistance = 1.9f;
    [SerializeField, Min(0.1f)] private float attackRecoveryDuration = 0.46f;
    [SerializeField, Min(0f)] private float contactRange = 0.96f;
    [SerializeField, Min(0f)] private float contactDamage = 16f;
    [SerializeField, Min(0.1f)] private float contactCooldown = 1.55f;
    [SerializeField, Min(0f)] private float verticalAttackRange = 2.1f;

    [Header("Arcane special attacks")]
    [SerializeField, Min(0.1f)] private float teleportCooldown = 8f;
    [SerializeField, Min(0.1f)] private float teleportMinRange = 3.2f;
    [SerializeField, Min(0.1f)] private float teleportMaxRange = 12f;
    [SerializeField, Min(0.1f)] private float teleportBehindDistance = 2.8f;
    [SerializeField, Min(0.1f)] private float teleportWarningDuration = 0.58f;
    [SerializeField, Min(0.05f)] private float teleportFadeDuration = 0.20f;
    [SerializeField, Min(0.1f)] private float teleportRecoveryDuration = 0.48f;
    [SerializeField, Min(0.1f)] private float projectileAttackRange = 11f;
    [SerializeField, Min(0.1f)] private float projectileCooldown = 5f;
    [SerializeField, Min(0.1f)] private float projectileWarningDuration = 0.62f;
    [SerializeField, Min(0.1f)] private float projectileSpeed = 9.5f;
    [SerializeField, Min(0f)] private float projectileDamage = 17f;
    [SerializeField, Min(0.1f)] private float areaAttackRange = 7.4f;
    [SerializeField, Min(0.1f)] private float areaAttackCooldown = 8.5f;
    [SerializeField, Min(0.1f)] private float areaWarningDuration = 1.22f;
    [SerializeField, Min(0.1f)] private float areaAttackRadius = 3.5f;
    [SerializeField, Min(0f)] private float areaAttackDamage = 38f;
    [SerializeField, Min(1f)] private float phaseTwoSpeedMultiplier = 1.52f;
    [SerializeField, Range(0.5f, 1f)] private float phaseTwoCooldownMultiplier = 0.72f;
    [SerializeField, Range(0.5f, 1f)] private float phaseTwoWindupMultiplier = 0.84f;

    private Player target;
    private CombatHealth targetHealth;
    private CombatHealth health;
    private CombatFeedback combatFeedback;
    private Animation legacyAnimation;
    private Animator animator;
    private AnimationClip importedWalkClip;
    private PlayableGraph walkGraph;
    private AnimationClipPlayable walkClipPlayable;
    private CapsuleCollider bodyCollider;
    private Transform headBone;
    private Transform poseRoot;
    private Renderer[] bodyRenderers;
    private bool[] bodyRendererWasEnabled;
    private Light warningGlowLight;
    private string walkStateName;
    private bool combatActive;
    private bool phaseTwo;
    private bool bodyHiddenForTeleport;
    private bool attackDamageApplied;
    private bool walkSetupDiagnosticIssued;
    private float nextContactAttackTime;
    private float nextTeleportTime;
    private float nextProjectileTime;
    private float nextAreaAttackTime;
    private float phaseGlowEndsAt;
    private float attackPhaseStartedAt;
    private float lungeDistanceTravelled;
    private float hitReactionStartedAt = -1f;
    private float hitReactionStrength;
    private AttackPhase attackPhase;
    private float staggerUntil;
    private Vector3 poseRootRestPosition;
    private Quaternion poseRootRestRotation;

    private readonly Collider[] projectileOverlapBuffer = new Collider[16];
    private readonly RaycastHit[] projectileHitBuffer = new RaycastHit[16];
    private GameObject magicProjectile;
    private Material projectileMaterial;
    private Material projectileTrailMaterial;
    private Vector3 projectileDirection;
    private float projectileTravelled;
    private float activeProjectileSpeed;
    private float activeProjectileDamage;
    private GameObject areaMarker;
    private Renderer areaMarkerRenderer;
    private LineRenderer areaMarkerRing;
    private Material areaMarkerMaterial;
    private Material areaRingMaterial;
    private Vector3 areaAttackCenter;

    public CombatHealth Health => health;
    public bool IsCombatActive => combatActive;
    public bool IsAttacking => attackPhase != AttackPhase.None;
    public bool IsPhaseTwo => phaseTwo;
    public bool IsAreaAttackWarning => attackPhase == AttackPhase.AreaWarning;
    public float AreaAttackWarningRemaining => IsAreaAttackWarning
        ? Mathf.Max(0f, GetPhaseTwoWindup(areaWarningDuration) - (Time.time - attackPhaseStartedAt))
        : 0f;
    public Vector3 FocusPoint => headBone != null ? headBone.position : transform.position + Vector3.up * 1.55f;

    public Vector3 HealthBarAnchor
    {
        get
        {
            float highestPoint = transform.position.y + 1.85f;
            if (bodyRenderers != null)
            {
                for (int i = 0; i < bodyRenderers.Length; i++)
                {
                    Renderer bodyRenderer = bodyRenderers[i];
                    if (bodyRenderer != null && !(bodyRenderer is ParticleSystemRenderer) && bodyRenderer.enabled)
                    {
                        highestPoint = Mathf.Max(highestPoint, bodyRenderer.bounds.max.y);
                    }
                }
            }

            return new Vector3(transform.position.x, highestPoint + 0.16f, transform.position.z);
        }
    }

    private void Awake()
    {
        health = GetComponent<CombatHealth>();
        combatFeedback = GetComponent<CombatFeedback>();
        CacheModelParts();
        EnsureBodyCollider();
        CreateWarningLight();
    }

    public void Initialize(Player player, CombatHealth playerHealth, CombatHealth ownHealth, AnimationClip walkClip)
    {
        target = player;
        targetHealth = playerHealth;
        importedWalkClip = walkClip;

        if (health != null)
        {
            health.Depleted -= HandleDepleted;
        }
        health = ownHealth != null ? ownHealth : GetComponent<CombatHealth>();
        if (health != null)
        {
            health.Depleted += HandleDepleted;
        }

        combatFeedback = GetComponent<CombatFeedback>();
        CacheModelParts();
        EnsureBodyCollider();
        ReportWalkSetupIfNeeded();
        PlayWalkAnimation();
    }

    private void ReportWalkSetupIfNeeded()
    {
        if (walkSetupDiagnosticIssued)
        {
            return;
        }
        walkSetupDiagnosticIssued = true;

        if (importedWalkClip == null)
        {
            Debug.LogWarning("MISS GALAXY has no walk AnimationClip assigned in BattleDirector.", this);
            return;
        }
        if (importedWalkClip.length <= 0f)
        {
            Debug.LogWarning("MISS GALAXY walk clip '" + importedWalkClip.name + "' has no duration.", importedWalkClip);
            return;
        }
        if (importedWalkClip.legacy && legacyAnimation == null)
        {
            Debug.LogWarning("MISS GALAXY walk clip is Legacy, but no Animation component is available.", this);
            return;
        }
        if (!importedWalkClip.legacy && animator == null)
        {
            Debug.LogWarning("MISS GALAXY walk clip is non-Legacy, but no Animator is available for the Playables output.", this);
            return;
        }
        if (!importedWalkClip.legacy && (animator.avatar == null || !animator.avatar.isValid))
        {
            Debug.LogWarning(
                "MISS GALAXY's non-Legacy walk clip is assigned to an Animator with no valid Avatar. Generic clips can work without one; for a Humanoid clip, assign a valid Avatar to the FBX model.",
                this);
        }
    }

    public void SetCombatActive(bool active)
    {
        combatActive = active && health != null && health.IsAlive && target != null;
        if (combatActive)
        {
            nextContactAttackTime = Time.time + 0.25f;
            nextTeleportTime = Time.time + 3.5f;
            nextProjectileTime = Time.time + 2f;
            nextAreaAttackTime = Time.time + 6f;
            PlayWalkAnimation();
            return;
        }

        attackPhase = AttackPhase.None;
        SetBodyVisible(true);
        DestroyMagicProjectile();
        DestroyAreaMarker();
        SetWarningGlow(0f);
        if (combatFeedback != null) combatFeedback.PlayMagicBurst(14, true, 0.06f, 0.10f);
        RestorePoseImmediately();
        if (health != null && health.IsAlive)
        {
            SetWalkAnimationPaused(false);
            PlayWalkAnimation();
        }
    }

    public void FaceTargetInstantly()
    {
        if (target == null)
        {
            return;
        }

        Vector3 direction = target.transform.position - transform.position;
        direction.y = 0f;
        if (IsUsableDirection(direction))
        {
            transform.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
        }
    }

    public void ReactToDamage(float amount)
    {
        if (health != null && !health.IsAlive)
        {
            return;
        }

        hitReactionStartedAt = Time.unscaledTime;
        hitReactionStrength = Mathf.Clamp(amount / 28f, 0.35f, 1f);
    }

    private void Update()
    {
        float deltaTime = Time.deltaTime * FairyDomain.GetEnemyTimeMultiplier(transform.position, false);
        LoopWalkClipIfNeeded();
        UpdateMagicProjectile(deltaTime);
        if (!combatActive || target == null || targetHealth == null || !targetHealth.IsAlive || health == null || !health.IsAlive)
        {
            return;
        }

        if (Time.time < staggerUntil)
        {
            return;
        }

        if (!phaseTwo && health.NormalizedHealth <= 0.40f)
        {
            EnterPhaseTwo();
        }

        if (attackPhase == AttackPhase.None)
        {
            if (phaseTwo && Time.time < phaseGlowEndsAt)
            {
                float phasePulse = 0.14f + 0.10f * Mathf.Sin(Time.unscaledTime * 7f);
                SetWarningGlow(phasePulse, new Color(0.82f, 0.12f, 0.72f, 1f));
            }
            else if (phaseTwo)
            {
                SetWarningGlow(0f, new Color(0.82f, 0.12f, 0.72f, 1f));
            }
            PursueTarget(deltaTime);
        }

        if (attackPhase != AttackPhase.None)
        {
            UpdateAttackPhase(deltaTime);
        }
    }

    private void LateUpdate()
    {
        UpdateModelPose(Time.deltaTime);
    }

    private void PursueTarget(float deltaTime)
    {
        Vector3 toTarget = target.transform.position - transform.position;
        float verticalDistance = Mathf.Abs(toTarget.y);
        toTarget.y = 0f;
        float distance = toTarget.magnitude;

        if (IsUsableDirection(toTarget))
        {
            Vector3 direction = toTarget.normalized;
            float aggression = phaseTwo ? phaseTwoSpeedMultiplier : 1f;
            RotateToward(direction, turnSpeed * (phaseTwo ? 1.25f : 1f) * deltaTime);

            if (distance > stoppingDistance)
            {
                float movement = Mathf.Min(walkSpeed * aggression * deltaTime, distance - stoppingDistance);
                transform.position += direction * movement;
            }
        }

        if (TryBeginSpecialAttack(distance, verticalDistance))
        {
            return;
        }

        if (distance <= attackStartRange && verticalDistance <= verticalAttackRange && Time.time >= nextContactAttackTime)
        {
            BeginWarning();
        }
    }

    private bool TryBeginSpecialAttack(float distance, float verticalDistance)
    {
        if (verticalDistance > verticalAttackRange * 1.6f)
        {
            return false;
        }

        if (phaseTwo && distance <= areaAttackRange && Time.time >= nextAreaAttackTime)
        {
            BeginAreaAttack();
            return true;
        }

        if (distance >= Mathf.Max(6f, teleportMinRange) && distance <= projectileAttackRange &&
            Time.time >= nextProjectileTime)
        {
            BeginProjectileAttack();
            return true;
        }

        if (distance >= teleportMinRange && distance <= teleportMaxRange && Time.time >= nextTeleportTime)
        {
            BeginTeleportAttack();
            return true;
        }

        if (distance >= Mathf.Max(4.5f, attackStartRange) && distance <= projectileAttackRange &&
            Time.time >= nextProjectileTime)
        {
            BeginProjectileAttack();
            return true;
        }

        return false;
    }

    private void BeginTeleportAttack()
    {
        attackPhase = AttackPhase.TeleportWarning;
        attackPhaseStartedAt = Time.time;
        nextTeleportTime = Time.time + GetPhaseTwoCooldown(teleportCooldown);
        SetWalkAnimationPaused(true);
        SetWarningGlow(0.22f, new Color(0.72f, 0.18f, 1f, 1f));
        if (combatFeedback != null)
        {
            combatFeedback.PlayMagicBurst(8, false);
        }
    }

    private void BeginProjectileAttack()
    {
        attackPhase = AttackPhase.ProjectileWarning;
        attackPhaseStartedAt = Time.time;
        nextProjectileTime = Time.time + GetPhaseTwoCooldown(projectileCooldown);
        SetWalkAnimationPaused(true);
        SetWarningGlow(0.22f, new Color(0.18f, 0.62f, 1f, 1f));
    }

    private void BeginAreaAttack()
    {
        attackPhase = AttackPhase.AreaWarning;
        attackPhaseStartedAt = Time.time;
        nextAreaAttackTime = Time.time + GetPhaseTwoCooldown(areaAttackCooldown);
        areaAttackCenter = target.transform.position;
        areaAttackCenter.y = target.transform.position.y + 0.035f;
        SetWalkAnimationPaused(true);
        CreateAreaMarker();
        SetWarningGlow(0.30f, new Color(1f, 0.12f, 0.035f, 1f));
    }

    private float GetPhaseTwoCooldown(float baseDuration)
    {
        return baseDuration * (phaseTwo ? phaseTwoCooldownMultiplier : 1f);
    }

    private float GetPhaseTwoWindup(float baseDuration)
    {
        return Mathf.Max(0.35f, baseDuration * (phaseTwo ? phaseTwoWindupMultiplier : 1f));
    }

    private void BeginWarning()
    {
        attackPhase = AttackPhase.Warning;
        attackPhaseStartedAt = Time.time;
        attackDamageApplied = false;
        lungeDistanceTravelled = 0f;
        nextContactAttackTime = Time.time + GetPhaseTwoCooldown(contactCooldown);
        SetWalkAnimationPaused(true);
    }

    private void UpdateAttackPhase(float deltaTime)
    {
        if (target == null || targetHealth == null || !targetHealth.IsAlive)
        {
            return;
        }

        Vector3 toTarget = target.transform.position - transform.position;
        toTarget.y = 0f;
        float distance = toTarget.magnitude;
        if (IsUsableDirection(toTarget) && attackPhase != AttackPhase.TeleportHidden)
        {
            RotateToward(toTarget.normalized, turnSpeed * 1.8f * deltaTime);
        }

        float elapsed = Time.time - attackPhaseStartedAt;
        switch (attackPhase)
        {
            case AttackPhase.Warning:
            {
                float duration = GetPhaseTwoWindup(warningDuration);
                float progress = Mathf.Clamp01(elapsed / duration);
                float glow = Mathf.Lerp(0.28f, 1f, progress) * (0.70f + 0.30f * Mathf.Sin(Time.unscaledTime * 13f));
                SetWarningGlow(glow, phaseTwo ? new Color(1f, 0.08f, 0.34f, 1f) : new Color(1f, 0.025f, 0.09f, 1f));
                if (progress >= 1f)
                {
                    BeginLunge();
                }
                break;
            }

            case AttackPhase.Lunge:
                UpdateLunge(elapsed, deltaTime);
                SetWarningGlow(0.26f, phaseTwo ? new Color(1f, 0.08f, 0.34f, 1f) : new Color(1f, 0.025f, 0.09f, 1f));
                break;

            case AttackPhase.Recovery:
                SetWarningGlow(0f);
                if (elapsed >= GetPhaseTwoCooldown(attackRecoveryDuration))
                {
                    FinishAttack();
                }
                break;

            case AttackPhase.TeleportWarning:
            {
                float duration = GetPhaseTwoWindup(teleportWarningDuration);
                float progress = Mathf.Clamp01(elapsed / duration);
                float glow = Mathf.Lerp(0.22f, 1f, progress) * (0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 15f));
                SetWarningGlow(glow, new Color(0.72f, 0.18f, 1f, 1f));
                if (progress >= 1f)
                {
                    BeginTeleportFade();
                }
                break;
            }

            case AttackPhase.TeleportHidden:
                SetWarningGlow(0f, new Color(0.72f, 0.18f, 1f, 1f));
                if (elapsed >= teleportFadeDuration)
                {
                    MoveBehindTarget();
                    SetBodyVisible(true);
                    if (combatFeedback != null)
                    {
                        combatFeedback.PlayMagicBurst(22, true, 0.12f, 0.18f);
                    }
                    attackPhase = AttackPhase.TeleportRecovery;
                    attackPhaseStartedAt = Time.time;
                }
                break;

            case AttackPhase.TeleportRecovery:
                SetWarningGlow(0f);
                if (elapsed >= GetPhaseTwoCooldown(teleportRecoveryDuration))
                {
                    FinishAttack();
                }
                break;

            case AttackPhase.ProjectileWarning:
            {
                float duration = GetPhaseTwoWindup(projectileWarningDuration);
                float progress = Mathf.Clamp01(elapsed / duration);
                float glow = Mathf.Lerp(0.20f, 0.95f, progress) * (0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 12f));
                SetWarningGlow(glow, new Color(0.18f, 0.62f, 1f, 1f));
                if (progress >= 1f)
                {
                    LaunchMagicProjectile();
                    attackPhase = AttackPhase.ProjectileRecovery;
                    attackPhaseStartedAt = Time.time;
                }
                break;
            }

            case AttackPhase.ProjectileRecovery:
                SetWarningGlow(0f);
                if (elapsed >= GetPhaseTwoCooldown(attackRecoveryDuration))
                {
                    FinishAttack();
                }
                break;

            case AttackPhase.AreaWarning:
            {
                float duration = GetPhaseTwoWindup(areaWarningDuration);
                float progress = Mathf.Clamp01(elapsed / duration);
                float glow = Mathf.Lerp(0.25f, 1f, progress) * (0.70f + 0.30f * Mathf.Sin(Time.unscaledTime * 14f));
                SetWarningGlow(glow, new Color(1f, 0.12f, 0.035f, 1f));
                UpdateAreaMarker(progress);
                if (progress >= 1f)
                {
                    ResolveAreaAttack();
                    attackPhase = AttackPhase.AreaRecovery;
                    attackPhaseStartedAt = Time.time;
                }
                break;
            }

            case AttackPhase.AreaRecovery:
                SetWarningGlow(0f);
                if (elapsed >= GetPhaseTwoCooldown(attackRecoveryDuration + 0.18f))
                {
                    FinishAttack();
                }
                break;
        }
    }

    private void BeginTeleportFade()
    {
        attackPhase = AttackPhase.TeleportHidden;
        attackPhaseStartedAt = Time.time;
        SetBodyVisible(false);
        if (combatFeedback != null)
        {
            combatFeedback.PlayMagicBurst(14, false);
        }
    }

    private void MoveBehindTarget()
    {
        if (target == null)
        {
            return;
        }

        Vector3 behind = Vector3.ProjectOnPlane(-target.transform.forward, Vector3.up);
        if (!IsUsableDirection(behind))
        {
            behind = Vector3.ProjectOnPlane(-transform.forward, Vector3.up);
        }
        if (!IsUsableDirection(behind))
        {
            behind = Vector3.back;
        }
        behind.Normalize();
        Vector3 sideways = Vector3.Cross(Vector3.up, behind).normalized;
        Vector3 basePosition = target.transform.position + behind * teleportBehindDistance;
        basePosition.y = target.transform.position.y;
        Vector3 destination = basePosition;
        Vector3[] offsets = { Vector3.zero, sideways * 1.1f, -sideways * 1.1f };
        for (int i = 0; i < offsets.Length; i++)
        {
            Vector3 candidate = basePosition + offsets[i];
            Vector3 checkCenter = candidate + Vector3.up * 0.88f;
            if (!Physics.CheckSphere(checkCenter, 0.38f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                destination = candidate;
                break;
            }
        }

        transform.position = destination;
        FaceTargetInstantly();
    }

    private void LaunchMagicProjectile()
    {
        if (target == null || targetHealth == null || !targetHealth.IsAlive)
        {
            return;
        }

        DestroyMagicProjectile();
        Vector3 origin = FocusPoint + transform.forward * 0.48f;
        Vector3 aimPoint = target.transform.position + Vector3.up * 0.88f;
        Vector3 direction = aimPoint - origin;
        if (!IsUsableDirection(direction))
        {
            direction = transform.forward;
        }
        if (!IsUsableDirection(direction))
        {
            direction = Vector3.forward;
        }
        projectileDirection = direction.normalized;
        projectileTravelled = 0f;
        activeProjectileSpeed = projectileSpeed * (phaseTwo ? 1.18f : 1f);
        activeProjectileDamage = projectileDamage * (phaseTwo ? 1.12f : 1f);

        magicProjectile = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        magicProjectile.name = "Miss Galaxy Arcane Projectile";
        magicProjectile.transform.position = origin;
        magicProjectile.transform.localScale = Vector3.one * 0.38f;
        Collider projectileCollider = magicProjectile.GetComponent<Collider>();
        if (projectileCollider != null)
        {
            projectileCollider.enabled = false;
        }

        Renderer projectileRenderer = magicProjectile.GetComponent<Renderer>();
        if (projectileMaterial == null)
        {
            projectileMaterial = CreateArcaneMaterial(
                "Miss Galaxy Projectile Material",
                new Color(0.72f, 0.28f, 1f, 1f),
                new Color(0.68f, 0.12f, 1.25f, 1f),
                false);
        }
        if (projectileRenderer != null && projectileMaterial != null)
        {
            projectileRenderer.sharedMaterial = projectileMaterial;
        }

        Light projectileLight = magicProjectile.AddComponent<Light>();
        projectileLight.type = LightType.Point;
        projectileLight.color = new Color(0.72f, 0.25f, 1f, 1f);
        projectileLight.intensity = phaseTwo ? 3.8f : 2.8f;
        projectileLight.range = phaseTwo ? 5.4f : 4.2f;
        projectileLight.shadows = LightShadows.None;

        TrailRenderer projectileTrail = magicProjectile.AddComponent<TrailRenderer>();
        projectileTrail.time = 0.42f;
        projectileTrail.minVertexDistance = 0.035f;
        projectileTrail.startWidth = 0.18f;
        projectileTrail.endWidth = 0f;
        projectileTrail.startColor = new Color(0.88f, 0.53f, 1f, 0.92f);
        projectileTrail.endColor = new Color(0.44f, 0.15f, 1f, 0f);
        projectileTrail.alignment = LineAlignment.View;
        projectileTrail.shadowCastingMode = ShadowCastingMode.Off;
        projectileTrail.receiveShadows = false;
        if (projectileTrailMaterial == null)
        {
            Shader trailShader = Shader.Find("Sprites/Default");
            if (trailShader != null)
            {
                projectileTrailMaterial = new Material(trailShader)
                {
                    name = "Miss Galaxy Projectile Trail Material",
                    color = new Color(0.76f, 0.35f, 1f, 0.9f)
                };
            }
        }
        if (projectileTrailMaterial != null)
        {
            projectileTrail.sharedMaterial = projectileTrailMaterial;
        }
        projectileTrail.emitting = true;
    }

    private void UpdateMagicProjectile(float deltaTime)
    {
        if (magicProjectile == null)
        {
            return;
        }
        if (targetHealth == null || !targetHealth.IsAlive)
        {
            DestroyMagicProjectile();
            return;
        }

        Vector3 start = magicProjectile.transform.position;
        float radius = 0.19f;
        int overlapCount = Physics.OverlapSphereNonAlloc(
            start,
            radius,
            projectileOverlapBuffer,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore);
        for (int i = 0; i < overlapCount; i++)
        {
            Collider overlap = projectileOverlapBuffer[i];
            if (overlap == null || overlap.transform == transform || overlap.transform.IsChildOf(transform))
            {
                continue;
            }
            if (overlap.GetComponentInParent<CombatHealth>() == targetHealth)
            {
                targetHealth.TakeDamage(activeProjectileDamage, this, true);
                DestroyMagicProjectile();
                return;
            }
        }

        float stepDistance = activeProjectileSpeed * deltaTime;
        int hitCount = Physics.SphereCastNonAlloc(
            start,
            radius,
            projectileDirection,
            projectileHitBuffer,
            stepDistance + 0.08f,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore);
        float nearestDistance = float.MaxValue;
        Collider nearestCollider = null;
        for (int i = 0; i < hitCount; i++)
        {
            Collider hitCollider = projectileHitBuffer[i].collider;
            if (hitCollider == null || hitCollider.transform == transform || hitCollider.transform.IsChildOf(transform))
            {
                continue;
            }
            if (projectileHitBuffer[i].distance < nearestDistance)
            {
                nearestDistance = projectileHitBuffer[i].distance;
                nearestCollider = hitCollider;
            }
        }

        if (nearestCollider != null)
        {
            if (nearestCollider.GetComponentInParent<CombatHealth>() == targetHealth)
            {
                targetHealth.TakeDamage(activeProjectileDamage);
            }
            DestroyMagicProjectile();
            return;
        }

        magicProjectile.transform.position += projectileDirection * stepDistance;
        projectileTravelled += stepDistance;
        if (projectileTravelled >= 30f)
        {
            DestroyMagicProjectile();
        }
    }

    private void DestroyMagicProjectile()
    {
        if (magicProjectile != null)
        {
            Destroy(magicProjectile);
            magicProjectile = null;
        }
    }

    private void CreateAreaMarker()
    {
        DestroyAreaMarker();
        areaMarker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        areaMarker.name = "Miss Galaxy Area Attack Warning";
        areaMarker.transform.position = areaAttackCenter;
        areaMarker.transform.localScale = new Vector3(areaAttackRadius * 2f, 0.015f, areaAttackRadius * 2f);
        Collider markerCollider = areaMarker.GetComponent<Collider>();
        if (markerCollider != null)
        {
            markerCollider.enabled = false;
        }

        areaMarkerRenderer = areaMarker.GetComponent<Renderer>();
        if (areaMarkerMaterial == null)
        {
            areaMarkerMaterial = CreateArcaneMaterial(
                "Miss Galaxy Area Warning Material",
                new Color(1f, 0.06f, 0.025f, 0.20f),
                new Color(1f, 0.025f, 0.005f, 0.72f),
                true);
        }
        if (areaMarkerRenderer != null && areaMarkerMaterial != null)
        {
            areaMarkerRenderer.sharedMaterial = areaMarkerMaterial;
        }

        areaMarkerRing = areaMarker.AddComponent<LineRenderer>();
        areaMarkerRing.useWorldSpace = true;
        areaMarkerRing.loop = true;
        areaMarkerRing.positionCount = 64;
        areaMarkerRing.startWidth = 0.055f;
        areaMarkerRing.endWidth = 0.055f;
        areaMarkerRing.shadowCastingMode = ShadowCastingMode.Off;
        areaMarkerRing.receiveShadows = false;
        if (areaRingMaterial == null)
        {
            Shader ringShader = Shader.Find("Sprites/Default");
            if (ringShader != null)
            {
                areaRingMaterial = new Material(ringShader)
                {
                    name = "Miss Galaxy Area Warning Ring Material",
                    color = new Color(1f, 0.12f, 0.035f, 0.95f)
                };
            }
        }
        if (areaRingMaterial != null)
        {
            areaMarkerRing.sharedMaterial = areaRingMaterial;
        }
        UpdateAreaMarker(0f);
    }

    private void UpdateAreaMarker(float progress)
    {
        if (areaMarker == null)
        {
            return;
        }

        float pulse = 1f + 0.045f * Mathf.Sin(Time.unscaledTime * 12f);
        float radius = areaAttackRadius * pulse;
        areaMarker.transform.localScale = new Vector3(radius * 2f, 0.015f, radius * 2f);
        if (areaMarkerMaterial != null)
        {
            float alpha = Mathf.Lerp(0.12f, 0.25f, Mathf.Clamp01(progress));
            areaMarkerMaterial.color = new Color(1f, 0.06f, 0.025f, alpha);
            if (areaMarkerMaterial.HasProperty("_EmissionColor"))
            {
                areaMarkerMaterial.SetColor("_EmissionColor", new Color(1f, 0.025f, 0.005f, 0.45f + progress * 0.55f));
            }
        }

        if (areaMarkerRing != null)
        {
            for (int i = 0; i < areaMarkerRing.positionCount; i++)
            {
                float angle = i / (float)areaMarkerRing.positionCount * Mathf.PI * 2f;
                Vector3 point = areaAttackCenter + new Vector3(Mathf.Cos(angle) * radius, 0.025f, Mathf.Sin(angle) * radius);
                areaMarkerRing.SetPosition(i, point);
            }
        }
    }

    private void ResolveAreaAttack()
    {
        if (target == null || targetHealth == null || !targetHealth.IsAlive)
        {
            return;
        }

        Vector3 difference = target.transform.position - areaAttackCenter;
        float verticalDistance = Mathf.Abs(difference.y);
        difference.y = 0f;
        if (difference.sqrMagnitude <= areaAttackRadius * areaAttackRadius && verticalDistance <= verticalAttackRange)
        {
            targetHealth.TakeDamage(areaAttackDamage);
        }
        if (areaMarkerMaterial != null)
        {
            areaMarkerMaterial.color = new Color(1f, 0.20f, 0.08f, 0.36f);
        }
    }

    private void DestroyAreaMarker()
    {
        if (areaMarker != null)
        {
            Destroy(areaMarker);
            areaMarker = null;
            areaMarkerRenderer = null;
            areaMarkerRing = null;
        }
    }

    public void ApplyParryStagger(float duration)
    {
        if (!combatActive || health == null || !health.IsAlive || attackPhase == AttackPhase.AreaWarning)
            return;

        attackPhase = AttackPhase.None;
        staggerUntil = Mathf.Max(staggerUntil, Time.time + Mathf.Max(0.1f, duration));
        DestroyAreaMarker();
        SetWarningGlow(0f);
    }

    private void EnterPhaseTwo()
    {
        phaseTwo = true;
        phaseGlowEndsAt = Time.time + 1.35f;
        nextTeleportTime = Mathf.Min(nextTeleportTime, Time.time + 1.8f);
        nextProjectileTime = Mathf.Min(nextProjectileTime, Time.time + 1.1f);
        nextAreaAttackTime = Mathf.Min(nextAreaAttackTime, Time.time + 2.2f);
        if (combatFeedback != null)
        {
            combatFeedback.PlayMagicBurst(32, true, 0.20f, 0.26f);
        }
    }

    private void SetBodyVisible(bool visible)
    {
        if (bodyRenderers == null)
        {
            return;
        }

        if (!visible)
        {
            if (bodyHiddenForTeleport)
            {
                return;
            }
            bodyRendererWasEnabled = new bool[bodyRenderers.Length];
            for (int i = 0; i < bodyRenderers.Length; i++)
            {
                Renderer bodyRenderer = bodyRenderers[i];
                bodyRendererWasEnabled[i] = bodyRenderer != null && bodyRenderer.enabled;
                if (bodyRenderer != null)
                {
                    bodyRenderer.enabled = false;
                }
            }
            bodyHiddenForTeleport = true;
            return;
        }

        if (!bodyHiddenForTeleport)
        {
            return;
        }
        for (int i = 0; i < bodyRenderers.Length; i++)
        {
            Renderer bodyRenderer = bodyRenderers[i];
            if (bodyRenderer != null)
            {
                bodyRenderer.enabled = bodyRendererWasEnabled == null ||
                    (i < bodyRendererWasEnabled.Length && bodyRendererWasEnabled[i]);
            }
        }
        bodyRendererWasEnabled = null;
        bodyHiddenForTeleport = false;
    }

    private Material CreateArcaneMaterial(string materialName, Color color, Color emission, bool transparent)
    {
        Shader shader = Shader.Find("Standard");
        if (shader == null)
        {
            shader = transparent ? Shader.Find("Legacy Shaders/Transparent/Diffuse") : Shader.Find("Diffuse");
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
        if (material.HasProperty("_Glossiness"))
        {
            material.SetFloat("_Glossiness", 0.78f);
        }
        if (material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", emission);
        }
        if (transparent && material.HasProperty("_Mode"))
        {
            material.SetFloat("_Mode", 3f);
            material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite", 0);
            material.DisableKeyword("_ALPHATEST_ON");
            material.EnableKeyword("_ALPHABLEND_ON");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.renderQueue = 3000;
        }
        return material;
    }

    private void BeginLunge()
    {
        attackPhase = AttackPhase.Lunge;
        attackPhaseStartedAt = Time.time;
        lungeDistanceTravelled = 0f;
        FaceTargetInstantly();
    }

    private void UpdateLunge(float elapsed, float deltaTime)
    {
        Vector3 toTarget = target.transform.position - transform.position;
        toTarget.y = 0f;
        float currentDistance = toTarget.magnitude;
        Vector3 direction = IsUsableDirection(toTarget) ? toTarget.normalized : transform.forward;
        if (!IsUsableDirection(direction))
        {
            direction = Vector3.forward;
        }
        RotateToward(direction, turnSpeed * 2.5f * deltaTime);

        float progress = Mathf.Clamp01(elapsed / lungeDuration);
        float distanceAtTime = lungeDistance * progress;
        float requestedStep = Mathf.Max(0f, distanceAtTime - lungeDistanceTravelled);
        float safeStoppingDistance = Mathf.Max(0.55f, contactRange * 0.66f);
        float availableStep = Mathf.Max(0f, currentDistance - safeStoppingDistance);
        float actualStep = Mathf.Min(requestedStep, availableStep);
        if (actualStep > 0f)
        {
            transform.position += direction * actualStep;
            lungeDistanceTravelled += actualStep;
        }

        Vector3 remaining = target.transform.position - transform.position;
        float remainingVerticalDistance = Mathf.Abs(remaining.y);
        remaining.y = 0f;
        TryDealLungeDamage(remaining.magnitude, remainingVerticalDistance);

        if (progress >= 1f || lungeDistanceTravelled >= lungeDistance || remaining.magnitude <= safeStoppingDistance + 0.01f)
        {
            attackPhase = AttackPhase.Recovery;
            attackPhaseStartedAt = Time.time;
            SetWarningGlow(0f);
        }
    }

    private void TryDealLungeDamage(float distance, float verticalDistance)
    {
        if (attackDamageApplied || distance > contactRange || verticalDistance > verticalAttackRange)
        {
            return;
        }

        attackDamageApplied = true;
        targetHealth.TakeDamage(contactDamage, this, true);
    }

    private void FinishAttack()
    {
        attackPhase = AttackPhase.None;
        SetBodyVisible(true);
        DestroyAreaMarker();
        SetWarningGlow(0f);
        SetWalkAnimationPaused(false);
        PlayWalkAnimation();
    }

    private static bool IsUsableDirection(Vector3 direction)
    {
        float magnitudeSquared = direction.sqrMagnitude;
        return magnitudeSquared > 0.000001f &&
            !float.IsNaN(magnitudeSquared) && !float.IsInfinity(magnitudeSquared);
    }

    private void RotateToward(Vector3 direction, float maxDegrees)
    {
        if (!IsUsableDirection(direction))
        {
            return;
        }

        Quaternion targetRotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, maxDegrees);
    }

    private void UpdateModelPose(float deltaTime)
    {
        if (poseRoot == null)
        {
            return;
        }

        float warningPose = 0f;
        float lungePose = 0f;
        if (attackPhase == AttackPhase.Warning || attackPhase == AttackPhase.TeleportWarning ||
            attackPhase == AttackPhase.ProjectileWarning || attackPhase == AttackPhase.AreaWarning)
        {
            float duration = attackPhase == AttackPhase.Warning
                ? GetPhaseTwoWindup(warningDuration)
                : (attackPhase == AttackPhase.TeleportWarning
                    ? GetPhaseTwoWindup(teleportWarningDuration)
                    : (attackPhase == AttackPhase.ProjectileWarning
                        ? GetPhaseTwoWindup(projectileWarningDuration)
                        : GetPhaseTwoWindup(areaWarningDuration)));
            warningPose = Mathf.Clamp01((Time.time - attackPhaseStartedAt) / duration);
        }
        else if (attackPhase == AttackPhase.Lunge)
        {
            float progress = Mathf.Clamp01((Time.time - attackPhaseStartedAt) / lungeDuration);
            warningPose = 1f - progress;
            lungePose = progress;
        }
        else if (attackPhase == AttackPhase.TeleportHidden)
        {
            lungePose = 0.65f;
        }
        else if (attackPhase == AttackPhase.Recovery || attackPhase == AttackPhase.TeleportRecovery ||
            attackPhase == AttackPhase.ProjectileRecovery || attackPhase == AttackPhase.AreaRecovery)
        {
            float duration = attackPhase == AttackPhase.TeleportRecovery
                ? GetPhaseTwoCooldown(teleportRecoveryDuration)
                : (attackPhase == AttackPhase.AreaRecovery
                    ? GetPhaseTwoCooldown(attackRecoveryDuration + 0.18f)
                    : GetPhaseTwoCooldown(attackRecoveryDuration));
            float progress = Mathf.Clamp01((Time.time - attackPhaseStartedAt) / duration);
            lungePose = (1f - progress) * 0.35f;
        }

        float hitPose = 0f;
        if (hitReactionStartedAt >= 0f && (health == null || health.IsAlive))
        {
            const float hitReactionDuration = 0.24f;
            float hitProgress = Mathf.Clamp01((Time.unscaledTime - hitReactionStartedAt) / hitReactionDuration);
            hitPose = Mathf.Sin(hitProgress * Mathf.PI) * hitReactionStrength;
            if (hitProgress >= 1f)
            {
                hitReactionStartedAt = -1f;
                hitReactionStrength = 0f;
            }
        }

        float pitch = -15f * warningPose + 25f * lungePose - 12f * hitPose;
        Vector3 offset = Vector3.down * (0.12f * warningPose + 0.035f * lungePose)
            + Vector3.back * (0.07f * warningPose + 0.08f * hitPose)
            + Vector3.forward * (0.15f * lungePose);
        Vector3 desiredPosition = poseRootRestPosition + offset;
        Quaternion desiredRotation = poseRootRestRotation * Quaternion.Euler(pitch, 0f, 0f);
        float blend = Mathf.Clamp01(deltaTime * 13f);
        poseRoot.localPosition = Vector3.Lerp(poseRoot.localPosition, desiredPosition, blend);
        poseRoot.localRotation = Quaternion.Slerp(poseRoot.localRotation, desiredRotation, blend);
    }

    private void RestorePoseImmediately()
    {
        if (poseRoot != null)
        {
            poseRoot.localPosition = poseRootRestPosition;
            poseRoot.localRotation = poseRootRestRotation;
        }
    }

    private void SetWarningGlow(float strength)
    {
        Color defaultColor = phaseTwo
            ? new Color(1f, 0.08f, 0.34f, 1f)
            : new Color(1f, 0.025f, 0.09f, 1f);
        SetWarningGlow(strength, defaultColor);
    }

    private void SetWarningGlow(float strength, Color color)
    {
        float normalized = Mathf.Clamp01(strength);
        if (warningGlowLight != null)
        {
            warningGlowLight.color = color;
            warningGlowLight.intensity = normalized * 2.8f;
            warningGlowLight.range = 2.2f + normalized * 2.0f;
        }

        if (combatFeedback != null)
        {
            combatFeedback.SetWarningGlow(normalized, color);
        }
    }

    private void CacheModelParts()
    {
        legacyAnimation = GetComponentInChildren<Animation>(true);
        animator = GetComponentInChildren<Animator>(true);
        if (animator == null && importedWalkClip != null && !importedWalkClip.legacy &&
            GetComponentInChildren<SkinnedMeshRenderer>(true) != null)
        {
            // Imported FBX model instances do not always carry an Animator component. The
            // serialized walk clip is a non-legacy clip, so provide the target needed by Playables.
            animator = gameObject.AddComponent<Animator>();
        }
        if (animator != null)
        {
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        if (legacyAnimation == null && importedWalkClip != null && importedWalkClip.legacy)
        {
            legacyAnimation = gameObject.AddComponent<Animation>();
        }

        walkStateName = null;
        if (legacyAnimation != null)
        {
            legacyAnimation.playAutomatically = false;
            legacyAnimation.wrapMode = WrapMode.Loop;

            if (importedWalkClip != null && importedWalkClip.legacy)
            {
                if (legacyAnimation[importedWalkClip.name] == null)
                {
                    legacyAnimation.AddClip(importedWalkClip, importedWalkClip.name);
                }
                legacyAnimation.clip = importedWalkClip;
            }

            if (legacyAnimation.clip != null)
            {
                walkStateName = legacyAnimation.clip.name;
            }

            foreach (AnimationState state in legacyAnimation)
            {
                state.wrapMode = WrapMode.Loop;
                if (walkStateName == null && !string.IsNullOrEmpty(state.name))
                {
                    walkStateName = state.name;
                }
            }
        }

        Transform[] modelTransforms = GetComponentsInChildren<Transform>(true);
        headBone = FindNamedTransform(modelTransforms, "Head");
        if (headBone == null)
        {
            headBone = FindNamedTransform(modelTransforms, "Face");
        }
        bodyRenderers = Array.FindAll(
            GetComponentsInChildren<Renderer>(true),
            candidate => !(candidate is ParticleSystemRenderer));
        bodyRendererWasEnabled = new bool[bodyRenderers.Length];
        for (int i = 0; i < bodyRenderers.Length; i++)
        {
            bodyRendererWasEnabled[i] = bodyRenderers[i] != null && bodyRenderers[i].enabled;
        }
        CachePoseRoot();
    }

    private void CachePoseRoot()
    {
        poseRoot = null;
        int largestRendererCount = 0;
        for (int i = 0; i < transform.childCount; i++)
        {
            Transform candidate = transform.GetChild(i);
            Renderer[] candidateRenderers = candidate.GetComponentsInChildren<Renderer>(true);
            int rendererCount = 0;
            for (int rendererIndex = 0; rendererIndex < candidateRenderers.Length; rendererIndex++)
            {
                if (!(candidateRenderers[rendererIndex] is ParticleSystemRenderer))
                {
                    rendererCount++;
                }
            }
            if (rendererCount > largestRendererCount)
            {
                largestRendererCount = rendererCount;
                poseRoot = candidate;
            }
        }

        if (poseRoot != null)
        {
            poseRootRestPosition = poseRoot.localPosition;
            poseRootRestRotation = poseRoot.localRotation;
        }
    }

    private Transform FindNamedTransform(Transform[] transforms, string desiredName)
    {
        for (int i = 0; i < transforms.Length; i++)
        {
            string nodeName = transforms[i].name;
            int separator = Mathf.Max(nodeName.LastIndexOf(':'), nodeName.LastIndexOf('_'));
            string shortName = separator >= 0 ? nodeName.Substring(separator + 1) : nodeName;
            if (string.Equals(shortName, desiredName, StringComparison.OrdinalIgnoreCase))
            {
                return transforms[i];
            }
        }

        return null;
    }

    private void PlayWalkAnimation()
    {
        if (importedWalkClip != null && !importedWalkClip.legacy && animator != null)
        {
            PlayGenericWalkClip();
            if (walkGraph.IsValid())
            {
                walkGraph.Play();
                return;
            }
        }

        if (legacyAnimation != null)
        {
            if (!string.IsNullOrEmpty(walkStateName))
            {
                AnimationState state = legacyAnimation[walkStateName];
                if (state != null)
                {
                    state.wrapMode = WrapMode.Loop;
                    state.speed = 1f;
                }
                if (!legacyAnimation.IsPlaying(walkStateName))
                {
                    legacyAnimation.Play(walkStateName);
                }
            }
            else
            {
                legacyAnimation.Play();
            }

            return;
        }

        // Animator-driven imports with a controller use their default locomotion state automatically.
        if (animator != null && animator.runtimeAnimatorController != null)
        {
            animator.speed = 1f;
            animator.enabled = true;
        }
    }

    private void SetWalkAnimationPaused(bool paused)
    {
        if (importedWalkClip != null && !importedWalkClip.legacy && walkGraph.IsValid())
        {
            if (paused)
            {
                walkGraph.Stop();
            }
            else
            {
                walkGraph.Play();
            }
            return;
        }

        if (legacyAnimation != null && !string.IsNullOrEmpty(walkStateName))
        {
            AnimationState state = legacyAnimation[walkStateName];
            if (state != null)
            {
                state.speed = paused ? 0f : 1f;
            }
            return;
        }

        if (animator != null)
        {
            animator.speed = paused ? 0f : 1f;
        }
    }

    private void LoopWalkClipIfNeeded()
    {
        if (!walkGraph.IsValid() || importedWalkClip == null || importedWalkClip.legacy)
        {
            return;
        }

        double clipLength = importedWalkClip.length;
        if (clipLength <= 0.0001d || double.IsNaN(clipLength) || double.IsInfinity(clipLength))
        {
            return;
        }

        double clipTime = walkClipPlayable.GetTime();
        if (double.IsNaN(clipTime) || double.IsInfinity(clipTime) || clipTime < clipLength)
        {
            return;
        }

        // Wrap the imported clip directly so it keeps looping on Unity 2020.3's Playables API.
        walkClipPlayable.SetTime(clipTime % clipLength);
    }

    private void PlayGenericWalkClip()
    {
        if (animator == null || importedWalkClip == null)
        {
            return;
        }

        animator.applyRootMotion = false;
        animator.enabled = true;
        importedWalkClip.wrapMode = WrapMode.Loop;
        if (!walkGraph.IsValid())
        {
            walkGraph = PlayableGraph.Create("Miss Galaxy Walk Cycle");
            walkGraph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            AnimationPlayableOutput output = AnimationPlayableOutput.Create(walkGraph, "Miss Galaxy", animator);
            walkClipPlayable = AnimationClipPlayable.Create(walkGraph, importedWalkClip);
            output.SetSourcePlayable(walkClipPlayable);
            walkGraph.Play();
        }
    }

    private void EnsureBodyCollider()
    {
        bodyCollider = GetComponent<CapsuleCollider>();
        if (bodyCollider == null)
        {
            bodyCollider = gameObject.AddComponent<CapsuleCollider>();
        }

        bodyCollider.isTrigger = false;
        bodyCollider.direction = 1;
        bodyCollider.center = new Vector3(0f, 0.92f, 0f);
        bodyCollider.height = 1.84f;
        bodyCollider.radius = 0.4f;
    }

    private void CreateWarningLight()
    {
        GameObject lightObject = new GameObject("Miss Galaxy Attack Warning Glow");
        lightObject.transform.SetParent(transform, false);
        lightObject.transform.localPosition = new Vector3(0f, 1.05f, 0f);

        warningGlowLight = lightObject.AddComponent<Light>();
        warningGlowLight.type = LightType.Point;
        warningGlowLight.color = new Color(1f, 0.025f, 0.09f, 1f);
        warningGlowLight.intensity = 0f;
        warningGlowLight.range = 3f;
        warningGlowLight.shadows = LightShadows.None;
    }

    private void HandleDepleted(CombatHealth depletedHealth)
    {
        combatActive = false;
        attackPhase = AttackPhase.None;
        SetBodyVisible(true);
        DestroyMagicProjectile();
        DestroyAreaMarker();
        SetWarningGlow(0f);
        RestorePoseImmediately();
        if (legacyAnimation != null)
        {
            legacyAnimation.Stop();
        }
        if (animator != null)
        {
            animator.speed = 0f;
        }
        if (walkGraph.IsValid())
        {
            walkGraph.Stop();
        }
    }

    private void OnDestroy()
    {
        if (walkGraph.IsValid())
        {
            walkGraph.Destroy();
        }
        if (health != null)
        {
            health.Depleted -= HandleDepleted;
        }
        DestroyMagicProjectile();
        DestroyAreaMarker();
        if (projectileMaterial != null)
        {
            Destroy(projectileMaterial);
        }
        if (projectileTrailMaterial != null)
        {
            Destroy(projectileTrailMaterial);
        }
        if (areaMarkerMaterial != null)
        {
            Destroy(areaMarkerMaterial);
        }
        if (areaRingMaterial != null)
        {
            Destroy(areaRingMaterial);
        }
    }
}
