using System.Collections;
using System.Collections.Generic;
using System;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// FAYA's Star Rift: a short charge followed by a large star-shaped magical impact.
/// </summary>
[DisallowMultipleComponent]
public sealed class StarRiftAbility : MonoBehaviour
{
    [Header("Ability")]
    [SerializeField, Min(0.1f)] private float cooldown = 9f;
    [SerializeField, Min(0.1f)] private float damage = 45f;
    [SerializeField, Min(0.5f)] private float radius = 5f;
    [SerializeField, Range(0.1f, 1f)] private float chargeDuration = 0.22f;
    [SerializeField, Range(0.1f, 1f)] private float impactDuration = 0.48f;

    [Header("Homing")]
    [SerializeField, Min(1f)] private float autoAimRange = 32f;
    [SerializeField, Range(5f, 85f)] private float autoAimAngle = 62f;
    [SerializeField, Min(30f)] private float homingTurnSpeed = 540f;

    private Player player;
    private TrueAwakening trueAwakening;
    private ThirdPersonCamera battleCamera;
    private TargetLockOn targetLockOn;
    private float nextReadyTime;
    private bool isPlaying;
    private readonly HashSet<CombatHealth> hitTargets = new HashSet<CombatHealth>();

    public event Action<StarRiftAbility> ImpactStarted;

    public float CooldownRemaining => Mathf.Max(0f, nextReadyTime - Time.time);
    public float CooldownNormalized => cooldown > 0f ? Mathf.Clamp01(CooldownRemaining / cooldown) : 0f;
    public bool IsReady => Time.time >= nextReadyTime;
    public bool IsPlaying => isPlaying;

    private void Awake()
    {
        player = GetComponent<Player>();
        trueAwakening = GetComponent<TrueAwakening>();
        battleCamera = FindObjectOfType<ThirdPersonCamera>();
        targetLockOn = GetComponent<TargetLockOn>();
        if (targetLockOn == null) targetLockOn = gameObject.AddComponent<TargetLockOn>();
    }

    public bool TryActivate(Vector3 requestedDirection)
    {
        if (trueAwakening == null) trueAwakening = GetComponent<TrueAwakening>();
        if (isPlaying || Time.time < nextReadyTime || player == null ||
            !player.IsFairyFormActive || player.IsAnnaFormActive ||
            !player.isActiveAndEnabled)
            return false;

        CombatHealth health = GetComponent<CombatHealth>();
        if (health != null && !health.IsAlive) return false;

        Vector3 direction = Vector3.ProjectOnPlane(requestedDirection, Vector3.up);
        if (direction.sqrMagnitude < 0.001f)
        {
            Camera aimCamera = Camera.main;
            direction = aimCamera != null ? Vector3.ProjectOnPlane(aimCamera.transform.forward, Vector3.up) : transform.forward;
        }
        if (direction.sqrMagnitude < 0.001f) direction = transform.forward;
        direction.Normalize();

        Transform homingTarget = FindHomingTarget(direction);
        if (homingTarget != null)
        {
            Vector3 toTarget = GetTargetFocusPoint(homingTarget) - transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > 0.001f) direction = toTarget.normalized;
        }
        transform.rotation = Quaternion.LookRotation(direction, Vector3.up);

        nextReadyTime = Time.time + cooldown;
        hitTargets.Clear();
        StartCoroutine(PlayStarRift(direction, homingTarget));
        return true;
    }

    private IEnumerator PlayStarRift(Vector3 direction, Transform homingTarget)
    {
        isPlaying = true;
        player.SetMagicCastPose(0.85f, 0f);
        CreateChargeBurst();
        if (battleCamera == null) battleCamera = FindObjectOfType<ThirdPersonCamera>();
        if (battleCamera != null) battleCamera.AddImpactZoom(0.35f, 0.42f);

        float elapsed = 0f;
        while (elapsed < chargeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            if (homingTarget != null && homingTarget.gameObject.activeInHierarchy &&
                (targetLockOn == null || targetLockOn.IsValidMagicAimTarget(homingTarget)))
            {
                Vector3 toTarget = GetTargetFocusPoint(homingTarget) - transform.position;
                toTarget.y = 0f;
                if (toTarget.sqrMagnitude > 0.001f)
                {
                    Vector3 desired = toTarget.normalized;
                    direction = Vector3.RotateTowards(direction, desired,
                        homingTurnSpeed * Mathf.Deg2Rad * Time.unscaledDeltaTime, 0f).normalized;
                    transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
                }
            }
            player.SetMagicCastPose(1f, Mathf.Clamp01(elapsed / chargeDuration) * 0.18f);
            yield return null;
        }

        player.SetMagicCastPose(0.2f, 1f);
        Vector3 impactCenter = homingTarget != null && homingTarget.gameObject.activeInHierarchy
            ? GetTargetImpactPoint(homingTarget)
            : transform.position + direction * 2.15f + Vector3.up * (player.IsFlying ? 1.0f : 0.35f);
        Action<StarRiftAbility> impactHandler = ImpactStarted;
        if (impactHandler != null) impactHandler(this);
        ResolveImpact(impactCenter, direction);
        CreateStarImpact(impactCenter, direction);

        if (battleCamera != null)
        {
            battleCamera.AddImpactZoom(0.95f, 0.24f);
            battleCamera.AddCameraShake(0.24f, 0.22f);
        }
        CombatTimeEffects.RequestHitStop(this, 0.075f, 0.055f, 0.04f);

        elapsed = 0f;
        while (elapsed < impactDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float fade = 1f - Mathf.Clamp01(elapsed / impactDuration);
            player.SetMagicCastPose(0f, fade);
            yield return null;
        }

        player.SetMagicCastPose(0f, 0f);
        isPlaying = false;
    }


    private Transform FindHomingTarget(Vector3 attackDirection)
    {
        if (targetLockOn == null)
        {
            targetLockOn = GetComponent<TargetLockOn>();
            if (targetLockOn == null) targetLockOn = gameObject.AddComponent<TargetLockOn>();
        }
        Camera aimCamera = Camera.main;
        Vector3 viewDirection = aimCamera != null ? aimCamera.transform.forward : attackDirection;
        if (viewDirection.sqrMagnitude < 0.001f) viewDirection = transform.forward;
        viewDirection.Normalize();

        Transform locked = targetLockOn != null ? targetLockOn.CurrentTargetTransform : null;
        if (IsHomingCandidate(locked, viewDirection)) return locked;

        Collider[] nearby = Physics.OverlapSphere(
            transform.position, autoAimRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        Transform bestTarget = null;
        float bestScore = float.PositiveInfinity;
        HashSet<Transform> checkedTargets = new HashSet<Transform>();

        for (int i = 0; i < nearby.Length; i++)
        {
            Collider candidateCollider = nearby[i];
            if (candidateCollider == null) continue;

            EnemyAgent enemy = candidateCollider.GetComponentInParent<EnemyAgent>();
            DarkFayaAgent darkBoss = candidateCollider.GetComponentInParent<DarkFayaAgent>();
            Transform candidate = enemy != null ? enemy.transform : (darkBoss != null ? darkBoss.transform : null);
            if (candidate == null || !checkedTargets.Add(candidate) || !IsHomingCandidate(candidate, viewDirection))
                continue;

            Vector3 point = GetTargetFocusPoint(candidate);
            float distance = Vector3.Distance(transform.position, point);
            Vector3 cameraOrigin = aimCamera != null ? aimCamera.transform.position : transform.position;
            float angle = Vector3.Angle(viewDirection, point - cameraOrigin);
            float score = angle * 1.8f + distance * 0.22f;
            if (score < bestScore)
            {
                bestScore = score;
                bestTarget = candidate;
            }
        }
        return bestTarget;
    }

    private bool IsHomingCandidate(Transform candidate, Vector3 viewDirection)
    {
        if (candidate == null || !candidate.gameObject.activeInHierarchy ||
            targetLockOn == null || !targetLockOn.IsValidMagicAimTarget(candidate))
            return false;

        Camera aimCamera = Camera.main;
        Vector3 cameraOrigin = aimCamera != null ? aimCamera.transform.position : transform.position;
        Vector3 fromCamera = GetTargetFocusPoint(candidate) - cameraOrigin;
        float distance = Vector3.Distance(transform.position, GetTargetFocusPoint(candidate));
        return distance <= autoAimRange && fromCamera.sqrMagnitude > 0.001f &&
            Vector3.Angle(viewDirection, fromCamera) <= autoAimAngle;
    }

    private Vector3 GetTargetFocusPoint(Transform candidate)
    {
        return targetLockOn != null ? targetLockOn.GetMagicAimPoint(candidate) : candidate.position + Vector3.up;
    }

    private Vector3 GetTargetImpactPoint(Transform candidate)
    {
        Vector3 point = GetTargetFocusPoint(candidate);
        return point - Vector3.up * (player.IsFlying ? 0.35f : 0.75f);
    }

    private void ResolveImpact(Vector3 center, Vector3 direction)
    {
        Collider[] hits = Physics.OverlapSphere(center, radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        int hitCount = 0;
        for (int i = 0; i < hits.Length; i++)
        {
            Collider hit = hits[i];
            if (hit == null || hit.transform == transform || hit.transform.IsChildOf(transform)) continue;

            CombatHealth targetHealth = hit.GetComponentInParent<CombatHealth>();
            if (targetHealth == null || !targetHealth.IsAlive || hitTargets.Contains(targetHealth)) continue;

            EnemyAgent enemy = targetHealth.GetComponentInParent<EnemyAgent>();
            DarkFayaAgent darkBoss = targetHealth.GetComponentInParent<DarkFayaAgent>();
            if (enemy == null && darkBoss == null) continue;

            Vector3 toTarget = targetHealth.transform.position - transform.position;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > 0.01f && Vector3.Dot(direction, toTarget.normalized) < -0.35f) continue;

            hitTargets.Add(targetHealth);
            float awakenedDamage = trueAwakening != null && trueAwakening.IsAwakened ? damage * 1.55f : damage;
            targetHealth.TakeDamage(awakenedDamage, this, false);
            hitCount++;
            FairyDomain.AddResonance(12f, targetHealth.transform.position);
        }

        if (hitCount > 0 && battleCamera != null)
        {
            battleCamera.AddCameraShake(Mathf.Min(0.34f, 0.18f + hitCount * 0.035f), 0.26f);
        }
    }

    private void CreateChargeBurst()
    {
        GameObject charge = new GameObject("FAYA Star Rift - charge");
        charge.transform.position = transform.position + Vector3.up * 1.15f;
        charge.transform.rotation = transform.rotation;
        LineRenderer ring = charge.AddComponent<LineRenderer>();
        ring.useWorldSpace = false;
        ring.loop = true;
        ring.positionCount = 49;
        ring.startWidth = 0.045f;
        ring.endWidth = 0.025f;
        ring.material = CreateGlowMaterial(trueAwakening != null && trueAwakening.IsAwakened
            ? new Color(0.70f, 0.34f, 1f, 0.98f)
            : new Color(0.55f, 0.82f, 1f, 0.95f));
        for (int i = 0; i < ring.positionCount; i++)
        {
            float angle = i * Mathf.PI * 2f / (ring.positionCount - 1);
            ring.SetPosition(i, new Vector3(Mathf.Cos(angle) * 0.7f, Mathf.Sin(angle) * 0.7f, 0f));
        }
        Destroy(charge, chargeDuration + 0.15f);
    }

    private void CreateStarImpact(Vector3 center, Vector3 direction)
    {
        GameObject effect = new GameObject("FAYA Star Rift - impact");
        effect.transform.position = center;
        effect.transform.rotation = Quaternion.LookRotation(direction, Vector3.up);

        Material starMaterial = CreateGlowMaterial(trueAwakening != null && trueAwakening.IsAwakened
            ? new Color(0.76f, 0.38f, 1f, 1f)
            : new Color(0.55f, 0.84f, 1f, 1f));
        LineRenderer star = effect.AddComponent<LineRenderer>();
        star.useWorldSpace = false;
        star.loop = true;
        star.positionCount = 11;
        star.startWidth = 0.13f;
        star.endWidth = 0.075f;
        star.numCapVertices = 4;
        star.material = starMaterial;
        star.startColor = new Color(0.68f, 0.9f, 1f, 1f);
        star.endColor = new Color(1f, 0.86f, 0.56f, 0.95f);

        for (int i = 0; i < 10; i++)
        {
            float angle = Mathf.PI * 0.5f + i * Mathf.PI / 5f;
            float pointRadius = i % 2 == 0 ? 2.25f : 0.92f;
            star.SetPosition(i, new Vector3(Mathf.Cos(angle) * pointRadius, Mathf.Sin(angle) * pointRadius, 0f));
        }
        star.SetPosition(10, star.GetPosition(0));

        for (int ray = 0; ray < 5; ray++)
        {
            float angle = Mathf.PI * 0.5f + ray * Mathf.PI * 2f / 5f;
            GameObject rayObject = new GameObject("Star ray " + ray);
            rayObject.transform.SetParent(effect.transform, false);
            LineRenderer line = rayObject.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.positionCount = 2;
            line.startWidth = 0.11f;
            line.endWidth = 0.025f;
            line.material = starMaterial;
            line.SetPosition(0, Vector3.zero);
            line.SetPosition(1, new Vector3(Mathf.Cos(angle) * 3.2f, Mathf.Sin(angle) * 3.2f, 0f));
        }

        CreateGroundShockwave(center, starMaterial);
        Light glow = effect.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = trueAwakening != null && trueAwakening.IsAwakened
            ? new Color(0.72f, 0.40f, 1f, 1f)
            : new Color(0.48f, 0.78f, 1f, 1f);
        glow.intensity = 5f;
        glow.range = 8f;

        Material impactSheetMaterial;
        ParticleSystem impactFrames = CreateImpactFrameAnimation(center, impactDuration,
            out impactSheetMaterial);
        StartCoroutine(AnimateImpact(effect, star, glow, impactFrames, impactSheetMaterial,
            starMaterial, impactDuration));
    }

    private ParticleSystem CreateImpactFrameAnimation(Vector3 center, float duration,
        out Material animationMaterial)
    {
        animationMaterial = null;
        Texture2D frameSheet = Resources.Load<Texture2D>("Combat/Star_Rift_Impact_Sheet");
        if (frameSheet == null)
        {
            Debug.LogWarning("[Star Rift] Missing Resources/Combat/Star_Rift_Impact_Sheet.png.", this);
            return null;
        }

        Shader shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null)
        {
            Debug.LogWarning("[Star Rift] No transparent shader is available for the impact animation.", this);
            return null;
        }

        animationMaterial = new Material(shader)
        {
            name = "FAYA Star Rift - Chromatic Impact Frames",
            mainTexture = frameSheet,
            color = Color.white,
            renderQueue = (int)RenderQueue.Transparent
        };
        if (animationMaterial.HasProperty("_MainTex"))
            animationMaterial.SetTexture("_MainTex", frameSheet);
        if (animationMaterial.HasProperty("_BaseMap"))
            animationMaterial.SetTexture("_BaseMap", frameSheet);
        if (animationMaterial.HasProperty("_Color"))
            animationMaterial.SetColor("_Color", Color.white);
        if (animationMaterial.HasProperty("_BaseColor"))
            animationMaterial.SetColor("_BaseColor", Color.white);
        if (animationMaterial.HasProperty("_Surface")) animationMaterial.SetFloat("_Surface", 1f);
        if (animationMaterial.HasProperty("_Blend")) animationMaterial.SetFloat("_Blend", 0f);
        if (animationMaterial.HasProperty("_Mode")) animationMaterial.SetFloat("_Mode", 2f);
        if (animationMaterial.HasProperty("_ZWrite")) animationMaterial.SetFloat("_ZWrite", 0f);
        if (animationMaterial.HasProperty("_Cull")) animationMaterial.SetFloat("_Cull", 0f);
        if (animationMaterial.HasProperty("_SrcBlend"))
            animationMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (animationMaterial.HasProperty("_DstBlend"))
            animationMaterial.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        animationMaterial.SetOverrideTag("RenderType", "Transparent");
        animationMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        animationMaterial.EnableKeyword("_ALPHABLEND_ON");

        GameObject animationObject = new GameObject("FAYA Star Rift - Frame-by-frame Impact");
        animationObject.transform.position = center;
        ParticleSystem particles = animationObject.AddComponent<ParticleSystem>();
        var main = particles.main;
        main.duration = duration;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = duration;
        main.startSpeed = 0f;
        main.startSize = radius * 1.65f;
        main.useUnscaledTime = true;
        main.startColor = Color.white;
        main.maxParticles = 1;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;

        var emission = particles.emission;
        emission.enabled = false;
        var shape = particles.shape;
        shape.enabled = false;

        // Play the generated 4x4 flipbook over the particle lifetime instead of holding one image frame.
        var textureAnimation = particles.textureSheetAnimation;
        textureAnimation.enabled = true;
        textureAnimation.mode = ParticleSystemAnimationMode.Grid;
        textureAnimation.numTilesX = 4;
        textureAnimation.numTilesY = 4;
        textureAnimation.animation = ParticleSystemAnimationType.WholeSheet;
        textureAnimation.cycleCount = 1;
        textureAnimation.frameOverTime = new ParticleSystem.MinMaxCurve(1f,
            AnimationCurve.Linear(0f, 0f, 1f, 1f));

        var sizeOverLifetime = particles.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.42f), new Keyframe(0.18f, 1.12f),
            new Keyframe(0.62f, 0.84f), new Keyframe(1f, 0.42f)));

        Gradient fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.95f, 0.12f),
                new GradientAlphaKey(0.82f, 0.58f),
                new GradientAlphaKey(0f, 1f)
            });
        var colorOverLifetime = particles.colorOverLifetime;
        colorOverLifetime.enabled = true;
        colorOverLifetime.color = new ParticleSystem.MinMaxGradient(fade);

        ParticleSystemRenderer renderer = particles.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = animationMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        particles.Play(true);
        ParticleSystem.EmitParams emit = new ParticleSystem.EmitParams
        {
            position = center,
            velocity = Vector3.zero,
            startSize = radius * 1.65f,
            startLifetime = duration,
            startColor = Color.white,
            rotation = UnityEngine.Random.Range(-0.04f, 0.04f)
        };
        particles.Emit(emit, 1);
        return particles;
    }

    private void CreateGroundShockwave(Vector3 center, Material material)
    {
        GameObject ringObject = new GameObject("Star Rift - ground shockwave");
        ringObject.transform.position = new Vector3(center.x, center.y - 0.25f, center.z);
        LineRenderer ring = ringObject.AddComponent<LineRenderer>();
        ring.useWorldSpace = false;
        ring.loop = true;
        ring.positionCount = 65;
        ring.startWidth = 0.14f;
        ring.endWidth = 0.06f;
        ring.material = material;
        for (int i = 0; i < ring.positionCount; i++)
        {
            float angle = i * Mathf.PI * 2f / (ring.positionCount - 1);
            ring.SetPosition(i, new Vector3(Mathf.Cos(angle) * 0.35f, 0f, Mathf.Sin(angle) * 0.35f));
        }
        StartCoroutine(AnimateShockwave(ringObject.transform, ring, impactDuration));
    }

    private IEnumerator AnimateImpact(GameObject effect, LineRenderer star, Light glow,
        ParticleSystem frameAnimation, Material frameMaterial, Material starMaterial, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration && effect != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float scale = Mathf.Lerp(0.45f, 1.15f, Mathf.SmoothStep(0f, 1f, t));
            effect.transform.localScale = Vector3.one * scale;
            if (glow != null) glow.intensity = Mathf.Lerp(5f, 0f, t);
            if (star != null)
            {
                Color color = Color.Lerp(new Color(0.7f, 0.92f, 1f, 1f), new Color(0.45f, 0.72f, 1f, 0f), t);
                star.startColor = color;
                star.endColor = new Color(1f, 0.82f, 0.5f, 1f - t);
            }
            yield return null;
        }
        if (effect != null) Destroy(effect);
        if (frameAnimation != null) Destroy(frameAnimation.gameObject);
        if (frameMaterial != null) Destroy(frameMaterial);
        if (starMaterial != null) Destroy(starMaterial);
    }

    private IEnumerator AnimateShockwave(Transform ringTransform, LineRenderer ring, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration && ringTransform != null)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float radiusNow = Mathf.Lerp(0.35f, radius, t);
            ringTransform.localScale = new Vector3(radiusNow / 0.35f, 1f, radiusNow / 0.35f);
            if (ring != null)
            {
                ring.startColor = new Color(0.62f, 0.86f, 1f, 1f - t);
                ring.endColor = new Color(1f, 0.8f, 0.48f, 0.65f * (1f - t));
            }
            yield return null;
        }
        if (ringTransform != null) Destroy(ringTransform.gameObject);
    }

    private static Material CreateGlowMaterial(Color color)
    {
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        Material material = new Material(shader);
        material.color = color;
        return material;
    }
}
