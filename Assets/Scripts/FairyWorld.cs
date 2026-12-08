using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Gives the prototype its first enchanted-meadow look and builds a few lightweight landmarks.
/// The playable ground and player remain regular scene objects that are easy to extend in Unity.
/// </summary>
public sealed class FairyWorld : MonoBehaviour
{
    [SerializeField] private Renderer groundRenderer;
    [SerializeField] private Light sunLight;
    [SerializeField] private bool buildFairyGrove = true;

    private readonly List<Material> generatedMaterials = new List<Material>();
    private readonly List<Transform> motes = new List<Transform>();
    private readonly List<Vector3> moteStartPositions = new List<Vector3>();
    private readonly List<LineRenderer> corruptionRings = new List<LineRenderer>();
    private Transform groveRoot;
    private Material moteMaterial;
    private Material corruptionRingMaterial;
    private Vector3 darkFayaCorruptionCenter;
    private float darkFayaCorruptionRadius = 10f;
    private float darkFayaCorruption;
    private readonly Color moteBaseColor = new Color(0.92f, 0.84f, 0.57f, 1f);
    private readonly Color moteBaseEmission = new Color(0.72f, 0.40f, 0.08f, 1f);

    private void Awake()
    {
        SetAtmosphere();
        SetGroundMaterial();
        CreateCorruptionVisual();

        if (buildFairyGrove)
        {
            BuildFairyGrove();
        }
    }

    public void SetDarkFayaCorruption(float strength)
    {
        darkFayaCorruption = Mathf.Clamp01(strength);
    }

    public void SetDarkFayaCorruption(float strength, Vector3 center, float radius)
    {
        darkFayaCorruption = Mathf.Clamp01(strength);
        if (IsFinite(center))
        {
            darkFayaCorruptionCenter = center;
        }
        darkFayaCorruptionRadius = Mathf.Max(1f, radius);
    }

    private void Update()
    {
        float corruption = Mathf.Clamp01(darkFayaCorruption);
        for (int i = 0; i < motes.Count; i++)
        {
            if (motes[i] == null)
            {
                continue;
            }

            float phase = i * 0.83f;
            Vector3 origin = moteStartPositions[i];
            Vector3 erraticDrift = new Vector3(
                Mathf.Sin(Time.time * (2.8f + i * 0.07f) + phase) * 0.38f,
                Mathf.Sin(Time.time * 4.1f + phase * 1.7f) * 0.24f,
                Mathf.Cos(Time.time * (3.1f + i * 0.05f) + phase) * 0.38f) * corruption;
            float bob = Mathf.Sin(Time.time * Mathf.Lerp(1.4f, 3.6f, corruption) + phase) * Mathf.Lerp(0.22f, 0.38f, corruption);
            motes[i].position = origin + Vector3.up * bob + erraticDrift;
            motes[i].Rotate(0f, Mathf.Lerp(34f, 190f, corruption) * Time.deltaTime, 0f, Space.Self);
        }

        if (moteMaterial != null)
        {
            Color shadowColor = new Color(0.20f, 0.07f, 0.34f, 1f);
            Color shadowEmission = new Color(0.31f, 0.015f, 0.62f, 1f);
            moteMaterial.color = Color.Lerp(moteBaseColor, shadowColor, corruption);
            if (moteMaterial.HasProperty("_EmissionColor"))
            {
                moteMaterial.SetColor("_EmissionColor", Color.Lerp(moteBaseEmission, shadowEmission, corruption));
            }
        }

        UpdateCorruptionVisual(corruption);
    }

    private void CreateCorruptionVisual()
    {
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null)
        {
            shader = Shader.Find("Particles/Standard Unlit");
        }
        if (shader == null)
        {
            return;
        }

        corruptionRingMaterial = new Material(shader)
        {
            name = "DARK FAYA - corrupted ground material",
            color = new Color(0.38f, 0.025f, 0.64f, 0.75f)
        };
        for (int ringIndex = 0; ringIndex < 3; ringIndex++)
        {
            GameObject ringObject = new GameObject("DARK FAYA - corruption boundary " + (ringIndex + 1));
            ringObject.transform.SetParent(transform, false);
            LineRenderer ring = ringObject.AddComponent<LineRenderer>();
            ring.useWorldSpace = true;
            ring.loop = true;
            ring.positionCount = 97;
            ring.startWidth = 0.08f;
            ring.endWidth = 0.035f;
            ring.numCapVertices = 3;
            ring.shadowCastingMode = ShadowCastingMode.Off;
            ring.receiveShadows = false;
            ring.sortingOrder = 1;
            ring.enabled = false;
            ring.sharedMaterial = corruptionRingMaterial;
            corruptionRings.Add(ring);
        }
    }

    private void UpdateCorruptionVisual(float corruption)
    {
        float pulse = 0.84f + 0.16f * Mathf.Sin(Time.time * 2.1f);
        for (int ringIndex = 0; ringIndex < corruptionRings.Count; ringIndex++)
        {
            LineRenderer ring = corruptionRings[ringIndex];
            if (ring == null)
            {
                continue;
            }
            ring.enabled = corruption > 0.025f;
            if (!ring.enabled)
            {
                continue;
            }

            float ringPhase = Time.time * (ringIndex % 2 == 0 ? 0.16f : -0.13f) + ringIndex * 1.8f;
            float baseRadius = darkFayaCorruptionRadius * (0.70f + ringIndex * 0.12f) * pulse;
            float alpha = corruption * (ringIndex == 1 ? 0.58f : 0.78f);
            Color color = ringIndex == 1
                ? new Color(0.30f, 0.055f, 0.48f, alpha)
                : new Color(0.62f, 0.035f, 0.82f, alpha);
            ring.startColor = color;
            ring.endColor = new Color(0.22f, 0.015f, 0.37f, alpha * 0.52f);
            ring.startWidth = 0.035f + corruption * 0.075f;
            ring.endWidth = 0.02f + corruption * 0.04f;

            for (int pointIndex = 0; pointIndex < ring.positionCount; pointIndex++)
            {
                float progress = pointIndex / (float)(ring.positionCount - 1);
                float angle = progress * Mathf.PI * 2f + ringPhase;
                float ripple = Mathf.Sin(angle * (4f + ringIndex) + Time.time * 2.7f) * darkFayaCorruptionRadius * 0.025f * corruption;
                float radius = baseRadius + ripple;
                float y = darkFayaCorruptionCenter.y + 0.025f + ringIndex * 0.018f;
                ring.SetPosition(pointIndex, darkFayaCorruptionCenter + new Vector3(Mathf.Cos(angle) * radius, y - darkFayaCorruptionCenter.y, Mathf.Sin(angle) * radius));
            }
        }

        if (corruptionRingMaterial != null)
        {
            corruptionRingMaterial.color = new Color(0.58f, 0.025f, 0.78f, corruption * 0.78f);
        }
    }

    private static bool IsFinite(Vector3 value)
    {
        return !float.IsNaN(value.x) && !float.IsInfinity(value.x) &&
            !float.IsNaN(value.y) && !float.IsInfinity(value.y) &&
            !float.IsNaN(value.z) && !float.IsInfinity(value.z);
    }

    private void SetAtmosphere()
    {
        Color skyTint = new Color(0.48f, 0.66f, 0.72f, 1f);
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.56f, 0.70f, 0.76f, 1f);
        RenderSettings.ambientEquatorColor = new Color(0.34f, 0.46f, 0.45f, 1f);
        RenderSettings.ambientGroundColor = new Color(0.13f, 0.20f, 0.18f, 1f);
        RenderSettings.ambientIntensity = 1.05f;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = skyTint;
        RenderSettings.fogStartDistance = 42f;
        RenderSettings.fogEndDistance = 145f;

        if (sunLight != null)
        {
            sunLight.color = new Color(1f, 0.91f, 0.76f, 1f);
            sunLight.intensity = 1.15f;
            sunLight.shadows = LightShadows.Soft;
        }
    }

    private void SetGroundMaterial()
    {
        if (groundRenderer == null)
        {
            return;
        }

        Material meadow = CreateMaterial(
            new Color(0.20f, 0.36f, 0.30f, 1f),
            Color.black,
            0.05f,
            0.28f);

        if (meadow != null)
        {
            meadow.name = "Enchanted Meadow (runtime)";
            groundRenderer.sharedMaterial = meadow;
        }
    }

    private void BuildFairyGrove()
    {
        groveRoot = new GameObject("Fairy Grove - generated details").transform;
        groveRoot.SetParent(transform, false);

        Material stoneMaterial = CreateMaterial(
            new Color(0.20f, 0.27f, 0.30f, 1f),
            Color.black,
            0.08f,
            0.3f);
        Material tealCrystal = CreateMaterial(
            new Color(0.25f, 0.82f, 0.78f, 1f),
            new Color(0.05f, 0.42f, 0.36f, 1f),
            0.22f,
            0.7f);
        Material violetCrystal = CreateMaterial(
            new Color(0.72f, 0.47f, 0.90f, 1f),
            new Color(0.28f, 0.08f, 0.42f, 1f),
            0.18f,
            0.7f);
        moteMaterial = CreateMaterial(
            new Color(0.92f, 0.84f, 0.57f, 1f),
            new Color(0.72f, 0.40f, 0.08f, 1f),
            0f,
            0.82f);

        Vector3[] sites =
        {
            new Vector3(-13f, 0f, -10f),
            new Vector3(0f, 0f, -17f),
            new Vector3(13f, 0f, -10f),
            new Vector3(13f, 0f, 10f),
            new Vector3(0f, 0f, 17f),
            new Vector3(-13f, 0f, 10f)
        };

        for (int i = 0; i < sites.Length; i++)
        {
            Color crystalGlow = i % 2 == 0
                ? new Color(0.34f, 0.94f, 0.84f, 1f)
                : new Color(0.78f, 0.56f, 1f, 1f);
            Material crystalMaterial = i % 2 == 0 ? tealCrystal : violetCrystal;

            CreatePrimitive(
                PrimitiveType.Cylinder,
                "Mossstone plinth",
                sites[i] + new Vector3(0f, 0.14f, 0f),
                new Vector3(1.35f, 0.16f, 1.35f),
                Quaternion.identity,
                stoneMaterial);

            for (int shard = 0; shard < 3; shard++)
            {
                float angle = (shard * 120f + i * 21f) * Mathf.Deg2Rad;
                Vector3 offset = new Vector3(Mathf.Cos(angle) * 0.3f, 0f, Mathf.Sin(angle) * 0.3f);
                float height = 0.78f + (shard == 1 ? 0.22f : 0f);
                Quaternion shardRotation = Quaternion.Euler(0f, angle * Mathf.Rad2Deg, (shard - 1) * 5f);

                CreatePrimitive(
                    PrimitiveType.Cube,
                    "Fairy crystal shard",
                    sites[i] + offset + Vector3.up * height,
                    new Vector3(0.24f, height * 1.65f, 0.24f),
                    shardRotation,
                    crystalMaterial);
            }

            if (i % 2 == 0)
            {
                GameObject glow = new GameObject("Fairy-glow lantern");
                glow.transform.SetParent(groveRoot, false);
                glow.transform.position = sites[i] + Vector3.up * 1.45f;
                Light pointLight = glow.AddComponent<Light>();
                pointLight.type = LightType.Point;
                pointLight.color = crystalGlow;
                pointLight.intensity = 0.8f;
                pointLight.range = 4.5f;
                pointLight.shadows = LightShadows.None;
            }
        }

        for (int i = 0; i < 8; i++)
        {
            float angle = i * Mathf.PI * 2f / 8f;
            float radius = 6.5f + (i % 2) * 1.4f;
            Vector3 position = new Vector3(Mathf.Cos(angle) * radius, 0.75f + (i % 3) * 0.48f, Mathf.Sin(angle) * radius);
            GameObject mote = CreatePrimitive(
                PrimitiveType.Sphere,
                "Floating fairy mote",
                position,
                Vector3.one * 0.16f,
                Quaternion.identity,
                moteMaterial);

            motes.Add(mote.transform);
            moteStartPositions.Add(position);
        }
    }

    private GameObject CreatePrimitive(
        PrimitiveType primitiveType,
        string objectName,
        Vector3 position,
        Vector3 scale,
        Quaternion rotation,
        Material material)
    {
        GameObject instance = GameObject.CreatePrimitive(primitiveType);
        instance.name = objectName;
        instance.transform.SetParent(groveRoot, true);
        instance.transform.position = position;
        instance.transform.rotation = rotation;
        instance.transform.localScale = scale;

        Renderer instanceRenderer = instance.GetComponent<Renderer>();
        if (instanceRenderer != null && material != null)
        {
            instanceRenderer.sharedMaterial = material;
        }

        Collider instanceCollider = instance.GetComponent<Collider>();
        if (instanceCollider != null)
        {
            Destroy(instanceCollider);
        }

        return instance;
    }

    private Material CreateMaterial(Color color, Color emission, float metallic, float smoothness)
    {
        Shader shader = Shader.Find("Standard");
        if (shader == null)
        {
            shader = Shader.Find("Diffuse");
        }

        if (shader == null)
        {
            return null;
        }

        Material material = new Material(shader);
        material.color = color;
        if (material.HasProperty("_Metallic"))
        {
            material.SetFloat("_Metallic", metallic);
        }

        if (material.HasProperty("_Glossiness"))
        {
            material.SetFloat("_Glossiness", smoothness);
        }

        if (emission.maxColorComponent > 0.001f && material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", emission);
        }

        generatedMaterials.Add(material);
        return material;
    }

    private void OnDestroy()
    {
        if (corruptionRingMaterial != null)
        {
            Destroy(corruptionRingMaterial);
        }
        for (int i = 0; i < generatedMaterials.Count; i++)
        {
            if (generatedMaterials[i] != null)
            {
                Destroy(generatedMaterials[i]);
            }
        }
    }
}
