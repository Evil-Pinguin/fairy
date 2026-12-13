using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Adds a compact, reusable climbing test course beside the player in SampleScene.
/// The course contains a vertical wall and a steep rock ramp, both marked climbable.
/// </summary>
[InitializeOnLoad]
public static class ClimbingTestCourseBaker
{
    private const string TargetScene = "Assets/Scenes/SampleScene.unity";
    private const string RootName = "FAYA Climbing Test Course";

    static ClimbingTestCourseBaker()
    {
        EditorSceneManager.sceneOpened += OnSceneOpened;
        EditorApplication.delayCall += TryBake;
    }

    [MenuItem("FAYA/Build Climbing Test Course")]
    private static void BuildFromMenu()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("Stop Play Mode before building the climbing test course.");
            return;
        }
        if (SceneManager.GetActiveScene().path != TargetScene)
        {
            Debug.LogWarning("Open " + TargetScene + " before building the climbing test course.");
            return;
        }
        if (GameObject.Find(RootName) != null)
        {
            Debug.Log("The FAYA climbing test course already exists.");
            return;
        }
        Build();
    }

    private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
    {
        if (scene.path == TargetScene)
            EditorApplication.delayCall += TryBake;
    }

    private static void TryBake()
    {
        if (EditorApplication.isPlaying || EditorApplication.isCompiling ||
            SceneManager.GetActiveScene().path != TargetScene || GameObject.Find(RootName) != null)
            return;

        if (GameObject.Find("Fairy Core Player") == null)
            return;

        Build();
    }

    private static void Build()
    {
        GameObject player = GameObject.Find("Fairy Core Player");
        if (player == null) return;

        Transform root = new GameObject(RootName).transform;
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Build FAYA Climbing Test Course");

        Vector3 forward = Vector3.ProjectOnPlane(player.transform.forward, Vector3.up).normalized;
        if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
        Vector3 origin = player.transform.position + forward * 9f;

        Material rock = CreateMaterial("FAYA Test Rock", new Color(0.34f, 0.37f, 0.36f));
        Material wall = CreateMaterial("FAYA Test Wall", new Color(0.48f, 0.46f, 0.42f));
        Material trim = CreateMaterial("FAYA Test Course Trim", new Color(0.25f, 0.29f, 0.28f));

        BuildWall(root, origin - right * 6f, forward, right, wall, trim);
        BuildMountain(root, origin + right * 6f, forward, right, rock, trim);

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log("FAYA climbing test course created: wall on the left, steep rock ramp on the right. Save SampleScene (Ctrl+S).");
    }

    private static void BuildWall(Transform root, Vector3 center, Vector3 forward, Vector3 right, Material wall, Material trim)
    {
        GameObject platform = GameObject.CreatePrimitive(PrimitiveType.Cube);
        platform.name = "Climbing Test - Wall Platform";
        platform.transform.SetParent(root, true);
        platform.transform.position = center + Vector3.down * 0.22f;
        platform.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
        platform.transform.localScale = new Vector3(8.5f, 0.45f, 4f);
        platform.GetComponent<Renderer>().sharedMaterial = trim;

        GameObject face = GameObject.CreatePrimitive(PrimitiveType.Cube);
        face.name = "Climbing Test - Vertical Wall";
        face.transform.SetParent(root, true);
        face.transform.position = center + Vector3.up * 2.65f;
        face.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
        face.transform.localScale = new Vector3(6.5f, 5.3f, 0.7f);
        face.GetComponent<Renderer>().sharedMaterial = wall;
        face.AddComponent<ClimbableSurface>();

        GameObject cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cap.name = "Climbing Test - Wall Top";
        cap.transform.SetParent(root, true);
        cap.transform.position = center + Vector3.up * 5.35f + forward * 0.12f;
        cap.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
        cap.transform.localScale = new Vector3(6.8f, 0.18f, 1.2f);
        cap.GetComponent<Renderer>().sharedMaterial = trim;
    }

    private static void BuildMountain(Transform root, Vector3 center, Vector3 forward, Vector3 right, Material rock, Material trim)
    {
        GameObject basePlatform = GameObject.CreatePrimitive(PrimitiveType.Cube);
        basePlatform.name = "Climbing Test - Mountain Base";
        basePlatform.transform.SetParent(root, true);
        basePlatform.transform.position = center + Vector3.down * 0.25f;
        basePlatform.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
        basePlatform.transform.localScale = new Vector3(9.5f, 0.5f, 7.5f);
        basePlatform.GetComponent<Renderer>().sharedMaterial = trim;

        Mesh mesh = new Mesh { name = "FAYA Climbing Mountain Mesh" };
        Vector3[] vertices =
        {
            new Vector3(-4.3f, 0f, -2.7f),
            new Vector3( 4.3f, 0f, -2.7f),
            new Vector3(-4.3f, 7.2f, 2.7f),
            new Vector3( 4.3f, 7.2f, 2.7f),
            new Vector3(-4.3f, 0f, 2.7f),
            new Vector3( 4.3f, 0f, 2.7f)
        };
        int[] triangles =
        {
            0, 2, 3, 0, 3, 1,
            0, 4, 2, 1, 3, 5,
            4, 5, 3, 4, 3, 2,
            0, 1, 5, 0, 5, 4
        };
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        GameObject mountain = new GameObject("Climbing Test - Steep Mountain");
        mountain.transform.SetParent(root, true);
        mountain.transform.position = center;
        mountain.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
        MeshFilter filter = mountain.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;
        MeshRenderer renderer = mountain.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = rock;
        MeshCollider collider = mountain.AddComponent<MeshCollider>();
        collider.sharedMesh = mesh;
        mountain.AddComponent<ClimbableSurface>();

        GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
        marker.name = "Climbing Test - Mountain Summit Marker";
        marker.transform.SetParent(root, true);
        marker.transform.position = center + Vector3.up * 7.3f + forward * 2.7f;
        marker.transform.localScale = new Vector3(8.6f, 0.2f, 1.2f);
        marker.GetComponent<Renderer>().sharedMaterial = trim;
    }

    private static Material CreateMaterial(string name, Color color)
    {
        Shader shader = Shader.Find("Standard");
        Material material = new Material(shader) { name = name, color = color };
        return material;
    }
}
