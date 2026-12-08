using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Acquires Miss Galaxy near the centre of the view, keeps a soft lock while she remains visible,
/// and provides a small spell-aim correction toward her focus point.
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

    [SerializeField, Min(1f)] private float maxLockDistance = 45f;
    [SerializeField, Min(0.01f)] private float acquireSphereRadius = 0.3f;
    [SerializeField, Range(5f, 60f)] private float releaseAngle = 34f;
    [SerializeField, Range(5f, 60f)] private float aimAssistAngle = 42f;
    [SerializeField, Range(0f, 1f)] private float aimAssistStrength = 0.90f;

    private readonly RaycastHit[] hitBuffer = new RaycastHit[32];

    private Player player;
    private Camera viewCamera;
    private BattleDirector battleDirector;
    private ThirdPersonCamera cameraRig;
    private EnemyAgent lockedTarget;

    public EnemyAgent CurrentTarget
    {
        get
        {
            return IsValidTarget(lockedTarget) ? lockedTarget : null;
        }
    }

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

        EnemyAgent targetEnemy = CurrentTarget;
        if (targetEnemy == null)
        {
            return direction;
        }

        Vector3 toTarget = targetEnemy.FocusPoint - origin;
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

    private bool IsPlayerCollider(Collider candidate)
    {
        return player != null && candidate.GetComponentInParent<Player>() == player;
    }

    private void SetTarget(EnemyAgent targetEnemy)
    {
        if (lockedTarget == targetEnemy)
        {
            return;
        }

        lockedTarget = targetEnemy;
        if (cameraRig == null)
        {
            cameraRig = FindObjectOfType<ThirdPersonCamera>();
        }
        if (cameraRig != null)
        {
            cameraRig.SetLockOnTarget(lockedTarget != null ? lockedTarget.transform : null);
        }
    }

    private void OnDisable()
    {
        SetTarget(null);
    }
}
