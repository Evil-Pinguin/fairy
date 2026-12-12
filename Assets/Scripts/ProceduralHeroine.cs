using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Connects the player's rigged heroine model to the transformation and spell visuals.
/// A procedural character remains available as a fallback when no imported rig is present.
/// </summary>
public sealed class ProceduralHeroine : MonoBehaviour
{
    private const string AnnaSceneCharacterName = "Animation_Walking_withSkin (1)";
    private const string DefaultImportedCharacterName = "Animation_Walking_withSkin";
    private const string TelimiaSceneCharacterName = "charTelimia_007";

    private readonly List<Renderer> bodyRenderers = new List<Renderer>();
    private readonly List<Material> runtimeMaterials = new List<Material>();
    private readonly List<Mesh> runtimeMeshes = new List<Mesh>();
    private readonly List<LineRenderer> wingVeins = new List<LineRenderer>();
    private readonly List<LineRenderer> armPatterns = new List<LineRenderer>();
    private readonly List<LineRenderer> chargeAuraRings = new List<LineRenderer>();

    private Transform visualRoot;
    private Transform effectsRoot;
    private Transform hairRoot;
    private Transform leftArmPivot;
    private Transform rightArmPivot;
    private Transform leftWingRoot;
    private Transform rightWingRoot;
    private Transform fairySkirtRoot;
    private Transform rightPalmAnchor;
    private Sprite leftWingSprite;
    private Sprite rightWingSprite;
    private Material wingSpriteMaterial;
    private SpriteRenderer leftWingRenderer;
    private SpriteRenderer rightWingRenderer;

    private Material outfitMaterial;
    private Material hairMaterial;
    private Material hairHighlightMaterial;
    private Material fairyLayerMaterial;
    private Material trimMaterial;
    private Material chestGemMaterial;
    private Material wingMaterial;
    private Material wingFeatherMaterial;
    private Material wingLineMaterial;
    private Material armPatternMaterial;
    private Material chargeAuraMaterial;
    private Light chargeAuraLight;
    private float armPoseAmount;
    [SerializeField] private Texture2D wingTexture;
    private float wingRevealAmount;
    private float wingModelScale = 1f;
    private float wingModelWidthScale = 1.8f;
    private Vector3 wingAnchorPosition = new Vector3(0f, 1.31f, 0f);
    private int activeComboPoseStage;

    private readonly Color humanOutfitColor = new Color(0.12f, 0.15f, 0.21f, 1f);
    private readonly Color fairyOutfitColor = new Color(0.10f, 0.35f, 0.43f, 1f);
    private readonly Color humanOutfitEmission = new Color(0f, 0f, 0f, 1f);
    private readonly Color fairyOutfitEmission = new Color(0.035f, 0.22f, 0.31f, 1f);

    public Transform VisualRoot => visualRoot;
    public Transform RightPalmAnchor => rightPalmAnchor;

    private void Awake()
    {
        HideOriginalCube();

        Transform importedCharacter = FindImportedCharacterRoot();
        if (importedCharacter != null)
        {
            InitializeImportedCharacter(importedCharacter);
            return;
        }

        CreatePalette();
        BuildModel();
    }

    private void Start()
    {
        Player player = GetComponent<Player>();
        if (player != null)
        {
            player.SetVisualRoot(visualRoot);
        }

        FairyMagic magic = GetComponent<FairyMagic>();
        if (magic != null)
        {
            magic.SetHandAnchor(rightPalmAnchor);
        }
    }

    private void HideOriginalCube()
    {
        Transform oldVisual = transform.Find("Luminous Cube");
        if (oldVisual == null)
        {
            Player player = GetComponent<Player>();
            oldVisual = player != null ? player.VisualRoot : null;
        }

        if (oldVisual == null || oldVisual.GetComponentInChildren<SkinnedMeshRenderer>(true) != null)
        {
            return;
        }

        Renderer[] oldRenderers = oldVisual.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < oldRenderers.Length; i++)
        {
            oldRenderers[i].enabled = false;
        }
    }

    private Transform FindImportedCharacterRoot()
    {
        SkinnedMeshRenderer[] attachedRenderers = GetComponentsInChildren<SkinnedMeshRenderer>(true);
        if (attachedRenderers.Length > 0)
        {
            return FindModelContainer(attachedRenderers[0].transform);
        }

        SkinnedMeshRenderer[] sceneRenderers = FindObjectsOfType<SkinnedMeshRenderer>();
        Transform namedCandidate = null;
        Transform animatedCandidate = null;
        Transform fallbackCandidate = null;

        for (int i = 0; i < sceneRenderers.Length; i++)
        {
            SkinnedMeshRenderer renderer = sceneRenderers[i];
            if (renderer == null || renderer.transform == transform || renderer.transform.IsChildOf(transform))
            {
                continue;
            }

            Transform candidate = FindModelContainer(renderer.transform);
            if (candidate == null ||
                string.Equals(candidate.name, AnnaSceneCharacterName, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(candidate.name, TelimiaSceneCharacterName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (string.Equals(candidate.name, DefaultImportedCharacterName, StringComparison.OrdinalIgnoreCase))
            {
                return candidate;
            }

            if (candidate.name.IndexOf(DefaultImportedCharacterName, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                namedCandidate = candidate;
                continue;
            }

            if (candidate.GetComponentInChildren<Animation>(true) != null ||
                candidate.GetComponentInChildren<Animator>(true) != null)
            {
                animatedCandidate = candidate;
            }
            else if (fallbackCandidate == null)
            {
                fallbackCandidate = candidate;
            }
        }

        return namedCandidate != null ? namedCandidate :
            (animatedCandidate != null ? animatedCandidate : fallbackCandidate);
    }

    private Transform FindModelContainer(Transform node)
    {
        Transform namedCandidate = null;
        Transform animatedCandidate = null;
        Transform top = node;

        while (top != null && top != transform)
        {
            if (top.name.IndexOf("Animation_Walking_withSkin", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                namedCandidate = top;
            }

            if (top.GetComponent<Animation>() != null || top.GetComponent<Animator>() != null)
            {
                animatedCandidate = top;
            }

            if (top.parent == transform || top.parent == null)
            {
                break;
            }
            top = top.parent;
        }

        if (namedCandidate != null)
        {
            return namedCandidate;
        }
        if (animatedCandidate != null)
        {
            return animatedCandidate;
        }
        return top;
    }

    private void InitializeImportedCharacter(Transform importedCharacter)
    {
        visualRoot = importedCharacter;
        if (visualRoot.parent != transform)
        {
            visualRoot.SetParent(transform, false);
        }
        visualRoot.localPosition = Vector3.zero;
        visualRoot.localRotation = Quaternion.identity;
        effectsRoot = visualRoot;

        Renderer[] importedRenderers = visualRoot.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < importedRenderers.Length; i++)
        {
            if (!bodyRenderers.Contains(importedRenderers[i]))
            {
                bodyRenderers.Add(importedRenderers[i]);
            }
        }

        // Wings live on the Player root, not under the imported model. This avoids
        // inheriting arbitrary FBX/GLB root scales (often 0.01 or 100).
        Bounds worldCharacterBounds = GetCharacterWorldBounds(importedRenderers);
        float characterHeight = Mathf.Max(0.5f, worldCharacterBounds.size.y);
        float playerScaleX = Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.x));
        float playerScaleY = Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.y));
        wingModelWidthScale = Mathf.Clamp(characterHeight * 1.18f / playerScaleX, 0.5f, 24f);
        wingModelScale = Mathf.Clamp(characterHeight * 0.78f / playerScaleY, 0.5f, 16f);
        Vector3 worldAnchor = new Vector3(
            worldCharacterBounds.center.x,
            worldCharacterBounds.min.y + characterHeight * 0.72f,
            worldCharacterBounds.center.z);
        wingAnchorPosition = transform.InverseTransformPoint(worldAnchor);
        Debug.Log("[FAYA Wings] Character height: " + characterHeight.ToString("F2") +
            "m, pair canvas: " + wingModelWidthScale.ToString("F2") + " x " + wingModelScale.ToString("F2") +
            "m, anchor: " + wingAnchorPosition, this);

        CreateImportedPalette();
        CreateWings();
        CreateChargeAura();
        rightPalmAnchor = CreateImportedHandAnchor();
        SetFairyBlend(0f);
        SetWingReveal(0f);
        SetAttackCharge(0f, Time.time);

        Player player = GetComponent<Player>();
        if (player != null)
        {
            player.SetVisualRoot(visualRoot);
        }
    }

    private Bounds GetCharacterWorldBounds(Renderer[] renderers)
    {
        bool hasBounds = false;
        Bounds combined = new Bounds(Vector3.zero, Vector3.zero);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null) continue;
            Bounds world = renderer.bounds;
            Vector3 min = world.min;
            Vector3 max = world.max;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 point = new Vector3(
                    (corner & 1) == 0 ? min.x : max.x,
                    (corner & 2) == 0 ? min.y : max.y,
                    (corner & 4) == 0 ? min.z : max.z);
                Vector3 local = point;
                if (!hasBounds)
                {
                    combined = new Bounds(local, Vector3.zero);
                    hasBounds = true;
                }
                else
                {
                    combined.Encapsulate(local);
                }
            }
        }

        return hasBounds ? combined : new Bounds(transform.position + Vector3.up, new Vector3(0.8f, 2f, 0.5f));
    }

    private void CreateImportedPalette()
    {
        wingMaterial = CreateMaterial("Heroine - ether wings", new Color(0.30f, 0.68f, 0.94f, 1f), new Color(0.12f, 0.48f, 1.2f, 1f), 0.05f, 0.72f);
        wingFeatherMaterial = CreateMaterial("Heroine - celestial feather layers", new Color(0.72f, 0.90f, 1f, 1f), new Color(0.28f, 0.72f, 1.65f, 1f), 0.02f, 0.82f);
        SetOpaque(wingMaterial);
        SetOpaque(wingFeatherMaterial);
        wingLineMaterial = CreateLineMaterial("Heroine - wing filaments");
        chargeAuraMaterial = CreateLineMaterial("Heroine - charged aura rings");
    }

    private Transform CreateImportedHandAnchor()
    {
        Transform hand = null;
        Transform[] bones = visualRoot.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < bones.Length; i++)
        {
            if (string.Equals(bones[i].name, "RightHand", StringComparison.OrdinalIgnoreCase))
            {
                hand = bones[i];
                break;
            }
        }

        GameObject anchorObject = new GameObject("Right palm magic anchor");
        Transform anchor = anchorObject.transform;
        anchor.SetParent(hand != null ? hand : transform, false);
        anchor.localPosition = hand != null ? new Vector3(0f, 0.015f, 0.025f) : new Vector3(0.26f, 1.05f, 0.08f);
        return anchor;
    }

    private void CreatePalette()
    {
        Material skin = CreateMaterial("Heroine - porcelain skin", new Color(0.78f, 0.61f, 0.54f, 1f), Color.black, 0f, 0.42f);
        Material eyeWhite = CreateMaterial("Heroine - eye whites", new Color(0.88f, 0.91f, 0.96f, 1f), Color.black, 0f, 0.5f);
        Material iris = CreateMaterial("Heroine - deep teal irises", new Color(0.08f, 0.31f, 0.39f, 1f), new Color(0.01f, 0.05f, 0.08f, 1f), 0.05f, 0.65f);
        Material pupil = CreateMaterial("Heroine - pupils", new Color(0.018f, 0.025f, 0.046f, 1f), Color.black, 0f, 0.5f);
        Material glint = CreateMaterial("Heroine - eye glints", new Color(0.92f, 0.98f, 1f, 1f), new Color(0.25f, 0.38f, 0.48f, 1f), 0f, 0.8f);
        Material boots = CreateMaterial("Heroine - dark boots", new Color(0.055f, 0.069f, 0.105f, 1f), Color.black, 0.12f, 0.4f);
        trimMaterial = CreateMaterial("Heroine - antique silver trim", new Color(0.30f, 0.39f, 0.47f, 1f), new Color(0.018f, 0.07f, 0.12f, 1f), 0.48f, 0.72f);
        outfitMaterial = CreateMaterial("Heroine - travelling dress", humanOutfitColor, humanOutfitEmission, 0.08f, 0.55f);
        hairMaterial = CreateMaterial("Heroine - midnight hair", new Color(0.045f, 0.052f, 0.12f, 1f), new Color(0.008f, 0.016f, 0.045f, 1f), 0.06f, 0.7f);
        hairHighlightMaterial = CreateMaterial("Heroine - hair highlights", new Color(0.18f, 0.25f, 0.42f, 1f), new Color(0.015f, 0.035f, 0.11f, 1f), 0.05f, 0.75f);
        fairyLayerMaterial = CreateMaterial("Heroine - fairy organza", new Color(0.34f, 0.77f, 0.86f, 0f), new Color(0.12f, 0.62f, 0.82f, 1f), 0f, 0.75f);
        MakeTransparent(fairyLayerMaterial);
        chestGemMaterial = CreateMaterial("Heroine - heartstone", new Color(0.12f, 0.56f, 0.67f, 1f), Color.black, 0.12f, 0.84f);
        wingMaterial = CreateMaterial("Heroine - ether wings", new Color(0.42f, 0.78f, 0.96f, 0f), new Color(0.12f, 0.48f, 1.2f, 1f), 0f, 0.72f);
        MakeTransparent(wingMaterial);
        wingFeatherMaterial = CreateMaterial("Heroine - celestial feather layers", new Color(0.66f, 0.88f, 1f, 0f), new Color(0.28f, 0.72f, 1.65f, 1f), 0f, 0.82f);
        MakeTransparent(wingFeatherMaterial);
        wingLineMaterial = CreateLineMaterial("Heroine - wing filaments");
        armPatternMaterial = CreateLineMaterial("Heroine - awakening sigils");
        chargeAuraMaterial = CreateLineMaterial("Heroine - charged aura rings");

        // Keep local references alive through shared materials on the generated meshes.
        if (skin == null || eyeWhite == null || iris == null || pupil == null || glint == null || boots == null)
        {
            Debug.LogWarning("Some procedural heroine materials could not be created; Unity will use defaults.", this);
        }
    }

    private void BuildModel()
    {
        GameObject model = new GameObject("FAYA - Procedural Heroine Preview");
        visualRoot = model.transform;
        visualRoot.SetParent(transform, false);
        visualRoot.localPosition = Vector3.zero;
        visualRoot.localRotation = Quaternion.identity;
        effectsRoot = visualRoot;

        Material skin = FindMaterial("Heroine - porcelain skin");
        Material eyeWhite = FindMaterial("Heroine - eye whites");
        Material iris = FindMaterial("Heroine - deep teal irises");
        Material pupil = FindMaterial("Heroine - pupils");
        Material glint = FindMaterial("Heroine - eye glints");
        Material boots = FindMaterial("Heroine - dark boots");

        CreatePrimitive(PrimitiveType.Capsule, "Dress bodice", visualRoot, new Vector3(0f, 1.08f, 0f), new Vector3(0.30f, 0.39f, 0.19f), outfitMaterial);
        CreatePrimitive(PrimitiveType.Cylinder, "High collar", visualRoot, new Vector3(0f, 1.38f, 0f), new Vector3(0.12f, 0.075f, 0.105f), trimMaterial);
        CreateFrustum("Travelling skirt", visualRoot, new Vector3(0f, 0.75f, 0f), 0.54f, 0.16f, 0.35f, outfitMaterial);

        GameObject fairySkirt = CreateFrustum("Awakened organza overskirt", visualRoot, new Vector3(0f, 0.76f, -0.012f), 0.62f, 0.17f, 0.43f, fairyLayerMaterial);
        fairySkirtRoot = fairySkirt.transform;
        fairySkirtRoot.localScale = Vector3.one * 0.002f;

        CreatePrimitive(PrimitiveType.Cylinder, "Waist cinch", visualRoot, new Vector3(0f, 0.94f, 0f), new Vector3(0.19f, 0.035f, 0.145f), trimMaterial);
        CreatePrimitive(PrimitiveType.Sphere, "Heartstone setting", visualRoot, new Vector3(0f, 1.18f, 0.176f), new Vector3(0.12f, 0.15f, 0.06f), chestGemMaterial);
        CreatePrimitive(PrimitiveType.Sphere, "Heartstone glint", visualRoot, new Vector3(-0.018f, 1.205f, 0.211f), new Vector3(0.025f, 0.038f, 0.012f), glint);

        for (int side = -1; side <= 1; side += 2)
        {
            float x = side * 0.105f;
            CreatePrimitive(PrimitiveType.Capsule, side < 0 ? "Left leg" : "Right leg", visualRoot,
                new Vector3(x, 0.34f, 0f), new Vector3(0.105f, 0.34f, 0.105f), skin);
            CreatePrimitive(PrimitiveType.Cube, side < 0 ? "Left travelling boot" : "Right travelling boot", visualRoot,
                new Vector3(x, 0.085f, 0.045f), new Vector3(0.15f, 0.13f, 0.245f), boots);
        }

        CreatePrimitive(PrimitiveType.Cylinder, "Neck", visualRoot, new Vector3(0f, 1.405f, 0f), new Vector3(0.09f, 0.105f, 0.085f), skin);
        CreatePrimitive(PrimitiveType.Sphere, "Face", visualRoot, new Vector3(0f, 1.625f, 0.025f), new Vector3(0.295f, 0.35f, 0.255f), skin);
        CreatePrimitive(PrimitiveType.Sphere, "Left ear", visualRoot, new Vector3(-0.148f, 1.61f, 0.015f), new Vector3(0.065f, 0.09f, 0.07f), skin);
        CreatePrimitive(PrimitiveType.Sphere, "Right ear", visualRoot, new Vector3(0.148f, 1.61f, 0.015f), new Vector3(0.065f, 0.09f, 0.07f), skin);

        for (int side = -1; side <= 1; side += 2)
        {
            float x = side * 0.074f;
            CreatePrimitive(PrimitiveType.Sphere, side < 0 ? "Left eye" : "Right eye", visualRoot,
                new Vector3(x, 1.652f, 0.145f), new Vector3(0.062f, 0.078f, 0.031f), eyeWhite);
            CreatePrimitive(PrimitiveType.Sphere, side < 0 ? "Left iris" : "Right iris", visualRoot,
                new Vector3(x, 1.65f, 0.167f), new Vector3(0.035f, 0.052f, 0.018f), iris);
            CreatePrimitive(PrimitiveType.Sphere, side < 0 ? "Left pupil" : "Right pupil", visualRoot,
                new Vector3(x, 1.651f, 0.181f), new Vector3(0.017f, 0.035f, 0.011f), pupil);
            CreatePrimitive(PrimitiveType.Sphere, side < 0 ? "Left eye shine" : "Right eye shine", visualRoot,
                new Vector3(x - 0.009f, 1.672f, 0.191f), new Vector3(0.012f, 0.016f, 0.008f), glint);
        }
        CreatePrimitive(PrimitiveType.Sphere, "Soft nose", visualRoot, new Vector3(0f, 1.60f, 0.15f), new Vector3(0.025f, 0.032f, 0.022f), skin);
        CreatePrimitive(PrimitiveType.Sphere, "Small mouth", visualRoot, new Vector3(0f, 1.545f, 0.157f), new Vector3(0.045f, 0.012f, 0.009f), trimMaterial);

        hairRoot = new GameObject("Midnight hair silhouette").transform;
        hairRoot.SetParent(visualRoot, false);
        CreatePrimitive(PrimitiveType.Sphere, "Hair crown", hairRoot, new Vector3(0f, 1.77f, -0.012f), new Vector3(0.32f, 0.245f, 0.285f), hairMaterial);
        CreatePrimitive(PrimitiveType.Sphere, "Long back hair", hairRoot, new Vector3(0f, 1.36f, -0.105f), new Vector3(0.285f, 0.54f, 0.205f), hairMaterial);
        CreatePrimitive(PrimitiveType.Capsule, "Left long lock", hairRoot, new Vector3(-0.22f, 1.33f, -0.01f), new Vector3(0.115f, 0.48f, 0.12f), hairMaterial);
        CreatePrimitive(PrimitiveType.Capsule, "Right long lock", hairRoot, new Vector3(0.22f, 1.33f, -0.01f), new Vector3(0.115f, 0.48f, 0.12f), hairMaterial);
        CreatePrimitive(PrimitiveType.Capsule, "Left swept fringe", hairRoot, new Vector3(-0.112f, 1.742f, 0.111f), new Vector3(0.105f, 0.18f, 0.082f), hairHighlightMaterial,
            new Vector3(0f, 0f, -14f));
        CreatePrimitive(PrimitiveType.Capsule, "Center swept fringe", hairRoot, new Vector3(0f, 1.72f, 0.14f), new Vector3(0.10f, 0.17f, 0.08f), hairMaterial,
            new Vector3(0f, 0f, 4f));
        CreatePrimitive(PrimitiveType.Capsule, "Right swept fringe", hairRoot, new Vector3(0.12f, 1.742f, 0.111f), new Vector3(0.105f, 0.18f, 0.082f), hairHighlightMaterial,
            new Vector3(0f, 0f, 14f));
        CreatePrimitive(PrimitiveType.Cube, "Old silver hair clasp", hairRoot, new Vector3(0.13f, 1.825f, 0.115f), new Vector3(0.08f, 0.035f, 0.025f), trimMaterial,
            new Vector3(0f, 0f, 24f));

        leftArmPivot = CreateArm(-1, skin, glint).transform;
        rightArmPivot = CreateArm(1, skin, glint).transform;
        CreateArmPattern(leftArmPivot, -1);
        CreateArmPattern(rightArmPivot, 1);
        CreateWings();
        CreateChargeAura();
        SetArmPose(0f);
        wingAnchorPosition = new Vector3(0f, 1.31f, 0f);
        wingModelWidthScale = 2.0f;
        wingModelScale = 1.4f;
        SetFairyBlend(0f);
        SetWingReveal(0f);
    }

    private GameObject CreateArm(int side, Material skin, Material cuff)
    {
        GameObject arm = new GameObject(side < 0 ? "Left arm rig" : "Right arm rig");
        arm.transform.SetParent(visualRoot, false);
        arm.transform.localPosition = new Vector3(side * 0.215f, 1.285f, 0f);

        CreatePrimitive(PrimitiveType.Capsule, side < 0 ? "Left sleeve" : "Right sleeve", arm.transform,
            new Vector3(0f, -0.17f, 0f), new Vector3(0.105f, 0.20f, 0.105f), outfitMaterial);
        CreatePrimitive(PrimitiveType.Capsule, side < 0 ? "Left forearm" : "Right forearm", arm.transform,
            new Vector3(0f, -0.42f, 0.015f), new Vector3(0.083f, 0.16f, 0.083f), skin);
        CreatePrimitive(PrimitiveType.Cylinder, side < 0 ? "Left wrist sigil" : "Right wrist sigil", arm.transform,
            new Vector3(0f, -0.505f, 0.015f), new Vector3(0.093f, 0.018f, 0.093f), cuff);
        GameObject hand = CreatePrimitive(PrimitiveType.Sphere, side < 0 ? "Left hand" : "Right hand", arm.transform,
            new Vector3(0f, -0.585f, 0.035f), new Vector3(0.105f, 0.105f, 0.085f), skin);

        if (side > 0)
        {
            GameObject anchor = new GameObject("Right palm magic anchor");
            rightPalmAnchor = anchor.transform;
            rightPalmAnchor.SetParent(arm.transform, false);
            rightPalmAnchor.localPosition = new Vector3(0f, -0.465f, 0.135f);
        }

        return arm;
    }

    private void CreateArmPattern(Transform arm, int side)
    {
        if (armPatternMaterial == null) return;
        for (int patternIndex = 0; patternIndex < 3; patternIndex++)
        {
            GameObject patternObject = new GameObject("Awakening pattern line");
            patternObject.transform.SetParent(arm, false);
            LineRenderer pattern = patternObject.AddComponent<LineRenderer>();
            pattern.useWorldSpace = false;
            pattern.positionCount = 7;
            pattern.startWidth = 0.012f;
            pattern.endWidth = 0.006f;
            pattern.sharedMaterial = armPatternMaterial;
            pattern.startColor = new Color(0.45f, 0.95f, 1f, 0f);
            pattern.endColor = new Color(0.70f, 0.62f, 1f, 0f);
            pattern.shadowCastingMode = ShadowCastingMode.Off;
            pattern.receiveShadows = false;

            float yCenter = -0.28f - patternIndex * 0.055f;
            for (int point = 0; point < pattern.positionCount; point++)
            {
                float p = point / (float)(pattern.positionCount - 1);
                float x = side * (Mathf.Sin(p * Mathf.PI * 2f) * 0.028f);
                float y = yCenter + Mathf.Lerp(-0.045f, 0.045f, p);
                pattern.SetPosition(point, new Vector3(x, y, 0.06f));
            }
            armPatterns.Add(pattern);
            bodyRenderers.Add(pattern);
        }
    }

    private void CreateChargeAura()
    {
        for (int i = 0; i < 3; i++)
        {
            GameObject ringObject = new GameObject("Charged aura orbit " + i);
            ringObject.transform.SetParent(effectsRoot != null ? effectsRoot : visualRoot, false);
            LineRenderer ring = ringObject.AddComponent<LineRenderer>();
            ring.useWorldSpace = false;
            ring.loop = true;
            ring.positionCount = 49;
            ring.startWidth = 0.018f;
            ring.endWidth = 0.012f;
            ring.sharedMaterial = chargeAuraMaterial;
            ring.startColor = new Color(0.42f, 0.88f, 1f, 0f);
            ring.endColor = new Color(0.72f, 0.62f, 1f, 0f);
            ring.shadowCastingMode = ShadowCastingMode.Off;
            ring.receiveShadows = false;
            ring.enabled = false;
            chargeAuraRings.Add(ring);
        }

        GameObject lightObject = new GameObject("Charged aura light");
        lightObject.transform.SetParent(effectsRoot != null ? effectsRoot : visualRoot, false);
        lightObject.transform.localPosition = new Vector3(0f, 1.05f, 0f);
        chargeAuraLight = lightObject.AddComponent<Light>();
        chargeAuraLight.type = LightType.Point;
        chargeAuraLight.color = new Color(0.28f, 0.76f, 1f, 1f);
        chargeAuraLight.range = 2.5f;
        chargeAuraLight.intensity = 0f;
        chargeAuraLight.shadows = LightShadows.None;
    }

    private void CreateWings()
    {
        // Remove wing objects left behind by earlier procedural builds before
        // creating the pearl-texture pair. This also cleans stale scene instances.
        RemoveLegacyWingObjects(transform);

        if (wingTexture == null)
        {
            Debug.LogError("[FAYA Wings] Pearl texture is not assigned on ProceduralHeroine.", this);
            return;
        }
        if (wingTexture.width < 2 || wingTexture.height < 2)
        {
            Debug.LogError("[FAYA Wings] Pearl texture must be at least 2 by 2 pixels.", this);
            return;
        }

        int splitX = wingTexture.width / 2;
        float pixelsPerUnit = wingTexture.height;
        const float attachmentPivotY = 0.24f;
        leftWingSprite = Sprite.Create(
            wingTexture,
            new Rect(0f, 0f, splitX, wingTexture.height),
            new Vector2(1f, attachmentPivotY),
            pixelsPerUnit,
            0,
            SpriteMeshType.FullRect);
        rightWingSprite = Sprite.Create(
            wingTexture,
            new Rect(splitX, 0f, wingTexture.width - splitX, wingTexture.height),
            new Vector2(0f, attachmentPivotY),
            pixelsPerUnit,
            0,
            SpriteMeshType.FullRect);

        if (leftWingSprite == null || rightWingSprite == null)
        {
            Debug.LogError("[FAYA Wings] Unity could not create the two wing sprites from the assigned texture.", this);
            return;
        }

        bool usesScriptableRenderPipeline = GraphicsSettings.currentRenderPipeline != null;
        Shader wingShader = usesScriptableRenderPipeline
            ? Shader.Find("Universal Render Pipeline/Unlit")
            : Shader.Find("Sprites/Default");
        if (wingShader == null) wingShader = Shader.Find("Unlit/Transparent");
        if (wingShader == null)
        {
            Debug.LogError("[FAYA Wings] No transparent sprite shader is available.", this);
            return;
        }

        wingSpriteMaterial = new Material(wingShader);
        wingSpriteMaterial.name = "FAYA Pearl Wings - Alpha Blend";
        wingSpriteMaterial.mainTexture = wingTexture;
        if (wingSpriteMaterial.HasProperty("_MainTex"))
            wingSpriteMaterial.SetTexture("_MainTex", wingTexture);
        if (wingSpriteMaterial.HasProperty("_BaseMap"))
            wingSpriteMaterial.SetTexture("_BaseMap", wingTexture);
        if (wingSpriteMaterial.HasProperty("_Color"))
            wingSpriteMaterial.SetColor("_Color", Color.white);
        if (wingSpriteMaterial.HasProperty("_BaseColor"))
            wingSpriteMaterial.SetColor("_BaseColor", Color.white);
        if (wingSpriteMaterial.HasProperty("_Surface"))
            wingSpriteMaterial.SetFloat("_Surface", 1f);
        if (wingSpriteMaterial.HasProperty("_Blend"))
            wingSpriteMaterial.SetFloat("_Blend", 0f);
        if (wingSpriteMaterial.HasProperty("_ZWrite"))
            wingSpriteMaterial.SetFloat("_ZWrite", 0f);
        if (wingSpriteMaterial.HasProperty("_SrcBlend"))
            wingSpriteMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (wingSpriteMaterial.HasProperty("_DstBlend"))
            wingSpriteMaterial.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (wingSpriteMaterial.HasProperty("_Cull"))
            wingSpriteMaterial.SetFloat("_Cull", 0f);
        wingSpriteMaterial.SetOverrideTag("RenderType", "Transparent");
        wingSpriteMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        wingSpriteMaterial.EnableKeyword("_ALPHABLEND_ON");
        wingSpriteMaterial.renderQueue = (int)RenderQueue.Transparent;
        runtimeMaterials.Add(wingSpriteMaterial);

        leftWingSprite.name = "FAYA pearl left wing";
        rightWingSprite.name = "FAYA pearl right wing";
        leftWingRoot = CreateWing("Left pearl wing", -1, leftWingSprite);
        rightWingRoot = CreateWing("Right pearl wing", 1, rightWingSprite);
        Debug.Log("[FAYA Wings] Created visible-on-reveal SpriteRenderers from " + wingTexture.name +
            " (" + wingTexture.width + "x" + wingTexture.height + ").", this);
    }

    private void RemoveLegacyWingObjects(Transform root)
    {
        if (root == null) return;

        for (int i = root.childCount - 1; i >= 0; i--)
        {
            Transform child = root.GetChild(i);
            string childName = child.name;
            bool isLegacyWing = childName.IndexOf("ether wing", StringComparison.OrdinalIgnoreCase) >= 0 ||
                childName.IndexOf("celestial feather", StringComparison.OrdinalIgnoreCase) >= 0 ||
                childName.IndexOf("wing vein", StringComparison.OrdinalIgnoreCase) >= 0 ||
                childName.IndexOf("wing filament", StringComparison.OrdinalIgnoreCase) >= 0;

            if (isLegacyWing)
            {
                child.gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(child.gameObject);
                else DestroyImmediate(child.gameObject);
                Debug.Log("[FAYA Wings] Removed legacy wing object: " + childName, this);
                continue;
            }

            RemoveLegacyWingObjects(child);
        }
    }

    private Transform CreateWing(string objectName, int side, Sprite sprite)
    {
        GameObject wing = new GameObject(objectName);
        Transform wingTransform = wing.transform;
        wingTransform.SetParent(transform, false);

        float parentScaleY = Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.y));
        float parentScaleZ = Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.z));
        float characterHeightWorld = wingModelScale * parentScaleY / 0.78f;
        wingTransform.localPosition = wingAnchorPosition + new Vector3(
            0f,
            0f,
            -characterHeightWorld * 0.10f / parentScaleZ);
        wingTransform.localScale = Vector3.one * 0.002f;

        SpriteRenderer renderer = wing.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        if (wingSpriteMaterial != null) renderer.sharedMaterial = wingSpriteMaterial;
        renderer.color = new Color(1f, 1f, 1f, 0f);
        renderer.enabled = false;
        renderer.sortingOrder = 0;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        bodyRenderers.Add(renderer);

        if (side < 0)
        {
            leftWingRenderer = renderer;
        }
        else
        {
            rightWingRenderer = renderer;
        }

        return wingTransform;
    }

    private void CreateWingFeather(Transform parent, int side, int index, float length, float spread, float width)
    {
        GameObject feather = new GameObject("Celestial feather " + index);
        feather.transform.SetParent(parent, false);
        feather.transform.localPosition = new Vector3(side * (0.04f + index * 0.012f), 0.02f + (index >= 10 ? index * 0.012f : 0f), -0.035f - index * 0.001f);

        Mesh mesh = BuildWingFeatherMesh(side, length, spread, width);
        runtimeMeshes.Add(mesh);
        MeshFilter filter = feather.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;
        MeshRenderer renderer = feather.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = index >= 10 ? wingMaterial : wingFeatherMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        bodyRenderers.Add(renderer);

        GameObject spineObject = new GameObject("Feather luminous spine");
        spineObject.transform.SetParent(feather.transform, false);
        LineRenderer spine = spineObject.AddComponent<LineRenderer>();
        spine.useWorldSpace = false;
        spine.positionCount = 4;
        spine.startWidth = 0.012f;
        spine.endWidth = 0.0025f;
        spine.sharedMaterial = wingLineMaterial;
        spine.startColor = new Color(0.72f, 0.94f, 1f, 0f);
        spine.endColor = new Color(0.42f, 0.72f, 1f, 0f);
        spine.shadowCastingMode = ShadowCastingMode.Off;
        spine.receiveShadows = false;
        spine.SetPosition(0, Vector3.zero);
        spine.SetPosition(1, new Vector3(side * spread * 0.24f, length * 0.34f, -0.012f));
        spine.SetPosition(2, new Vector3(side * spread * 0.62f, length * 0.70f, -0.012f));
        spine.SetPosition(3, new Vector3(side * spread, length, -0.012f));
        wingVeins.Add(spine);
        bodyRenderers.Add(spine);
    }

    private Mesh BuildWingFeatherMesh(int side, float length, float spread, float width)
    {
        const int segments = 7;
        Vector3[] vertices = new Vector3[segments * 2 + 2];
        Vector3 tip = new Vector3(side * spread, length, 0f);
        Vector2 direction = new Vector2(tip.x, tip.y).normalized;
        Vector2 perpendicular = new Vector2(-direction.y, direction.x);
        for (int i = 0; i <= segments; i++)
        {
            float t = i / (float)segments;
            Vector3 center = Vector3.Lerp(Vector3.zero, tip, t);
            center.x += side * Mathf.Sin(t * Mathf.PI) * spread * 0.12f;
            float featherWidth = Mathf.Sin(t * Mathf.PI) * width * (0.82f + 0.18f * t);
            Vector2 offset = perpendicular * featherWidth;
            vertices[i * 2] = center + new Vector3(offset.x, offset.y, 0f);
            vertices[i * 2 + 1] = center - new Vector3(offset.x, offset.y, 0f);
        }

        List<int> triangles = new List<int>();
        for (int i = 0; i < segments; i++)
        {
            int a = i * 2;
            int b = a + 1;
            int c = a + 2;
            int d = a + 3;
            triangles.Add(a); triangles.Add(c); triangles.Add(b);
            triangles.Add(b); triangles.Add(c); triangles.Add(d);
            triangles.Add(a); triangles.Add(b); triangles.Add(c);
            triangles.Add(b); triangles.Add(d); triangles.Add(c);
        }

        Mesh mesh = new Mesh { name = "Tapered celestial feather" };
        mesh.vertices = vertices;
        mesh.triangles = triangles.ToArray();
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private Mesh BuildWingMesh(int side)
    {
        Vector3[] outline =
        {
            new Vector3(0f, 0f, 0f),
            new Vector3(side * 0.20f, 0.34f, 0f),
            new Vector3(side * 0.42f, 0.68f, 0f),
            new Vector3(side * 0.84f, 0.96f, 0f),
            new Vector3(side * 1.22f, 0.91f, 0f),
            new Vector3(side * 1.12f, 0.60f, 0f),
            new Vector3(side * 0.78f, 0.28f, 0f),
            new Vector3(side * 0.40f, -0.10f, 0f)
        };

        Vector3 center = new Vector3(side * 0.52f, 0.43f, -0.018f);
        Vector3[] vertices = new Vector3[outline.Length + 1];
        vertices[0] = center;
        for (int i = 0; i < outline.Length; i++) vertices[i + 1] = outline[i];

        List<int> triangles = new List<int>();
        for (int i = 0; i < outline.Length; i++)
        {
            int current = i + 1;
            int next = ((i + 1) % outline.Length) + 1;
            triangles.Add(0); triangles.Add(current); triangles.Add(next);
            triangles.Add(0); triangles.Add(next); triangles.Add(current);
        }

        Mesh mesh = new Mesh { name = "Celestial wing inner membrane" };
        mesh.vertices = vertices;
        mesh.triangles = triangles.ToArray();
        Vector3[] normals = new Vector3[vertices.Length];
        for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.forward;
        mesh.normals = normals;
        mesh.RecalculateBounds();
        return mesh;
    }

    private void CreateWingVein(Transform parent, int side, Vector3 start, Vector3 end)
    {
        GameObject veinObject = new GameObject("Wing light vein");
        veinObject.transform.SetParent(parent, false);
        LineRenderer vein = veinObject.AddComponent<LineRenderer>();
        vein.useWorldSpace = false;
        vein.positionCount = 4;
        vein.startWidth = 0.026f;
        vein.endWidth = 0.004f;
        vein.sharedMaterial = wingLineMaterial;
        vein.startColor = new Color(0.58f, 0.90f, 1f, 0f);
        vein.endColor = new Color(0.70f, 0.82f, 1f, 0f);
        vein.shadowCastingMode = ShadowCastingMode.Off;
        vein.receiveShadows = false;
        wingVeins.Add(vein);
        bodyRenderers.Add(vein);

        Vector3 bend = new Vector3(side * 0.34f, (start.y + end.y) * 0.52f, -0.06f);
        vein.SetPosition(0, start);
        vein.SetPosition(1, bend);
        vein.SetPosition(2, Vector3.Lerp(bend, end, 0.68f));
        vein.SetPosition(3, end);
    }

    private GameObject CreatePrimitive(PrimitiveType type, string objectName, Transform parent, Vector3 localPosition,
        Vector3 localScale, Material material, Vector3 localEulerAngles = default(Vector3))
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = objectName;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localRotation = Quaternion.Euler(localEulerAngles);
        part.transform.localScale = localScale;

        Collider collider = part.GetComponent<Collider>();
        if (collider != null)
        {
            collider.enabled = false;
        }

        Renderer renderer = part.GetComponent<Renderer>();
        if (renderer != null)
        {
            if (material != null)
            {
                renderer.sharedMaterial = material;
            }
            renderer.shadowCastingMode = ShadowCastingMode.On;
            bodyRenderers.Add(renderer);
        }

        return part;
    }

    private GameObject CreateFrustum(string objectName, Transform parent, Vector3 localPosition, float height,
        float topRadius, float bottomRadius, Material material)
    {
        GameObject part = new GameObject(objectName);
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;

        const int segments = 24;
        Vector3[] vertices = new Vector3[segments * 2];
        Vector2[] uv = new Vector2[vertices.Length];
        int[] triangles = new int[segments * 6];
        for (int i = 0; i < segments; i++)
        {
            float angle = i * Mathf.PI * 2f / segments;
            float x = Mathf.Cos(angle);
            float z = Mathf.Sin(angle);
            vertices[i] = new Vector3(x * bottomRadius, -height * 0.5f, z * bottomRadius);
            vertices[i + segments] = new Vector3(x * topRadius, height * 0.5f, z * topRadius);
            uv[i] = new Vector2((float)i / segments, 0f);
            uv[i + segments] = new Vector2((float)i / segments, 1f);

            int next = (i + 1) % segments;
            int index = i * 6;
            triangles[index] = i;
            triangles[index + 1] = next + segments;
            triangles[index + 2] = next;
            triangles[index + 3] = i;
            triangles[index + 4] = i + segments;
            triangles[index + 5] = next + segments;
        }

        Mesh mesh = new Mesh { name = objectName + " mesh" };
        mesh.vertices = vertices;
        mesh.uv = uv;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        runtimeMeshes.Add(mesh);

        MeshFilter filter = part.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;
        MeshRenderer renderer = part.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.On;
        bodyRenderers.Add(renderer);
        return part;
    }

    public void SetArmPose(float openAmount)
    {
        float pose = Mathf.Clamp01(openAmount);
        armPoseAmount = pose;
        if (leftArmPivot != null)
        {
            float leftAngle = Mathf.Lerp(-7f, -134f, pose);
            leftArmPivot.localRotation = Quaternion.Euler(0f, 0f, leftAngle);
        }

        if (rightArmPivot != null)
        {
            float rightAngle = Mathf.Lerp(7f, 125f, pose);
            rightArmPivot.localRotation = Quaternion.Euler(0f, 0f, rightAngle);
        }
    }

    public void SetAttackPose(float chargeAmount, float strikeAmount)
    {
        if (rightArmPivot == null) return;

        float charge = Mathf.Clamp01(chargeAmount);
        float strike = Mathf.Clamp01(strikeAmount);
        if (charge <= 0.001f && strike <= 0.001f)
        {
            activeComboPoseStage = 0;
        }
        else if (strike > 0.001f && activeComboPoseStage == 0)
        {
            activeComboPoseStage = 1;
        }

        float baseAngle = Mathf.Lerp(7f, 125f, armPoseAmount);
        float chargedAngle = baseAngle + 12f * charge;
        float strikeAngle;
        TrueAwakening awakening = GetComponent<TrueAwakening>();
        bool awakenedAttack = awakening != null && awakening.IsAwakened;
        if (awakenedAttack)
        {
            switch (activeComboPoseStage)
            {
                case 1: strikeAngle = 24f; break;
                case 2: strikeAngle = 146f; break;
                case 3: strikeAngle = 112f; break;
                case 4: strikeAngle = 164f; break;
                case 5: strikeAngle = -18f; break;
                default: strikeAngle = 58f; break;
            }
            chargedAngle += 18f;
        }
        else
        {
            switch (activeComboPoseStage)
            {
                case 2: strikeAngle = 38f; break;
                case 3: strikeAngle = 92f; break;
                case 4: strikeAngle = 18f; break;
                case 5: strikeAngle = 112f; break;
                default: strikeAngle = 58f; break;
            }
        }
        float finalAngle = Mathf.Lerp(chargedAngle, strikeAngle, strike);
        rightArmPivot.localRotation = Quaternion.Euler(0f, 0f, finalAngle);
    }

    public void SetAttackPose(float chargeAmount, float strikeAmount, int comboStage)
    {
        activeComboPoseStage = Mathf.Clamp(comboStage, 0, 5);
        SetAttackPose(chargeAmount, strikeAmount);
    }

    public void SetAttackCharge(float amount, float time, int stage = 1)
    {
        float charge = Mathf.Clamp01(amount);
        int safeStage = Mathf.Clamp(stage, 1, 3);
        float stageBlend = (safeStage - 1) / 2f;
        Color stageColor = safeStage == 1
            ? new Color(0.98f, 0.40f, 0.74f, 1f)
            : (safeStage == 2
                ? new Color(0.68f, 0.38f, 0.96f, 1f)
                : new Color(1f, 0.76f, 0.94f, 1f));
        float pulse = 0.88f + 0.12f * Mathf.Sin(time * 10f);

        for (int i = 0; i < chargeAuraRings.Count; i++)
        {
            LineRenderer ring = chargeAuraRings[i];
            if (ring == null) continue;
            ring.enabled = charge > 0.015f;
            if (!ring.enabled) continue;

            float alpha = charge * pulse;
            ring.startWidth = 0.014f + 0.026f * charge + 0.006f * stageBlend;
            ring.endWidth = 0.010f + 0.018f * charge + 0.004f * stageBlend;
            Color ringColor = Color.Lerp(stageColor, Color.white, charge * 0.28f);
            Color ringEndColor = Color.Lerp(stageColor, new Color(1f, 0.57f, 0.86f, 1f), 0.34f + charge * 0.22f);
            ring.startColor = new Color(ringColor.r, ringColor.g, ringColor.b, alpha);
            ring.endColor = new Color(ringEndColor.r, ringEndColor.g, ringEndColor.b, alpha * 0.42f);

            float baseRadius = i == 1 ? 0.64f : (i == 0 ? 0.48f : 0.43f);
            float centerY = i == 0 ? 0.36f : (i == 1 ? 1.02f : 1.66f);
            float orbitDirection = i == 1 ? -1f : 1f;
            for (int point = 0; point < ring.positionCount; point++)
            {
                float p = point / (float)(ring.positionCount - 1);
                float angle = p * Mathf.PI * 2f + time * orbitDirection *
                    (1.1f + charge * 1.7f + stageBlend * 0.45f) + i * 2.1f;
                float wave = Mathf.Sin(angle * 2.5f + time * 2.8f) * charge;
                float radius = baseRadius + 0.075f * wave;
                float y = centerY + 0.055f * Mathf.Sin(angle * 1.8f - time * 3.2f) * charge;
                ring.SetPosition(point, new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * (radius * 0.72f)));
            }
        }

        if (chargeAuraLight != null)
        {
            chargeAuraLight.intensity = charge * (2.0f + pulse * 2.4f + stageBlend * 0.7f);
            chargeAuraLight.range = 2.5f + charge * 4.5f;
            chargeAuraLight.color = Color.Lerp(stageColor, Color.white, charge * 0.32f);
        }

        float brightness = 1f + charge * (2.6f + stageBlend * 0.65f);
        if (chestGemMaterial != null)
        {
            chestGemMaterial.SetColor("_EmissionColor", stageColor * (0.66f + charge * 2.1f));
        }
        if (outfitMaterial != null)
        {
            outfitMaterial.SetColor("_EmissionColor", new Color(0.035f + 0.025f * charge, 0.22f + 0.13f * charge, 0.31f + 0.19f * charge, 1f));
        }
        if (fairyLayerMaterial != null)
        {
            fairyLayerMaterial.SetColor("_EmissionColor", new Color(0.12f * brightness, 0.62f * brightness, 0.82f * brightness, 1f));
        }
        if (hairMaterial != null)
        {
            hairMaterial.SetColor("_EmissionColor", new Color(0.04f + 0.025f * charge, 0.10f + 0.10f * charge, 0.24f + 0.28f * charge, 1f));
        }
        if (hairHighlightMaterial != null)
        {
            hairHighlightMaterial.SetColor("_EmissionColor", new Color(0.10f + 0.06f * charge, 0.28f + 0.18f * charge, 0.52f + 0.34f * charge, 1f));
        }
        if (trimMaterial != null)
        {
            trimMaterial.SetColor("_EmissionColor", new Color(0.06f + 0.04f * charge, 0.20f + 0.16f * charge, 0.30f + 0.24f * charge, 1f));
        }
        if (wingMaterial != null)
        {
            wingMaterial.SetColor("_EmissionColor", new Color(0.08f * brightness, 0.44f * brightness, 0.72f * brightness, 1f));
        }
        for (int i = 0; i < wingVeins.Count; i++)
        {
            LineRenderer vein = wingVeins[i];
            if (vein == null) continue;
            float intensity = 1f + charge * 1.4f;
            vein.startColor = new Color(0.45f * intensity, 0.95f * intensity, 1f, 0.95f);
            vein.endColor = new Color(0.58f * intensity, 0.72f * intensity, 1f, 0.2f);
        }
        for (int i = 0; i < armPatterns.Count; i++)
        {
            LineRenderer pattern = armPatterns[i];
            if (pattern == null) continue;
            float intensity = 1f + charge * 1.4f;
            pattern.startColor = new Color(0.46f * intensity, 0.94f * intensity, 1f, 1f);
            pattern.endColor = new Color(0.72f * intensity, 0.63f * intensity, 1f, 0.48f);
        }
    }

    public void SetFairyBlend(float amount)
    {
        float blend = Mathf.Clamp01(amount);
        if (outfitMaterial != null)
        {
            outfitMaterial.color = Color.Lerp(humanOutfitColor, fairyOutfitColor, blend);
            outfitMaterial.SetColor("_EmissionColor", Color.Lerp(humanOutfitEmission, fairyOutfitEmission, blend));
        }

        if (fairyLayerMaterial != null)
        {
            fairyLayerMaterial.color = new Color(0.34f, 0.77f, 0.86f, 0.42f * blend);
            fairyLayerMaterial.SetColor("_EmissionColor", new Color(0.12f, 0.62f, 0.82f, blend));
        }

        if (fairySkirtRoot != null)
        {
            float reveal = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.82f, blend));
            fairySkirtRoot.localScale = Vector3.one * Mathf.Lerp(0.002f, 1f, reveal);
        }

        if (hairMaterial != null)
        {
            hairMaterial.SetColor("_EmissionColor", Color.Lerp(new Color(0.008f, 0.016f, 0.045f, 1f), new Color(0.04f, 0.10f, 0.24f, 1f), blend));
        }

        if (hairHighlightMaterial != null)
        {
            hairHighlightMaterial.SetColor("_EmissionColor", Color.Lerp(new Color(0.015f, 0.035f, 0.11f, 1f), new Color(0.10f, 0.28f, 0.52f, 1f), blend));
        }

        if (chestGemMaterial != null)
        {
            chestGemMaterial.SetColor("_EmissionColor", new Color(0.05f, 0.52f, 0.76f, Mathf.Lerp(0.05f, 1f, blend)));
        }

        if (trimMaterial != null)
        {
            trimMaterial.SetColor("_EmissionColor", new Color(0.06f, 0.20f, 0.30f, blend));
        }
        for (int i = 0; i < armPatterns.Count; i++)
        {
            LineRenderer pattern = armPatterns[i];
            if (pattern == null) continue;
            pattern.enabled = blend > 0.008f;
            Color baseColor = (i % 2 == 0) ? new Color(0.46f, 0.94f, 1f) : new Color(0.72f, 0.63f, 1f);
            pattern.startColor = new Color(baseColor.r, baseColor.g, baseColor.b, blend);
            pattern.endColor = new Color(baseColor.r, baseColor.g, baseColor.b, blend * 0.48f);
        }
    }

    public void SetWingReveal(float amount)
    {
        wingRevealAmount = Mathf.Clamp01(amount);
        float reveal = Mathf.SmoothStep(0f, 1f, wingRevealAmount);
        Vector3 scale = new Vector3(wingModelWidthScale, wingModelScale, 1f) *
            Mathf.Lerp(0.002f, 1f, reveal);
        if (leftWingRoot != null) leftWingRoot.localScale = scale;
        if (rightWingRoot != null) rightWingRoot.localScale = scale;

        Color wingTint = new Color(1f, 1f, 1f, reveal);
        if (wingSpriteMaterial != null)
        {
            wingSpriteMaterial.color = wingTint;
            if (wingSpriteMaterial.HasProperty("_Color"))
                wingSpriteMaterial.SetColor("_Color", wingTint);
            if (wingSpriteMaterial.HasProperty("_BaseColor"))
                wingSpriteMaterial.SetColor("_BaseColor", wingTint);
        }
        if (leftWingRenderer != null)
        {
            leftWingRenderer.color = wingTint;
            leftWingRenderer.enabled = reveal > 0.001f;
        }
        if (rightWingRenderer != null)
        {
            rightWingRenderer.color = wingTint;
            rightWingRenderer.enabled = reveal > 0.001f;
        }
        if (wingFeatherMaterial != null)
        {
            wingFeatherMaterial.color = new Color(0.78f, 0.93f, 1f, 1f);
            wingFeatherMaterial.SetColor("_EmissionColor", new Color(0.28f, 0.72f, 1.65f, 1.65f * reveal));
        }

        if (wingLineMaterial != null)
        {
            wingLineMaterial.color = new Color(0.62f, 0.91f, 1f, reveal);
        }
        for (int i = 0; i < wingVeins.Count; i++)
        {
            if (wingVeins[i] != null)
            {
                wingVeins[i].enabled = reveal > 0.008f;
                wingVeins[i].startColor = new Color(0.45f, 0.95f, 1f, 0.95f * reveal);
                wingVeins[i].endColor = new Color(0.58f, 0.72f, 1f, 0.2f * reveal);
            }
        }
    }

    public void SetWindIntensity(float intensity, float time)
    {
        float wind = Mathf.Clamp(intensity, 0f, 1.6f);
        if (hairRoot != null)
        {
            hairRoot.localRotation = Quaternion.Euler(
                Mathf.Sin(time * 1.6f) * 3f * wind,
                Mathf.Sin(time * 1.1f) * 4f * wind,
                Mathf.Sin(time * 2.2f) * 8f * wind);
        }
        if (fairySkirtRoot != null)
        {
            fairySkirtRoot.localRotation = Quaternion.Euler(
                Mathf.Sin(time * 2.0f) * 2.5f * wind,
                Mathf.Sin(time * 1.3f) * 4f * wind,
                Mathf.Sin(time * 2.4f) * 6f * wind);
        }

        float reveal = Mathf.SmoothStep(0f, 1f, wingRevealAmount);
        float wingFold = Mathf.Lerp(78f, 8f, reveal);
        float gentleFlap = Mathf.Sin(time * 2.35f) * (2.5f + 7.5f * wind) * reveal;
        float secondaryFlap = Mathf.Sin(time * 2.35f + 0.45f) * (2f + 6f * wind) * reveal;
        if (leftWingRoot != null)
        {
            leftWingRoot.localRotation = Quaternion.Euler(
                Mathf.Sin(time * 1.8f) * 3f * wind,
                Mathf.Sin(time * 1.35f) * 5f * wind,
                -wingFold - gentleFlap);
        }
        if (rightWingRoot != null)
        {
            rightWingRoot.localRotation = Quaternion.Euler(
                Mathf.Sin(time * 1.8f + 0.35f) * 3f * wind,
                Mathf.Sin(time * 1.35f + 0.4f) * 5f * wind,
                wingFold + secondaryFlap);
        }
    }

    public void SetCharacterVisible(bool visible)
    {
        for (int i = 0; i < bodyRenderers.Count; i++)
        {
            if (bodyRenderers[i] != null)
            {
                bodyRenderers[i].enabled = visible;
            }
        }
    }

    private Material CreateMaterial(string name, Color color, Color emission, float metallic, float smoothness)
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

        Material material = new Material(shader)
        {
            name = name,
            color = color
        };
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
        if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);
        if (material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", emission);
        }
        runtimeMaterials.Add(material);
        return material;
    }

    private Material CreateLineMaterial(string name)
    {
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) return null;

        Material material = new Material(shader) { name = name, color = Color.white };
        runtimeMaterials.Add(material);
        return material;
    }

    private void SetOpaque(Material material)
    {
        if (material == null) return;
        if (material.HasProperty("_Mode")) material.SetFloat("_Mode", 0f);
        if (material.HasProperty("_SrcBlend")) material.SetInt("_SrcBlend", (int)BlendMode.One);
        if (material.HasProperty("_DstBlend")) material.SetInt("_DstBlend", (int)BlendMode.Zero);
        if (material.HasProperty("_ZWrite")) material.SetInt("_ZWrite", 1);
        material.DisableKeyword("_ALPHATEST_ON");
        material.DisableKeyword("_ALPHABLEND_ON");
        material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        material.renderQueue = -1;
    }

    private Material SetTransparent(Material material)
    {
        if (material == null || !material.HasProperty("_Mode")) return material;
        material.SetFloat("_Mode", 3f);
        material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        material.SetInt("_ZWrite", 0);
        material.DisableKeyword("_ALPHATEST_ON");
        material.EnableKeyword("_ALPHABLEND_ON");
        material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        material.renderQueue = 3000;
        return material;
    }

    private void MakeTransparent(Material material)
    {
        SetTransparent(material);
    }

    private Material FindMaterial(string materialName)
    {
        for (int i = 0; i < runtimeMaterials.Count; i++)
        {
            if (runtimeMaterials[i] != null && runtimeMaterials[i].name == materialName)
            {
                return runtimeMaterials[i];
            }
        }
        return null;
    }

    private void OnDestroy()
    {
        if (leftWingSprite != null) Destroy(leftWingSprite);
        if (rightWingSprite != null) Destroy(rightWingSprite);

        for (int i = 0; i < runtimeMaterials.Count; i++)
        {
            if (runtimeMaterials[i] != null)
            {
                Destroy(runtimeMaterials[i]);
            }
        }
        for (int i = 0; i < runtimeMeshes.Count; i++)
        {
            if (runtimeMeshes[i] != null)
            {
                Destroy(runtimeMeshes[i]);
            }
        }
    }
}
