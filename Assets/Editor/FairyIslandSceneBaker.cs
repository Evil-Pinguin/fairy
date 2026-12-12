using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Bakes the first FAYA island into SampleScene as ordinary saved scene objects.
/// This is an editor-only authoring tool: it never runs in Play Mode or in a build.
/// </summary>
[InitializeOnLoad]
public static class FairyIslandSceneBaker
{
    private const string TargetScene = "Assets/Scenes/SampleScene.unity";
    private const string RootName = "FAYA Island Map - Static Environment";
    private const string MaterialFolder = "Assets/Materials/FAYA Island";

    static FairyIslandSceneBaker()
    {
        EditorSceneManager.sceneOpened += OnSceneOpened;
        EditorApplication.delayCall += TryBakeActiveScene;
    }

    [MenuItem("FAYA/Build Static Island In Open Scene")]
    private static void BuildFromMenu()
    {
        if (EditorApplication.isPlaying)
        {
            Debug.LogWarning("Stop Play Mode before baking the FAYA island.");
            return;
        }

        if (SceneManager.GetActiveScene().path != TargetScene)
        {
            Debug.LogWarning("Open " + TargetScene + " before building the FAYA island.");
            return;
        }

        if (GameObject.Find(RootName) != null)
        {
            Debug.Log("FAYA static island already exists. No duplicate objects were created.");
            return;
        }

        BuildIsland();
    }

    private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
    {
        if (scene.path == TargetScene)
        {
            EditorApplication.delayCall += TryBakeActiveScene;
        }
    }

    private static void TryBakeActiveScene()
    {
        if (EditorApplication.isPlaying || EditorApplication.isCompiling)
        {
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != TargetScene || GameObject.Find(RootName) != null)
        {
            return;
        }

        if (GameObject.Find("Enchanted Meadow") == null)
        {
            return;
        }

        BuildIsland();
    }

    private static void BuildIsland()
    {
        EnsureFolder("Assets/Materials");
        EnsureFolder(MaterialFolder);

        Material grassStone = MakeMaterial("Island Stone", new Color(0.19f, 0.27f, 0.28f), 0.12f, 0.32f, Color.black);
        Material moss = MakeMaterial("Moss", new Color(0.20f, 0.36f, 0.27f), 0.02f, 0.24f, Color.black);
        Material paleStone = MakeMaterial("Ancient Pale Stone", new Color(0.48f, 0.56f, 0.54f), 0.18f, 0.42f, Color.black);
        Material trunk = MakeMaterial("Tree Bark", new Color(0.22f, 0.15f, 0.12f), 0.02f, 0.22f, Color.black);
        Material leaf = MakeMaterial("Enchanted Foliage", new Color(0.13f, 0.34f, 0.27f), 0.02f, 0.28f, new Color(0.015f, 0.10f, 0.055f));
        Material teal = MakeMaterial("Teal Crystal", new Color(0.24f, 0.82f, 0.78f), 0.18f, 0.68f, new Color(0.08f, 0.72f, 0.65f));
        Material violet = MakeMaterial("Violet Crystal", new Color(0.58f, 0.34f, 0.82f), 0.16f, 0.7f, new Color(0.35f, 0.08f, 0.65f));
        Material path = MakeMaterial("Ancient Path", new Color(0.34f, 0.40f, 0.39f), 0.08f, 0.35f, Color.black);

        GameObject rootObject = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(rootObject, "Build FAYA Static Island");
        Transform root = rootObject.transform;

        BuildCliffRing(root, grassStone);
        BuildForest(root, trunk, leaf, moss);
        BuildRuins(root, paleStone, moss);
        BuildCrystalShrine(root, paleStone, teal, violet);
        BuildCrystalOutcrops(root, grassStone, teal, violet);
        BuildPath(root, path, moss);

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log("FAYA island baked into SampleScene. Save the scene (Ctrl+S) to keep the static environment.");
    }

    private static void BuildCliffRing(Transform root, Material rock)
    {
        const int count = 32;
        const float radius = 52.0f;
        for (int i = 0; i < count; i++)
        {
            float angle = i * Mathf.PI * 2f / count;
            float wave = Mathf.Sin(i * 2.31f);
            float dx = Mathf.Cos(angle);
            float dz = Mathf.Sin(angle);
            float edgeScale = radius / Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz));
            Vector3 p = new Vector3(dx * edgeScale, -1.25f + wave * 0.45f, dz * edgeScale);
            Vector3 size = new Vector3(10.5f + Mathf.Sin(i * 1.7f) * 1.2f, 7.5f + Mathf.Cos(i * 1.13f) * 1.8f, 8.0f + Mathf.Sin(i * 0.91f) * 1.1f);
            GameObject boulder = Create(root, PrimitiveType.Sphere, "Island Edge - Boulder " + (i + 1), p, size, Quaternion.Euler(i * 7f, i * 31f, wave * 12f), rock, true);
            GameObjectUtility.SetStaticEditorFlags(boulder, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        }
    }

    private static void BuildForest(Transform root, Material bark, Material leaves, Material moss)
    {
        Vector2[] sites =
        {
            new Vector2(-34f, -31f), new Vector2(-25f, -35f), new Vector2(-39f, -20f),
            new Vector2(-29f, -20f), new Vector2(-19f, -31f), new Vector2(-35f, -35f),
            new Vector2(-16f, -39f), new Vector2(-32f, -10f), new Vector2(-43f, -28f),
            new Vector2(-22f, -13f), new Vector2(-11f, -27f)
        };

        for (int i = 0; i < sites.Length; i++)
        {
            float x = sites[i].x;
            float z = sites[i].y;
            float height = 4.2f + (i % 4) * 0.55f;
            Create(root, PrimitiveType.Cylinder, "Forest Tree - Trunk " + (i + 1),
                new Vector3(x, height * 0.5f, z), new Vector3(0.62f, height * 0.5f, 0.62f),
                Quaternion.Euler(0f, i * 37f, (i % 3 - 1) * 3f), bark, true);
            Create(root, PrimitiveType.Sphere, "Forest Tree - Canopy " + (i + 1),
                new Vector3(x, height + 1.15f, z), new Vector3(3.0f, 3.1f, 3.0f),
                Quaternion.Euler(0f, i * 29f, 0f), leaves, false);
            if (i % 2 == 0)
            {
                Create(root, PrimitiveType.Sphere, "Mossy Forest Rock " + i,
                    new Vector3(x + 2.1f, 0.55f, z - 1.4f), new Vector3(2.0f, 1.1f, 1.5f),
                    Quaternion.Euler(8f, i * 19f, 12f), moss, true);
            }
        }
    }

    private static void BuildRuins(Transform root, Material stone, Material moss)
    {
        Vector3 center = new Vector3(27f, 0f, -22f);
        float[] x = { -5f, 5f };
        float[] z = { -4f, 4f };
        int index = 0;
        for (int xi = 0; xi < 2; xi++)
        {
            for (int zi = 0; zi < 2; zi++)
            {
                index++;
                Create(root, PrimitiveType.Cube, "Ruins - Pillar " + index,
                    center + new Vector3(x[xi], 2.4f, z[zi]),
                    new Vector3(1.35f, 4.8f, 1.35f),
                    Quaternion.Euler(0f, (xi + zi) * 7f, 0f), stone, true);
                Create(root, PrimitiveType.Cube, "Ruins - Broken Capital " + index,
                    center + new Vector3(x[xi], 5.0f, z[zi]),
                    new Vector3(2.0f, 0.55f, 2.0f),
                    Quaternion.Euler(0f, (xi - zi) * 9f, 0f), moss, true);
            }
        }

        Create(root, PrimitiveType.Cube, "Ruins - Fallen Lintel",
            center + new Vector3(0f, 5.2f, -4f), new Vector3(11.5f, 0.8f, 1.4f),
            Quaternion.Euler(0f, 4f, 7f), stone, true);
        Create(root, PrimitiveType.Cube, "Ruins - Broken Floor",
            center + new Vector3(0f, 0.12f, 0f), new Vector3(13f, 0.24f, 11f),
            Quaternion.identity, moss, true);
    }

    private static void BuildCrystalShrine(Transform root, Material stone, Material teal, Material violet)
    {
        Vector3 center = new Vector3(0f, 0f, -23f);
        Create(root, PrimitiveType.Cylinder, "Shrine - Circular Foundation",
            center + new Vector3(0f, 0.18f, 0f), new Vector3(6.5f, 0.35f, 6.5f),
            Quaternion.identity, stone, true);
        Create(root, PrimitiveType.Cylinder, "Shrine - Upper Ring",
            center + new Vector3(0f, 0.48f, 0f), new Vector3(4.4f, 0.16f, 4.4f),
            Quaternion.identity, teal, false);
        Create(root, PrimitiveType.Cube, "Shrine - Heart Crystal",
            center + new Vector3(0f, 2.4f, 0f), new Vector3(1.5f, 4.0f, 1.5f),
            Quaternion.Euler(0f, 45f, 0f), teal, false);
        Create(root, PrimitiveType.Cube, "Shrine - Crystal Shard Left",
            center + new Vector3(-2.0f, 1.35f, 0.2f), new Vector3(0.75f, 2.5f, 0.75f),
            Quaternion.Euler(0f, 18f, -12f), violet, false);
        Create(root, PrimitiveType.Cube, "Shrine - Crystal Shard Right",
            center + new Vector3(2.0f, 1.5f, -0.2f), new Vector3(0.8f, 2.8f, 0.8f),
            Quaternion.Euler(0f, -22f, 13f), teal, false);
        Create(root, PrimitiveType.Cube, "Shrine - Rear Shard",
            center + new Vector3(0f, 1.15f, 2.1f), new Vector3(0.7f, 2.1f, 0.7f),
            Quaternion.Euler(0f, 32f, 8f), violet, false);

        GameObject glow = new GameObject("Shrine - Teal Light");
        glow.transform.SetParent(root, false);
        glow.transform.position = center + Vector3.up * 3.0f;
        Light light = glow.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(0.30f, 0.92f, 0.86f);
        light.intensity = 2.0f;
        light.range = 12f;
        light.shadows = LightShadows.None;
    }

    private static void BuildCrystalOutcrops(Transform root, Material rock, Material teal, Material violet)
    {
        Vector3[] points =
        {
            new Vector3(-42f, 0f, 4f), new Vector3(42f, 0f, 3f),
            new Vector3(37f, 0f, -37f), new Vector3(-43f, 0f, -5f),
            new Vector3(10f, 0f, 42f)
        };

        for (int i = 0; i < points.Length; i++)
        {
            Vector3 p = points[i];
            Create(root, PrimitiveType.Sphere, "Crystal Outcrop - Base " + (i + 1),
                p + Vector3.up * 0.5f, new Vector3(3.0f, 1.0f, 2.6f),
                Quaternion.Euler(0f, i * 43f, 0f), rock, true);
            Material crystal = i % 2 == 0 ? teal : violet;
            Create(root, PrimitiveType.Cube, "Crystal Outcrop - Tall Shard " + (i + 1),
                p + Vector3.up * 1.9f, new Vector3(0.9f, 3.8f, 0.9f),
                Quaternion.Euler(0f, i * 21f, 9f), crystal, false);
            Create(root, PrimitiveType.Cube, "Crystal Outcrop - Small Shard " + (i + 1),
                p + new Vector3(1.25f, 1.25f, 0.4f), new Vector3(0.55f, 2.5f, 0.55f),
                Quaternion.Euler(0f, 35f + i * 19f, -12f), crystal, false);
        }
    }

    private static void BuildPath(Transform root, Material stone, Material moss)
    {
        for (int i = 0; i < 8; i++)
        {
            float z = -3.5f - i * 2.15f;
            float x = Mathf.Sin(i * 0.62f) * 0.8f;
            Create(root, PrimitiveType.Cube, "Shrine Path - Stone " + (i + 1),
                new Vector3(x, 0.08f, z), new Vector3(3.1f, 0.16f, 1.75f),
                Quaternion.Euler(0f, Mathf.Sin(i) * 7f, 0f), i % 3 == 0 ? moss : stone, true);
        }
    }

    private static GameObject Create(Transform parent, PrimitiveType type, string objectName,
        Vector3 position, Vector3 scale, Quaternion rotation, Material material, bool keepCollider)
    {
        GameObject instance = GameObject.CreatePrimitive(type);
        instance.name = objectName;
        instance.transform.SetParent(parent, true);
        instance.transform.position = position;
        instance.transform.rotation = rotation;
        instance.transform.localScale = scale;

        Renderer renderer = instance.GetComponent<Renderer>();
        if (renderer != null)
        {
            renderer.sharedMaterial = material;
        }

        Collider collider = instance.GetComponent<Collider>();
        if (!keepCollider && collider != null)
        {
            Object.DestroyImmediate(collider);
        }

        GameObjectUtility.SetStaticEditorFlags(instance, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
        return instance;
    }

    private static Material MakeMaterial(string materialName, Color color, float metallic, float smoothness, Color emission)
    {
        string path = MaterialFolder + "/" + materialName.Replace(" ", "") + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null)
        {
            return material;
        }

        Shader shader = Shader.Find("Standard");
        material = new Material(shader);
        material.name = materialName;
        material.color = color;
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Glossiness", smoothness);
        if (emission.maxColorComponent > 0.001f)
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", emission);
        }

        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
        {
            return;
        }

        string parent = System.IO.Path.GetDirectoryName(path).Replace("\\", "/");
        string folder = System.IO.Path.GetFileName(path);
        if (!AssetDatabase.IsValidFolder(parent))
        {
            EnsureFolder(parent);
        }
        AssetDatabase.CreateFolder(parent, folder);
    }
}
