using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Procedural star charge and release effects for FAYA's G-key ultimate.</summary>
[DisallowMultipleComponent]
public sealed class UltimateCinematicVfx : MonoBehaviour
{
    private static readonly Color Ice = new Color(0.62f, 0.84f, 1f, 1f);
    private static readonly Color Violet = new Color(0.72f, 0.48f, 1f, 1f);
    private static readonly Color StarGold = new Color(1f, 0.78f, 0.42f, 1f);
    private const int StarTextureSize = 64;
    private const int EdgeSamplesPerAxis = 4;

    private ParticleSystem chargeStars;
    private ParticleSystem releaseBurst;
    private ParticleSystem fallingComets;
    private Transform groundRingRoot;
    private LineRenderer groundRing;
    private Transform groundArtwork;
    private Mesh groundArtworkMesh;
    private Material groundArtworkMaterial;
    private readonly Transform[] orbitRings = new Transform[3];
    private readonly LineRenderer[] orbitLines = new LineRenderer[3];
    private Light starLight;
    private Material particleMaterial;
    private Material lineMaterial;
    private Texture2D starTexture;
    private bool ownsStarTexture;
    private float domainRadius;
    private float targetCharge;
    private float currentCharge;
    private float releaseStartedAt;
    private bool isReleased;
    private bool initialized;

    public void Initialize(Vector3 center, float radius)
    {
        transform.position = center;
        transform.rotation = Quaternion.identity;
        transform.localScale = Vector3.one;
        domainRadius = Mathf.Max(3f, radius);

        CreateMaterials();
        CreateRings();
        CreateGroundArtwork();
        CreateChargeParticles();
        CreateReleaseParticles();
        CreateStarLight();
        initialized = true;

        if (chargeStars != null)
            chargeStars.Play(true);
    }

    public void SetCharge(float amount)
    {
        if (isReleased) return;
        targetCharge = Mathf.Clamp01(amount);
    }

    public void Release()
    {
        if (!initialized || isReleased) return;

        isReleased = true;
        releaseStartedAt = Time.unscaledTime;
        targetCharge = 1f;

        if (releaseBurst != null)
        {
            releaseBurst.Play(true);
            const int particleCount = 160;
            Vector3 burstCenter = transform.position + Vector3.up * 1.35f;
            for (int i = 0; i < particleCount; i++)
            {
                Vector3 direction = UnityEngine.Random.onUnitSphere;
                ParticleSystem.EmitParams emit = new ParticleSystem.EmitParams
                {
                    position = burstCenter + UnityEngine.Random.insideUnitSphere * 0.16f,
                    velocity = direction * UnityEngine.Random.Range(4f, 7.2f),
                    startSize = UnityEngine.Random.Range(0.075f, 0.24f),
                    startLifetime = UnityEngine.Random.Range(0.9f, 1.55f),
                    startColor = Color.Lerp(
                        new Color(0.72f, 0.91f, 1f, 1f),
                        new Color(1f, 0.78f, 0.42f, 1f), UnityEngine.Random.value),
                    rotation = UnityEngine.Random.Range(-Mathf.PI, Mathf.PI)
                };
                releaseBurst.Emit(emit, 1);
            }
        }

        if (fallingComets != null)
        {
            var emission = fallingComets.emission;
            emission.rateOverTime = 28f;
            fallingComets.Play(true);
        }
    }

    public void Cancel()
    {
        if (gameObject != null) Destroy(gameObject);
    }

    private void Update()
    {
        if (!initialized) return;

        float deltaTime = Time.unscaledDeltaTime;
        currentCharge = Mathf.MoveTowards(currentCharge, targetCharge, deltaTime * 1.35f);
        float releaseAge = isReleased ? Time.unscaledTime - releaseStartedAt : 0f;
        float releaseFade = isReleased ? 1f - Mathf.Clamp01(releaseAge / 1.25f) : 1f;
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * (4f + currentCharge * 7f));

        UpdateChargeParticles(releaseAge, releaseFade);
        UpdateRings(deltaTime, releaseAge, releaseFade, pulse);
        UpdateLight(releaseAge, releaseFade, pulse);

        if (isReleased && releaseAge >= 3.1f)
            Destroy(gameObject);
    }

    private void CreateMaterials()
    {
        starTexture = Resources.Load<Texture2D>("Ultimate/Star_Particle");
        if (starTexture == null)
        {
            starTexture = CreateStarTexture();
            ownsStarTexture = true;
            Debug.LogWarning("[FAYA Ultimate] Missing generated particle artwork; using the procedural fallback.", this);
        }

        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Transparent");

        if (shader == null)
        {
            Debug.LogError("[FAYA Ultimate] No transparent shader is available for the star particles.", this);
            return;
        }

        particleMaterial = new Material(shader)
        {
            name = "FAYA Ultimate - Generated Star Particles",
            mainTexture = starTexture,
            color = Color.white,
            renderQueue = (int)RenderQueue.Transparent
        };
        if (particleMaterial.HasProperty("_MainTex"))
            particleMaterial.SetTexture("_MainTex", starTexture);
        if (particleMaterial.HasProperty("_BaseMap"))
            particleMaterial.SetTexture("_BaseMap", starTexture);
        if (particleMaterial.HasProperty("_Surface")) particleMaterial.SetFloat("_Surface", 1f);
        if (particleMaterial.HasProperty("_Blend")) particleMaterial.SetFloat("_Blend", 0f);
        if (particleMaterial.HasProperty("_Mode")) particleMaterial.SetFloat("_Mode", 2f);
        if (particleMaterial.HasProperty("_ZWrite")) particleMaterial.SetFloat("_ZWrite", 0f);
        if (particleMaterial.HasProperty("_SrcBlend"))
            particleMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (particleMaterial.HasProperty("_DstBlend"))
            particleMaterial.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        particleMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        particleMaterial.EnableKeyword("_ALPHABLEND_ON");
        particleMaterial.SetOverrideTag("RenderType", "Transparent");
        lineMaterial = new Material(shader)
        {
            name = "FAYA Ultimate - Celestial Ring Lines",
            mainTexture = Texture2D.whiteTexture,
            color = Color.white,
            renderQueue = (int)RenderQueue.Transparent
        };
        lineMaterial.SetOverrideTag("RenderType", "Transparent");
    }

    private void CreateGroundArtwork()
    {
        Texture2D texture = Resources.Load<Texture2D>("Ultimate/Ultimate_Ground_Ring");
        if (texture == null)
        {
            Debug.LogWarning("[FAYA Ultimate] Missing Resources/Ultimate/Ultimate_Ground_Ring.png.", this);
            return;
        }

        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null && particleMaterial != null) shader = particleMaterial.shader;
        if (shader == null)
        {
            Debug.LogWarning("[FAYA Ultimate] No transparent shader is available for the ground artwork.", this);
            return;
        }

        groundArtworkMaterial = new Material(shader)
        {
            name = "FAYA Ultimate - Ground Aurora Artwork",
            mainTexture = texture,
            color = new Color(1f, 1f, 1f, 0f),
            renderQueue = (int)RenderQueue.Transparent
        };
        if (groundArtworkMaterial.HasProperty("_MainTex"))
            groundArtworkMaterial.SetTexture("_MainTex", texture);
        if (groundArtworkMaterial.HasProperty("_BaseMap"))
            groundArtworkMaterial.SetTexture("_BaseMap", texture);
        if (groundArtworkMaterial.HasProperty("_Color"))
            groundArtworkMaterial.SetColor("_Color", new Color(1f, 1f, 1f, 0f));
        if (groundArtworkMaterial.HasProperty("_BaseColor"))
            groundArtworkMaterial.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0f));
        if (groundArtworkMaterial.HasProperty("_Surface")) groundArtworkMaterial.SetFloat("_Surface", 1f);
        if (groundArtworkMaterial.HasProperty("_Blend")) groundArtworkMaterial.SetFloat("_Blend", 0f);
        if (groundArtworkMaterial.HasProperty("_Mode")) groundArtworkMaterial.SetFloat("_Mode", 2f);
        if (groundArtworkMaterial.HasProperty("_ZWrite")) groundArtworkMaterial.SetFloat("_ZWrite", 0f);
        if (groundArtworkMaterial.HasProperty("_Cull")) groundArtworkMaterial.SetFloat("_Cull", 0f);
        if (groundArtworkMaterial.HasProperty("_SrcBlend"))
            groundArtworkMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (groundArtworkMaterial.HasProperty("_DstBlend"))
            groundArtworkMaterial.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        groundArtworkMaterial.SetOverrideTag("RenderType", "Transparent");
        groundArtworkMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        groundArtworkMaterial.EnableKeyword("_ALPHABLEND_ON");

        GameObject artworkObject = new GameObject("Eden Ground Aurora Artwork");
        groundArtwork = artworkObject.transform;
        groundArtwork.SetParent(transform, false);
        groundArtwork.localPosition = Vector3.up * 0.08f;
        groundArtwork.localScale = new Vector3(0.01f, 1f, 0.01f);

        groundArtworkMesh = new Mesh { name = "FAYA Ultimate - Ground Aurora Quad" };
        groundArtworkMesh.vertices = new[]
        {
            new Vector3(-0.5f, 0f, -0.5f),
            new Vector3(0.5f, 0f, -0.5f),
            new Vector3(-0.5f, 0f, 0.5f),
            new Vector3(0.5f, 0f, 0.5f)
        };
        groundArtworkMesh.uv = new[]
        {
            new Vector2(0f, 0f), new Vector2(1f, 0f),
            new Vector2(0f, 1f), new Vector2(1f, 1f)
        };
        groundArtworkMesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        groundArtworkMesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
        groundArtworkMesh.RecalculateBounds();

        MeshFilter meshFilter = artworkObject.AddComponent<MeshFilter>();
        meshFilter.sharedMesh = groundArtworkMesh;
        MeshRenderer renderer = artworkObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = groundArtworkMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.sortingOrder = 1;
    }

    private void CreateChargeParticles()
    {
        chargeStars = CreateParticleSystem(
            "Swirling Star Charge", Vector3.up * 1.25f, ParticleSystemShapeType.Sphere,
            1.9f, Vector3.one, true, 2.4f, 0.15f, 0.08f, 0.22f,
            new Color(0.57f, 0.77f, 1f, 1f), new Color(0.86f, 0.62f, 1f, 1f), 360);
        if (chargeStars == null) return;

        var emission = chargeStars.emission;
        emission.rateOverTime = 30f;
        var velocity = chargeStars.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.Local;
        velocity.x = new ParticleSystem.MinMaxCurve(-0.36f, 0.36f);
        velocity.y = new ParticleSystem.MinMaxCurve(0.28f, 1.05f);
        velocity.z = new ParticleSystem.MinMaxCurve(-0.36f, 0.36f);
        velocity.orbitalY = new ParticleSystem.MinMaxCurve(0.55f, 1.25f);
        var noise = chargeStars.noise;
        noise.enabled = true;
        noise.strength = 0.14f;
        noise.frequency = 0.55f;
    }

    private void CreateReleaseParticles()
    {
        releaseBurst = CreateParticleSystem(
            "Eden Crown Starburst", Vector3.up * 1.35f, ParticleSystemShapeType.Sphere,
            0.16f, Vector3.one, false, 1.55f, 7.2f, 0.075f, 0.24f,
            new Color(0.72f, 0.91f, 1f, 1f), new Color(1f, 0.78f, 0.42f, 1f), 220);
        if (releaseBurst != null)
        {
            var emission = releaseBurst.emission;
            emission.rateOverTime = 0f;
            var shape = releaseBurst.shape;
            shape.enabled = false;
        }

        fallingComets = CreateParticleSystem(
            "Falling Eden Comets", Vector3.up * (domainRadius * 0.78f), ParticleSystemShapeType.Box,
            0f, new Vector3(domainRadius * 1.65f, 0.18f, domainRadius * 1.65f),
            true, 1.2f, 0f, 0.045f, 0.13f,
            new Color(0.68f, 0.87f, 1f, 1f), new Color(1f, 0.76f, 0.46f, 1f), 180);
        if (fallingComets != null)
        {
            var emission = fallingComets.emission;
            emission.rateOverTime = 0f;
            var velocity = fallingComets.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = new ParticleSystem.MinMaxCurve(-0.38f, 0.38f);
            velocity.y = new ParticleSystem.MinMaxCurve(-8.5f, -5.5f);
            velocity.z = new ParticleSystem.MinMaxCurve(-0.38f, 0.38f);
            ParticleSystemRenderer cometRenderer = fallingComets.GetComponent<ParticleSystemRenderer>();
            cometRenderer.renderMode = ParticleSystemRenderMode.Stretch;
            cometRenderer.lengthScale = 2.8f;
            cometRenderer.velocityScale = 0.12f;
            fallingComets.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
    }

    private ParticleSystem CreateParticleSystem(string objectName, Vector3 localPosition,
        ParticleSystemShapeType shapeType, float shapeRadius, Vector3 shapeScale,
        bool loop, float lifetime, float speed, float minimumSize, float maximumSize,
        Color firstColor, Color secondColor, int maxParticles)
    {
        GameObject particleObject = new GameObject(objectName);
        particleObject.transform.SetParent(transform, false);
        particleObject.transform.localPosition = localPosition;
        ParticleSystem particles = particleObject.AddComponent<ParticleSystem>();

        var main = particles.main;
        main.duration = 5f;
        main.loop = loop;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.58f, lifetime);
        main.startSpeed = speed > 0f
            ? new ParticleSystem.MinMaxCurve(speed * 0.55f, speed)
            : new ParticleSystem.MinMaxCurve(0f);
        main.startSize = new ParticleSystem.MinMaxCurve(minimumSize, maximumSize);
        main.startColor = new ParticleSystem.MinMaxGradient(firstColor, secondColor);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = maxParticles;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;

        var emission = particles.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;

        var shape = particles.shape;
        shape.enabled = true;
        shape.shapeType = shapeType;
        if (shapeType == ParticleSystemShapeType.Sphere)
        {
            shape.radius = shapeRadius;
            shape.radiusThickness = 0.08f;
        }
        else
        {
            shape.scale = shapeScale;
        }

        var colorOverLifetime = particles.colorOverLifetime;
        colorOverLifetime.enabled = true;
        colorOverLifetime.color = new ParticleSystem.MinMaxGradient(CreateFadeGradient());
        var sizeOverLifetime = particles.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.12f), new Keyframe(0.16f, 1f),
            new Keyframe(0.72f, 0.76f), new Keyframe(1f, 0f)));
        var rotation = particles.rotationOverLifetime;
        rotation.enabled = true;
        rotation.z = new ParticleSystem.MinMaxCurve(-220f, 220f);

        ParticleSystemRenderer particleRenderer = particles.GetComponent<ParticleSystemRenderer>();
        particleRenderer.renderMode = ParticleSystemRenderMode.Billboard;
        particleRenderer.sharedMaterial = particleMaterial;
        particleRenderer.shadowCastingMode = ShadowCastingMode.Off;
        particleRenderer.receiveShadows = false;

        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        return particles;
    }

    private void CreateRings()
    {
        groundRingRoot = CreateRing("Eden Ground Star Pulse", Vector3.up * 0.06f,
            true, 0.035f, out groundRing);
        groundRingRoot.localScale = Vector3.one * 0.45f;
        groundRing.startColor = new Color(Ice.r, Ice.g, Ice.b, 0.12f);
        groundRing.endColor = new Color(StarGold.r, StarGold.g, StarGold.b, 0.12f);

        for (int i = 0; i < orbitRings.Length; i++)
        {
            Quaternion rotation = i == 0
                ? Quaternion.identity
                : (i == 1 ? Quaternion.Euler(0f, 90f, 0f) : Quaternion.Euler(90f, 0f, 0f));
            orbitRings[i] = CreateRing("Eden Orbit Ring " + i, Vector3.up * 1.22f,
                false, 0.022f + i * 0.004f, out orbitLines[i]);
            orbitRings[i].localRotation = rotation;
            orbitRings[i].localScale = Vector3.one * (1.05f + i * 0.18f);
            SetLineColor(orbitLines[i], i == 2 ? StarGold : Ice, 0.16f);
        }
    }

    private Transform CreateRing(string objectName, Vector3 localPosition, bool horizontal,
        float width, out LineRenderer line)
    {
        GameObject ringObject = new GameObject(objectName);
        Transform ringTransform = ringObject.transform;
        ringTransform.SetParent(transform, false);
        ringTransform.localPosition = localPosition;

        line = ringObject.AddComponent<LineRenderer>();
        line.useWorldSpace = false;
        line.loop = true;
        line.positionCount = 97;
        line.startWidth = width;
        line.endWidth = width;
        line.widthMultiplier = 1f;
        line.sharedMaterial = lineMaterial;
        line.numCapVertices = 3;
        line.numCornerVertices = 3;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        for (int i = 0; i < line.positionCount; i++)
        {
            float angle = i / (float)(line.positionCount - 1) * Mathf.PI * 2f;
            Vector3 point = horizontal
                ? new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle))
                : new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
            line.SetPosition(i, point);
        }
        return ringTransform;
    }

    private void CreateStarLight()
    {
        GameObject lightObject = new GameObject("Eden Star Charge Light");
        lightObject.transform.SetParent(transform, false);
        lightObject.transform.localPosition = Vector3.up * 1.4f;
        starLight = lightObject.AddComponent<Light>();
        starLight.type = LightType.Point;
        starLight.color = Ice;
        starLight.range = Mathf.Max(4f, domainRadius * 0.35f);
        starLight.intensity = 0.2f;
        starLight.shadows = LightShadows.None;
    }

    private void UpdateChargeParticles(float releaseAge, float releaseFade)
    {
        if (chargeStars != null)
        {
            var emission = chargeStars.emission;
            emission.rateOverTime = isReleased
                ? Mathf.Lerp(120f, 0f, 1f - releaseFade)
                : Mathf.Lerp(30f, 142f, currentCharge);

            var main = chargeStars.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(
                Mathf.Lerp(0.08f, 0.24f, currentCharge), Mathf.Lerp(0.35f, 1.05f, currentCharge));
            if (isReleased && releaseAge > 1f && chargeStars.isEmitting)
                chargeStars.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        if (fallingComets != null && isReleased)
        {
            var emission = fallingComets.emission;
            emission.rateOverTime = Mathf.Lerp(28f, 0f, Mathf.Clamp01(releaseAge / 1.25f));
            if (releaseAge >= 1.3f && fallingComets.isEmitting)
                fallingComets.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    private void UpdateRings(float deltaTime, float releaseAge, float releaseFade, float pulse)
    {
        if (groundArtwork != null && groundArtworkMaterial != null)
        {
            float diameter;
            float alpha;
            if (!isReleased)
            {
                float charge = Mathf.SmoothStep(0f, 1f, currentCharge);
                diameter = Mathf.Lerp(1.5f, domainRadius * 2f, charge);
                alpha = 0.035f + currentCharge * (0.28f + pulse * 0.07f);
            }
            else
            {
                float t = Mathf.Clamp01(releaseAge / 1.25f);
                float eased = 1f - Mathf.Pow(1f - t, 2f);
                diameter = Mathf.Lerp(domainRadius * 2f, domainRadius * 2.35f, eased);
                alpha = releaseFade;
            }

            groundArtwork.localScale = new Vector3(diameter, 1f, diameter);
            SetGroundArtworkOpacity(alpha);
        }

        if (groundRingRoot != null)
        {
            if (!isReleased)
            {
                float radius = Mathf.Lerp(0.55f, domainRadius * 0.72f, currentCharge);
                groundRingRoot.localScale = Vector3.one * radius;
                Color color = Color.Lerp(Ice, StarGold, currentCharge * 0.65f);
                SetLineColor(groundRing, color, 0.12f + currentCharge * (0.32f + 0.18f * pulse));
            }
            else
            {
                float t = Mathf.Clamp01(releaseAge / 1.25f);
                float eased = 1f - Mathf.Pow(1f - t, 2f);
                float radius = Mathf.Lerp(domainRadius * 0.72f, domainRadius * 1.08f, eased);
                groundRingRoot.localScale = Vector3.one * radius;
                SetLineColor(groundRing, Color.Lerp(StarGold, Ice, t), releaseFade);
            }
        }

        for (int i = 0; i < orbitRings.Length; i++)
        {
            Transform ring = orbitRings[i];
            LineRenderer line = orbitLines[i];
            if (ring == null || line == null) continue;

            float direction = i == 1 ? -1f : 1f;
            ring.Rotate(Vector3.up, direction * (28f + i * 9f) * deltaTime, Space.World);
            ring.Rotate(Vector3.forward, direction * (12f + i * 4f) * deltaTime, Space.Self);
            float ringPulse = 0.94f + 0.09f * pulse + currentCharge * 0.12f;
            if (isReleased)
                ringPulse *= 1f + 0.28f * Mathf.Clamp01(releaseAge / 0.65f);
            ring.localScale = Vector3.one * (1.05f + i * 0.18f) * ringPulse;

            Color color = i == 2 ? StarGold : (i == 1 ? Violet : Ice);
            float alpha = isReleased ? 0.72f * releaseFade : 0.12f + currentCharge * 0.62f;
            SetLineColor(line, color, alpha);
        }
    }

    private void SetGroundArtworkOpacity(float opacity)
    {
        if (groundArtworkMaterial == null) return;

        Color tint = new Color(1f, 1f, 1f, Mathf.Clamp01(opacity));
        if (groundArtworkMaterial.HasProperty("_Color"))
            groundArtworkMaterial.SetColor("_Color", tint);
        if (groundArtworkMaterial.HasProperty("_BaseColor"))
            groundArtworkMaterial.SetColor("_BaseColor", tint);
    }

    private void UpdateLight(float releaseAge, float releaseFade, float pulse)
    {
        if (starLight == null) return;

        if (isReleased)
        {
            starLight.intensity = 7.5f * releaseFade;
            starLight.range = Mathf.Lerp(domainRadius * 0.45f, domainRadius * 0.9f,
                Mathf.Clamp01(releaseAge / 0.8f));
            starLight.color = Color.Lerp(StarGold, Ice, Mathf.Clamp01(releaseAge / 0.8f));
        }
        else
        {
            starLight.intensity = 0.18f + currentCharge * (2.3f + pulse * 1.2f);
            starLight.range = Mathf.Lerp(4f, domainRadius * 0.62f, currentCharge);
            starLight.color = Color.Lerp(Ice, StarGold, 0.35f + pulse * 0.32f);
        }
    }

    private void SetLineColor(LineRenderer line, Color color, float alpha)
    {
        if (line == null) return;
        color.a = Mathf.Clamp01(alpha);
        line.startColor = color;
        line.endColor = new Color(color.r, color.g, color.b, color.a * 0.35f);
    }

    private static Gradient CreateFadeGradient()
    {
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(Color.white, 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.95f, 0.12f),
                new GradientAlphaKey(0.68f, 0.72f),
                new GradientAlphaKey(0f, 1f)
            });
        return gradient;
    }

    private static Texture2D CreateStarTexture()
    {
        Vector2[] vertices = new Vector2[10];
        for (int i = 0; i < vertices.Length; i++)
        {
            float angle = Mathf.PI * 0.5f + i * Mathf.PI / 5f;
            float radius = i % 2 == 0 ? 0.94f : 0.38f;
            vertices[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }

        Color32[] pixels = new Color32[StarTextureSize * StarTextureSize];
        for (int y = 0; y < StarTextureSize; y++)
        {
            for (int x = 0; x < StarTextureSize; x++)
            {
                int coveredSamples = 0;
                for (int sampleY = 0; sampleY < EdgeSamplesPerAxis; sampleY++)
                {
                    for (int sampleX = 0; sampleX < EdgeSamplesPerAxis; sampleX++)
                    {
                        float u = (x + (sampleX + 0.5f) / EdgeSamplesPerAxis) / StarTextureSize;
                        float v = (y + (sampleY + 0.5f) / EdgeSamplesPerAxis) / StarTextureSize;
                        Vector2 point = new Vector2(u * 2f - 1f, v * 2f - 1f);
                        if (InsidePolygon(point, vertices)) coveredSamples++;
                    }
                }

                byte alpha = (byte)Mathf.RoundToInt(
                    255f * coveredSamples / (EdgeSamplesPerAxis * EdgeSamplesPerAxis));
                pixels[y * StarTextureSize + x] = new Color32(255, 255, 255, alpha);
            }
        }

        Texture2D texture = new Texture2D(StarTextureSize, StarTextureSize, TextureFormat.RGBA32, false, false)
        {
            name = "FAYA Procedural Five-Point Star Particle",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    private static bool InsidePolygon(Vector2 point, Vector2[] vertices)
    {
        bool inside = false;
        int previous = vertices.Length - 1;
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector2 currentVertex = vertices[i];
            Vector2 previousVertex = vertices[previous];
            bool crosses = (currentVertex.y > point.y) != (previousVertex.y > point.y);
            if (crosses && point.x < (previousVertex.x - currentVertex.x) *
                (point.y - currentVertex.y) / (previousVertex.y - currentVertex.y) + currentVertex.x)
                inside = !inside;
            previous = i;
        }
        return inside;
    }

    private void OnDestroy()
    {
        if (particleMaterial != null) Destroy(particleMaterial);
        if (lineMaterial != null) Destroy(lineMaterial);
        if (groundArtworkMaterial != null) Destroy(groundArtworkMaterial);
        if (groundArtworkMesh != null) Destroy(groundArtworkMesh);
        if (ownsStarTexture && starTexture != null) Destroy(starTexture);
    }
}
