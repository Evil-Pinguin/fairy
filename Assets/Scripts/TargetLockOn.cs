using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Acquires the active encounter target near the centre of the view, keeps a soft lock while it
/// remains visible, and shares that target data with magic projectiles.
/// </summary>
[RequireComponent(typeof(Player))]
public sealed class TargetLockOn : MonoBehaviour
{
    private sealed class HitDistanceComparer : IComparer<RaycastHit>
    {
        public static readonly HitDistanceComparer Instance = new HitDistanceComparer();

        public int Compare(RaycastHit left, RaycastHit right)
        {
            return left.distance.CompareTo(right.distance);
        }
    }

    [SerializeField, Min(1f)] private float maxLockDistance = 55f;
    [SerializeField, Min(0.01f)] private float acquireSphereRadius = 0.48f;
    [SerializeField, Range(5f, 60f)] private float releaseAngle = 42f;
    [SerializeField, Range(5f, 60f)] private float aimAssistAngle = 50f;
    [SerializeField, Range(0f, 1f)] private float aimAssistStrength = 0.90f;

    private readonly RaycastHit[] hitBuffer = new RaycastHit[32];

    private Player player;
    private Camera viewCamera;
    private BattleDirector battleDirector;
    private DarkFayaEncounter darkFayaEncounter;
    private ThirdPersonCamera cameraRig;
    private EnemyAgent lockedTarget;
    private DarkFayaAgent lockedDarkTarget;

    public EnemyAgent CurrentTarget => IsValidTarget(lockedTarget) ? lockedTarget : null;
    public DarkFayaAgent CurrentDarkTarget => IsValidDarkTarget(lockedDarkTarget) ? lockedDarkTarget : null;
    public Transform CurrentTargetTransform => CurrentTarget != null
        ? CurrentTarget.transform
        : (CurrentDarkTarget != null ? CurrentDarkTarget.transform : null);
    public Vector3 CurrentTargetFocusPoint => CurrentTarget != null
        ? CurrentTarget.FocusPoint
        : (CurrentDarkTarget != null ? CurrentDarkTarget.FocusPoint : Vector3.zero);

    public void Initialize(BattleDirector director, ThirdPersonCamera thirdPersonCamera)
    {
        battleDirector = director;
        cameraRig = thirdPersonCamera;
    }

    private void Awake()
    {
        player = GetComponent<Player>();
        viewCamera = Camera.main;
        if (battleDirector == null)
        {
            battleDirector = FindObjectOfType<BattleDirector>();
        }
        if (darkFayaEncounter == null)
        {
            darkFayaEncounter = FindObjectOfType<DarkFayaEncounter>();
        }
        if (cameraRig == null)
        {
            cameraRig = FindObjectOfType<ThirdPersonCamera>();
        }
    }

    private void Start()
    {
        if (viewCamera == null)
        {
            viewCamera = Camera.main;
        }
        if (battleDirector == null)
        {
            battleDirector = FindObjectOfType<BattleDirector>();
        }
        if (darkFayaEncounter == null)
        {
            darkFayaEncounter = FindObjectOfType<DarkFayaEncounter>();
        }
        if (cameraRig == null)
        {
            cameraRig = FindObjectOfType<ThirdPersonCamera>();
        }
    }

    private void Update()
    {
        if (viewCamera == null)
        {
            viewCamera = Camera.main;
        }
        if (battleDirector == null)
        {
            battleDirector = FindObjectOfType<BattleDirector>();
        }
        if (darkFayaEncounter == null)
        {
            darkFayaEncounter = FindObjectOfType<DarkFayaEncounter>();
        }

        if (darkFayaEncounter != null && darkFayaEncounter.IsBossFightActive)
        {
            DarkFayaAgent darkTarget = darkFayaEncounter.ActiveBoss;
            if (viewCamera == null || !IsValidDarkTarget(darkTarget))
            {
                SetDarkTarget(null);
                return;
            }

            if (CurrentDarkTarget != null)
            {
                if (lockedDarkTarget != darkTarget || !CanKeepDarkTarget(lockedDarkTarget))
                {
                    SetDarkTarget(null);
                }
                return;
            }

            if (CurrentTarget != null)
            {
                SetTarget(null);
            }
            DarkFayaAgent darkCandidate = AcquireDarkTarget(darkTarget);
            if (darkCandidate != null)
            {
                SetDarkTarget(darkCandidate);
            }
            return;
        }

        if (lockedDarkTarget != null)
        {
            SetDarkTarget(null);
        }

        EnemyAgent encounterTarget = battleDirector != null ? battleDirector.Enemy : null;
        if (viewCamera == null || battleDirector == null || !battleDirector.IsBattleActive || !IsValidTarget(encounterTarget))
        {
            SetTarget(null);
            return;
        }

        if (CurrentTarget != null)
        {
            if (lockedTarget != encounterTarget || !CanKeepTarget(lockedTarget))
            {
                SetTarget(null);
            }
            return;
        }

        EnemyAgent candidate = AcquireTarget(encounterTarget);
        if (candidate != null)
        {
            SetTarget(candidate);
        }
    }

    public Vector3 GetAssistedAimDirection(Vector3 origin, Vector3 baseDirection)
    {
        Vector3 direction = IsUsableDirection(baseDirection)
            ? baseDirection.normalized
            : (viewCamera != null ? viewCamera.transform.forward : transform.forward);
        if (!IsUsableDirection(direction))
        {
            direction = Vector3.forward;
        }

        Transform targetTransform = CurrentTargetTransform;
        if (targetTransform == null)
        {
            return direction;
        }

        Vector3 toTarget = CurrentTargetFocusPoint - origin;
        if (!IsUsableDirection(toTarget))
        {
            return direction;
        }

        Vector3 desiredDirection = toTarget.normalized;
        float angle = Vector3.Angle(direction, desiredDirection);
        if (float.IsNaN(angle) || float.IsInfinity(angle) || angle > aimAssistAngle)
        {
            return direction;
        }

        float angleFactor = 1f - Mathf.Clamp01(angle / aimAssistAngle) * 0.25f;
        float assist = aimAssistStrength * angleFactor;
        Vector3 assistedDirection = Vector3.Slerp(direction, desiredDirection, assist);
        return IsUsableDirection(assistedDirection) ? assistedDirection.normalized : direction;
    }

    /// <summary>
    /// Chooses the current lock first, then falls back to an encounter target near the camera's
    /// centre ray. The projectile's own range remains the hard limit for either choice.
    /// </summary>
    public bool TryGetMagicAimTarget(
        Vector3 launchOrigin,
        float projectileMaxDistance,
        float autoAimRadius,
        float autoAimAngle,
        float autoAimMaxDistance,
        float targetSelectionPriority,
        out Transform aimTarget,
        out Vector3 aimPoint)
    {
        aimTarget = null;
        aimPoint = Vector3.zero;
        CacheMagicAimSources();
        if (viewCamera == null || projectileMaxDistance <= 0f)
        {
            return false;
        }

        float projectileRange = Mathf.Max(0.1f, projectileMaxDistance);
        Transform currentLock = CurrentTargetTransform;
        if (currentLock != null)
        {
            bool active = IsValidMagicAimTarget(currentLock);
            bool accessible = active && IsCurrentMagicTargetAccessible(currentLock);
            if (!active || !accessible)
            {
                ClearCurrentMagicAimTarget();
            }
            else
            {
                Vector3 lockedPoint = GetMagicAimPoint(currentLock);
                Vector3 toLockedPoint = lockedPoint - launchOrigin;
                float lockedDistance = toLockedPoint.magnitude;
                if (IsUsableDirection(toLockedPoint) &&
                    !float.IsNaN(lockedDistance) && !float.IsInfinity(lockedDistance) &&
                    lockedDistance <= projectileRange)
                {
                    aimTarget = currentLock;
                    aimPoint = lockedPoint;
                    return true;
                }
            }
        }
        else if (lockedTarget != null || lockedDarkTarget != null)
        {
            // Drop a stale/dead lock before searching for another usable target.
            ClearCurrentMagicAimTarget();
        }

        float searchDistance = Mathf.Min(projectileRange, Mathf.Max(0.1f, autoAimMaxDistance));
        float searchRadius = Mathf.Max(0.01f, autoAimRadius);
        float searchAngle = Mathf.Clamp(autoAimAngle, 1f, 60f);
        float priority = Mathf.Clamp01(targetSelectionPriority);
        float bestScore = float.NegativeInfinity;

        if (battleDirector != null && battleDirector.IsBattleActive)
        {
            EnemyAgent enemy = battleDirector.Enemy;
            if (enemy != null)
            {
                ConsiderAutoAimCandidate(
                    enemy.transform,
                    launchOrigin,
                    searchDistance,
                    searchRadius,
                    searchAngle,
                    priority,
                    ref bestScore,
                    ref aimTarget,
                    ref aimPoint);
            }
        }

        if (darkFayaEncounter != null && darkFayaEncounter.IsBossFightActive)
        {
            DarkFayaAgent darkTarget = darkFayaEncounter.ActiveBoss;
            if (darkTarget != null)
            {
                ConsiderAutoAimCandidate(
                    darkTarget.transform,
                    launchOrigin,
                    searchDistance,
                    searchRadius,
                    searchAngle,
                    priority,
                    ref bestScore,
                    ref aimTarget,
                    ref aimPoint);
            }
        }

        return aimTarget != null;
    }

    /// <summary>Returns whether a target is still a live, active encounter target.</summary>
    public bool IsValidMagicAimTarget(Transform candidate)
    {
        if (candidate == null || !candidate.gameObject.activeInHierarchy)
        {
            return false;
        }

        CacheMagicAimSources();
        EnemyAgent enemy = candidate.GetComponentInParent<EnemyAgent>();
        if (enemy != null)
        {
            return battleDirector != null && battleDirector.IsBattleActive &&
                battleDirector.Enemy == enemy && enemy.IsCombatActive && IsValidTarget(enemy);
        }

        DarkFayaAgent darkTarget = candidate.GetComponentInParent<DarkFayaAgent>();
        return darkTarget != null && darkFayaEncounter != null &&
            darkFayaEncounter.IsBossFightActive && darkFayaEncounter.ActiveBoss == darkTarget &&
            IsValidDarkTarget(darkTarget);
    }

    /// <summary>Returns the body's existing focus point for an encounter target.</summary>
    public Vector3 GetMagicAimPoint(Transform candidate)
    {
        if (candidate == null)
        {
            return Vector3.zero;
        }

        EnemyAgent enemy = candidate.GetComponentInParent<EnemyAgent>();
        if (enemy != null)
        {
            return enemy.FocusPoint;
        }

        DarkFayaAgent darkTarget = candidate.GetComponentInParent<DarkFayaAgent>();
        return darkTarget != null ? darkTarget.FocusPoint : candidate.position;
    }

    private bool IsCurrentMagicTargetAccessible(Transform candidate)
    {
        EnemyAgent enemy = candidate.GetComponentInParent<EnemyAgent>();
        if (enemy != null)
        {
            return CanKeepTarget(enemy);
        }

        DarkFayaAgent darkTarget = candidate.GetComponentInParent<DarkFayaAgent>();
        return darkTarget != null && CanKeepDarkTarget(darkTarget);
    }

    private void ClearCurrentMagicAimTarget()
    {
        if (lockedTarget != null)
        {
            SetTarget(null);
        }
        else if (lockedDarkTarget != null)
        {
            SetDarkTarget(null);
        }
    }

    private void ConsiderAutoAimCandidate(
        Transform candidate,
        Vector3 launchOrigin,
        float maxDistance,
        float radius,
        float maxAngle,
        float centerPriority,
        ref float bestScore,
        ref Transform bestTarget,
        ref Vector3 bestPoint)
    {
        if (!IsValidMagicAimTarget(candidate))
        {
            return;
        }

        Vector3 point = GetMagicAimPoint(candidate);
        Vector3 toCandidate = point - launchOrigin;
        float distance = toCandidate.magnitude;
        if (!IsUsableDirection(toCandidate) || float.IsNaN(distance) || float.IsInfinity(distance) ||
            distance > maxDistance)
        {
            return;
        }

        Vector3 cameraDirection = viewCamera.transform.forward;
        Vector3 cameraToCandidate = point - viewCamera.transform.position;
        if (!IsUsableDirection(cameraDirection) || !IsUsableDirection(cameraToCandidate))
        {
            return;
        }
        cameraDirection.Normalize();
        float angle = Vector3.Angle(cameraDirection, cameraToCandidate);
        float lateralOffset = Vector3.ProjectOnPlane(cameraToCandidate, cameraDirection).magnitude;
        if (float.IsNaN(angle) || float.IsInfinity(angle) ||
            float.IsNaN(lateralOffset) || float.IsInfinity(lateralOffset) ||
            angle > maxAngle || lateralOffset > radius ||
            !HasMagicAimLineOfSight(candidate, point))
        {
            return;
        }

        float angleScore = 1f - Mathf.Clamp01(angle / maxAngle);
        float radiusScore = 1f - Mathf.Clamp01(lateralOffset / radius);
        float centerScore = Mathf.Min(angleScore, radiusScore);
        float distanceScore = 1f - Mathf.Clamp01(distance / maxDistance);
        float score = Mathf.Lerp(distanceScore, centerScore, centerPriority);
        if (score <= bestScore)
        {
            return;
        }

        bestScore = score;
        bestTarget = candidate;
        bestPoint = point;
    }

    private bool HasMagicAimLineOfSight(Transform candidate, Vector3 aimPoint)
    {
        if (viewCamera == null || candidate == null)
        {
            return false;
        }

        Vector3 origin = viewCamera.transform.position;
        Vector3 toTarget = aimPoint - origin;
        float distance = toTarget.magnitude;
        if (!IsUsableDirection(toTarget) || float.IsNaN(distance) || float.IsInfinity(distance))
        {
            return false;
        }

        int hitCount = Physics.RaycastNonAlloc(
            origin,
            toTarget / distance,
            hitBuffer,
            distance + 0.05f,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore);
        Array.Sort(hitBuffer, 0, hitCount, HitDistanceComparer.Instance);
        for (int i = 0; i < hitCount; i++)
        {
            Collider hitCollider = hitBuffer[i].collider;
            if (hitCollider == null || IsPlayerCollider(hitCollider))
            {
                continue;
            }

            EnemyAgent hitEnemy = hitCollider.GetComponentInParent<EnemyAgent>();
            if (hitEnemy != null)
            {
                return candidate.GetComponentInParent<EnemyAgent>() == hitEnemy;
            }

            DarkFayaAgent hitDarkTarget = hitCollider.GetComponentInParent<DarkFayaAgent>();
            if (hitDarkTarget != null)
            {
                return candidate.GetComponentInParent<DarkFayaAgent>() == hitDarkTarget;
            }

            // The first non-player collider blocks the camera-to-target line.
            return false;
        }

        // Targets without a collider can still be selected if there is no intervening obstruction.
        return true;
    }

    private void CacheMagicAimSources()
    {
        if (viewCamera == null)
        {
            viewCamera = Camera.main;
        }
        if (battleDirector == null)
        {
            battleDirector = FindObjectOfType<BattleDirector>();
        }
        if (darkFayaEncounter == null)
        {
            darkFayaEncounter = FindObjectOfType<DarkFayaEncounter>();
        }
    }

    private static bool IsUsableDirection(Vector3 direction)
    {
        float magnitudeSquared = direction.sqrMagnitude;
        return magnitudeSquared > 0.000001f &&
            !float.IsNaN(magnitudeSquared) && !float.IsInfinity(magnitudeSquared);
    }

    public void ClearTarget()
    {
        SetTarget(null);
    }

    private EnemyAgent AcquireTarget(EnemyAgent encounterTarget)
    {
        Ray aimRay = viewCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        int hitCount = Physics.SphereCastNonAlloc(
            aimRay,
            acquireSphereRadius,
            hitBuffer,
            maxLockDistance,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore);

        Array.Sort(hitBuffer, 0, hitCount, HitDistanceComparer.Instance);
        for (int i = 0; i < hitCount; i++)
        {
            Collider hitCollider = hitBuffer[i].collider;
            if (hitCollider == null || IsPlayerCollider(hitCollider))
            {
                continue;
            }

            EnemyAgent hitEnemy = hitCollider.GetComponentInParent<EnemyAgent>();
            if (hitEnemy == encounterTarget && IsValidTarget(hitEnemy))
            {
                return hitEnemy;
            }

            // A nearer world object blocks target acquisition.
            return null;
        }

        return null;
    }

    private DarkFayaAgent AcquireDarkTarget(DarkFayaAgent encounterTarget)
    {
        Ray aimRay = viewCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        int hitCount = Physics.SphereCastNonAlloc(
            aimRay,
            acquireSphereRadius,
            hitBuffer,
            maxLockDistance,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore);

        Array.Sort(hitBuffer, 0, hitCount, HitDistanceComparer.Instance);
        for (int i = 0; i < hitCount; i++)
        {
            Collider hitCollider = hitBuffer[i].collider;
            if (hitCollider == null || IsPlayerCollider(hitCollider))
            {
                continue;
            }

            DarkFayaAgent hitBoss = hitCollider.GetComponentInParent<DarkFayaAgent>();
            if (hitBoss == encounterTarget && IsValidDarkTarget(hitBoss))
            {
                return hitBoss;
            }
            return null;
        }
        return null;
    }

    private bool CanKeepDarkTarget(DarkFayaAgent targetBoss)
    {
        if (!IsValidDarkTarget(targetBoss) || viewCamera == null)
        {
            return false;
        }

        Vector3 toTarget = targetBoss.FocusPoint - viewCamera.transform.position;
        if (!IsUsableDirection(toTarget))
        {
            return false;
        }
        float distance = toTarget.magnitude;
        if (float.IsNaN(distance) || float.IsInfinity(distance) || distance < 0.01f || distance > maxLockDistance ||
            Vector3.Angle(viewCamera.transform.forward, toTarget) > releaseAngle)
        {
            return false;
        }

        int hitCount = Physics.RaycastNonAlloc(
            viewCamera.transform.position,
            toTarget.normalized,
            hitBuffer,
            distance + 0.15f,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore);
        Array.Sort(hitBuffer, 0, hitCount, HitDistanceComparer.Instance);
        for (int i = 0; i < hitCount; i++)
        {
            Collider hitCollider = hitBuffer[i].collider;
            if (hitCollider == null || IsPlayerCollider(hitCollider))
            {
                continue;
            }
            return hitCollider.GetComponentInParent<DarkFayaAgent>() == targetBoss;
        }
        return false;
    }

    private bool CanKeepTarget(EnemyAgent targetEnemy)
    {
        if (!IsValidTarget(targetEnemy) || viewCamera == null)
        {
            return false;
        }

        Vector3 toTarget = targetEnemy.FocusPoint - viewCamera.transform.position;
        if (!IsUsableDirection(toTarget))
        {
            return false;
        }

        float distance = toTarget.magnitude;
        if (float.IsNaN(distance) || float.IsInfinity(distance) || distance < 0.01f || distance > maxLockDistance ||
            Vector3.Angle(viewCamera.transform.forward, toTarget) > releaseAngle)
        {
            return false;
        }

        int hitCount = Physics.RaycastNonAlloc(
            viewCamera.transform.position,
            toTarget.normalized,
            hitBuffer,
            distance + 0.15f,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore);

        Array.Sort(hitBuffer, 0, hitCount, HitDistanceComparer.Instance);
        for (int i = 0; i < hitCount; i++)
        {
            Collider hitCollider = hitBuffer[i].collider;
            if (hitCollider == null || IsPlayerCollider(hitCollider))
            {
                continue;
            }

            return hitCollider.GetComponentInParent<EnemyAgent>() == targetEnemy;
        }

        return false;
    }

    private bool IsValidTarget(EnemyAgent targetEnemy)
    {
        return targetEnemy != null && targetEnemy.Health != null && targetEnemy.Health.IsAlive;
    }

    private bool IsValidDarkTarget(DarkFayaAgent targetBoss)
    {
        return targetBoss != null && targetBoss.IsCombatActive && targetBoss.Health != null && targetBoss.Health.IsAlive;
    }

    private bool IsPlayerCollider(Collider candidate)
    {
        return player != null && candidate.GetComponentInParent<Player>() == player;
    }

    private void SetTarget(EnemyAgent targetEnemy)
    {
        if (lockedTarget == targetEnemy && lockedDarkTarget == null)
        {
            return;
        }

        lockedTarget = targetEnemy;
        lockedDarkTarget = null;
        UpdateCameraLockTarget();
    }

    private void SetDarkTarget(DarkFayaAgent targetBoss)
    {
        if (lockedDarkTarget == targetBoss && lockedTarget == null)
        {
            return;
        }

        lockedDarkTarget = targetBoss;
        lockedTarget = null;
        UpdateCameraLockTarget();
    }

    private void UpdateCameraLockTarget()
    {
        if (cameraRig == null)
        {
            cameraRig = FindObjectOfType<ThirdPersonCamera>();
        }
        if (cameraRig != null)
        {
            Transform targetTransform = lockedTarget != null
                ? lockedTarget.transform
                : (lockedDarkTarget != null ? lockedDarkTarget.transform : null);
            cameraRig.SetLockOnTarget(targetTransform);
        }
    }

    private void OnDisable()
    {
        SetTarget(null);
    }
}
