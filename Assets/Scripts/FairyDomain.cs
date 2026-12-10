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

    private readonly HashSet<CombatHealth> pulseHits = new HashSet<CombatHealth>();
    private readonly List<Transform> orbiters = new List<Transform>();
    private float expiresAt;
    private Material domeMaterial;
    private Material runeMaterial;
    private Light domainLight;

    public static bool IsActive => activeDomain != null;
    public float Remaining => Mathf.Max(0f, expiresAt - Time.time);
    public float Radius => radius;

    public static float GetEnemyTimeMultiplier(Vector3 position, bool boss)
    {
        if (activeDomain == null || !activeDomain.Contains(position)) return 1f;
        return boss ? activeDomain.bossSlow : activeDomain.enemySlow;
    }

    public static float GetPlayerDamageMultiplier(Vector3 position)
    {
        return activeDomain != null && activeDomain.Contains(position)
            ? activeDomain.magicDamageMultiplier : 1f;
    }

    public static void TriggerParryPulse(Vector3 position)
    {
        if (activeDomain != null && activeDomain.Contains(position))
            activeDomain.EmitParryPulse(position);
    }

    public void Initialize(Vector3 center, float domainRadius, float domainDuration)
    {
        transform.position = center;
        radius = Mathf.Max(3f, domainRadius);
        duration = Mathf.Max(1f, domainDuration);
        expiresAt = Time.time + duration;
        activeDomain = this;
        BuildVisuals();
    }

    private bool Contains(Vector3 point)
    {
        Vector3 flat = point - transform.position;
        flat.y = 0f;
        return flat.sqrMagnitude <= radius * radius && Mathf.Abs(point.y - transform.position.y) <= radius * 1.35f;
    }

    private void Update()
    {
        if (Time.time >= expiresAt)
        {
            Destroy(gameObject);
            return;
        }

        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 2.2f);
        if (domeMaterial != null)
            domeMaterial.SetColor("_Color", new Color(0.34f, 0.58f, 1f, 0.075f + pulse * 0.035f));
        if (domainLight != null)
            domainLight.intensity = 1.1f + pulse * 0.45f;

        for (int i = 0; i < orbiters.Count; i++)
        {
            Transform orbiter = orbiters[i];
            if (orbiter == null) continue;
            orbiter.Rotate(Vector3.up, (18f + i * 4f) * Time.deltaTime, Space.World);
            Vector3 p = orbiter.localPosition;
            p.y = 2.0f + Mathf.Sin(Time.time * 1.5f + i * 1.7f) * 0.35f;
            orbiter.localPosition = p;
        }
    }

    private void BuildVisuals()
    {
        Shader shader = Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Color");

        GameObject dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        dome.name = "Eden Celestial Dome";
        dome.transform.SetParent(transform, false);
        dome.transform.localPosition = Vector3.up * 0.25f;
        dome.transform.localScale = Vector3.one * radius * 2f;
        Collider domeCollider = dome.GetComponent<Collider>();
        if (domeCollider != null) Destroy(domeCollider);
        Renderer domeRenderer = dome.GetComponent<Renderer>();
        domeMaterial = new Material(shader);
        ConfigureTransparent(domeMaterial, new Color(0.34f, 0.58f, 1f, 0.09f));
        domeRenderer.sharedMaterial = domeMaterial;

        runeMaterial = new Material(shader);
        ConfigureTransparent(runeMaterial, new Color(0.62f, 0.78f, 1f, 0.9f));
        CreateRing("Eden Outer Rune", radius * 0.98f, 0.09f, runeMaterial, 144);
        CreateRing("Eden Inner Rune", radius * 0.72f, 0.045f, runeMaterial, 120);
        CreateRing("Eden Core Rune", radius * 0.38f, 0.035f, runeMaterial, 96);

        GameObject lightObject = new GameObject("Eden Celestial Light");
        lightObject.transform.SetParent(transform, false);
        lightObject.transform.localPosition = Vector3.up * 4f;
        domainLight = lightObject.AddComponent<Light>();
        domainLight.type = LightType.Point;
        domainLight.color = new Color(0.48f, 0.68f, 1f);
        domainLight.range = radius * 1.7f;
        domainLight.intensity = 1.35f;

        for (int i = 0; i < 8; i++)
        {
            GameObject crystal = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            crystal.name = "Eden Floating Star Crystal";
            crystal.transform.SetParent(transform, false);
            float angle = i * Mathf.PI * 2f / 8f;
            crystal.transform.localPosition = new Vector3(Mathf.Cos(angle) * radius * 0.72f, 2f, Mathf.Sin(angle) * radius * 0.72f);
            crystal.transform.localScale = new Vector3(0.22f, Random.Range(0.42f, 0.68f), 0.22f);
            crystal.transform.localRotation = Quaternion.Euler(0f, i * 31f, 45f);
            Collider crystalCollider = crystal.GetComponent<Collider>();
            if (crystalCollider != null) Destroy(crystalCollider);
            crystal.GetComponent<Renderer>().sharedMaterial = runeMaterial;
            orbiters.Add(crystal.transform);
        }

        CreateStars();
    }

    private void CreateRing(string objectName, float ringRadius, float width, Material material, int segments)
    {
        GameObject ringObject = new GameObject(objectName);
        ringObject.transform.SetParent(transform, false);
        ringObject.transform.localPosition = Vector3.up * 0.08f;
        LineRenderer line = ringObject.AddComponent<LineRenderer>();
        line.useWorldSpace = false;
        line.loop = true;
        line.positionCount = segments;
        line.startWidth = width;
        line.endWidth = width;
        line.sharedMaterial = material;
        line.numCapVertices = 2;
        for (int i = 0; i < segments; i++)
        {
            float angle = i * Mathf.PI * 2f / segments;
            line.SetPosition(i, new Vector3(Mathf.Cos(angle) * ringRadius, 0f, Mathf.Sin(angle) * ringRadius));
        }
    }

    private void CreateStars()
    {
        GameObject starsObject = new GameObject("Eden Starfield Particles");
        starsObject.transform.SetParent(transform, false);
        starsObject.transform.localPosition = Vector3.up * 3f;
        ParticleSystem particles = starsObject.AddComponent<ParticleSystem>();
        var main = particles.main;
        main.loop = true;
        main.startLifetime = 5f;
        main.startSpeed = 0.12f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.11f);
        main.maxParticles = 180;
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.68f, 0.82f, 1f, 0.9f), new Color(1f, 0.76f, 0.98f, 0.9f));
        var emission = particles.emission;
        emission.rateOverTime = 28f;
        var shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = radius * 0.92f;
        var velocity = particles.velocityOverLifetime;
        velocity.enabled = true;
        // Unity requires X, Y and Z to use the same MinMaxCurve mode.
        // Use Two Constants for all axes to avoid the Particle System mode error.
        velocity.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        velocity.y = new ParticleSystem.MinMaxCurve(0.08f, 0.28f);
        velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        particles.Play();
    }

    private void EmitParryPulse(Vector3 position)
    {
        pulseHits.Clear();
        Collider[] overlaps = Physics.OverlapSphere(position, parryPulseRadius);
        for (int i = 0; i < overlaps.Length; i++)
        {
            CombatHealth target = overlaps[i].GetComponentInParent<CombatHealth>();
            if (target == null || target.GetComponent<Player>() != null || !target.IsAlive || !pulseHits.Add(target))
                continue;
            if (target.GetComponent<EnemyAgent>() == null && target.GetComponent<DarkFayaAgent>() == null)
                continue;
            target.TakeDamage(parryPulseDamage);
        }
        GameObject pulse = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        pulse.name = "Eden Parry Pulse";
        pulse.transform.position = position;
        pulse.transform.localScale = Vector3.one * 0.2f;
        Collider pulseCollider = pulse.GetComponent<Collider>();
        if (pulseCollider != null) Destroy(pulseCollider);
        Renderer renderer = pulse.GetComponent<Renderer>();
        renderer.material = new Material(runeMaterial);
        StartCoroutine(ExpandPulse(pulse, renderer.material));
    }

    private System.Collections.IEnumerator ExpandPulse(GameObject pulse, Material material)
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

    private void OnDestroy()
    {
        if (activeDomain == this) activeDomain = null;
        if (domeMaterial != null) Destroy(domeMaterial);
        if (runeMaterial != null) Destroy(runeMaterial);
    }
}