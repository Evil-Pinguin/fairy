using UnityEngine;
using UnityEngine.UI;
using UnityEngine.UIVertex;
using UnityEngine.UIElements;
using UnityEngine.UI;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RectTransform))]
public sealed class CelestialRingGraphic : MaskableGraphic
{
    [SerializeField, Range(0f, 1f)] private float progress = 1f;
    [SerializeField, Range(1f, 16f)] private float thickness = 4f;
    [SerializeField] private Color trackColor = new Color(0.48f, 0.57f, 0.76f, 0.24f);
    [SerializeField] private Color progressColor = new Color(0.72f, 0.66f, 0.96f, 1f);

    public float Progress
    {
        get { return progress; }
        set { progress = Mathf.Clamp01(value); SetVerticesDirty(); }
    }

    public float Thickness
    {
        get { return thickness; }
        set { thickness = Mathf.Max(1f, value); SetVerticesDirty(); }
    }

    public Color TrackColor
    {
        get { return trackColor; }
        set { trackColor = value; SetVerticesDirty(); }
    }

    public Color ProgressColor
    {
        get { return progressColor; }
        set { progressColor = value; SetVerticesDirty(); }
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect rect = GetPixelAdjustedRect();
        float radius = Mathf.Max(1f, Mathf.Min(rect.width, rect.height) * 0.5f - thickness * 0.5f);
        Vector2 center = rect.center;
        AddArc(vh, center, radius, thickness, -90f, 360f, trackColor, 64);
        if (progress > 0.001f)
            AddArc(vh, center, radius, thickness, -90f, 360f * progress, progressColor, Mathf.Max(2, Mathf.CeilToInt(64f * progress)));
    }

    private static void AddArc(VertexHelper vh, Vector2 center, float radius, float width, float startDegrees, float sweepDegrees, Color color, int segments)
    {
        float inner = Mathf.Max(0f, radius - width * 0.5f);
        float outer = radius + width * 0.5f;
        for (int i = 0; i <= segments; i++)
        {
            float angle = (startDegrees + sweepDegrees * i / segments) * Mathf.Deg2Rad;
            Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            UIVertex a = UIVertex.simpleVert;
            UIVertex b = UIVertex.simpleVert;
            a.color = color;
            b.color = color;
            a.position = center + direction * inner;
            b.position = center + direction * outer;
            vh.AddVert(a);
            vh.AddVert(b);
        }
        for (int i = 0; i < segments; i++)
        {
            int index = i * 2;
            vh.AddTriangle(index, index + 1, index + 2);
            vh.AddTriangle(index + 1, index + 3, index + 2);
        }
    }
}
