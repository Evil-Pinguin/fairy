using UnityEngine;

/// <summary>
/// Third-person climbing controller driven by Player.Update.
/// Uses marked colliders, a stamina pool, wall alignment, and a simple mantle at ledges.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterController))]
public sealed class ClimbingSystem : MonoBehaviour
{
    [Header("Detection")]
    [SerializeField, Min(0.3f)] private float detectionDistance = 1.35f;
    [SerializeField, Min(0.1f)] private float chestHeight = 1.05f;
    [SerializeField, Min(0.1f)] private float wallOffset = 0.48f;
    [SerializeField] private LayerMask surfaceMask = ~0;
    [SerializeField] private bool requireMarkedSurfaces = false;
    [SerializeField, Range(0.5f, 0.99f)] private float maxAutoClimbNormalY = 0.94f;

    [Header("Movement")]
    [SerializeField, Min(0.1f)] private float verticalSpeed = 3.2f;
    [SerializeField, Min(0.1f)] private float horizontalSpeed = 2.6f;
    [SerializeField, Min(0.1f)] private float rotationSpeed = 720f;
    [SerializeField, Min(0.1f)] private float wallSnapSpeed = 8f;
    [SerializeField, Min(0.1f)] private float mantleHeight = 1.15f;
    [SerializeField, Min(0.1f)] private float mantleForward = 0.85f;

    [Header("Stamina")]
    [SerializeField, Min(1f)] private float maxStamina = 160f;
    [SerializeField, Min(0.1f)] private float verticalDrain = 8.5f;
    [SerializeField, Min(0.1f)] private float horizontalDrain = 6.5f;
    [SerializeField, Min(0.1f)] private float recoveryRate = 24f;

    private CharacterController controller;
    private bool isClimbing;
    private Vector3 wallNormal;
    private float stamina;
    private float mantleStartedAt;
    private Vector3 mantleStart;
    private Vector3 mantleEnd;
    private bool isMantling;

    public bool IsClimbing => isClimbing || isMantling;
    public float Stamina => stamina;
    public float NormalizedStamina => maxStamina > 0f ? Mathf.Clamp01(stamina / maxStamina) : 0f;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        stamina = maxStamina;
    }

    public bool TryBeginClimb()
    {
        if (isClimbing || isMantling || controller == null || !controller.enabled || stamina <= 0.1f)
            return false;

        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < 0.01f) forward = transform.forward;
        Vector3 origin = transform.position + Vector3.up * chestHeight;
        RaycastHit hit;
        if (!Physics.Raycast(origin, forward, out hit, detectionDistance, surfaceMask, QueryTriggerInteraction.Ignore))
            return false;

        if (!IsAllowedSurface(hit.collider, hit.normal))
            return false;

        // Keep wall attachment horizontal; the slope component must not lift the player during snap.
        wallNormal = GetPlanarWallNormal(hit.normal);
        if (wallNormal.sqrMagnitude < 0.001f)
            return false;

        isClimbing = true;
        isMantling = false;
        stamina = Mathf.Clamp(stamina, 0f, maxStamina);
        AlignToWall();
        SnapToWall(hit.distance);
        return true;
    }

    public void Tick(Vector2 input)
    {
        if (!isClimbing && !isMantling)
        {
            stamina = Mathf.MoveTowards(stamina, maxStamina, recoveryRate * Time.deltaTime);
            return;
        }

        if (isMantling)
        {
            UpdateMantle();
            return;
        }

        if (Input.GetKeyDown(KeyCode.LeftControl) || Input.GetKeyDown(KeyCode.RightControl))
        {
            Drop();
            return;
        }

        if (Input.GetKeyDown(KeyCode.Space))
        {
            if (TryBeginMantle())
                return;

            JumpOffWall();
            return;
        }

        UpdateWallNormal();
        AlignToWall();

        Vector3 right = Vector3.Cross(Vector3.up, -wallNormal).normalized;
        Vector3 movement = Vector3.up * input.y * verticalSpeed + right * input.x * horizontalSpeed;
        float drain = Mathf.Abs(input.y) * verticalDrain + Mathf.Abs(input.x) * horizontalDrain;
        if (drain > 0.01f)
            stamina = Mathf.Max(0f, stamina - drain * Time.deltaTime);
        else
            stamina = Mathf.MoveTowards(stamina, maxStamina, recoveryRate * 0.12f * Time.deltaTime);

        if (stamina <= 0f)
        {
            Drop();
            return;
        }

        if (movement.sqrMagnitude > 0.0001f)
            controller.Move(movement * Time.deltaTime);

        KeepAtWall();
        if (!HasWallAhead())
        {
            if (input.y > 0.15f && TryBeginMantle())
                return;

            Drop();
        }
    }

    private void UpdateWallNormal()
    {
        Vector3 origin = transform.position + Vector3.up * chestHeight - wallNormal * 0.12f;
        RaycastHit hit;
        if (Physics.Raycast(origin, -wallNormal, out hit, detectionDistance, surfaceMask, QueryTriggerInteraction.Ignore))
        {
            if (IsAllowedSurface(hit.collider, hit.normal))
            {
                Vector3 planarNormal = GetPlanarWallNormal(hit.normal);
                if (planarNormal.sqrMagnitude > 0.001f)
                    wallNormal = planarNormal;
            }
        }
    }

    private static Vector3 GetPlanarWallNormal(Vector3 normal)
    {
        Vector3 planarNormal = Vector3.ProjectOnPlane(normal, Vector3.up);
        return planarNormal.sqrMagnitude > 0.001f ? planarNormal.normalized : Vector3.zero;
    }

    private bool IsAllowedSurface(Collider candidate, Vector3 normal)
    {
        if (candidate == null)
            return false;

        ClimbableSurface markedSurface = candidate.GetComponentInParent<ClimbableSurface>();
        if (markedSurface != null)
            return markedSurface.AllowClimbing;

        if (requireMarkedSurfaces)
            return false;

        // The prototype island does not mark every cliff and terrain collider.
        // Allow steep, upward-facing geometry by default so natural mountain meshes
        // can be climbed without adding a component to every individual collider.
        float normalY = Vector3.Dot(normal.normalized, Vector3.up);
        return normalY >= -0.1f && normalY <= maxAutoClimbNormalY;
    }

    private void AlignToWall()
    {
        Vector3 facing = -wallNormal;
        facing.y = 0f;
        if (facing.sqrMagnitude < 0.001f) return;
        Quaternion target = Quaternion.LookRotation(facing.normalized, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, target, rotationSpeed * Time.deltaTime);
    }

    private void SnapToWall(float hitDistance)
    {
        float correction = hitDistance - wallOffset;
        if (Mathf.Abs(correction) > 0.02f)
            controller.Move(-wallNormal * correction);
    }

    private void KeepAtWall()
    {
        Vector3 origin = transform.position + Vector3.up * chestHeight;
        RaycastHit hit;
        if (!Physics.Raycast(origin, -wallNormal, out hit, detectionDistance, surfaceMask, QueryTriggerInteraction.Ignore))
            return;

        if (!IsAllowedSurface(hit.collider, hit.normal)) return;
        float correction = hit.distance - wallOffset;
        if (Mathf.Abs(correction) > 0.025f)
            controller.Move(-wallNormal * Mathf.Clamp(correction, -wallSnapSpeed * Time.deltaTime, wallSnapSpeed * Time.deltaTime));
    }

    private bool HasWallAhead()
    {
        Vector3 origin = transform.position + Vector3.up * chestHeight;
        RaycastHit hit;
        if (!Physics.Raycast(origin, -wallNormal, out hit, detectionDistance, surfaceMask, QueryTriggerInteraction.Ignore))
            return false;
        return IsAllowedSurface(hit.collider, hit.normal);
    }

    private bool TryBeginMantle()
    {
        Vector3 forward = -wallNormal;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.001f) return false;
        forward.Normalize();

        Vector3 probeOrigin = transform.position + Vector3.up * (chestHeight + mantleHeight) + forward * mantleForward;
        RaycastHit topHit;
        if (!Physics.Raycast(probeOrigin, Vector3.down, out topHit, mantleHeight + 1.8f, surfaceMask, QueryTriggerInteraction.Ignore))
            return false;
        if (Vector3.Dot(topHit.normal, Vector3.up) < 0.55f ||
            topHit.point.y < transform.position.y + 0.55f)
            return false;

        mantleStart = transform.position;
        mantleEnd = topHit.point + Vector3.up * (controller.height * 0.5f + 0.08f) + forward * 0.35f;
        mantleStartedAt = Time.time;
        isClimbing = false;
        isMantling = true;
        return true;
    }

    private void UpdateMantle()
    {
        float t = Mathf.Clamp01((Time.time - mantleStartedAt) / 0.46f);
        Vector3 apex = new Vector3(mantleStart.x, mantleEnd.y + 0.16f, mantleStart.z);
        Vector3 desired;
        if (t < 0.58f)
        {
            float lift = Mathf.SmoothStep(0f, 1f, t / 0.58f);
            desired = Vector3.Lerp(mantleStart, apex, lift);
        }
        else
        {
            float forward = Mathf.SmoothStep(0f, 1f, (t - 0.58f) / 0.42f);
            desired = Vector3.Lerp(apex, mantleEnd, forward);
        }
        controller.Move(desired - transform.position);
        if (t >= 1f)
        {
            isMantling = false;
            stamina = Mathf.Max(0f, stamina - 5f);
        }
    }

    private void JumpOffWall()
    {
        Vector3 away = wallNormal * 3.2f + Vector3.up * 3.4f;
        isClimbing = false;
        isMantling = false;
        stamina = Mathf.Max(0f, stamina - 8f);
        controller.Move(away * 0.30f);
    }

    private void Drop()
    {
        isClimbing = false;
        isMantling = false;
    }

    private bool IsFacingClimbableSurface()
    {
        if (controller == null || !controller.enabled || isClimbing || isMantling || stamina <= 0.1f)
            return false;

        Vector3 origin = transform.position + Vector3.up * chestHeight;
        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        RaycastHit hit;
        if (!Physics.Raycast(origin, forward, out hit, detectionDistance, surfaceMask, QueryTriggerInteraction.Ignore))
            return false;

        return IsAllowedSurface(hit.collider, hit.normal);
    }

    private void OnGUI()
    {
        if (!IsClimbing)
        {
            if (IsFacingClimbableSurface())
                GUI.Label(new Rect(Screen.width * 0.5f - 80f, Screen.height - 118f, 160f, 24f), "SPACE  CLIMB");
            return;
        }

        const float width = 220f;
        const float height = 16f;
        float x = (Screen.width - width) * 0.5f;
        float y = Screen.height - 92f;
        GUI.Box(new Rect(x, y, width, height), GUIContent.none);
        GUI.color = stamina > 25f ? new Color(0.88f, 0.75f, 0.34f) : new Color(0.85f, 0.28f, 0.22f);
        GUI.Box(new Rect(x + 2f, y + 2f, (width - 4f) * NormalizedStamina, height - 4f), GUIContent.none);
        GUI.color = Color.white;
        GUI.Label(new Rect(x, y - 22f, width, 20f), "CLIMBING  " + Mathf.CeilToInt(stamina) + " / " + Mathf.CeilToInt(maxStamina));
        GUI.Label(new Rect(x - 75f, y + 23f, width + 150f, 22f), "WASD  MOVE     SPACE  MANTLE / JUMP     CTRL  DROP");
    }
}
