using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Beta-only True Awakening form, activated with Alpha3.
/// A cinematic reveal followed by a temporary spectral form.
/// </summary>
[DisallowMultipleComponent]
public sealed class TrueAwakening : MonoBehaviour
{
    private const float IntroDuration = 3.6f;
    private const float ActiveDuration = 24f;
    private const float OutroDuration = 1.8f;
    private const float Cooldown = 45f;

    private static readonly Color Ice = new Color(0.52f, 0.84f, 1f, 1f);
    private static readonly Color Violet = new Color(0.62f, 0.48f, 1f, 1f);
    private static readonly Color StarGold = new Color(1f, 0.82f, 0.53f, 1f);

    private Player player;
    private FairyMagic magic;
    private ProceduralHeroine heroine;
    private FairyTransformation baseTransformation;
    private ThirdPersonCamera cameraRig;
    private Camera viewCamera;
    private CharacterController characterController;

    private Transform effectRoot;
    private Transform haloRoot;
    private Transform sigilRoot;
    private readonly List<LineRenderer> spectralWings = new List<LineRenderer>();
    private readonly List<LineRenderer> orbitRings = new List<LineRenderer>();
    private readonly List<LineRenderer> starRays = new List<LineRenderer>();
    private Material glowMaterial;
    private Material goldMaterial;
    private Light awakeningLight;
    private ParticleSystem starParticles;

    private bool playing;
    private bool awakened;
    private float nextAvailableAt;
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
        SetVisualIntensity(0f);
    }

    private void Update()
    {
        if (playing) return;
        if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3))
        {
            if (Time.time >= nextAvailableAt && player != null && player.IsFairyFormActive &&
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

        glowMaterial = CreateLineMaterial("True Awakening - Glacial Glow", Ice);
        goldMaterial = CreateLineMaterial("True Awakening - Star Gold", StarGold);

        haloRoot = new GameObject("Crown of the First Star").transform;
        haloRoot.SetParent(effectRoot, false);
        haloRoot.localPosition = new Vector3(0f, 2.18f, 0f);

        sigilRoot = new GameObject("Awakening Ground Constellation").transform;
        sigilRoot.SetParent(effectRoot, false);
        sigilRoot.localPosition = new Vector3(0f, 0.035f, 0f);

        CreateRing(haloRoot, "Crown Halo", 0.52f, 0.018f, goldMaterial, 96, orbitRings);
        CreateRing(haloRoot, "Crown Inner Halo", 0.39f, 0.009f, glowMaterial, 80, orbitRings);
        CreateRing(sigilRoot, "Ground Outer Circle", 2.7f, 0.026f, glowMaterial, 128, orbitRings);
        CreateRing(sigilRoot, "Ground Inner Circle", 1.95f, 0.014f, goldMaterial, 112, orbitRings);
        CreateRing(sigilRoot, "Ground Orbit", 2.35f, 0.012f, glowMaterial, 112, orbitRings);

        CreateStarRays(sigilRoot, 2.7f);
        CreateSpectralWings();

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
    }

    private void CreateSpectralWings()
    {
        for (int sideIndex = 0; sideIndex < 2; sideIndex++)
        {
            float side = sideIndex == 0 ? -1f : 1f;
            for (int layer = 0; layer < 3; layer++)
            {
                LineRenderer wing = CreateLine(effectRoot, "Spectral Wing " + sideIndex + " " + layer,
                    glowMaterial, 28, 0.035f - layer * 0.006f);
                wing.useWorldSpace = false;
                wing.startColor = new Color(Ice.r, Ice.g, Ice.b, 0f);
                wing.endColor = new Color(Violet.r, Violet.g, Violet.b, 0f);
                spectralWings.Add(wing);
                UpdateWingShape(wing, side, layer, 0f);
            }
        }
    }

    private void UpdateWingShape(LineRenderer wing, float side, int layer, float intensity)
    {
        float spread = 1.15f + layer * 0.43f;
        float height = 0.65f + layer * 0.28f;
        float depth = -0.22f - layer * 0.035f;
        for (int i = 0; i < wing.positionCount; i++)
        {
            float t = i / (float)(wing.positionCount - 1);
            float curve = Mathf.Sin(t * Mathf.PI);
            float x = side * (0.12f + spread * t);
            float y = 1.48f + height * curve + (t * 0.24f);
            float z = depth - 0.12f * curve + 0.06f * Mathf.Sin(t * Mathf.PI * 2f);
            wing.SetPosition(i, new Vector3(x, y, z));
        }
        float alpha = intensity * (0.9f - layer * 0.16f);
        wing.startColor = new Color(0.76f, 0.93f, 1f, alpha);
        wing.endColor = new Color(0.55f, 0.47f, 1f, alpha * 0.12f);
    }

    private void CreateStarRays(Transform parent, float radius)
    {
        for (int i = 0; i < 8; i++)
        {
            float angle = i * Mathf.PI / 4f;
            Vector3 direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
            LineRenderer ray = CreateLine(parent, "Constellation Ray " + i, goldMaterial, 3, 0.018f);
            ray.useWorldSpace = false;
            ray.SetPosition(0, direction * (radius * 0.72f));
            ray.SetPosition(1, direction * radius + Vector3.up * 0.018f);
            ray.SetPosition(2, direction * (radius * 0.72f) + Vector3.up * 0.018f);
            ray.startColor = new Color(1f, 0.84f, 0.56f, 0f);
            ray.endColor = new Color(0.65f, 0.85f, 1f, 0f);
            starRays.Add(ray);
        }
    }

    private void CreateRing(Transform parent, string name, float radius, float width,
        Material material, int points, List<LineRenderer> collection)
    {
        LineRenderer ring = CreateLine(parent, name, material, points + 1, width);
        ring.useWorldSpace = false;
        for (int i = 0; i <= points; i++)
        {
            float angle = i / (float)points * Mathf.PI * 2f;
            ring.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius));
        }
        ring.startColor = new Color(1f, 1f, 1f, 0f);
        ring.endColor = new Color(1f, 1f, 1f, 0f);
        collection.Add(ring);
    }

    private LineRenderer CreateLine(Transform parent, string name, Material material, int count, float width)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        LineRenderer line = go.AddComponent<LineRenderer>();
        line.positionCount = count;
        line.useWorldSpace = false;
        line.loop = false;
        line.widthMultiplier = width;
        line.sharedMaterial = material;
        line.numCapVertices = 3;
        line.numCornerVertices = 3;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        return line;
    }

    private Material CreateLineMaterial(string name, Color color)
    {
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        Material material = new Material(shader) { name = name, color = color };
        return material;
    }

    private void ConfigureParticles(ParticleSystem system)
    {
        var main = system.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 1.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.09f);
        main.startColor = new ParticleSystem.MinMaxGradient(Ice, new Color(0.72f, 0.55f, 1f, 1f));
        main.maxParticles = 260;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = system.emission;
        emission.rateOverTime = 0f;
        var shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 1.9f;
        var velocity = system.velocityOverLifetime;
        velocity.enabled = true;
        velocity.y = new ParticleSystem.MinMaxCurve(0.2f, 0.75f);
        var renderer = system.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.material = glowMaterial;
    }

    private IEnumerator PlayAwakening()
    {
        playing = true;
        nextAvailableAt = Time.time + Cooldown;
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
        while (elapsed < IntroDuration)
        {
            float t = Mathf.Clamp01(elapsed / IntroDuration);
            float reveal = Ease(t, 0.08f, 0.82f);
            float pulse = 0.75f + 0.25f * Mathf.Sin(elapsed * 12f);
            SetVisualIntensity(reveal);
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
        if (starParticles != null) starParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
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
        if (haloRoot != null)
        {
            haloRoot.localRotation = Quaternion.Euler(0f, time * 38f, 0f);
            haloRoot.localScale = Vector3.one * (0.94f + 0.06f * pulse);
        }
        if (sigilRoot != null)
            sigilRoot.localRotation = Quaternion.Euler(0f, -time * 14f, 0f);

        int index = 0;
        for (int sideIndex = 0; sideIndex < 2; sideIndex++)
        {
            float side = sideIndex == 0 ? -1f : 1f;
            for (int layer = 0; layer < 3; layer++)
            {
                if (index < spectralWings.Count)
                    UpdateWingShape(spectralWings[index++], side, layer,
                        Mathf.Clamp01(pulse) * (0.95f - layer * 0.12f));
            }
        }

        for (int i = 0; i < orbitRings.Count; i++)
        {
            LineRenderer ring = orbitRings[i];
            if (ring == null) continue;
            float alpha = Mathf.Clamp01(pulse);
            ring.startColor = new Color(0.68f, 0.88f, 1f, alpha * (i % 2 == 0 ? 0.72f : 0.45f));
            ring.endColor = new Color(1f, 0.78f, 0.52f, alpha * 0.2f);
            ring.widthMultiplier = (i < 2 ? 0.018f : 0.024f) * (0.9f + 0.12f * pulse);
        }
        for (int i = 0; i < starRays.Count; i++)
        {
            if (starRays[i] == null) continue;
            starRays[i].startColor = new Color(1f, 0.83f, 0.55f, pulse * 0.9f);
            starRays[i].endColor = new Color(0.55f, 0.84f, 1f, pulse * 0.22f);
        }
        if (awakeningLight != null)
        {
            awakeningLight.intensity = 1.2f + pulse * 4.5f;
            awakeningLight.range = 6f + pulse * 5f;
        }
        if (starParticles != null)
        {
            var emission = starParticles.emission;
            emission.rateOverTime = 18f + pulse * 54f;
            starParticles.transform.position = transform.position + Vector3.up * 1.1f;
        }
    }

    private void SetVisualIntensity(float intensity)
    {
        float value = Mathf.Clamp01(intensity);
        if (effectRoot != null) effectRoot.gameObject.SetActive(value > 0.005f);
        if (awakeningLight != null) awakeningLight.intensity = value * 5.7f;
        for (int i = 0; i < spectralWings.Count; i++)
        {
            if (spectralWings[i] != null)
            {
                Color start = spectralWings[i].startColor;
                Color end = spectralWings[i].endColor;
                start.a = value * 0.9f;
                end.a = value * 0.16f;
                spectralWings[i].startColor = start;
                spectralWings[i].endColor = end;
            }
        }
        for (int i = 0; i < orbitRings.Count; i++)
        {
            if (orbitRings[i] != null)
            {
                orbitRings[i].startColor = new Color(0.7f, 0.88f, 1f, value * 0.8f);
                orbitRings[i].endColor = new Color(1f, 0.8f, 0.54f, value * 0.22f);
            }
        }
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
        RenderSettings.fogColor = new Color(0.035f, 0.045f, 0.12f, 1f);
        RenderSettings.ambientIntensity = 0.28f;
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
        if (player != null) player.SetUltimateCinematicLock(false);
        if (player != null) player.SetCinematicInvulnerable(false);
    }

    private void OnDestroy()
    {
        RestoreAtmosphere();
        if (glowMaterial != null) Destroy(glowMaterial);
        if (goldMaterial != null) Destroy(goldMaterial);
    }
}
