using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>
/// Plays Miss Galaxy's imported walk cycle, pursues the player, and deals periodic contact damage.
/// </summary>
public sealed class EnemyAgent : MonoBehaviour
{
    [Header("Pursuit")]
    [SerializeField, Min(0f)] private float walkSpeed = 2.45f;
    [SerializeField, Min(0f)] private float turnSpeed = 540f;
    [SerializeField, Min(0f)] private float stoppingDistance = 0.82f;

    [Header("Contact attack")]
    [SerializeField, Min(0f)] private float contactRange = 0.96f;
    [SerializeField, Min(0f)] private float contactDamage = 12f;
    [SerializeField, Min(0.1f)] private float contactCooldown = 1.15f;
    [SerializeField, Min(0f)] private float verticalAttackRange = 2.1f;

    private Player target;
    private CombatHealth targetHealth;
    private CombatHealth health;
    private Animation legacyAnimation;
    private Animator animator;
    private AnimationClip importedWalkClip;
    private PlayableGraph walkGraph;
    private CapsuleCollider bodyCollider;
    private Transform headBone;
    private Renderer[] bodyRenderers;
    private string walkStateName;
    private bool combatActive;
    private float nextContactAttackTime;

    public CombatHealth Health => health;
    public bool IsCombatActive => combatActive;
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
                    if (bodyRenderer != null && bodyRenderer.enabled)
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
        CacheModelParts();
        EnsureBodyCollider();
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

    private void Update()
    {
        if (!combatActive || target == null || targetHealth == null || !targetHealth.IsAlive || health == null || !health.IsAlive)
        {
            return;
        }

        Vector3 toTarget = target.transform.position - transform.position;
        float verticalDistance = Mathf.Abs(toTarget.y);
        toTarget.y = 0f;
        float distance = toTarget.magnitude;

        if (distance > 0.001f)
        {
            Vector3 direction = toTarget / distance;
            Quaternion targetRotation = Quaternion.LookRotation(direction, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation,
                targetRotation,
                turnSpeed * Time.deltaTime);

            if (distance > stoppingDistance)
            {
                float movement = Mathf.Min(walkSpeed * Time.deltaTime, distance - stoppingDistance);
                transform.position += direction * movement;
            }
        }

        if (distance <= contactRange && verticalDistance <= verticalAttackRange && Time.time >= nextContactAttackTime)
        {
            if (targetHealth.TakeDamage(contactDamage))
            {
                nextContactAttackTime = Time.time + contactCooldown;
            }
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
        bodyRenderers = GetComponentsInChildren<Renderer>(true);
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
            animator.enabled = true;
        }
    }

    private void PlayGenericWalkClip()
    {
        if (animator == null || importedWalkClip == null || walkGraph.IsValid())
        {
            return;
        }

        animator.applyRootMotion = false;
        animator.enabled = true;
        importedWalkClip.wrapMode = WrapMode.Loop;
        walkGraph = PlayableGraph.Create("Miss Galaxy Walk Cycle");
        walkGraph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
        AnimationPlayableOutput output = AnimationPlayableOutput.Create(walkGraph, "Miss Galaxy", animator);
        AnimationClipPlayable clipPlayable = AnimationClipPlayable.Create(walkGraph, importedWalkClip);
        output.SetSourcePlayable(clipPlayable);
        walkGraph.Play();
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

    private void HandleDepleted(CombatHealth depletedHealth)
    {
        combatActive = false;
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
