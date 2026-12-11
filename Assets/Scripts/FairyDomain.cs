using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Celestial battlefield domain created by FAYA's Eden ultimate.</summary>
public sealed class FairyDomain : MonoBehaviour
{
    private static FairyDomain activeDomain;

    [SerializeField] private float radius = 12f;
    [SerializeField] private float duration = 12f;
    [SerializeField] private float enemySlow = 0.65f;
    [SerializeField] private float bossSlow = 0.85f;
    [SerializeField] private float magicDamageMultiplier = 1.30f;
    [SerializeField] private float parryPulseDamage = 12f;
    [SerializeField] private float parryPulseRadius = 4f;
    [SerializeField, Min(0.5f)] private float resonanceSurgeDuration = 3.2f;

    private readonly HashSet<CombatHealth> pulseHits = new HashSet<CombatHealth>();
    private readonly List<Transform> orbiters = new List<Transform>();
    private float expiresAt;
    private float resonance;
    private float resonanceSurgeExpiresAt;
    private Material domeMaterial;
    private Material runeMaterial;
    private Material accentMaterial;
    private Light domainLight;
    private Transform visualRoot;
    private Transform starRoot;
    private Transform boundaryRoot;
    private ParticleSystem boundaryMotes;
    private ParticleSystem fallingStars;
    private ParticleSystem starfield;

    public static bool IsActive => activeDomain != null;
    public static float ResonanceNormalized => activeDomain != null ? Mathf.Clamp01(activeDomain.resonance / 100f) : 0f;
    public static bool IsResonanceSurgeActive => activeDomain != null && activeDomain.resonanceSurgeExpiresAt > Time.time;
    public static float ResonanceSurgeRemaining => activeDomain != null ? Mathf.Max(0f, activeDomain.resonanceSurgeExpiresAt - Time.time) : 0f;
    public float Remaining => Mathf.Max(0f, expiresAt - Time.time);
    public float Radius => radius;

    public static float GetEnemyTimeMultiplier(Vector3 position, bool boss)
    {
        if (activeDomain == null || !activeDomain.Contains(position)) return 1f;
        return boss ? activeDomain.bossSlow : activeDomain.enemySlow;
    }

    public static float GetPlayerDamageMultiplier(Vector3 position)
    {
        if (activeDomain == null || !activeDomain.Contains(position)) return 1f;
        return activeDomain.magicDamageMultiplier * (activeDomain.resonanceSurgeExpiresAt > Time.time ? 1.25f : 1f);
    }

    public static float GetAttackCooldownMultiplier(Vector3 position)
    {
        if (activeDomain == null || !activeDomain.Contains(position)) return 1f;
        return activeDomain.resonanceSurgeExpiresAt > Time.time ? 0.48f : 0.68f;
    }

    public static float GetProjectileSpeedMultiplier(Vector3 position)
    {
        if (activeDomain == null || !activeDomain.Contains(position)) return 1f;
        return activeDomain.resonanceSurgeExpiresAt > Time.time ? 1.65f : 1.35f;
    }

    public static void AddResonance(float amount, Vector3 position)
    {
        if (activeDomain == null || !activeDomain.Contains(position) || amount <= 0f ||
            activeDomain.resonanceSurgeExpiresAt > Time.time) return;

        activeDomain.resonance = Mathf.Clamp(activeDomain.resonance + amount, 0f, 100f);
        if (activeDomain.resonance >= 100f)
        {
            activeDomain.resonance = 0f;
            activeDomain.resonanceSurgeExpiresAt = Time.time + activeDomain.resonanceSurgeDuration;
            activeDomain.EmitResonanceSurge(position);
        }
    }

    public static void TriggerAttackPulse(Vector3 position, int stage)
    {
        if (activeDomain != null && activeDomain.Contains(position))
            activeDomain.EmitAttackPulse(position, stage);
    }

    public static void TriggerParryPulse(Vector3 position)
    {
        if (activeDomain != null && activeDomain.Contains(position))
        {
            FairyDomain.AddResonance(20f, position);
            activeDomain.EmitParryPulse(position);
        }
    }

    public void Initialize(Vector3 center, float domainRadius, float domainDuration)
    {
        transform.position = center;
        radius = Mathf.Max(3f, domainRadius);
        duration = Mathf.Max(1f, domainDuration);
        expiresAt = Time.time + duration;
        activeDomain = this;
        BuildVisuals();
        StartCoroutine(RevealVisuals());
    }

    private bool Contains(Vector3 point)
    {
        Vector3 flat = point - transform.position;
        flat.y = 0f;
        return flat.sqrMagnitude <= radius * radius &&
            Mathf.Abs(point.y - transform.position.y) <= radius * 1.35f;
    }

    private void Update()
    {
        if (Time.time >= expiresAt)
        {
            Destroy(gameObject);
            return;
        }

        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 2.2f);
        bool surgeActive = resonanceSurgeExpiresAt > Time.time;
        float surgePulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 17f);
        if (domeMaterial != null)
        {
            Color canopyColor = surgeActive
                ? Color.Lerp(new Color(0.42f, 0.66f, 1f, 0.095f), new Color(0.78f, 0.86f, 1f, 0.15f), surgePulse)
                : new Color(0.34f, 0.58f, 1f, 0.07f + pulse * 0.025f);
            domeMaterial.SetColor("_Color", canopyColor);
            SetEmission(domeMaterial, surgeActive ? new Color(0.42f, 0.62f, 1f) : new Color(0.12f, 0.28f, 0.8f),
                surgeActive ? 0.95f + surgePulse * 0.75f : 0.35f);
        }
        if (runeMaterial != null)
            runeMaterial.color = surgeActive
                ? Color.Lerp(new Color(0.68f, 0.86f, 1f, 1f), new Color(1f, 0.91f, 0.68f, 1f), surgePulse)
                : new Color(0.55f, 0.82f, 1f, 0.95f);
        if (accentMaterial != null)
            accentMaterial.color = surgeActive
                ? Color.Lerp(new Color(1f, 0.88f, 0.64f, 1f), new Color(1f, 1f, 1f, 1f), surgePulse)
                : new Color(1f, 0.82f, 0.55f, 0.95f);
        if (domainLight != null)
            domainLight.intensity = surgeActive ? 3.0f + surgePulse * 1.6f : 1.35f + pulse * 0.6f;
        if (starRoot != null)
        {
            starRoot.Rotate(Vector3.up, (surgeActive ? 112f : 12f) * Time.deltaTime, Space.Self);
            float starPulse = surgeActive ? 1.18f + 0.20f * surgePulse : 1f;
            starRoot.localScale = Vector3.one * starPulse;
        }
        if (boundaryRoot != null)
        {
            float boundaryScale = surgeActive ? 1f : 0.78f;
            float current = boundaryRoot.localScale.x;
            float next = Mathf.MoveTowards(current, boundaryScale, Time.deltaTime * (surgeActive ? 1.4f : 1.8f));
            boundaryRoot.localScale = Vector3.one * next;
        }
        if (boundaryMotes != null)
        {
            var emission = boundaryMotes.emission;
            emission.rateOverTime = surgeActive ? 190f : 48f;
            var main = boundaryMotes.main;
            main.startSpeed = surgeActive
                ? new ParticleSystem.MinMaxCurve(0.25f, 0.85f)
                : new ParticleSystem.MinMaxCurve(0.08f, 0.34f);
        }
        if (starfield != null)
        {
            var starEmission = starfield.emission;
            starEmission.rateOverTime = surgeActive ? 120f : 42f;
            var starMain = starfield.main;
            starMain.startSize = surgeActive
                ? new ParticleSystem.MinMaxCurve(0.06f, 0.19f)
                : new ParticleSystem.MinMaxCurve(0.035f, 0.13f);
        }
        if (fallingStars != null)
        {
            var emission = fallingStars.emission;
            emission.rateOverTime = surgeActive ? 42f : 0f;
            if (surgeActive && !fallingStars.isPlaying)
                fallingStars.Play(true);
            else if (!surgeActive && fallingStars.isPlaying)
                fallingStars.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        if (surgeActive && domainLight != null)
            domainLight.intensity = 2.4f + Mathf.Sin(Time.time * 16f) * 0.45f;

        for (int i = 0; i < orbiters.Count; i++)
        {
            Transform orbiter = orbiters[i];
            if (orbiter == null) continue;
            orbiter.Rotate(Vector3.up, (22f + i * 3f) * Time.deltaTime, Space.World);
            Vector3 p = orbiter.localPosition;
            p.y = 2.4f + Mathf.Sin(Time.time * 1.5f + i * 1.7f) * 0.42f;
            orbiter.localPosition = p;
        }
    }

    private void BuildVisuals()
    {
        visualRoot = new GameObject("Eden Revealing Celestial Architecture").transform;
        visualRoot.SetParent(transform, false);

        Shader standard = Shader.Find("Standard");
        Shader lineShader = Shader.Find("Sprites/Default");
        if (standard == null) standard = Shader.Find("Unlit/Color");
        if (lineShader == null) lineShader = standard;

        domeMaterial = new Material(standard);
        ConfigureTransparent(domeMaterial, new Color(0.34f, 0.58f, 1f, 0.075f));
        SetEmission(domeMaterial, new Color(0.12f, 0.28f, 0.8f), 0.35f);

        runeMaterial = new Material(lineShader);
        runeMaterial.color = new Color(0.55f, 0.82f, 1f, 0.95f);
        accentMaterial = new Material(lineShader);
        accentMaterial.color = new Color(1f, 0.82f, 0.55f, 0.95f);

        CreateDome();
        CreateGroundSigil();
        CreateCelestialStar();
        CreateBoundaryParticles();
        CreateCelestialLight();
        CreateStars();
        CreateFallingStars();
    }

    private void CreateDome()
    {
        boundaryRoot = new GameObject("Eden Compact Boundary").transform;
        boundaryRoot.SetParent(visualRoot, false);
        boundaryRoot.localScale = Vector3.one * 0.78f;

        GameObject dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        dome.name = "Eden Translucent Celestial Canopy";
        dome.transform.SetParent(boundaryRoot, false);
        dome.transform.localPosition = Vector3.up * 0.25f;
        dome.transform.localScale = Vector3.one * radius * 2f;
        RemoveCollider(dome);
        dome.GetComponent<Renderer>().sharedMaterial = domeMaterial;

        // Great-circle meridians make the boundary readable from every camera angle.
        for (int i = 0; i < 12; i++)
        {
            float angle = i * Mathf.PI / 12f;
            Vector3[] points = new Vector3[97];
            for (int p = 0; p < points.Length; p++)
            {
                float phi = p * Mathf.PI * 2f / (points.Length - 1);
                points[p] = new Vector3(
                    Mathf.Cos(angle) * Mathf.Sin(phi) * radius,
                    0.25f + Mathf.Cos(phi) * radius,
                    Mathf.Sin(angle) * Mathf.Sin(phi) * radius);
            }
            CreateLine("Eden Canopy Meridian", points, 0.025f, runeMaterial, false, boundaryRoot);
        }

        float[] latitudeHeights = { -0.42f, -0.12f, 0.18f, 0.48f };
        for (int i = 0; i < latitudeHeights.Length; i++)
        {
            float y = latitudeHeights[i] * radius;
            float ringRadius = Mathf.Sqrt(Mathf.Max(0f, radius * radius - y * y));
            CreateHorizontalRing("Eden Canopy Latitude", ringRadius, 0.018f, runeMaterial, y + 0.25f, boundaryRoot);
        }
    }

    private void CreateGroundSigil()
    {
        CreateHorizontalRing("Eden Outer Invocation Circle", radius * 0.98f, 0.10f, accentMaterial, 0.10f);
        CreateHorizontalRing("Eden Middle Invocation Circle", radius * 0.72f, 0.055f, runeMaterial, 0.12f);
        CreateHorizontalRing("Eden Inner Invocation Circle", radius * 0.38f, 0.045f, accentMaterial, 0.14f);
        CreateHorizontalRing("Eden Core Seal", radius * 0.17f, 0.035f, runeMaterial, 0.16f);

        for (int i = 0; i < 8; i++)
        {
            float angle = i * Mathf.PI / 4f;
            Vector3 outer = new Vector3(Mathf.Cos(angle) * radius * 0.95f, 0.13f,
                Mathf.Sin(angle) * radius * 0.95f);
            Vector3 inner = new Vector3(Mathf.Cos(angle) * radius * 0.17f, 0.13f,
                Mathf.Sin(angle) * radius * 0.17f);
            CreateLine("Eden Radial Seal", new[] { inner, outer }, 0.045f, runeMaterial, false, visualRoot);

            float starAngle = angle + Mathf.PI / 8f;
            Vector3 starA = new Vector3(Mathf.Cos(starAngle) * radius * 0.72f, 0.14f,
                Mathf.Sin(starAngle) * radius * 0.72f);
            Vector3 starB = new Vector3(Mathf.Cos(angle + Mathf.PI / 8f + Mathf.PI / 4f) * radius * 0.72f, 0.14f,
                Mathf.Sin(angle + Mathf.PI / 8f + Mathf.PI / 4f) * radius * 0.72f);
            CreateLine("Eden Star Seal Segment", new[] { outer, starA, inner, starB, outer }, 0.035f,
                accentMaterial, false, visualRoot);
        }

        // A second, smaller eight-point star sits beneath FAYA.
        Vector3[] starPoints = new Vector3[17];
        for (int i = 0; i < 16; i++)
        {
            float angle = i * Mathf.PI / 8f;
            float r = (i % 2 == 0 ? 1f : 0.38f) * radius * 0.29f;
            starPoints[i] = new Vector3(Mathf.Cos(angle) * r, 0.18f, Mathf.Sin(angle) * r);
        }
        starPoints[16] = starPoints[0];
        CreateLine("Eden Central Eight Point Star", starPoints, 0.07f, accentMaterial, false, visualRoot);
    }

    private void CreateCelestialStar()
    {
        starRoot = new GameObject("Eden Celestial Eight Point Star").transform;
        starRoot.SetParent(visualRoot, false);
        starRoot.localPosition = Vector3.up * 3.65f;

        const int pointCount = 16;
        Vector3[] starOutline = new Vector3[pointCount + 1];
        for (int i = 0; i < pointCount; i++)
        {
            float angle = i * Mathf.PI * 2f / pointCount;
            float pointRadius = (i % 2 == 0 ? 1.75f : 0.48f);
            starOutline[i] = new Vector3(Mathf.Cos(angle) * pointRadius,
                (i % 2 == 0 ? 0.10f : 0f), Mathf.Sin(angle) * pointRadius);
        }
        starOutline[pointCount] = starOutline[0];
        CreateLine("Eden Star Outer Radiance", starOutline, 0.075f, accentMaterial, false, starRoot);

        Vector3[] innerStar = new Vector3[pointCount + 1];
        for (int i = 0; i < pointCount; i++)
        {
            float angle = i * Mathf.PI * 2f / pointCount + Mathf.PI / pointCount;
            float pointRadius = (i % 2 == 0 ? 1.08f : 0.32f);
            innerStar[i] = new Vector3(Mathf.Cos(angle) * pointRadius, 0.06f,
                Mathf.Sin(angle) * pointRadius);
        }
        innerStar[pointCount] = innerStar[0];
        CreateLine("Eden Star Inner Geometry", innerStar, 0.045f, runeMaterial, false, starRoot);

        // Three luminous orbital halos turn the central star into a celestial crown.
        for (int halo = 0; halo < 3; halo++)
        {
            Vector3[] haloPoints = new Vector3[97];
            float haloRadius = 2.35f + halo * 0.22f;
            for (int point = 0; point < haloPoints.Length; point++)
            {
                float angle = point * Mathf.PI * 2f / (haloPoints.Length - 1);
                Vector3 p = new Vector3(Mathf.Cos(angle) * haloRadius, Mathf.Sin(angle) * haloRadius, 0f);
                if (halo == 1) p = new Vector3(0f, Mathf.Sin(angle) * haloRadius, Mathf.Cos(angle) * haloRadius);
                if (halo == 2) p = new Vector3(Mathf.Cos(angle) * haloRadius, 0f, Mathf.Sin(angle) * haloRadius);
                haloPoints[point] = p;
            }
            CreateLine("Eden Celestial Crown Halo", haloPoints, halo == 1 ? 0.045f : 0.028f,
                halo == 1 ? accentMaterial : runeMaterial, false, starRoot);
        }

        for (int i = 0; i < 8; i++)
        {
            float angle = i * Mathf.PI * 2f / 8f;
            Vector3 tip = new Vector3(Mathf.Cos(angle) * 2.15f, 0.02f,
                Mathf.Sin(angle) * 2.15f);
            CreateLine("Eden Star Radial Ray", new[] { Vector3.zero, tip },
                0.035f, i % 2 == 0 ? accentMaterial : runeMaterial, false, starRoot);
        }

        GameObject heart = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        heart.name = "Eden Star Heart";
        heart.transform.SetParent(starRoot, false);
        heart.transform.localScale = Vector3.one * 0.34f;
        RemoveCollider(heart);
        heart.GetComponent<Renderer>().sharedMaterial = accentMaterial;
    }

    private void CreateBoundaryParticles()
    {
        GameObject motesObject = new GameObject("Eden Perimeter Arcane Motes");
        motesObject.transform.SetParent(visualRoot, false);
        motesObject.transform.localPosition = Vector3.up * 0.25f;
        boundaryMotes = motesObject.AddComponent<ParticleSystem>();
        var main = boundaryMotes.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.34f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.15f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.52f, 0.78f, 1f, 0.82f), new Color(1f, 0.82f, 0.58f, 0.95f));
        main.maxParticles = 320;
        var emission = boundaryMotes.emission;
        emission.rateOverTime = 48f;
        var shape = boundaryMotes.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = radius * 0.78f;
        shape.radiusThickness = 0.08f;
        var velocity = boundaryMotes.velocityOverLifetime;
        velocity.enabled = true;
        velocity.x = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);
        velocity.y = new ParticleSystem.MinMaxCurve(0.12f, 0.75f);
        velocity.z = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);
        var renderer = boundaryMotes.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = runeMaterial;
        boundaryMotes.Play();
    }

    private void CreateCelestialLight()
    {
        GameObject lightObject = new GameObject("Eden Celestial Light");
        lightObject.transform.SetParent(visualRoot, false);
        lightObject.transform.localPosition = Vector3.up * 4f;
        domainLight = lightObject.AddComponent<Light>();
        domainLight.type = LightType.Point;
        domainLight.color = new Color(0.48f, 0.68f, 1f);
        domainLight.range = radius * 1.8f;
        domainLight.intensity = 1.6f;
    }

    private void CreateStars()
    {
        GameObject starsObject = new GameObject("Eden Starfield Particles");
        starsObject.transform.SetParent(visualRoot, false);
        starsObject.transform.localPosition = Vector3.up * 3f;
        starfield = starsObject.AddComponent<ParticleSystem>();
        ParticleSystem particles = starfield;
        var main = particles.main;
        main.loop = true;
        main.startLifetime = 6f;
        main.startSpeed = 0.14f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.13f);
        main.maxParticles = 260;
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.68f, 0.82f, 1f, 0.95f), new Color(1f, 0.76f, 0.98f, 0.95f));
        var emission = particles.emission;
        emission.rateOverTime = 42f;
        var shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = radius * 0.92f;
        var velocity = particles.velocityOverLifetime;
        velocity.enabled = true;
        velocity.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        velocity.y = new ParticleSystem.MinMaxCurve(0.08f, 0.28f);
        velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        particles.Play();

        for (int i = 0; i < 8; i++)
        {
            GameObject crystal = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            crystal.name = "Eden Floating Star Crystal";
            crystal.transform.SetParent(visualRoot, false);
            float angle = i * Mathf.PI * 2f / 8f;
            crystal.transform.localPosition = new Vector3(Mathf.Cos(angle) * radius * 0.66f,
                2.4f, Mathf.Sin(angle) * radius * 0.66f);
            crystal.transform.localScale = new Vector3(0.18f, Random.Range(0.38f, 0.62f), 0.18f);
            crystal.transform.localRotation = Quaternion.Euler(0f, i * 31f, 45f);
            RemoveCollider(crystal);
            crystal.GetComponent<Renderer>().sharedMaterial = i % 2 == 0 ? accentMaterial : runeMaterial;
            orbiters.Add(crystal.transform);
        }
    }

    private void CreateFallingStars()
    {
        GameObject rainObject = new GameObject("Eden Absolute Resonance Falling Stars");
        rainObject.transform.SetParent(visualRoot, false);
        rainObject.transform.localPosition = Vector3.up * (radius * 0.92f);
        fallingStars = rainObject.AddComponent<ParticleSystem>();
        var main = fallingStars.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.55f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.12f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.75f, 0.88f, 1f, 1f), new Color(1f, 0.78f, 0.48f, 1f));
        main.maxParticles = 180;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = fallingStars.emission;
        emission.rateOverTime = 0f;
        var shape = fallingStars.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(radius * 1.8f, 0.15f, radius * 1.8f);
        var velocity = fallingStars.velocityOverLifetime;
        velocity.enabled = true;
        velocity.x = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
        velocity.y = new ParticleSystem.MinMaxCurve(-10f, -7f);
        velocity.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
        var renderer = fallingStars.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.lengthScale = 3.2f;
        renderer.velocityScale = 0.15f;
        renderer.sharedMaterial = accentMaterial;
        fallingStars.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    private IEnumerator RevealVisuals()
    {
        visualRoot.localScale = Vector3.one * 0.015f;
        float elapsed = 0f;
        const float revealDuration = 0.95f;
        while (elapsed < revealDuration && visualRoot != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / revealDuration);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            visualRoot.localScale = Vector3.one * Mathf.Lerp(0.015f, 1f, eased);
            yield return null;
        }
        if (visualRoot != null) visualRoot.localScale = Vector3.one;
    }

    private void CreateHorizontalRing(string objectName, float ringRadius, float width, Material material, float y, Transform parent = null)
    {
        GameObject ringObject = new GameObject(objectName);
        ringObject.transform.SetParent(parent != null ? parent : visualRoot, false);
        ringObject.transform.localPosition = Vector3.up * y;
        LineRenderer line = ringObject.AddComponent<LineRenderer>();
        line.useWorldSpace = false;
        line.loop = true;
        line.positionCount = 144;
        line.startWidth = width;
        line.endWidth = width;
        line.sharedMaterial = material;
        line.numCapVertices = 2;
        for (int i = 0; i < line.positionCount; i++)
        {
            float angle = i * Mathf.PI * 2f / line.positionCount;
            line.SetPosition(i, new Vector3(Mathf.Cos(angle) * ringRadius, 0f,
                Mathf.Sin(angle) * ringRadius));
        }
    }

    private void CreateLine(string objectName, Vector3[] points, float width, Material material,
        bool loop, Transform parent)
    {
        GameObject lineObject = new GameObject(objectName);
        lineObject.transform.SetParent(parent, false);
        LineRenderer line = lineObject.AddComponent<LineRenderer>();
        line.useWorldSpace = false;
        line.loop = loop;
        line.positionCount = points.Length;
        line.startWidth = width;
        line.endWidth = width;
        line.sharedMaterial = material;
        line.numCapVertices = 2;
        line.SetPositions(points);
    }

    private void EmitResonanceSurge(Vector3 position)
    {
        EmitAttackPulse(position, 5);
        for (int ringIndex = 0; ringIndex < 3; ringIndex++)
        {
            GameObject ringObject = new GameObject("Eden Absolute Resonance Ring");
            ringObject.transform.position = position + Vector3.up * (0.20f + ringIndex * 0.08f);
            LineRenderer ring = ringObject.AddComponent<LineRenderer>();
            ring.useWorldSpace = false;
            ring.loop = true;
            ring.positionCount = 96;
            ring.startWidth = 0.12f - ringIndex * 0.018f;
            ring.endWidth = ring.startWidth;
            ring.sharedMaterial = new Material(accentMaterial);
            ring.numCapVertices = 4;
            for (int i = 0; i < ring.positionCount; i++)
            {
                float angle = i * Mathf.PI * 2f / ring.positionCount;
                ring.SetPosition(i, new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)));
            }
            StartCoroutine(ExpandResonanceRing(ringObject, ring, ringIndex));
        }
    }

    private IEnumerator ExpandResonanceRing(GameObject ringObject, LineRenderer ring, int ringIndex)
    {
        float delay = ringIndex * 0.09f;
        if (delay > 0f) yield return new WaitForSeconds(delay);
        float elapsed = 0f;
        float duration = 0.72f;
        float endRadius = radius * (1.05f + ringIndex * 0.12f);
        while (elapsed < duration && ringObject != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = 1f - Mathf.Pow(1f - t, 2f);
            ringObject.transform.localScale = Vector3.one * Mathf.Lerp(0.45f, endRadius, eased);
            Color color = Color.Lerp(Color.white, new Color(1f, 0.78f, 0.42f, 0f), t);
            ring.startColor = color;
            ring.endColor = color;
            yield return null;
        }
        if (ringObject != null)
        {
            Material material = ring.sharedMaterial;
            Destroy(ringObject);
            if (material != null) Destroy(material);
        }
    }

    private void EmitAttackPulse(Vector3 position, int stage)
    {
        GameObject ringObject = new GameObject("Eden Resonance Strike");
        ringObject.transform.position = new Vector3(position.x, transform.position.y + 0.18f, position.z);
        LineRenderer ring = ringObject.AddComponent<LineRenderer>();
        ring.useWorldSpace = false;
        ring.loop = true;
        ring.positionCount = 72;
        ring.startWidth = stage >= 5 ? 0.13f : 0.065f;
        ring.endWidth = ring.startWidth;
        ring.sharedMaterial = stage >= 5 ? accentMaterial : runeMaterial;
        ring.numCapVertices = 3;
        for (int i = 0; i < ring.positionCount; i++)
        {
            float angle = i * Mathf.PI * 2f / ring.positionCount;
            ring.SetPosition(i, new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)));
        }
        StartCoroutine(AnimateAttackPulse(ringObject, ring, stage));
    }

    private IEnumerator AnimateAttackPulse(GameObject ringObject, LineRenderer ring, int stage)
    {
        float elapsed = 0f;
        float duration = stage >= 5 ? 0.42f : 0.27f;
        float maxRadius = stage >= 5 ? 6.2f : 2.4f + stage * 0.45f;
        while (elapsed < duration && ringObject != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = 1f - Mathf.Pow(1f - t, 2f);
            ringObject.transform.localScale = Vector3.one * Mathf.Lerp(0.35f, maxRadius, eased);
            Color color = ring.sharedMaterial.color;
            color.a = 1f - t;
            ring.startColor = color;
            ring.endColor = color;
            yield return null;
        }
        if (ringObject != null) Destroy(ringObject);
    }

    private void EmitParryPulse(Vector3 position)
    {
        pulseHits.Clear();
        Collider[] overlaps = Physics.OverlapSphere(position, parryPulseRadius);
        for (int i = 0; i < overlaps.Length; i++)
        {
            CombatHealth target = overlaps[i].GetComponentInParent<CombatHealth>();
            if (target == null || target.GetComponent<Player>() != null || !target.IsAlive ||
                !pulseHits.Add(target)) continue;
            if (target.GetComponent<EnemyAgent>() == null && target.GetComponent<DarkFayaAgent>() == null)
                continue;
            target.TakeDamage(parryPulseDamage);
        }

        GameObject pulse = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        pulse.name = "Eden Parry Pulse";
        pulse.transform.position = position;
        pulse.transform.localScale = Vector3.one * 0.2f;
        RemoveCollider(pulse);
        Renderer renderer = pulse.GetComponent<Renderer>();
        Material pulseMaterial = new Material(runeMaterial);
        renderer.sharedMaterial = pulseMaterial;
        StartCoroutine(ExpandPulse(pulse, pulseMaterial));
    }

    private IEnumerator ExpandPulse(GameObject pulse, Material material)
    {
        float elapsed = 0f;
        Vector3 startScale = Vector3.one * 0.2f;
        Vector3 endScale = Vector3.one * parryPulseRadius * 2f;
        while (elapsed < 0.32f && pulse != null)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / 0.32f);
            pulse.transform.localScale = Vector3.Lerp(startScale, endScale, t);
            Color color = material.color;
            color.a = 1f - t;
            material.color = color;
            yield return null;
        }
        if (pulse != null) Destroy(pulse);
        if (material != null) Destroy(material);
    }

    private static void RemoveCollider(GameObject target)
    {
        Collider targetCollider = target.GetComponent<Collider>();
        if (targetCollider != null) Destroy(targetCollider);
    }

    private static void ConfigureTransparent(Material material, Color color)
    {
        material.color = color;
        if (material.HasProperty("_Mode"))
        {
            material.SetFloat("_Mode", 3f);
            material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite", 0);
            material.DisableKeyword("_ALPHATEST_ON");
            material.EnableKeyword("_ALPHABLEND_ON");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.renderQueue = 3000;
        }
    }

    private static void SetEmission(Material material, Color color, float intensity)
    {
        if (!material.HasProperty("_EmissionColor")) return;
        material.EnableKeyword("_EMISSION");
        material.SetColor("_EmissionColor", color * intensity);
    }

    private void OnDestroy()
    {
        if (activeDomain == this) activeDomain = null;
        if (domeMaterial != null) Destroy(domeMaterial);
        if (runeMaterial != null) Destroy(runeMaterial);
        if (accentMaterial != null) Destroy(accentMaterial);
    }
}