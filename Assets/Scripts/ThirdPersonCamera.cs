using UnityEngine;

/// <summary>
/// Smooth orbit camera. Hold the right mouse button to look around and use the wheel to zoom.
/// During a soft lock it subtly frames both combatants; hits can add a brief unscaled shake.
/// </summary>
public sealed class ThirdPersonCamera : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private Vector3 pivotOffset = new Vector3(0f, 0.95f, 0f);
    [SerializeField] private float distance = 8f;
    [SerializeField] private float minDistance = 3.5f;
    [SerializeField] private float maxDistance = 13f;
    [SerializeField] private float initialYaw = 0f;
    [SerializeField] private float initialPitch = 17f;
    [SerializeField] private float rotationSensitivity = 3.2f;
    [SerializeField] private float zoomSensitivity = 4f;
    [SerializeField] private float minPitch = -8f;
    [SerializeField] private float maxPitch = 58f;
    [SerializeField] private float followSmoothTime = 0.14f;
    [Header("Automatic Camera Recenter")]
    [SerializeField] private bool automaticRecenter = true;
    [SerializeField] private float recenterDelayAfterMouse = 1.15f;
    [SerializeField] private float recenterDelayAfterMovement = 0.22f;
    [SerializeField] private float recenterSmoothTime = 0.42f;
    [SerializeField] private float recenterMaxSpeed = 240f;
    [SerializeField] private float movementDetectionThreshold = 0.012f;

    private float yaw;
    private float pitch;
    private bool cinematicOrbit;
    private bool scriptedShotActive;
    private Vector3 scriptedShotPosition;
    private Vector3 scriptedLookAt;
    private Vector3 positionVelocity;
    private Vector3 previousTargetPosition;
    private bool hasPreviousTargetPosition;
    private float lastManualLookTime = -100f;
    private float lastMovementTime = -100f;
    private float lastMovementYaw;
    private float yawRecenterVelocity;
    private Transform lockOnTarget;
    private float shakeRemaining;
    private float shakeDuration;
    private float shakeMagnitude;
    private float shakeSeed;
    private float impactZoomAmount;
    private float impactZoomRemaining;
    private float impactZoomDuration;

    public float Yaw => yaw;
    public float Pitch => pitch;
    public float Distance => distance;

    private void Awake()
    {
        if (target == null)
        {
            Player player = FindObjectOfType<Player>();
            if (player != null)
            {
                target = player.transform;
            }
        }

        yaw = initialYaw;
        pitch = initialPitch;
        if (target != null)
        {
            previousTargetPosition = target.position;
            hasPreviousTargetPosition = true;
        }
    }

    public void BeginCinematicOrbit()
    {
        cinematicOrbit = true;
    }

    public void BeginCutscene()
    {
        cinematicOrbit = true;
        scriptedShotActive = true;
        scriptedShotPosition = transform.position;
        scriptedLookAt = transform.position + transform.forward * 5f;
        positionVelocity = Vector3.zero;
    }

    public void SetCutsceneShot(Vector3 cameraPosition, Vector3 lookAt)
    {
        scriptedShotPosition = cameraPosition;
        scriptedLookAt = lookAt;
        scriptedShotActive = true;
    }

    public void EndCutscene()
    {
        scriptedShotActive = false;
        cinematicOrbit = false;
        positionVelocity = Vector3.zero;
    }

    public void SetCinematicOrbit(float targetYaw, float targetPitch, float targetDistance)
    {
        cinematicOrbit = true;
        yaw = targetYaw;
        pitch = Mathf.Clamp(targetPitch, minPitch, maxPitch);
        distance = Mathf.Clamp(targetDistance, minDistance, maxDistance);
    }

    public void EndCinematicOrbit(float restoredYaw, float restoredPitch, float restoredDistance)
    {
        yaw = restoredYaw;
        pitch = Mathf.Clamp(restoredPitch, minPitch, maxPitch);
        distance = Mathf.Clamp(restoredDistance, minDistance, maxDistance);
        cinematicOrbit = false;
    }

    public void SetLockOnTarget(Transform combatTarget)
    {
        lockOnTarget = combatTarget;
    }

    public void AddCameraShake(float magnitude, float duration)
    {
        if (magnitude <= 0f || duration <= 0f)
        {
            return;
        }

        shakeRemaining = Mathf.Max(shakeRemaining, duration);
        shakeDuration = Mathf.Max(shakeDuration, duration);
        shakeMagnitude = Mathf.Max(shakeMagnitude, magnitude);
        shakeSeed = Random.Range(0f, 1000f);
    }

    public void AddImpactZoom(float amount, float duration)
    {
        if (amount <= 0f || duration <= 0f) return;
        impactZoomAmount = Mathf.Max(impactZoomAmount, amount);
        impactZoomRemaining = Mathf.Max(impactZoomRemaining, duration);
        impactZoomDuration = Mathf.Max(impactZoomDuration, duration);
    }

    private void LateUpdate()
    {
        if (impactZoomRemaining > 0f)
        {
            impactZoomRemaining = Mathf.Max(0f, impactZoomRemaining - Time.unscaledDeltaTime);
            if (impactZoomRemaining <= 0f)
            {
                impactZoomAmount = 0f;
                impactZoomDuration = 0f;
            }
        }
        if (scriptedShotActive)
        {
            transform.position = Vector3.SmoothDamp(
                transform.position,
                scriptedShotPosition,
                ref positionVelocity,
                followSmoothTime);
            ApplyCameraShake();

            Vector3 scriptedLookDirection = scriptedLookAt - transform.position;
            Vector3 normalizedScriptedDirection;
            if (TryNormalizeDirection(scriptedLookDirection, out normalizedScriptedDirection))
            {
                transform.rotation = Quaternion.LookRotation(normalizedScriptedDirection, Vector3.up);
            }
            return;
        }

        if (target == null)
        {
            ApplyCameraShake();
            return;
        }

        if (!cinematicOrbit)
        {
            if (Input.GetMouseButton(1))
            {
                yaw += Input.GetAxis("Mouse X") * rotationSensitivity;
                pitch -= Input.GetAxis("Mouse Y") * rotationSensitivity;
                pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
                lastManualLookTime = Time.unscaledTime;
            }

            TrackTargetMovement();
            float timeSinceMovement = Time.unscaledTime - lastMovementTime;
            if (automaticRecenter && !Input.GetMouseButton(1) && lockOnTarget == null &&
                Time.unscaledTime - lastManualLookTime >= recenterDelayAfterMouse &&
                timeSinceMovement >= recenterDelayAfterMovement && timeSinceMovement <= 3.5f)
            {
                // Recenter only after directional movement settles. Following a moving target's rotation
                // while strafing can create a camera/player feedback loop, so use the last travel heading.
                float desiredYaw = lastMovementYaw;
                yaw = Mathf.SmoothDampAngle(
                    yaw,
                    desiredYaw,
                    ref yawRecenterVelocity,
                    Mathf.Max(0.05f, recenterSmoothTime),
                    Mathf.Max(30f, recenterMaxSpeed),
                    Time.unscaledDeltaTime);
            }

            distance = Mathf.Clamp(
                distance - Input.GetAxis("Mouse ScrollWheel") * zoomSensitivity,
                minDistance,
                maxDistance);
        }

        Vector3 playerFocusPoint = target.position + pivotOffset;
        Vector3 focusPoint = playerFocusPoint;
        float zoomProgress = impactZoomDuration > 0f
            ? Mathf.Clamp01(impactZoomRemaining / impactZoomDuration)
            : 0f;
        float cameraDistance = Mathf.Max(minDistance, distance - impactZoomAmount * zoomProgress);
        if (lockOnTarget != null)
        {
            EnemyAgent enemyAgent = lockOnTarget.GetComponent<EnemyAgent>();
            DarkFayaAgent darkFayaAgent = lockOnTarget.GetComponent<DarkFayaAgent>();
            Vector3 targetFocusPoint = enemyAgent != null
                ? enemyAgent.FocusPoint
                : (darkFayaAgent != null
                    ? darkFayaAgent.FocusPoint
                    : lockOnTarget.position + Vector3.up * 1.2f);
            float separation = Vector3.Distance(playerFocusPoint, targetFocusPoint);

            // Bias the pivot toward the enemy without losing the player from the frame.
            focusPoint = Vector3.Lerp(playerFocusPoint, targetFocusPoint, 0.34f);
            float framingDistance = Mathf.Clamp(minDistance + 1.4f + separation * 0.62f, minDistance, maxDistance);
            cameraDistance = Mathf.Max(minDistance, Mathf.Max(distance, framingDistance) - impactZoomAmount * zoomProgress);
        }

        Quaternion orbitRotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 desiredPosition = focusPoint + orbitRotation * new Vector3(0f, 0f, -cameraDistance);

        transform.position = Vector3.SmoothDamp(
            transform.position,
            desiredPosition,
            ref positionVelocity,
            followSmoothTime);
        ApplyCameraShake();

        Vector3 lookDirection = focusPoint - transform.position;
        Vector3 normalizedLookDirection;
        if (TryNormalizeDirection(lookDirection, out normalizedLookDirection))
        {
            transform.rotation = Quaternion.LookRotation(normalizedLookDirection, Vector3.up);
        }
    }

    private void TrackTargetMovement()
    {
        if (target == null) return;
        Vector3 currentPosition = target.position;
        if (!hasPreviousTargetPosition)
        {
            previousTargetPosition = currentPosition;
            hasPreviousTargetPosition = true;
            return;
        }

        Vector3 planarDelta = Vector3.ProjectOnPlane(currentPosition - previousTargetPosition, Vector3.up);
        if (planarDelta.sqrMagnitude >= movementDetectionThreshold * movementDetectionThreshold)
        {
            lastMovementTime = Time.unscaledTime;
            lastMovementYaw = Mathf.Atan2(planarDelta.x, planarDelta.z) * Mathf.Rad2Deg;
        }

        previousTargetPosition = currentPosition;
    }

    private static bool TryNormalizeDirection(Vector3 direction, out Vector3 normalizedDirection)
    {
        float magnitudeSquared = direction.sqrMagnitude;
        if (magnitudeSquared <= 0.000001f || float.IsNaN(magnitudeSquared) || float.IsInfinity(magnitudeSquared))
        {
            normalizedDirection = Vector3.zero;
            return false;
        }

        normalizedDirection = direction / Mathf.Sqrt(magnitudeSquared);
        return true;
    }

    private void ApplyCameraShake()
    {
        if (shakeRemaining <= 0f)
        {
            return;
        }

        float normalizedRemaining = Mathf.Clamp01(shakeRemaining / Mathf.Max(0.01f, shakeDuration));
        float sampleTime = Time.unscaledTime * 31f;
        float x = (Mathf.PerlinNoise(shakeSeed, sampleTime) - 0.5f) * 2f;
        float y = (Mathf.PerlinNoise(shakeSeed + 19.7f, sampleTime + 5.3f) - 0.5f) * 2f;
        transform.position += (transform.right * x + transform.up * y) * (shakeMagnitude * normalizedRemaining);

        shakeRemaining = Mathf.Max(0f, shakeRemaining - Time.unscaledDeltaTime);
        if (shakeRemaining <= 0f)
        {
            shakeDuration = 0f;
            shakeMagnitude = 0f;
        }
    }
}
