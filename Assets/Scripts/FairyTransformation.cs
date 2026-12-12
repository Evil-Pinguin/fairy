using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Character selection and fairy transformation for the FAYA prototype.
/// Keys 1 and 2 choose separate heroes; selecting Anna reveals her through a short pink aura.
/// </summary>
public sealed class FairyTransformation : MonoBehaviour
{
    private const float SequenceDuration = 5f;
    private const float AnnaRevealDuration = 0.82f;
    private const float AnnaRevealSwitchTime = 0.45f;
    private const string AnnaSceneObjectName = "Animation_Walking_withSkin (1)";
    // Keep the heroine framed over her right shoulder during the magic strike.
    private const float EndingCameraOrbit = 0.22f;

    private readonly List<LineRenderer> circleLines = new List<LineRenderer>();
    private readonly List<LineRenderer> energyThreads = new List<LineRenderer>();
    private readonly List<LineRenderer> transformationBands = new List<LineRenderer>();
    private readonly List<LineRenderer> awakeningShockwaveRings = new List<LineRenderer>();
    private readonly List<Material> ownedMaterials = new List<Material>();

    private Player player;
    private CharacterController characterController;
    private FairyMagic fairyMagic;
    private ProceduralHeroine heroine;
    private Transform startingHeroVisualRoot;
    private Transform annaVisualRoot;
    private Transform annaHandAnchor;
    private GameHUD hud;
    private ThirdPersonCamera cameraRig;
    private Camera viewCamera;

    private Transform fxRoot;
    private Transform circleRoot;
    private Transform coreTransform;
    private Transform flashTransform;
    private Renderer coreRenderer;
    private Renderer flashRenderer;
    private Light coreLight;
    private ParticleSystem ambientMotes;
    private ParticleSystem burstParticles;
    private Material lineMaterial;
    private Material particleMaterial;
    private Material coreMaterial;
    private Material flashMaterial;

    private bool isPlaying;
    private Animator transformationAnimator;
    private bool transformationAnimatorWasEnabled;
    private bool transformationRigCached;
    private readonly Transform[] transformationBones = new Transform[7];
    private readonly Quaternion[] transformationBoneRestRotations = new Quaternion[7];
    public bool IsPlaying => isPlaying;
    private bool hasTransformed;
    private bool atmosphereCaptured;
    private bool originalFogEnabled;
    private FogMode originalFogMode;
    private float originalFogStart;
    private float originalFogEnd;
    private Color originalFogColor;
    private float originalAmbientIntensity;
    private Light sceneSun;
    private float originalSunIntensity;
    private Color originalSunColor;

    private void Awake()
    {
        if (GetComponent<Player>() == null || GetComponent<ProceduralHeroine>() == null)
        {
            Debug.LogError("FairyTransformation requires Player and ProceduralHeroine components on the same GameObject.", this);
            enabled = false;
            return;
        }

        player = GetComponent<Player>();
        characterController = GetComponent<CharacterController>();
        fairyMagic = GetComponent<FairyMagic>();
        heroine = GetComponent<ProceduralHeroine>();
        hud = FindObjectOfType<GameHUD>();
        cameraRig = FindObjectOfType<ThirdPersonCamera>();
        viewCamera = Camera.main;
        annaVisualRoot = FindAnnaSceneVisual();
        if (annaVisualRoot != null && (player == null || player.VisualRoot != annaVisualRoot))
        {
            annaVisualRoot.gameObject.SetActive(false);
        }
        else if (annaVisualRoot == null)
        {
            Debug.LogWarning("FairyTransformation could not find the Anna model '" + AnnaSceneObjectName + "' in the loaded scene.", this);
        }
        BuildEffects();
        if (GetComponent<TrueAwakening>() == null) gameObject.AddComponent<TrueAwakening>();
    }

    private void Start()
    {
        if (player != null && heroine != null)
        {
            startingHeroVisualRoot = heroine.VisualRoot;
            player.SetVisualRoot(startingHeroVisualRoot);
            player.SetCharacterForm("Фая", false);
        }

        if (fairyMagic != null && heroine != null)
        {
            fairyMagic.SetHandAnchor(heroine.RightPalmAnchor);
        }
    }

    private Transform FindAnnaSceneVisual()
    {
        GameObject directMatch = GameObject.Find(AnnaSceneObjectName);
        if (directMatch != null)
        {
            return directMatch.transform;
        }

        Transform[] sceneTransforms = FindObjectsOfType<Transform>(true);
        for (int i = 0; i < sceneTransforms.Length; i++)
        {
            if (sceneTransforms[i] != null &&
                string.Equals(sceneTransforms[i].name, AnnaSceneObjectName, System.StringComparison.OrdinalIgnoreCase))
            {
                return sceneTransforms[i];
            }
        }

        return null;
    }

    private void SelectStartingHero()
    {
        if (player == null || startingHeroVisualRoot == null)
        {
            Debug.LogWarning("The starting hero model is not available for selection.", this);
            return;
        }

        player.SetVisualRoot(startingHeroVisualRoot);
        player.SetCharacterForm("Фая", false);
        player.SetFairyFormActive(hasTransformed);
        if (fairyMagic != null && heroine != null)
        {
            fairyMagic.SetHandAnchor(heroine.RightPalmAnchor);
        }
    }

    private bool SelectAnnaModel()
    {
        if (player == null || annaVisualRoot == null)
        {
            Debug.LogError("Anna cannot appear because her scene model is missing.", this);
            return false;
        }

        if (annaVisualRoot.parent != transform)
        {
            annaVisualRoot.SetParent(transform, false);
        }
        annaVisualRoot.localPosition = Vector3.zero;
        annaVisualRoot.localRotation = Quaternion.identity;
        annaVisualRoot.gameObject.name = "Анна";

        player.SetVisualRoot(annaVisualRoot);
        player.SetCharacterForm("Анна", true);
        // Anna is a mage, not a fairy: she can charge spells, but cannot fly or reveal wings.
        player.SetFairyFormActive(false);
        if (fairyMagic != null)
        {
            fairyMagic.SetHandAnchor(FindOrCreateAnnaHandAnchor(annaVisualRoot));
        }

        return true;
    }

    private Transform FindOrCreateAnnaHandAnchor(Transform annaRoot)
    {
        if (annaHandAnchor != null)
        {
            return annaHandAnchor;
        }

        Transform rightHand = null;
        Transform[] bones = annaRoot.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < bones.Length; i++)
        {
            string boneName = bones[i].name;
            int separator = Mathf.Max(boneName.LastIndexOf(':'), boneName.LastIndexOf('_'));
            string shortName = separator >= 0 ? boneName.Substring(separator + 1) : boneName;
            if (string.Equals(shortName, "RightHand", System.StringComparison.OrdinalIgnoreCase))
            {
                rightHand = bones[i];
                break;
            }
        }

        GameObject anchorObject = new GameObject("Anna - Right Palm Magic Anchor");
        annaHandAnchor = anchorObject.transform;
        annaHandAnchor.SetParent(rightHand != null ? rightHand : annaRoot, false);
        annaHandAnchor.localPosition = rightHand != null
            ? new Vector3(0f, 0.015f, 0.025f)
            : new Vector3(0.32f, 1.05f, 0.08f);
        return annaHandAnchor;
    }

    private IEnumerator PlayAnnaSelectionAura()
    {
        if (player == null || annaVisualRoot == null)
        {
            Debug.LogError("Anna cannot be selected because her scene model is missing.", this);
            yield break;
        }
        if (player.VisualRoot == annaVisualRoot)
        {
            yield break;
        }

        isPlaying = true;
        bool playerWasEnabled = player.enabled;
        bool magicWasEnabled = fairyMagic != null && fairyMagic.enabled;
        bool controllerWasEnabled = characterController != null && characterController.enabled;
        if (player != null) player.enabled = false;
        if (fairyMagic != null) fairyMagic.enabled = false;
        if (characterController != null) characterController.enabled = false;

        EmitFinalBurst(0f);
        float elapsed = 0f;
        bool annaSelected = false;
        while (elapsed < AnnaRevealDuration)
        {
            float progress = Mathf.Clamp01(elapsed / AnnaRevealDuration);
            UpdateAnnaSelectionAura(progress);
            if (!annaSelected && progress >= AnnaRevealSwitchTime)
            {
                annaSelected = SelectAnnaModel();
            }

            elapsed += Time.deltaTime;
            yield return null;
        }

        UpdateAnnaSelectionAura(1f);
        if (flashRenderer != null)
        {
            flashRenderer.enabled = false;
        }
        if (characterController != null) characterController.enabled = controllerWasEnabled;
        if (player != null) player.enabled = playerWasEnabled;
        if (player != null) player.SetCinematicInvulnerable(false);
        if (fairyMagic != null) fairyMagic.enabled = magicWasEnabled;
        isPlaying = false;
    }

    private void UpdateAnnaSelectionAura(float progress)
    {
        if (flashTransform == null || flashRenderer == null)
        {
            return;
        }

        float expansion = Ease(progress, 0f, 0.42f);
        float fade = 1f - Ease(progress, 0.36f, 1f);
        flashTransform.position = transform.position + Vector3.up;
        flashTransform.localScale = Vector3.one * Mathf.Lerp(0.08f, 3.25f, expansion);
        flashRenderer.enabled = fade > 0.008f;
        if (flashMaterial != null)
        {
            flashMaterial.color = new Color(1f, 0.40f, 0.74f, 0.46f * fade);
            flashMaterial.SetColor("_EmissionColor", new Color(1.4f, 0.08f, 0.66f, 2.4f * fade));
        }
    }

    private void Update()
    {
        if (isPlaying)
        {
            return;
        }

        // Only block transformation while DARK FAYA owns the camera for her reveal cutscene.
        // IsEncounterStarted stays true after the player leaves the corrupted area, so it must
        // not be used as a permanent transformation lock.
        DarkFayaEncounter encounter = FindObjectOfType<DarkFayaEncounter>();
        if (encounter != null && encounter.IsCutscenePlaying)
        {
            return;
        }

        if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2))
        {
            StartCoroutine(PlayAnnaSelectionAura());
            return;
        }
        if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1))
        {
            SelectStartingHero();
            return;
        }
        if (!hasTransformed && player != null && player.VisualRoot == startingHeroVisualRoot &&
            Input.GetKeyDown(KeyCode.T))
        {
            StartCoroutine(PlayTransformation());
        }
    }

    private IEnumerator PlayTransformation()
    {
        isPlaying = true;
        hasTransformed = true;
        if (player != null) player.SetCinematicInvulnerable(true);

        Vector3 startingPosition = transform.position;
        float startingGroundY = startingPosition.y;
        float startingYaw = cameraRig != null ? cameraRig.Yaw : 0f;
        float startingPitch = cameraRig != null ? cameraRig.Pitch : 17f;
        float startingDistance = cameraRig != null ? cameraRig.Distance : 8f;
        float startingFov = viewCamera != null ? viewCamera.fieldOfView : 60f;
        Quaternion startingRotation = transform.rotation;
        float frontFacingYaw = startingRotation.eulerAngles.y + 200f;

        bool playerWasEnabled = player != null && player.enabled;
        bool magicWasEnabled = fairyMagic != null && fairyMagic.enabled;
        bool hudWasEnabled = hud != null && hud.enabled;
        bool controllerWasEnabled = characterController != null && characterController.enabled;
        bool cursorWasVisible = Cursor.visible;

        CacheAndPauseTransformationRig();

        if (player != null) player.enabled = false;
        if (fairyMagic != null) fairyMagic.enabled = false;
        if (hud != null) hud.enabled = false;
        Cursor.visible = false;
        if (characterController != null) characterController.enabled = false;
        if (cameraRig != null) cameraRig.BeginCinematicOrbit();

        CaptureAndDimAtmosphere();
        if (ambientMotes != null) ambientMotes.Play(true);

        if (heroine != null)
        {
            heroine.SetCharacterVisible(true);
            heroine.SetArmPose(0f);
            heroine.SetFairyBlend(0f);
            heroine.SetWingReveal(0f);
        }

        float elapsed = 0f;
        bool burstEmitted = false;
        bool wingClimaxTriggered = false;
        while (elapsed < SequenceDuration)
        {
            float t = elapsed;
            // Existing VFX choreography was authored on a 10-second timeline.
            // Retiming this clock preserves its authored curves while the complete scene lasts 3 seconds.
            float fxTime = t * (10f / SequenceDuration);
            float progress = Mathf.Clamp01(t / SequenceDuration);
            float ascent = Ease(fxTime, 2.45f, 3.85f);
            float descent = Ease(fxTime, 7.15f, 8.45f);
            float lift = 0.78f * ascent * (1f - descent);
            transform.position = startingPosition + Vector3.up * lift;

            float cameraOrbit = Ease(fxTime, 1.0f, 3.2f) * (1f - (1f - EndingCameraOrbit) * Ease(fxTime, 7.0f, 9.25f));
            float cinematicZoom = cameraOrbit * (1f - Ease(fxTime, 8.4f, 9.75f));
            if (cameraRig != null)
            {
                cameraRig.SetCinematicOrbit(
                    Mathf.LerpAngle(startingYaw, frontFacingYaw, cameraOrbit),
                    Mathf.Lerp(startingPitch, 21f, cameraOrbit),
                    Mathf.Lerp(startingDistance, 6.2f, cinematicZoom));
            }

            float outfitBlend = Ease(fxTime, 3.65f, 6.3f);
            float wingReveal = Ease(fxTime, 4.05f, 6.82f);
            float armPose = Ease(fxTime, 1.7f, 4.25f);
            float wind = Ease(fxTime, 1.2f, 2.0f) * (1f - Ease(fxTime, 8.0f, 9.5f));

            if (heroine != null)
            {
                heroine.SetFairyBlend(outfitBlend);
                heroine.SetWingReveal(wingReveal);
                heroine.SetArmPose(armPose);
                heroine.SetWindIntensity(wind, fxTime);
            }

            float bodyPose = Ease(progress, 0.08f, 0.48f) * (1f - 0.12f * Ease(progress, 0.78f, 1f));
            ApplyTransformationRigPose(bodyPose, progress);

            float awakening = Ease(fxTime, 1.05f, 2.05f);
            float heartbeat = 0.62f + 0.38f * Mathf.Sin(Mathf.Max(0f, fxTime - 1.05f) * 8.6f);
            float flash = FlashEnvelope(fxTime);
            UpdateCore(fxTime, lift, awakening, heartbeat, flash);
            UpdateFlash(fxTime, lift, flash);
            UpdateAwakeningShockwave(fxTime, lift);

            float sigilOpacity = Ease(fxTime, 1.65f, 2.3f) * (1f - Ease(fxTime, 8.0f, 9.2f));
            UpdateMagicCircle(fxTime, startingGroundY, sigilOpacity);

            float ribbonOpacity = Ease(fxTime, 1.25f, 2.05f) * (1f - Ease(fxTime, 6.7f, 7.55f));
            UpdateEnergyThreads(fxTime, ribbonOpacity);
            UpdateTransformationBands(fxTime);

            if (ambientMotes != null)
            {
                ambientMotes.transform.position = transform.position + Vector3.up * 0.95f;
                ParticleSystem.EmissionModule emission = ambientMotes.emission;
                emission.rateOverTime = Mathf.Lerp(2f, 26f, Ease(fxTime, 0.15f, 4.2f)) *
                    (1f - 0.55f * Ease(fxTime, 7.5f, 9.2f));
            }

            if (!wingClimaxTriggered && fxTime >= 6.36f)
            {
                wingClimaxTriggered = true;
                if (cameraRig != null)
                {
                    cameraRig.AddCameraShake(0.16f, 0.52f);
                    cameraRig.AddImpactZoom(0.85f, 0.58f);
                }
            }

            if (!burstEmitted && fxTime >= 6.4f)
            {
                EmitFinalBurst(lift);
                burstEmitted = true;
            }

            if (viewCamera != null)
            {
                viewCamera.fieldOfView = Mathf.Lerp(startingFov, 46f, cinematicZoom);
                viewCamera.fieldOfView = Mathf.Lerp(viewCamera.fieldOfView, 54f, flash * 0.3f);
            }

            UpdateAtmosphere(fxTime);
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        transform.position = startingPosition;
        transform.rotation = startingRotation;
        if (heroine != null)
        {
            heroine.SetCharacterVisible(true);
            heroine.SetFairyBlend(1f);
            heroine.SetWingReveal(1f);
            heroine.SetArmPose(1f);
            heroine.SetWindIntensity(0.08f, 10f);
        }

        if (viewCamera != null) viewCamera.fieldOfView = startingFov;
        if (cameraRig != null)
        {
            float endingYaw = Mathf.LerpAngle(startingYaw, frontFacingYaw, EndingCameraOrbit);
            float endingPitch = Mathf.Lerp(startingPitch, 21f, EndingCameraOrbit);
            cameraRig.EndCinematicOrbit(endingYaw, endingPitch, startingDistance);
        }

        RestoreAtmosphere();
        if (ambientMotes != null)
            ambientMotes.Stop(true, ParticleSystemStopBehavior.StopEmitting);

        RestoreTransformationRig();
        if (player != null) player.SetFairyFormActive(true);
        if (characterController != null) characterController.enabled = controllerWasEnabled;
        if (player != null) player.enabled = playerWasEnabled;
        if (fairyMagic != null) fairyMagic.enabled = magicWasEnabled;
        if (hud != null) hud.enabled = hudWasEnabled;
        Cursor.visible = cursorWasVisible;
        isPlaying = false;
    }

    private void CacheAndPauseTransformationRig()
    {
        Transform visualRoot = player != null && player.VisualRoot != null ? player.VisualRoot : transform;
        transformationAnimator = visualRoot.GetComponentInChildren<Animator>(true);
        transformationAnimatorWasEnabled = transformationAnimator != null && transformationAnimator.enabled;

        if (transformationAnimator != null && transformationAnimator.avatar != null && transformationAnimator.isHuman)
        {
            transformationBones[0] = transformationAnimator.GetBoneTransform(HumanBodyBones.Spine);
            transformationBones[1] = transformationAnimator.GetBoneTransform(HumanBodyBones.Chest);
            transformationBones[2] = transformationAnimator.GetBoneTransform(HumanBodyBones.Head);
            transformationBones[3] = transformationAnimator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            transformationBones[4] = transformationAnimator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            transformationBones[5] = transformationAnimator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            transformationBones[6] = transformationAnimator.GetBoneTransform(HumanBodyBones.RightLowerArm);
        }

        if (transformationBones[0] == null) transformationBones[0] = FindRigBone(visualRoot, "spine2", "spine1", "spine");
        if (transformationBones[1] == null) transformationBones[1] = FindRigBone(visualRoot, "chest", "spine2", "upperchest");
        if (transformationBones[2] == null) transformationBones[2] = FindRigBone(visualRoot, "head");
        if (transformationBones[3] == null) transformationBones[3] = FindRigBone(visualRoot, "leftupperarm", "leftarm");
        if (transformationBones[4] == null) transformationBones[4] = FindRigBone(visualRoot, "rightupperarm", "rightarm");
        if (transformationBones[5] == null) transformationBones[5] = FindRigBone(visualRoot, "leftforearm", "leftlowerarm");
        if (transformationBones[6] == null) transformationBones[6] = FindRigBone(visualRoot, "rightforearm", "rightlowerarm");

        for (int i = 0; i < transformationBones.Length; i++)
        {
            transformationBoneRestRotations[i] = transformationBones[i] != null
                ? transformationBones[i].localRotation
                : Quaternion.identity;
        }
        transformationRigCached = true;

        // Pause the imported idle/locomotion animator while the cinematic pose drives its bones.
        if (transformationAnimator != null) transformationAnimator.enabled = false;
    }

    private Transform FindRigBone(Transform root, params string[] suffixes)
    {
        if (root == null) return null;
        Transform[] nodes = root.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < nodes.Length; i++)
        {
            string normalized = nodes[i].name.Replace(":", "").Replace("_", "").Replace(" ", "").ToLowerInvariant();
            for (int j = 0; j < suffixes.Length; j++)
            {
                if (normalized.EndsWith(suffixes[j])) return nodes[i];
            }
        }
        return null;
    }

    private void ApplyTransformationRigPose(float amount, float progress)
    {
        if (!transformationRigCached) return;
        float pose = Mathf.Clamp01(amount);
        float flourish = Mathf.Sin(Mathf.Clamp01(progress) * Mathf.PI);

        SetTransformationBone(0, Quaternion.Euler(-7f * pose, 0f, 0f));
        SetTransformationBone(1, Quaternion.Euler(-5f * pose - 2f * flourish, 0f, 0f));
        SetTransformationBone(2, Quaternion.Euler(3f * pose, 0f, 2f * flourish));
        SetTransformationBone(3, Quaternion.Euler(0f, 0f, -78f * pose));
        SetTransformationBone(4, Quaternion.Euler(0f, 0f, 78f * pose));
        SetTransformationBone(5, Quaternion.Euler(0f, 0f, -18f * pose));
        SetTransformationBone(6, Quaternion.Euler(0f, 0f, 18f * pose));
    }

    private void SetTransformationBone(int index, Quaternion offset)
    {
        Transform bone = transformationBones[index];
        if (bone != null) bone.localRotation = transformationBoneRestRotations[index] * offset;
    }

    private void RestoreTransformationRig()
    {
        if (!transformationRigCached) return;
        for (int i = 0; i < transformationBones.Length; i++)
        {
            if (transformationBones[i] != null)
                transformationBones[i].localRotation = transformationBoneRestRotations[i];
        }
        if (transformationAnimator != null)
            transformationAnimator.enabled = transformationAnimatorWasEnabled;
        transformationRigCached = false;
    }

    private void BuildEffects()
    {
        GameObject fxObject = new GameObject("FAYA - Transformation Effects");
        fxRoot = fxObject.transform;
        fxRoot.SetParent(transform, false);

        lineMaterial = CreateLineMaterial("FAYA - pink aura filaments");
        particleMaterial = CreateParticleMaterial();
        coreMaterial = CreateStandardMaterial("FAYA - awakening heart", new Color(0.34f, 0.76f, 1f, 1f), new Color(0.08f, 0.48f, 1.35f, 1f));
        flashMaterial = CreateStandardMaterial("FAYA - pink transformation aura", new Color(0.72f, 0.90f, 1f, 0f), new Color(0.22f, 0.62f, 1.4f, 1f));
        MakeTransparent(flashMaterial);

        CreateMagicCircle();
        CreateEnergyThreads();
        CreateTransformationBands();
        CreateAwakeningShockwave();
        CreateCore();
        CreateFlash();
        ambientMotes = CreateParticleSystem("Gathering ether motes", true);
        burstParticles = CreateParticleSystem("Transformation particle burst", false);
    }

    private void CreateMagicCircle()
    {
        GameObject circleObject = new GameObject("Rotating invocation sigil");
        circleRoot = circleObject.transform;
        circleRoot.SetParent(fxRoot, false);

        CreateRing("Inner sigil", 0.73f, 0.026f);
        CreateRing("Middle sigil", 1.05f, 0.018f);
        CreateRing("Outer sigil", 1.48f, 0.024f);

        const int glyphCount = 16;
        for (int i = 0; i < glyphCount; i++)
        {
            float angle = i * Mathf.PI * 2f / glyphCount;
            float radius = i % 2 == 0 ? 1.30f : 1.22f;
            Vector3 radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            Vector3 tangent = new Vector3(-Mathf.Sin(angle), 0f, Mathf.Cos(angle));
            Vector3 center = radial * radius;
            Vector3[] glyphPoints =
            {
                center - tangent * 0.075f + radial * 0.06f + Vector3.up * 0.018f,
                center + tangent * 0.018f + Vector3.up * 0.018f,
                center + tangent * 0.075f - radial * 0.045f + Vector3.up * 0.018f,
                center - tangent * 0.02f - radial * 0.09f + Vector3.up * 0.018f
            };
            CreateSigilLine("Glyph " + i, glyphPoints, 0.016f);
        }
    }

    private void CreateRing(string name, float radius, float width)
    {
        LineRenderer ring = CreateLine(name, circleRoot, 81, false, width);
        ring.loop = true;
        for (int i = 0; i < 81; i++)
        {
            float angle = i * Mathf.PI * 2f / 80f;
            ring.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, 0.018f, Mathf.Sin(angle) * radius));
        }
        circleLines.Add(ring);
    }

    private void CreateSigilLine(string name, Vector3[] points, float width)
    {
        LineRenderer line = CreateLine(name, circleRoot, points.Length, false, width);
        for (int i = 0; i < points.Length; i++) line.SetPosition(i, points[i]);
        circleLines.Add(line);
    }

    private void CreateEnergyThreads()
    {
        for (int i = 0; i < 4; i++)
        {
            LineRenderer thread = CreateLine("Orbiting energy thread " + i, fxRoot, 38, true, i == 0 ? 0.026f : 0.018f);
            energyThreads.Add(thread);
        }
    }

    private void CreateTransformationBands()
    {
        for (int i = 0; i < 2; i++)
        {
            LineRenderer band = CreateLine("Clothing transformation wave " + i, fxRoot, 49, true, i == 0 ? 0.034f : 0.021f);
            band.loop = true;
            transformationBands.Add(band);
        }
    }

    private void CreateAwakeningShockwave()
    {
        for (int ringIndex = 0; ringIndex < 3; ringIndex++)
        {
            GameObject ringObject = new GameObject("Awakening shockwave " + ringIndex);
            ringObject.transform.SetParent(fxRoot, false);
            LineRenderer ring = ringObject.AddComponent<LineRenderer>();
            ring.useWorldSpace = false;
            ring.loop = true;
            ring.positionCount = 65;
            ring.startWidth = 0.042f - ringIndex * 0.006f;
            ring.endWidth = 0.009f;
            ring.sharedMaterial = lineMaterial;
            ring.shadowCastingMode = ShadowCastingMode.Off;
            ring.receiveShadows = false;
            ring.enabled = false;
            awakeningShockwaveRings.Add(ring);
        }
    }

    private void UpdateAwakeningShockwave(float time, float lift)
    {
        for (int ringIndex = 0; ringIndex < awakeningShockwaveRings.Count; ringIndex++)
        {
            LineRenderer ring = awakeningShockwaveRings[ringIndex];
            if (ring == null) continue;

            float progress = (time - 6.28f - ringIndex * 0.16f) / 1.05f;
            bool active = progress > 0f && progress < 1f;
            ring.enabled = active;
            if (!active) continue;

            float eased = Mathf.SmoothStep(0f, 1f, progress);
            float radius = Mathf.Lerp(0.18f, 2.45f, eased);
            float alpha = Mathf.Sin(progress * Mathf.PI) * 0.82f;
            Color tint = ringIndex == 1
                ? new Color(0.56f, 0.86f, 1f, alpha)
                : new Color(1f, 0.38f, 0.78f, alpha);
            ring.startColor = tint;
            ring.endColor = new Color(0.72f, 0.56f, 1f, alpha * 0.18f);

            for (int point = 0; point < ring.positionCount; point++)
            {
                float angle = point * Mathf.PI * 2f / (ring.positionCount - 1);
                ring.SetPosition(point, new Vector3(
                    Mathf.Cos(angle) * radius,
                    0.72f + lift * 0.45f + ringIndex * 0.045f,
                    Mathf.Sin(angle) * radius));
            }
        }
    }

    private void UpdateTransformationBands(float time)
    {
        for (int i = 0; i < transformationBands.Count; i++)
        {
            LineRenderer band = transformationBands[i];
            if (band == null) continue;

            float progress = (time - 3.72f) / 2.35f - i * 0.16f;
            bool active = progress > 0f && progress < 1f;
            band.enabled = active;
            if (!active) continue;

            float clamped = Mathf.Clamp01(progress);
            float glow = Mathf.Sin(clamped * Mathf.PI);
            float height = Mathf.Lerp(0.18f, 1.82f, clamped);
            float radius = i == 0 ? 0.48f : 0.56f;
            Color tint = i == 0 ? new Color(1f, 0.38f, 0.70f) : new Color(0.78f, 0.45f, 1f);
            band.startColor = new Color(tint.r, tint.g, tint.b, glow * 0.95f);
            band.endColor = new Color(tint.r, tint.g, tint.b, glow * 0.35f);

            for (int point = 0; point < band.positionCount; point++)
            {
                float angle = point * Mathf.PI * 2f / (band.positionCount - 1);
                Vector3 local = new Vector3(Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius);
                band.SetPosition(point, transform.TransformPoint(local));
            }
        }
    }

    private LineRenderer CreateLine(string name, Transform parent, int points, bool worldSpace, float width)
    {
        GameObject lineObject = new GameObject(name);
        lineObject.transform.SetParent(parent, false);
        LineRenderer line = lineObject.AddComponent<LineRenderer>();
        line.useWorldSpace = worldSpace;
        line.positionCount = points;
        line.startWidth = width;
        line.endWidth = width * 0.46f;
        line.sharedMaterial = lineMaterial;
        line.startColor = new Color(1f, 0.48f, 0.76f, 0f);
        line.endColor = new Color(0.78f, 0.38f, 1f, 0f);
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        return line;
    }

    private void CreateCore()
    {
        GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        core.name = "Heartbeat of the fairy";
        core.transform.SetParent(fxRoot, false);
        coreTransform = core.transform;
        coreTransform.localScale = Vector3.one * 0.08f;
        Collider collider = core.GetComponent<Collider>();
        if (collider != null) collider.enabled = false;
        coreRenderer = core.GetComponent<Renderer>();
        if (coreRenderer != null)
        {
            if (coreMaterial != null) coreRenderer.sharedMaterial = coreMaterial;
            coreRenderer.enabled = false;
        }
        coreLight = core.AddComponent<Light>();
        coreLight.type = LightType.Point;
        coreLight.color = new Color(0.38f, 0.78f, 1f, 1f);
        coreLight.range = 8f;
        coreLight.intensity = 0f;
        coreLight.shadows = LightShadows.None;
    }

    private void CreateFlash()
    {
        GameObject flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        flash.name = "Soft transformation flash";
        flash.transform.SetParent(fxRoot, false);
        flashTransform = flash.transform;
        flashTransform.localScale = Vector3.one * 0.1f;
        Collider collider = flash.GetComponent<Collider>();
        if (collider != null) collider.enabled = false;
        flashRenderer = flash.GetComponent<Renderer>();
        if (flashRenderer != null)
        {
            flashRenderer.sharedMaterial = flashMaterial;
            flashRenderer.shadowCastingMode = ShadowCastingMode.Off;
            flashRenderer.receiveShadows = false;
            flashRenderer.enabled = false;
        }
    }

    private ParticleSystem CreateParticleSystem(string objectName, bool looping)
    {
        GameObject particleObject = new GameObject(objectName);
        particleObject.transform.SetParent(fxRoot, false);
        ParticleSystem particles = particleObject.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule main = particles.main;
        // Disable automatic playback before configuring duration and other MainModule values.
        main.playOnAwake = false;
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        main.duration = 4f;
        main.loop = looping;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = looping ? 220 : 180;
        main.startLifetime = looping ? new ParticleSystem.MinMaxCurve(2.0f, 4.0f) : new ParticleSystem.MinMaxCurve(0.55f, 1.35f);
        main.startSpeed = looping ? new ParticleSystem.MinMaxCurve(0.08f, 0.42f) : new ParticleSystem.MinMaxCurve(1.6f, 4.2f);
        main.startSize = looping ? new ParticleSystem.MinMaxCurve(0.018f, 0.075f) : new ParticleSystem.MinMaxCurve(0.025f, 0.085f);
        main.startColor = new Color(0.68f, 0.86f, 1f, 0.90f);

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 0f;
        ParticleSystem.ShapeModule shape = particles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = looping ? 1.45f : 0.12f;
        shape.radiusThickness = looping ? 0.25f : 0f;

        ParticleSystem.ColorOverLifetimeModule colorOverLifetime = particles.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(new Color(0.54f, 0.84f, 1f), 0f), new GradientColorKey(new Color(0.68f, 0.58f, 1f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.88f, 0.18f), new GradientAlphaKey(0.55f, 0.72f), new GradientAlphaKey(0f, 1f) });
        colorOverLifetime.color = new ParticleSystem.MinMaxGradient(fade);

        ParticleSystemRenderer renderer = particles.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = particleMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        return particles;
    }

    private void UpdateCore(float time, float lift, float awakening, float heartbeat, float flash)
    {
        if (coreTransform == null)
        {
            return;
        }

        coreTransform.position = transform.position + Vector3.up * (1.17f + lift);
        float lingeringGlow = 1f - Ease(time, 8.2f, 9.15f);
        float size = Mathf.Lerp(0.01f, 0.22f, awakening) * (0.88f + heartbeat * 0.24f);
        size = Mathf.Lerp(size, 0.02f, Ease(time, 7.15f, 8.4f));
        coreTransform.localScale = Vector3.one * size;
        if (coreRenderer != null)
        {
            coreRenderer.enabled = size > 0.035f;
        }
        if (coreMaterial != null)
        {
            float glow = awakening * (0.5f + heartbeat * 1.4f) * lingeringGlow;
            coreMaterial.SetColor("_EmissionColor", new Color(1.1f, 0.06f, 0.42f, glow));
        }
        if (coreLight != null)
        {
            coreLight.intensity = (awakening * (1.6f + heartbeat * 2.4f) + flash * 6f) * lingeringGlow;
            coreLight.range = 5.5f + awakening * 4.5f + flash * 4f;
        }
    }

    private void UpdateFlash(float time, float lift, float strength)
    {
        if (flashTransform == null || flashRenderer == null)
        {
            return;
        }

        float expansion = Ease(time, 6.38f, 6.72f);
        flashTransform.position = transform.position + Vector3.up * (1.0f + lift);
        flashTransform.localScale = Vector3.one * Mathf.Lerp(0.08f, 4.4f, expansion);
        flashRenderer.enabled = strength > 0.008f;

        if (flashMaterial != null)
        {
            flashMaterial.color = new Color(1f, 0.48f, 0.76f, 0.46f * strength);
            flashMaterial.SetColor("_EmissionColor", new Color(1.4f, 0.10f, 0.66f, 2.3f * strength));
        }
    }

    private void UpdateMagicCircle(float time, float groundY, float opacity)
    {
        if (circleRoot == null)
        {
            return;
        }

        circleRoot.position = new Vector3(transform.position.x, groundY + 0.018f, transform.position.z);
        circleRoot.rotation = Quaternion.Euler(0f, time * 16f, 0f);
        for (int i = 0; i < circleLines.Count; i++)
        {
            LineRenderer line = circleLines[i];
            if (line == null) continue;
            line.enabled = opacity > 0.008f;
            float tint = (i % 3 == 0) ? 1f : 0.78f;
            Color color = new Color(1f * tint, 0.28f * tint, 0.62f * tint, opacity);
            line.startColor = color;
            line.endColor = new Color(0.64f, 0.62f, 1f, opacity * 0.76f);
        }
    }

    private void UpdateEnergyThreads(float time, float opacity)
    {
        Color[] palette =
        {
            new Color(0.30f, 0.72f, 1f),
            new Color(0.48f, 0.86f, 1f),
            new Color(0.62f, 0.54f, 1f),
            new Color(0.78f, 0.88f, 1f)
        };

        for (int i = 0; i < energyThreads.Count; i++)
        {
            LineRenderer line = energyThreads[i];
            if (line == null) continue;
            line.enabled = opacity > 0.008f;
            Color baseColor = palette[i % palette.Length];
            line.startColor = new Color(baseColor.r, baseColor.g, baseColor.b, opacity);
            line.endColor = new Color(baseColor.r, baseColor.g, baseColor.b, opacity * 0.22f);

            int count = line.positionCount;
            for (int point = 0; point < count; point++)
            {
                float p = point / (float)(count - 1);
                float angle = p * Mathf.PI * 4.5f + time * (i % 2 == 0 ? 2.4f : -2.0f) + i * Mathf.PI * 0.5f;
                float radius = 0.43f + 0.12f * Mathf.Sin(p * Mathf.PI);
                float y = 0.23f + p * 1.55f + 0.07f * Mathf.Sin(angle * 0.5f);
                Vector3 local = new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius);
                line.SetPosition(point, transform.TransformPoint(local));
            }
        }
    }

    private void EmitFinalBurst(float lift)
    {
        if (burstParticles == null)
        {
            return;
        }

        Vector3 center = transform.position + Vector3.up * (1.05f + lift);
        burstParticles.transform.position = center;
        burstParticles.Play(true);

        const int particleCount = 120;
        for (int i = 0; i < particleCount; i++)
        {
            Vector3 direction = Random.onUnitSphere;
            ParticleSystem.EmitParams emit = new ParticleSystem.EmitParams
            {
                position = center,
                velocity = direction * Random.Range(1.6f, 4.3f),
                startSize = Random.Range(0.025f, 0.09f),
                startLifetime = Random.Range(0.55f, 1.35f),
                startColor = Color.Lerp(new Color(0.34f, 0.76f, 1f, 1f), new Color(0.68f, 0.55f, 1f, 1f), Random.value)
            };
            burstParticles.Emit(emit, 1);
        }
    }

    private void CaptureAndDimAtmosphere()
    {
        originalFogEnabled = RenderSettings.fog;
        originalFogMode = RenderSettings.fogMode;
        originalFogStart = RenderSettings.fogStartDistance;
        originalFogEnd = RenderSettings.fogEndDistance;
        originalFogColor = RenderSettings.fogColor;
        originalAmbientIntensity = RenderSettings.ambientIntensity;
        sceneSun = RenderSettings.sun;
        if (sceneSun != null)
        {
            originalSunIntensity = sceneSun.intensity;
            originalSunColor = sceneSun.color;
        }
        atmosphereCaptured = true;

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 18f;
        RenderSettings.fogEndDistance = 58f;
    }

    private void UpdateAtmosphere(float time)
    {
        if (!atmosphereCaptured)
        {
            return;
        }

        float darken = Ease(time, 0f, 1.2f) * (1f - Ease(time, 7.25f, 9.6f));
        RenderSettings.ambientIntensity = Mathf.Lerp(originalAmbientIntensity, originalAmbientIntensity * 0.48f, darken);
        RenderSettings.fogStartDistance = Mathf.Lerp(originalFogStart, 18f, darken);
        RenderSettings.fogEndDistance = Mathf.Lerp(originalFogEnd, 58f, darken);
        RenderSettings.fogColor = Color.Lerp(originalFogColor, new Color(0.035f, 0.045f, 0.105f, 1f), darken * 0.88f);
        if (sceneSun != null)
        {
            sceneSun.intensity = Mathf.Lerp(originalSunIntensity, originalSunIntensity * 0.42f, darken);
            sceneSun.color = Color.Lerp(originalSunColor, new Color(0.47f, 0.56f, 0.75f, 1f), darken);
        }
    }

    private void RestoreAtmosphere()
    {
        if (!atmosphereCaptured)
        {
            return;
        }

        RenderSettings.fog = originalFogEnabled;
        RenderSettings.fogMode = originalFogMode;
        RenderSettings.fogStartDistance = originalFogStart;
        RenderSettings.fogEndDistance = originalFogEnd;
        RenderSettings.fogColor = originalFogColor;
        RenderSettings.ambientIntensity = originalAmbientIntensity;
        if (sceneSun != null)
        {
            sceneSun.intensity = originalSunIntensity;
            sceneSun.color = originalSunColor;
        }
        atmosphereCaptured = false;
    }

    private float FlashEnvelope(float time)
    {
        return Ease(time, 6.38f, 6.69f) * (1f - Ease(time, 6.88f, 7.28f));
    }

    private float Ease(float time, float start, float end)
    {
        float value = Mathf.Clamp01((time - start) / (end - start));
        return value * value * (3f - 2f * value);
    }

    private Material CreateLineMaterial(string name)
    {
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) return null;
        Material material = new Material(shader) { name = name, color = Color.white };
        ownedMaterials.Add(material);
        return material;
    }

    private Material CreateParticleMaterial()
    {
        Shader shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) return null;
        Material material = new Material(shader) { name = "FAYA - starlight particles", color = Color.white };
        ownedMaterials.Add(material);
        return material;
    }

    private Material CreateStandardMaterial(string name, Color color, Color emission)
    {
        Shader shader = Shader.Find("Standard");
        if (shader == null) return null;
        Material material = new Material(shader) { name = name, color = color };
        material.EnableKeyword("_EMISSION");
        material.SetColor("_EmissionColor", emission);
        ownedMaterials.Add(material);
        return material;
    }

    private void MakeTransparent(Material material)
    {
        if (material == null || !material.HasProperty("_Mode")) return;
        material.SetFloat("_Mode", 3f);
        material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        material.SetInt("_ZWrite", 0);
        material.DisableKeyword("_ALPHATEST_ON");
        material.EnableKeyword("_ALPHABLEND_ON");
        material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        material.renderQueue = 3000;
    }

    private void OnDisable()
    {
        RestoreTransformationRig();
        if (player != null) player.SetCinematicInvulnerable(false);
        isPlaying = false;
    }

    private void OnDestroy()
    {
        RestoreAtmosphere();
        for (int i = 0; i < ownedMaterials.Count; i++)
        {
            if (ownedMaterials[i] != null)
            {
                Destroy(ownedMaterials[i]);
            }
        }
    }
}
