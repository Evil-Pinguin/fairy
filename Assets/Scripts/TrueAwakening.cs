using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Beta-only True Awakening form, activated with Alpha3.
/// A cinematic reveal followed by a temporary spectral form.
/// </summary>
[DisallowMultipleComponent]
public sealed class TrueAwakening : MonoBehaviour
{
    private const float IntroDuration = 5f;
    private const float ActiveDuration = 45f;
    private const float OutroDuration = 1.8f;

    private const float AwakeningArtworkPixelsPerUnit = 400f;

    private static readonly Color Ice = new Color(0.72f, 0.84f, 1f, 1f);
    private static readonly Color Violet = new Color(0.58f, 0.24f, 0.92f, 1f);
    private static readonly Color StarGold = new Color(1f, 0.78f, 0.42f, 1f);

    private Player player;
    private FairyMagic magic;
    private ProceduralHeroine heroine;
    private FairyTransformation baseTransformation;
    private ThirdPersonCamera cameraRig;
    private Camera viewCamera;
    private CharacterController characterController;

    private Transform effectRoot;
    private Transform crownRoot;
    private Transform wingsRoot;
    private MeshRenderer crownRenderer;
    private MeshRenderer wingsRenderer;
    private Mesh crownMesh;
    private Mesh wingsMesh;
    private Material crownMaterial;
    private Material wingsMaterial;
    private Vector3 crownBasePosition;
    private Vector3 wingsBasePosition;
    private Vector3 crownBaseScale;
    private Vector3 wingsBaseScale;
    private Material glowMaterial;
    private Material awakeningBurstMaterial;
    private Light awakeningLight;
    private ParticleSystem starParticles;
    private ParticleSystem awakeningBurstParticles;
    private float visualIntensity;

    private bool playing;
    private bool awakened;
    private Canvas titleCanvas;
    private CanvasGroup titleCanvasGroup;
    private Text titleText;
    private readonly List<Renderer> appearanceRenderers = new List<Renderer>();
    private readonly List<Material[]> originalAppearanceMaterials = new List<Material[]>();
    private readonly List<Material[]> awakenedAppearanceMaterials = new List<Material[]>();
    private bool hybridAppearanceApplied;
    private float activeStartedAt;
    private float savedFov;
    private float savedYaw;
    private float savedPitch;
    private float savedDistance;
    private bool savedControllerEnabled;
    private bool savedCursorVisible;
    private bool atmosphereCaptured;
    private bool savedFog;
    private Color savedFogColor;
    private float savedAmbient;
    private Light savedSun;
    private float savedSunIntensity;
    private Color savedSunColor;
    private bool savedSunEnabled;

    public bool IsAwakened => awakened;
    public bool IsPlaying => playing;

    private void Awake()
    {
        player = GetComponent<Player>();
        magic = GetComponent<FairyMagic>();
        heroine = GetComponent<ProceduralHeroine>();
        baseTransformation = GetComponent<FairyTransformation>();
        characterController = GetComponent<CharacterController>();
        cameraRig = FindObjectOfType<ThirdPersonCamera>();
        viewCamera = Camera.main;
        BuildVisuals();
        BuildAwakeningTitle();
        SetVisualIntensity(0f);
    }

    private void Update()
    {
        if (playing) return;
        if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3))
        {
            if (!awakened && player != null && player.IsFairyFormActive &&
                !player.IsAnnaFormActive && player.VisualRoot != null &&
                (baseTransformation == null || !baseTransformation.IsPlaying) &&
                (heroine == null || player.VisualRoot == heroine.VisualRoot))
            {
                DarkFayaEncounter encounter = FindObjectOfType<DarkFayaEncounter>();
                if (encounter == null || !encounter.IsCutscenePlaying)
                    StartCoroutine(PlayAwakening());
            }
        }

        if (awakened)
        {
            float elapsed = Time.unscaledTime - activeStartedAt;
            float pulse = 0.86f + 0.14f * Mathf.Sin(elapsed * 2.8f);
            UpdateLivingEffects(elapsed, pulse);
            if (elapsed >= ActiveDuration)
                StartCoroutine(EndAwakening());
        }
    }

    private void BuildVisuals()
    {
        effectRoot = new GameObject("FAYA TRUE AWAKENING VFX").transform;
        effectRoot.SetParent(transform, false);
        effectRoot.localPosition = Vector3.zero;

        glowMaterial = CreateParticleMaterial("True Awakening - Star Sparkles", Color.white,
            "TrueAwakening/Star_Spark_Particle");
        awakeningBurstMaterial = CreateParticleMaterial("True Awakening - Generated Awakening Burst",
            Color.white, "TrueAwakening/Awakening_Burst_Particle");

        crownBasePosition = new Vector3(0f, 1.95f, 0f);
        crownRenderer = CreateTexturedArtwork("Crown of the First Star",
            "TrueAwakening/Crown", new Vector2(0.5f, 0.06f), crownBasePosition,
            new Vector2(0.55f, 0.55f), out crownMesh, out crownMaterial, out crownBaseScale);
        crownRoot = crownRenderer != null ? crownRenderer.transform : null;

        wingsBasePosition = new Vector3(0f, 1.48f, -0.22f);
        // The replacement has fewer source pixels; keep the awakening wings near their prior world height.
        wingsRenderer = CreateTexturedArtwork("Pearl Wings - True Awakening",
            "TrueAwakening/Wings", new Vector2(0.5f, 0.5f), wingsBasePosition,
            new Vector2(2f, 1.75f), out wingsMesh, out wingsMaterial, out wingsBaseScale);
        wingsRoot = wingsRenderer != null ? wingsRenderer.transform : null;

        GameObject lightObject = new GameObject("True Awakening Radiance");
        lightObject.transform.SetParent(effectRoot, false);
        lightObject.transform.localPosition = new Vector3(0f, 1.45f, 0f);
        awakeningLight = lightObject.AddComponent<Light>();
        awakeningLight.type = LightType.Point;
        awakeningLight.color = Ice;
        awakeningLight.range = 8f;
        awakeningLight.intensity = 0f;

        GameObject particleObject = new GameObject("Awakening Starfall Particles");
        particleObject.transform.SetParent(effectRoot, false);
        particleObject.transform.localPosition = new Vector3(0f, 1.2f, 0f);
        starParticles = particleObject.AddComponent<ParticleSystem>();
        ConfigureParticles(starParticles);
        starParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        GameObject burstObject = new GameObject("Awakening Starburst Particles");
        burstObject.transform.SetParent(effectRoot, false);
        awakeningBurstParticles = burstObject.AddComponent<ParticleSystem>();
        ConfigureAwakeningBurst(awakeningBurstParticles);
    }

    private MeshRenderer CreateTexturedArtwork(string objectName, string resourcePath,
        Vector2 normalizedPivot, Vector3 localPosition, Vector2 scaleMultiplier,
        out Mesh mesh, out Material material, out Vector3 artworkScale)
    {
        mesh = null;
        material = null;
        artworkScale = Vector3.one;

        Texture2D texture = Resources.Load<Texture2D>(resourcePath);
        if (texture == null)
        {
            Debug.LogWarning("[True Awakening] Missing artwork texture at Resources/" +
                resourcePath + ".png", this);
            return null;
        }

        material = CreateArtworkMaterial(objectName + " - Alpha Artwork", texture);
        if (material == null) return null;

        mesh = CreateArtworkQuadMesh(objectName + " - Textured Quad", normalizedPivot);
        artworkScale = new Vector3(
            texture.width / AwakeningArtworkPixelsPerUnit * scaleMultiplier.x,
            texture.height / AwakeningArtworkPixelsPerUnit * scaleMultiplier.y,
            1f);

        GameObject artwork = new GameObject(objectName);
        artwork.transform.SetParent(effectRoot, false);
        artwork.transform.localPosition = localPosition;
        artwork.transform.localScale = artworkScale;

        MeshFilter filter = artwork.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;
        MeshRenderer renderer = artwork.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.sortingOrder = 1;
        return renderer;
    }

    private Mesh CreateArtworkQuadMesh(string meshName, Vector2 normalizedPivot)
    {
        Mesh mesh = new Mesh { name = meshName };
        mesh.vertices = new[]
        {
            new Vector3(-normalizedPivot.x, -normalizedPivot.y, 0f),
            new Vector3(1f - normalizedPivot.x, -normalizedPivot.y, 0f),
            new Vector3(-normalizedPivot.x, 1f - normalizedPivot.y, 0f),
            new Vector3(1f - normalizedPivot.x, 1f - normalizedPivot.y, 0f)
        };
        mesh.uv = new[]
        {
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(0f, 1f),
            new Vector2(1f, 1f)
        };
        mesh.triangles = new[] { 0, 1, 2, 2, 1, 3, 0, 2, 1, 2, 3, 1 };
        mesh.normals = new[] { Vector3.forward, Vector3.forward, Vector3.forward, Vector3.forward };
        mesh.RecalculateBounds();
        return mesh;
    }

    private Material CreateArtworkMaterial(string name, Texture2D texture)
    {
        bool usesScriptableRenderPipeline =
            UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null;
        Shader shader = usesScriptableRenderPipeline
            ? Shader.Find("Universal Render Pipeline/Unlit")
            : Shader.Find("Unlit/Transparent");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null)
        {
            Debug.LogError("[True Awakening] No transparent artwork shader is available.", this);
            return null;
        }

        Material material = new Material(shader) { name = name, mainTexture = texture };
        if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
        if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
        if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
        if (material.HasProperty("_Blend")) material.SetFloat("_Blend", 0f);
        if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 0f);
        if (material.HasProperty("_SrcBlend"))
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (material.HasProperty("_DstBlend"))
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        if (material.HasProperty("_Cull")) material.SetFloat("_Cull", 2f);
        material.SetOverrideTag("RenderType", "Transparent");
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.EnableKeyword("_ALPHABLEND_ON");
        material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        return material;
    }

    private Material CreateParticleMaterial(string name, Color color,
        string resourcePath = "Ultimate/Star_Particle")
    {
        bool usesScriptableRenderPipeline =
            UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null;
        Shader shader = usesScriptableRenderPipeline
            ? Shader.Find("Universal Render Pipeline/Particles/Unlit")
            : Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null)
        {
            Debug.LogWarning("[True Awakening] No unlit sparkle shader is available.", this);
            return null;
        }

        Texture2D particleTexture = Resources.Load<Texture2D>(resourcePath);
        if (particleTexture == null)
            Debug.LogWarning("[True Awakening] Missing Resources/" + resourcePath + ".png.", this);

        Material material = new Material(shader)
        {
            name = name,
            color = color,
            mainTexture = particleTexture
        };
        if (particleTexture != null)
        {
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", particleTexture);
            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", particleTexture);
        }
        if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
        if (material.HasProperty("_Blend")) material.SetFloat("_Blend", 0f);
        if (material.HasProperty("_Mode")) material.SetFloat("_Mode", 2f);
        if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 0f);
        if (material.HasProperty("_SrcBlend"))
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        if (material.HasProperty("_DstBlend"))
            material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        if (material.HasProperty("_Cull")) material.SetFloat("_Cull", 0f);
        material.SetOverrideTag("RenderType", "Transparent");
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.EnableKeyword("_ALPHABLEND_ON");
        material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        return material;
    }

    private void ConfigureParticles(ParticleSystem system)
    {
        var main = system.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.8f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.2f);
        main.startColor = new ParticleSystem.MinMaxGradient(Ice, new Color(0.72f, 0.55f, 1f, 1f));
        main.maxParticles = 260;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = system.emission;
        emission.rateOverTime = 0f;
        // A spherical emitter and signed XYZ drift keep the star field from streaming upward only.
        var shape = system.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.62f;
        shape.radiusThickness = 0.9f;
        var velocity = system.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(-0.24f, 0.24f);
        velocity.y = new ParticleSystem.MinMaxCurve(-0.24f, 0.24f);
        velocity.z = new ParticleSystem.MinMaxCurve(-0.24f, 0.24f);
        Gradient particleFade = new Gradient();
        particleFade.SetKeys(
            new[]
            {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(Color.white, 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.9f, 0.12f),
                new GradientAlphaKey(0.72f, 0.72f),
                new GradientAlphaKey(0f, 1f)
            });
        var colorOverLifetime = system.colorOverLifetime;
        colorOverLifetime.enabled = true;
        colorOverLifetime.color = new ParticleSystem.MinMaxGradient(particleFade);
        var renderer = system.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = glowMaterial;
    }

    private void ConfigureAwakeningBurst(ParticleSystem system)
    {
        var main = system.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 1.5f;
        main.startLifetime = 0.9f;
        main.startSpeed = 0f;
        main.startSize = 0.18f;
        main.startColor = Color.white;
        main.maxParticles = 64;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;

        var emission = system.emission;
        emission.enabled = false;
        var shape = system.shape;
        shape.enabled = false;

        Gradient fade = new Gradient();
        fade.SetKeys(
            new[]
            {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(Color.white, 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.95f, 0.12f),
                new GradientAlphaKey(0.68f, 0.68f),
                new GradientAlphaKey(0f, 1f)
            });
        var colorOverLifetime = system.colorOverLifetime;
        colorOverLifetime.enabled = true;
        colorOverLifetime.color = new ParticleSystem.MinMaxGradient(fade);
        var sizeOverLifetime = system.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.55f), new Keyframe(0.14f, 1f),
            new Keyframe(0.72f, 0.78f), new Keyframe(1f, 0f)));

        var renderer = system.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = awakeningBurstMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private void EmitAwakeningBurst()
    {
        if (awakeningBurstParticles == null || !awakeningBurstParticles.gameObject.activeInHierarchy)
            return;

        Vector3 center = transform.position + Vector3.up * 1.25f;
        awakeningBurstParticles.transform.position = center;
        awakeningBurstParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        awakeningBurstParticles.Play(true);

        ParticleSystem.EmitParams centerFlash = new ParticleSystem.EmitParams
        {
            position = center,
            velocity = Vector3.up * 0.22f,
            startSize = 0.52f,
            startLifetime = 0.62f,
            startColor = Color.white,
            rotation = UnityEngine.Random.Range(-Mathf.PI, Mathf.PI)
        };
        awakeningBurstParticles.Emit(centerFlash, 1);

        const int particleCount = 36;
        for (int i = 0; i < particleCount; i++)
        {
            // Uniform 3D directions avoid a camera-facing line and make the burst scatter around FAYA.
            Vector3 direction = UnityEngine.Random.onUnitSphere;
            ParticleSystem.EmitParams emit = new ParticleSystem.EmitParams
            {
                position = center + UnityEngine.Random.insideUnitSphere * 0.12f,
                velocity = direction * UnityEngine.Random.Range(0.9f, 2.3f),
                startSize = UnityEngine.Random.Range(0.12f, 0.24f),
                startLifetime = UnityEngine.Random.Range(0.72f, 1.25f),
                startColor = Color.white,
                rotation = UnityEngine.Random.Range(-Mathf.PI, Mathf.PI)
            };
            awakeningBurstParticles.Emit(emit, 1);
        }
    }

    private IEnumerator PlayAwakening()
    {
        playing = true;
        awakened = false;

        bool playerWasEnabled = player.enabled;
        bool magicWasEnabled = magic != null && magic.enabled;
        savedControllerEnabled = characterController != null && characterController.enabled;
        savedCursorVisible = Cursor.visible;
        savedFov = viewCamera != null ? viewCamera.fieldOfView : 60f;
        savedYaw = cameraRig != null ? cameraRig.Yaw : 0f;
        savedPitch = cameraRig != null ? cameraRig.Pitch : 17f;
        savedDistance = cameraRig != null ? cameraRig.Distance : 8f;

        if (player != null)
        {
            player.SetCinematicInvulnerable(true);
            player.SetUltimateCinematicLock(true);
            player.enabled = false;
        }
        if (magic != null) magic.enabled = false;
        if (characterController != null) characterController.enabled = false;
        Cursor.visible = false;
        if (cameraRig != null) cameraRig.BeginCinematicOrbit();

        CaptureAtmosphere();
        if (starParticles != null) starParticles.Play(true);
        if (cameraRig != null)
        {
            cameraRig.AddCameraShake(0.12f, 0.6f);
            cameraRig.AddImpactZoom(0.75f, 0.8f);
        }

        float elapsed = 0f;
        bool awakeningBurstEmitted = false;
        while (elapsed < IntroDuration)
        {
            float t = Mathf.Clamp01(elapsed / IntroDuration);
            float reveal = Ease(t, 0.08f, 0.82f);
            float pulse = 0.75f + 0.25f * Mathf.Sin(elapsed * 12f);
            SetVisualIntensity(reveal);
            if (!awakeningBurstEmitted && reveal > 0.005f)
            {
                EmitAwakeningBurst();
                awakeningBurstEmitted = true;
            }
            UpdateLivingEffects(elapsed, pulse);
            if (cameraRig != null)
                cameraRig.SetCinematicOrbit(savedYaw + Mathf.Sin(t * Mathf.PI) * 32f,
                    Mathf.Lerp(savedPitch, 12f, reveal), Mathf.Lerp(savedDistance, savedDistance * 0.66f, reveal));
            if (viewCamera != null)
                viewCamera.fieldOfView = Mathf.Lerp(savedFov, savedFov - 13f, reveal);
            if (elapsed > 2.55f && cameraRig != null)
                cameraRig.AddCameraShake(0.055f, 0.18f);
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        SetVisualIntensity(1f);
        ApplyHybridAppearance();
        ShowAwakeningTitle();
        if (cameraRig != null)
        {
            cameraRig.AddCameraShake(0.32f, 0.72f);
            cameraRig.AddImpactZoom(1.25f, 0.8f);
            cameraRig.EndCinematicOrbit(savedYaw, savedPitch, savedDistance);
        }
        if (viewCamera != null) viewCamera.fieldOfView = savedFov;
        RestoreAtmosphere();

        if (characterController != null) characterController.enabled = savedControllerEnabled;
        if (player != null)
        {
            player.SetUltimateCinematicLock(false);
            player.enabled = playerWasEnabled;
            player.SetCinematicInvulnerable(false);
        }
        if (magic != null) magic.enabled = magicWasEnabled;
        Cursor.visible = savedCursorVisible;

        awakened = true;
        activeStartedAt = Time.unscaledTime;
        playing = false;
        yield return null;
    }

    private IEnumerator EndAwakening()
    {
        if (!awakened || playing) yield break;
        playing = true;
        awakened = false;

        bool playerWasEnabled = player != null && player.enabled;
        bool magicWasEnabled = magic != null && magic.enabled;
        if (player != null) player.SetUltimateCinematicLock(true);
        if (player != null) player.enabled = false;
        if (magic != null) magic.enabled = false;

        float elapsed = 0f;
        while (elapsed < OutroDuration)
        {
            float fade = 1f - Mathf.Clamp01(elapsed / OutroDuration);
            SetVisualIntensity(fade);
            UpdateLivingEffects(elapsed, fade);
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        SetVisualIntensity(0f);
        RestoreHybridAppearance();
        if (starParticles != null) starParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        if (awakeningBurstParticles != null)
            awakeningBurstParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        if (player != null)
        {
            player.SetUltimateCinematicLock(false);
            player.enabled = playerWasEnabled;
        }
        if (magic != null) magic.enabled = magicWasEnabled;
        playing = false;
    }

    private void UpdateLivingEffects(float time, float pulse)
    {
        float pulseValue = Mathf.Clamp01(pulse);
        if (viewCamera == null) viewCamera = Camera.main;

        ApplyArtworkPose(crownRoot,
            crownBasePosition + Vector3.up * (0.025f * Mathf.Sin(time * 1.7f)),
            crownBaseScale * (0.985f + 0.025f * pulseValue),
            Mathf.Sin(time * 1.15f) * 1.2f, true);

        float wingPulse = 1f + 0.025f * Mathf.Sin(time * 2.1f);
        ApplyArtworkPose(wingsRoot,
            wingsBasePosition + Vector3.up * (0.035f * Mathf.Sin(time * 1.9f + 0.3f)),
            new Vector3(wingsBaseScale.x * wingPulse,
                wingsBaseScale.y * (0.985f + 0.015f * pulseValue), wingsBaseScale.z),
            Mathf.Sin(time * 1.35f + 0.6f) * 1.1f, false);

        if (awakeningLight != null)
        {
            awakeningLight.color = Color.Lerp(Violet, StarGold, 0.22f + 0.18f * Mathf.Sin(time * 1.7f));
            awakeningLight.intensity = visualIntensity * (1.8f + pulseValue * 5.2f);
            awakeningLight.range = 7f + pulseValue * 5.5f;
        }
        if (starParticles != null)
        {
            var emission = starParticles.emission;
            emission.rateOverTime = visualIntensity * (18f + pulseValue * 54f);
            starParticles.transform.position = transform.position + Vector3.up * 1.1f;
        }
    }

    private void ApplyArtworkPose(Transform artwork, Vector3 localPosition,
        Vector3 localScale, float rollDegrees, bool faceCamera)
    {
        if (artwork == null) return;

        artwork.position = transform.TransformPoint(localPosition);
        artwork.localScale = localScale;
        if (faceCamera && viewCamera != null)
        {
            artwork.position -= viewCamera.transform.forward * 0.35f;
            Quaternion cameraFacing = Quaternion.LookRotation(
                -viewCamera.transform.forward, viewCamera.transform.up);
            artwork.rotation = cameraFacing * Quaternion.Euler(0f, 0f, rollDegrees);
        }
        else
        {
            // Keep wings mounted to the character's back, like the T-transformation wings.
            artwork.rotation = transform.rotation * Quaternion.Euler(0f, 0f, rollDegrees);
        }
    }

    private void SetVisualIntensity(float intensity)
    {
        visualIntensity = Mathf.Clamp01(intensity);
        bool shouldBeActive = visualIntensity > 0.005f;
        if (effectRoot != null && effectRoot.gameObject.activeSelf != shouldBeActive)
        {
            effectRoot.gameObject.SetActive(shouldBeActive);
            if (shouldBeActive && starParticles != null && !starParticles.isPlaying)
                starParticles.Play(true);
        }
        SetArtworkOpacity(crownMaterial, visualIntensity);
        SetArtworkOpacity(wingsMaterial, visualIntensity);
        if (awakeningLight != null)
            awakeningLight.intensity = visualIntensity * 5.7f;
        if (starParticles != null)
        {
            var emission = starParticles.emission;
            emission.rateOverTime = visualIntensity * 72f;
        }
    }

    private void SetArtworkOpacity(Material material, float opacity)
    {
        if (material == null) return;
        Color tint = new Color(1f, 1f, 1f, Mathf.Clamp01(opacity));
        if (material.HasProperty("_Color")) material.SetColor("_Color", tint);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", tint);
    }

    private void BuildAwakeningTitle()
    {
        GameObject canvasObject = new GameObject("TRUE AWAKENING - Title Canvas");
        titleCanvas = canvasObject.AddComponent<Canvas>();
        titleCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        titleCanvas.sortingOrder = 260;
        canvasObject.AddComponent<CanvasScaler>();
        canvasObject.AddComponent<GraphicRaycaster>();
        titleCanvasGroup = canvasObject.AddComponent<CanvasGroup>();
        titleCanvasGroup.alpha = 0f;
        canvasObject.SetActive(false);

        GameObject textObject = new GameObject("TRUE AWAKENING Title");
        textObject.transform.SetParent(canvasObject.transform, false);
        RectTransform rect = textObject.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.08f, 0.43f);
        rect.anchorMax = new Vector2(0.92f, 0.57f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        titleText = textObject.AddComponent<Text>();
        titleText.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        titleText.text = "TRUE AWAKENING";
        titleText.alignment = TextAnchor.MiddleCenter;
        titleText.fontSize = 58;
        titleText.fontStyle = FontStyle.Bold;
        titleText.color = new Color(0.92f, 0.88f, 1f, 1f);
        titleText.horizontalOverflow = HorizontalWrapMode.Overflow;
        titleText.verticalOverflow = VerticalWrapMode.Overflow;
        Outline outline = textObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.34f, 0.08f, 0.62f, 0.95f);
        outline.effectDistance = new Vector2(2.5f, -2.5f);
        Shadow shadow = textObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0.86f, 0.58f, 1f, 0.8f);
        shadow.effectDistance = new Vector2(0f, 0f);
    }

    private void ShowAwakeningTitle()
    {
        if (titleCanvas != null)
            StartCoroutine(AnimateAwakeningTitle());
    }

    private IEnumerator AnimateAwakeningTitle()
    {
        titleCanvas.gameObject.SetActive(true);
        float elapsed = 0f;
        const float duration = 2.35f;
        while (elapsed < duration && titleCanvasGroup != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float fadeIn = Ease(t, 0f, 0.16f);
            float fadeOut = 1f - Ease(t, 0.72f, 1f);
            titleCanvasGroup.alpha = fadeIn * fadeOut;
            float scale = 1f + 0.12f * (1f - Ease(t, 0f, 0.8f));
            titleText.rectTransform.localScale = Vector3.one * scale;
            yield return null;
        }
        if (titleCanvasGroup != null) titleCanvasGroup.alpha = 0f;
        if (titleCanvas != null) titleCanvas.gameObject.SetActive(false);
    }

    private void ApplyHybridAppearance()
    {
        RestoreHybridAppearance();
        if (player == null || player.VisualRoot == null) return;

        Renderer[] renderers = player.VisualRoot.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null || renderer is LineRenderer ||
                renderer is TrailRenderer || renderer is ParticleSystemRenderer) continue;

            Material[] originals = renderer.sharedMaterials;
            Material[] awakenedMaterials = new Material[originals.Length];
            bool hasMaterial = false;
            for (int j = 0; j < originals.Length; j++)
            {
                if (originals[j] == null) continue;
                Material clone = new Material(originals[j]);
                clone.name = originals[j].name + " (TRUE AWAKENING)";
                if (clone.HasProperty("_Color"))
                {
                    Color baseColor = clone.GetColor("_Color");
                    Color hybridTint = Color.Lerp(baseColor, new Color(0.66f, 0.54f, 0.88f, baseColor.a), 0.34f);
                    clone.SetColor("_Color", hybridTint);
                }
                if (clone.HasProperty("_EmissionColor"))
                {
                    clone.EnableKeyword("_EMISSION");
                    clone.SetColor("_EmissionColor", new Color(0.24f, 0.09f, 0.52f, 1f) * 1.8f);
                }
                awakenedMaterials[j] = clone;
                hasMaterial = true;
            }
            if (!hasMaterial) continue;
            appearanceRenderers.Add(renderer);
            originalAppearanceMaterials.Add(originals);
            awakenedAppearanceMaterials.Add(awakenedMaterials);
            renderer.sharedMaterials = awakenedMaterials;
        }
        hybridAppearanceApplied = true;
    }

    private void RestoreHybridAppearance()
    {
        if (!hybridAppearanceApplied && appearanceRenderers.Count == 0) return;
        for (int i = 0; i < appearanceRenderers.Count; i++)
        {
            Renderer renderer = appearanceRenderers[i];
            if (renderer != null) renderer.sharedMaterials = originalAppearanceMaterials[i];
            Material[] clones = awakenedAppearanceMaterials[i];
            for (int j = 0; j < clones.Length; j++)
                if (clones[j] != null) Destroy(clones[j]);
        }
        appearanceRenderers.Clear();
        originalAppearanceMaterials.Clear();
        awakenedAppearanceMaterials.Clear();
        hybridAppearanceApplied = false;
    }

    private void CaptureAtmosphere()
    {
        savedFog = RenderSettings.fog;
        savedFogColor = RenderSettings.fogColor;
        savedAmbient = RenderSettings.ambientIntensity;
        savedSun = RenderSettings.sun;
        savedSunEnabled = savedSun != null && savedSun.enabled;
        if (savedSun != null)
        {
            savedSunIntensity = savedSun.intensity;
            savedSunColor = savedSun.color;
        }
        atmosphereCaptured = true;
        RenderSettings.fog = true;
        RenderSettings.fogColor = new Color(0.018f, 0.012f, 0.055f, 1f);
        RenderSettings.ambientIntensity = 0.20f;
        if (savedSun != null) savedSun.intensity *= 0.35f;
    }

    private void RestoreAtmosphere()
    {
        if (!atmosphereCaptured) return;
        RenderSettings.fog = savedFog;
        RenderSettings.fogColor = savedFogColor;
        RenderSettings.ambientIntensity = savedAmbient;
        if (savedSun != null)
        {
            savedSun.intensity = savedSunIntensity;
            savedSun.color = savedSunColor;
            savedSun.enabled = savedSunEnabled;
        }
        atmosphereCaptured = false;
    }

    private float Ease(float value, float from, float to)
    {
        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, value));
    }

    private void OnDisable()
    {
        RestoreAtmosphere();
        RestoreHybridAppearance();
        SetVisualIntensity(0f);
        if (starParticles != null)
            starParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (awakeningBurstParticles != null)
            awakeningBurstParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (titleCanvas != null) titleCanvas.gameObject.SetActive(false);
        if (player != null) player.SetUltimateCinematicLock(false);
        if (player != null) player.SetCinematicInvulnerable(false);
    }

    private void OnDestroy()
    {
        RestoreAtmosphere();
        if (glowMaterial != null) Destroy(glowMaterial);
        if (awakeningBurstMaterial != null) Destroy(awakeningBurstMaterial);
        if (crownMaterial != null) Destroy(crownMaterial);
        if (wingsMaterial != null) Destroy(wingsMaterial);
        if (crownMesh != null) Destroy(crownMesh);
        if (wingsMesh != null) Destroy(wingsMesh);
        if (effectRoot != null) Destroy(effectRoot.gameObject);
    }
}
