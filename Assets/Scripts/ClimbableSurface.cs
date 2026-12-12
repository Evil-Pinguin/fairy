using UnityEngine;

/// <summary>
/// Marks a collider as a surface the player is allowed to climb.
/// Add this component to cliffs, walls, trees, or architectural props.
/// </summary>
[DisallowMultipleComponent]
public sealed class ClimbableSurface : MonoBehaviour
{
    [SerializeField] private bool allowClimbing = true;
    public bool AllowClimbing => allowClimbing;
}
