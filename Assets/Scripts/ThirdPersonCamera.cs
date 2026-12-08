using UnityEngine;

/// <summary>
/// Smooth orbit camera. Hold the right mouse button to look around and use the wheel to zoom.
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

    private float yaw;
    private float pitch;
    private bool cinematicOrbit;
    private bool scriptedShotActive;
    private Vector3 scriptedShotPosition;
    private Vector3 scriptedLookAt;
    private Vector3 positionVelocity;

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

    private void LateUpdate()
    {
        if (scriptedShotActive)
        {
            transform.position = Vector3.SmoothDamp(
                transform.position,
                scriptedShotPosition,
                ref positionVelocity,
                followSmoothTime);

            Vector3 scriptedLookDirection = scriptedLookAt - transform.position;
            if (scriptedLookDirection.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.LookRotation(scriptedLookDirection, Vector3.up);
            }
            return;
        }

        if (target == null)
        {
            return;
        }

        if (!cinematicOrbit)
        {
            if (Input.GetMouseButton(1))
            {
                yaw += Input.GetAxis("Mouse X") * rotationSensitivity;
                pitch -= Input.GetAxis("Mouse Y") * rotationSensitivity;
                pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
            }

            distance = Mathf.Clamp(
                distance - Input.GetAxis("Mouse ScrollWheel") * zoomSensitivity,
                minDistance,
                maxDistance);
        }

        Vector3 focusPoint = target.position + pivotOffset;
        Quaternion orbitRotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 desiredPosition = focusPoint + orbitRotation * new Vector3(0f, 0f, -distance);

        transform.position = Vector3.SmoothDamp(
            transform.position,
            desiredPosition,
            ref positionVelocity,
            followSmoothTime);

        Vector3 lookDirection = focusPoint - transform.position;
        if (lookDirection.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.LookRotation(lookDirection, Vector3.up);
        }
    }
}
