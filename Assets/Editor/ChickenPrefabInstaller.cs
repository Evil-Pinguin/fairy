using UnityEditor;
using UnityEngine;
using System.IO;

[InitializeOnLoad]
public static class ChickenPrefabInstaller
{
    static ChickenPrefabInstaller()
    {
        EditorApplication.delayCall += EnsureChickenPrefab;
    }

    private static void EnsureChickenPrefab()
    {
        const string sourcePath = "Assets/Chicken.FBX";
        const string folderPath = "Assets/Resources";
        const string prefabPath = folderPath + "/LiveChicken.prefab";

        if (File.Exists(prefabPath))
        {
            return;
        }

        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
        if (source == null)
        {
            Debug.LogWarning("FAYA: Chicken.FBX was not found. Anna's live chicken prefab could not be generated.");
            return;
        }

        if (!AssetDatabase.IsValidFolder(folderPath))
        {
            AssetDatabase.CreateFolder("Assets", "Resources");
        }

        GameObject instance = PrefabUtility.InstantiatePrefab(source) as GameObject;
        if (instance == null)
        {
            Debug.LogWarning("FAYA: Could not instantiate Chicken.FBX to create the live chicken prefab.");
            return;
        }

        instance.name = "LiveChicken";
        PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
        Object.DestroyImmediate(instance);
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("FAYA: Created Resources/LiveChicken.prefab for Anna's quest.");
    }
}
