using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>
/// Miss Galaxy pursues the player and uses a clearly telegraphed red-glow lunge attack.
/// </summary>
public sealed class EnemyAgent : MonoBehaviour
{
    private enum AttackPhase
    {
        None,
        Warning,
        Lunge,
        Recovery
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

    private Player target;
    private CombatHealth targetHealth;
    private CombatHealth health;
    private CombatFeedback combatFeedback;
    private Animation legacyAnimation;
    private Animator animator;
    private AnimationClip importedWalkClip;
    private PlayableGraph walkGraph;
    private CapsuleCollider bodyCollider;
    private Transform headBone;
    private Transform poseRoot;
    private Renderer[] bodyRenderers;
    private Light warningGlowLight;
    private string walkStateName;
    private bool combatActive;
    private bool attackDamageApplied;
    private float nextContactAttackTime;
    private float attackPhaseStartedAt;
    private float lungeDistanceTravelled;
    private float hitReactionStartedAt = -1f;
    private float hitReactionStrength;
    private AttackPhase attackPhase;
    private Vector3 poseRootRestPosition;
    private Quaternion poseRootRestRotation;

    public CombatHealth Health => health;
    public bool IsCombatActive => combatActive;
    public bool IsAttacking => attackPhase != AttackPhase.None;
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
        PlayWalkAnimation();
    }

    public void SetCombatActive(bool active)
    {
        combatActive = active && health != null && health.IsAlive && target != null;
        if (combatActive)
        {
            nextContactAttackTime = Time.time + 0.25f;
            PlayWalkAnimation();
            return;
        }

        attackPhase = AttackPhase.None;
        SetWarningGlow(0f);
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
        if (direction.sqrMagnitude > 0.001f)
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
        if (!combatActive || target == null || targetHealth == null || !targetHealth.IsAlive || health == null || !health.IsAlive)
        {
            return;
        }

        float deltaTime = Time.deltaTime;
        if (attackPhase == AttackPhase.None)
        {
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

        if (distance > 0.001f)
        {
            Vector3 direction = toTarget / distance;
            RotateToward(direction, turnSpeed * deltaTime);

            if (distance > stoppingDistance)
            {
                float movement = Mathf.Min(walkSpeed * deltaTime, distance - stoppingDistance);
                transform.position += direction * movement;
            }
        }

        if (distance <= attackStartRange && verticalDistance <= verticalAttackRange && Time.time >= nextContactAttackTime)
        {
            BeginWarning();
        }
    }

    private void BeginWarning()
    {
        attackPhase = AttackPhase.Warning;
        attackPhaseStartedAt = Time.time;
        attackDamageApplied = false;
        lungeDistanceTravelled = 0f;
        nextContactAttackTime = Time.time + contactCooldown;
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
        if (distance > 0.001f)
        {
            RotateToward(toTarget / distance, turnSpeed * 1.8f * deltaTime);
        }

        float elapsed = Time.time - attackPhaseStartedAt;
        switch (attackPhase)
        {
            case AttackPhase.Warning:
            {
                float progress = Mathf.Clamp01(elapsed / warningDuration);
                float glow = Mathf.Lerp(0.28f, 1f, progress) * (0.70f + 0.30f * Mathf.Sin(Time.unscaledTime * 13f));
                SetWarningGlow(glow);
                if (progress >= 1f)
                {
                    BeginLunge();
                }
                break;
            }

            case AttackPhase.Lunge:
                UpdateLunge(elapsed, deltaTime);
                SetWarningGlow(0.26f);
                break;

            case AttackPhase.Recovery:
                SetWarningGlow(0f);
                if (elapsed >= attackRecoveryDuration)
                {
                    FinishAttack();
                }
                break;
        }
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
        Vector3 direction = currentDistance > 0.001f ? toTarget / currentDistance : transform.forward;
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
        targetHealth.TakeDamage(contactDamage);
    }

    private void FinishAttack()
    {
        attackPhase = AttackPhase.None;
        SetWarningGlow(0f);
        SetWalkAnimationPaused(false);
        PlayWalkAnimation();
    }

    private void RotateToward(Vector3 direction, float maxDegrees)
    {
        if (direction.sqrMagnitude < 0.001f)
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
        if (attackPhase == AttackPhase.Warning)
        {
            warningPose = Mathf.Clamp01((Time.time - attackPhaseStartedAt) / warningDuration);
        }
        else if (attackPhase == AttackPhase.Lunge)
        {
            float progress = Mathf.Clamp01((Time.time - attackPhaseStartedAt) / lungeDuration);
            warningPose = 1f - progress;
            lungePose = progress;
        }
        else if (attackPhase == AttackPhase.Recovery)
        {
            float progress = Mathf.Clamp01((Time.time - attackPhaseStartedAt) / attackRecoveryDuration);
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
        float normalized = Mathf.Clamp01(strength);
        if (warningGlowLight != null)
        {
            warningGlowLight.intensity = normalized * 2.8f;
            warningGlowLight.range = 2.2f + normalized * 2.0f;
        }

        if (combatFeedback != null)
        {
            combatFeedback.SetWarningGlow(normalized, new Color(1f, 0.025f, 0.09f, 1f));
        }
    }

    private void CacheModelParts()
    {
        legacyAnimation = GetComponentInChildren<Animation>(true);
        animator = GetComponentInChildren<Animator>(true);
        if (animator != null)
        {
            animator.applyRootMotion = false;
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
        if (importedWalkClip != null && !importedWalkClip.legacy)
        {
            PlayGenericWalkClip();
            if (walkGraph.IsValid())
            {
                walkGraph.Play();
            }
            return;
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
            AnimationClipPlayable clipPlayable = AnimationClipPlayable.Create(walkGraph, importedWalkClip);
            output.SetSourcePlayable(clipPlayable);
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
    }
}
