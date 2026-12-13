using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RectTransform))]
public sealed class CelestialGradientGraphic : MaskableGraphic
{
    [SerializeField] private Color topColor = new Color(0.18f, 0.25f, 0.43f, 0.42f);
    [SerializeField] private Color bottomColor = new Color(0.04f, 0.08f, 0.17f, 0.5f);

    public Color TopColor
    {
        get { return topColor; }
        set { topColor = value; SetVerticesDirty(); }
    }

    public Color BottomColor
    {
        get { return bottomColor; }
        set { bottomColor = value; SetVerticesDirty(); }
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect rect = GetPixelAdjustedRect();
        UIVertex vertex = UIVertex.simpleVert;

        vertex.position = new Vector3(rect.xMin, rect.yMin, 0f);
        vertex.color = bottomColor;
        vh.AddVert(vertex);

        vertex.position = new Vector3(rect.xMin, rect.yMax, 0f);
        vertex.color = topColor;
        vh.AddVert(vertex);

        vertex.position = new Vector3(rect.xMax, rect.yMax, 0f);
        vertex.color = topColor;
        vh.AddVert(vertex);

        vertex.position = new Vector3(rect.xMax, rect.yMin, 0f);
        vertex.color = bottomColor;
        vh.AddVert(vertex);

        vh.AddTriangle(0, 1, 2);
        vh.AddTriangle(0, 2, 3);
    }
}
