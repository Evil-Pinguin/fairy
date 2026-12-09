using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Fairy combat abilities: combo-linked impulses, a chargeable strike, and a temporary barrier.
/// </summary>
public sealed class FairyMagic : MonoBehaviour
{
    private const float ImpulseSpeed = 14f;
    private const float ImpulseMaxDistance = 9f;
    private const float ImpulseCooldown = 0.65f;
    private const float ChargedAttackStartThreshold = 0.30f;
    private const float ChargedAttackHoldDuration = 1.8f;
    private const float AttackPoseRecoveryDuration = 0.28f;
    private const float ComboWindowSeconds = 3.5f;
    private const float ShieldCapacity = 40f;
    private const float ShieldDuration = 8.5f;
    private const float ShieldCooldown = 10f;

    private enum AttackType
    {
        Impulse,
        EmpoweredStrike
    }

    private sealed class ImpulseEffect
    {
        public Transform Transform;
        public Material Material;
        public Light Light;
        public Vector3 Direction;
        public float Travelled;
        public float Age;
        public float Charge;
        public float InitialWidth;
        public float Speed;
        public float MaxDistance;
        public float Damage;
        public AttackType AttackType;
        public bool ComboFinisher;
        public bool IsHeart;
        public bool HitSurface;
    }

    private readonly List<ImpulseEffect> impulseEffects = new List<ImpulseEffect>();
    private readonly List<Material> ownedMaterials = new List<Material>();

    private Mesh heartMesh;
    private Camera mainCamera;
    private Player player;
    private CombatHealth combatHealth;
    private ProceduralHeroine heroine;
    private TargetLockOn targetLockOn;
    private Transform handAnchor;
    private Transform fallbackHandAnchor;
    private float nextImpulseTime;
    private bool isChargingAttack;
    private bool isMouseAttackHeld;
    private bool mouseAttackChargeCancelled;
    private float mouseAttackStartedAt;
    private float attackChargeStartedAt;
    private float chargeVisualAmount;
    private float attackPoseCharge;
    private float attackReleasedAt = -1f;
    private int comboStep;
    private float comboLastHitAt = -ComboWindowSeconds;
    private float shieldExpiresAt;
    private float nextShieldReadyTime;

    /// <summary>Signals successful player spell or shield use to listeners such as adaptive enemies.</summary>
    public event Action<FairyMagic, string> AbilityUsed;

    public string ComboStatus
    {
        get
        {
            if (comboStep == 0 || Time.time - comboLastHitAt >= ComboWindowSeconds)
            {
                return "—";
            }
            return comboStep + "/3";
        }
    }

    public string ShieldStatus
    {
        get
        {
            if (combatHealth != null && combatHealth.HasShield)
            {
                return Mathf.CeilToInt(combatHealth.ShieldIntegrity) + "/" + Mathf.CeilToInt(combatHealth.ShieldCapacity);
            }

            float remaining = Mathf.Max(0f, nextShieldReadyTime - Time.time);
            return remaining > 0f ? remaining.ToString("0.0") + "с" : "ГОТОВ";
        }
    }

    private void Awake()
    {
        mainCamera = Camera.main;
        player = GetComponent<Player>();
        combatHealth = GetComponent<CombatHealth>();
        heroine = GetComponent<ProceduralHeroine>();
        targetLockOn = GetComponent<TargetLockOn>();

        GameObject anchorObject = new GameObject("Fairy Magic Hand Anchor");
        fallbackHandAnchor = anchorObject.transform;
        fallbackHandAnchor.SetParent(transform, false);
        fallbackHandAnchor.localPosition = new Vector3(0.72f, 1.08f, 0.08f);
        handAnchor = fallbackHandAnchor;
        heartMesh = CreateHeartMesh();
    }

    public void SetHandAnchor(Transform anchor)
    {
        if (anchor == null)
        {
            return;
        }

        handAnchor = anchor;
        if (fallbackHandAnchor != null && fallbackHandAnchor != anchor)
        {
            Destroy(fallbackHandAnchor.gameObject);
            fallbackHandAnchor = null;
        }
    }

    private void Update()
    {
        if (mainCamera == null)
        {
            mainCamera = Camera.main;
        }
        if (combatHealth == null)
        {
            combatHealth = GetComponent<CombatHealth>();
        }
        if (shieldExpiresAt > 0f && Time.time >= shieldExpiresAt)
        {
            if (combatHealth != null)
            {
                combatHealth.ClearShield();
            }
            shieldExpiresAt = 0f;
        }

        if (Input.GetKeyDown(KeyCode.R))
        {
            ActivateShield();
        }

        UpdatePrimaryAttack(Time.deltaTime);

        if (!isChargingAttack && (Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4)))
        {
            CastImpulse(0f, false);
        }

        UpdateImpulseEffects(Time.deltaTime);
    }

    private void ActivateShield()
    {
        if (Time.time < nextShieldReadyTime)
        {
            return;
        }
        if (combatHealth == null)
        {
            combatHealth = GetComponent<CombatHealth>();
        }
        if (combatHealth == null || !combatHealth.IsAlive || combatHealth.HasShield)
        {
            return;
        }

        combatHealth.GrantShield(ShieldCapacity);
        shieldExpiresAt = Time.time + ShieldDuration;
        nextShieldReadyTime = Time.time + ShieldCooldown;
        NotifyAbilityUsed("SHIELD");
    }

    private void NotifyAbilityUsed(string abilityName)
    {
        Action<FairyMagic, string> handler = AbilityUsed;
        if (handler != null)
        {
            handler(this, abilityName);
        }
    }

    private void UpdatePrimaryAttack(float deltaTime)
    {
        if (Input.GetMouseButtonDown(0) && !isMouseAttackHeld)
        {
            isMouseAttackHeld = true;
            mouseAttackStartedAt = Time.time;
            mouseAttackChargeCancelled = false;
        }

        bool canCharge = player != null && player.IsFairyFormActive;
        if (!canCharge && (isChargingAttack || chargeVisualAmount > 0f || attackReleasedAt >= 0f))
        {
            if (isChargingAttack)
            {
                mouseAttackChargeCancelled = true;
            }
            CancelChargedAttack();
        }

        float heldDuration = isMouseAttackHeld ? Time.time - mouseAttackStartedAt : 0f;
        if (isMouseAttackHeld && canCharge && !mouseAttackChargeCancelled && !isChargingAttack &&
            Time.time >= nextImpulseTime && heldDuration >= ChargedAttackStartThreshold)
        {
            isChargingAttack = true;
            attackChargeStartedAt = mouseAttackStartedAt + ChargedAttackStartThreshold;
            chargeVisualAmount = 0f;
            attackReleasedAt = -1f;
        }

        float charge = 0f;
        if (isChargingAttack)
        {
            charge = Mathf.Clamp01((Time.time - attackChargeStartedAt) / ChargedAttackHoldDuration);
            chargeVisualAmount = Mathf.Lerp(0.12f, 1f, charge);
            if (heroine != null)
            {
                heroine.SetAttackCharge(chargeVisualAmount, Time.time);
                heroine.SetAttackPose(charge, 0f);
            }
        }
        else if (chargeVisualAmount > 0f)
        {
            chargeVisualAmount = Mathf.MoveTowards(chargeVisualAmount, 0f, deltaTime * 4.5f);
            if (heroine != null)
            {
                heroine.SetAttackCharge(chargeVisualAmount, Time.time);
            }
        }

        if (isMouseAttackHeld && Input.GetMouseButtonUp(0))
        {
            bool releaseChargedAttack = isChargingAttack;
            isChargingAttack = false;
            if (releaseChargedAttack)
            {
                attackPoseCharge = charge;
                attackReleasedAt = Time.time;
                if (heroine != null)
                {
                    heroine.SetAttackPose(charge, 1f);
                }
                CastImpulse(Mathf.Lerp(0.25f, 1f, charge), true);
            }
            else if (!mouseAttackChargeCancelled)
            {
                CastImpulse(0f, false);
            }

            isMouseAttackHeld = false;
            mouseAttackChargeCancelled = false;
        }

        if (heroine != null && !isChargingAttack)
        {
            if (attackReleasedAt >= 0f)
            {
                float progress = Mathf.Clamp01((Time.time - attackReleasedAt) / AttackPoseRecoveryDuration);
                float returningCharge = Mathf.Lerp(attackPoseCharge, 0f, progress);
                float strike = 1f - Mathf.SmoothStep(0f, 1f, progress);
                heroine.SetAttackPose(returningCharge, strike);
                if (progress >= 1f)
                {
                    attackReleasedAt = -1f;
                    attackPoseCharge = 0f;
                    heroine.SetAttackPose(0f, 0f);
                }
            }
            else
            {
                heroine.SetAttackPose(0f, 0f);
            }
        }
    }

    private void CancelChargedAttack()
    {
        isChargingAttack = false;
        chargeVisualAmount = 0f;
        attackPoseCharge = 0f;
        attackReleasedAt = -1f;
        if (heroine != null)
        {
            heroine.SetAttackCharge(0f, Time.time);
            heroine.SetAttackPose(0f, 0f);
        }
    }

    private bool TryDamageInSphere(Vector3 center, float radius, float damage, AttackType attackType, bool comboFinisher = false)
    {
        Collider[] overlaps = Physics.OverlapSphere(
            center,
            radius,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore);
        CombatHealth ownerHealth = GetComponent<CombatHealth>();
        for (int i = 0; i < overlaps.Length; i++)
        {
            if (ApplyDamage(overlaps[i], damage, ownerHealth, attackType, comboFinisher))
            {
                return true;
            }
        }
        return false;
    }

    private bool ApplyDamage(Collider hitCollider, float damage, AttackType attackType, bool comboFinisher = false)
    {
        return ApplyDamage(hitCollider, damage, GetComponent<CombatHealth>(), attackType, comboFinisher);
    }

    private bool ApplyDamage(Collider hitCollider, float damage, CombatHealth ownerHealth, AttackType attackType, bool comboFinisher = false)
    {
        if (hitCollider == null)
        {
            return false;
        }

        CombatHealth targetHealth = hitCollider.GetComponentInParent<CombatHealth>();
        if (targetHealth == null || targetHealth == ownerHealth)
        {
            return false;
        }

        bool hit = targetHealth.TakeDamage(damage);
        if (hit)
        {
            RegisterComboHit(attackType);
            if (comboFinisher)
            {
                CombatFeedback targetFeedback = targetHealth.GetComponent<CombatFeedback>();
                if (targetFeedback != null)
                {
                    targetFeedback.PlayMagicBurst(22, true);
                }
            }
        }
        return hit;
    }

    private bool IsComboFinisherReady
    {
        get
        {
            return comboStep == 2 && Time.time - comboLastHitAt < ComboWindowSeconds;
        }
    }

    private void RegisterComboHit(AttackType attackType)
    {
        if (Time.time - comboLastHitAt >= ComboWindowSeconds)
        {
            comboStep = 0;
        }

        switch (attackType)
        {
            case AttackType.Impulse:
                comboStep = Mathf.Min(comboStep + 1, 2);
                break;
            case AttackType.EmpoweredStrike:
                comboStep = 0;
                break;
        }

        comboLastHitAt = Time.time;
    }

    private void CastImpulse(float charge, bool launchFromHand)
    {
        if (Time.time < nextImpulseTime)
        {
            return;
        }

        charge = Mathf.Clamp01(charge);
        nextImpulseTime = Time.time + ImpulseCooldown;
        Vector3 launchOrigin = launchFromHand && handAnchor != null
            ? handAnchor.position
            : transform.position + Vector3.up * 0.98f;
        Vector3 direction = Vector3.ProjectOnPlane(GetAimDirection(launchOrigin), Vector3.up);
        if (!IsUsableDirection(direction))
        {
            direction = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        }
        if (!IsUsableDirection(direction))
        {
            direction = Vector3.forward;
        }
        direction.Normalize();

        Vector3 startPosition = launchOrigin + direction * (launchFromHand ? 0.24f : 0.68f);
        bool comboFinisher = launchFromHand && IsComboFinisherReady;
        NotifyAbilityUsed(launchFromHand ? "EMPOWERED STRIKE" : "IMPULSE");
        float visualCharge = comboFinisher ? Mathf.Max(charge, 0.65f) : charge;
        float initialWidth = Mathf.Lerp(0.68f, 1.4f, visualCharge);
        float thickness = Mathf.Lerp(0.12f, 0.22f, visualCharge);
        float damage = Mathf.Lerp(18f, 45f, charge);
        float maxDistance = Mathf.Lerp(ImpulseMaxDistance, 15f, charge);
        if (comboFinisher)
        {
            damage *= 1.45f;
            maxDistance = Mathf.Max(maxDistance, 18f);
        }
        AttackType attackType = launchFromHand ? AttackType.EmpoweredStrike : AttackType.Impulse;
        bool heartProjectile = player != null && player.IsAnnaFormActive && heartMesh != null;

        GameObject pulse;
        Renderer pulseRenderer;
        if (heartProjectile)
        {
            pulse = new GameObject("Anna - Heart Spell");
            MeshFilter meshFilter = pulse.AddComponent<MeshFilter>();
            meshFilter.sharedMesh = heartMesh;
            pulseRenderer = pulse.AddComponent<MeshRenderer>();
            pulseRenderer.shadowCastingMode = ShadowCastingMode.Off;
            pulseRenderer.receiveShadows = false;
        }
        else
        {
            pulse = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            pulseRenderer = pulse.GetComponent<Renderer>();
        }

        pulse.name = heartProjectile
            ? (comboFinisher ? "Anna - Heart Combo Finisher" : (launchFromHand ? "Anna - Charged Heart Spell" : "Anna - Heart Spell"))
            : (comboFinisher ? "Fairy Combo Finisher" : (launchFromHand ? "Charged Fairy Strike" : "Fairy Magic Impulse"));
        pulse.transform.position = startPosition;
        pulse.transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
        pulse.transform.localScale = GetProjectileScale(initialWidth, thickness, heartProjectile);

        Collider pulseCollider = pulse.GetComponent<Collider>();
        if (pulseCollider != null)
        {
            pulseCollider.enabled = false;
        }

        Material pulseMaterial = CreatePulseMaterial(visualCharge, heartProjectile);
        if (pulseRenderer != null && pulseMaterial != null)
        {
            pulseRenderer.sharedMaterial = pulseMaterial;
        }

        Light pulseLight = pulse.AddComponent<Light>();
        pulseLight.type = LightType.Point;
        pulseLight.color = heartProjectile ? new Color(1f, 0.18f, 0.54f, 1f) : new Color(0.30f, 0.78f, 1f, 1f);
        pulseLight.intensity = 1.2f + visualCharge * 4.5f + (comboFinisher ? 2f : 0f);
        pulseLight.range = 2.2f + visualCharge * 4.8f + (comboFinisher ? 2f : 0f);
        pulseLight.shadows = LightShadows.None;

        impulseEffects.Add(new ImpulseEffect
        {
            Transform = pulse.transform,
            Material = pulseMaterial,
            Light = pulseLight,
            Direction = direction,
            Charge = visualCharge,
            InitialWidth = initialWidth,
            Damage = damage,
            AttackType = attackType,
            ComboFinisher = comboFinisher,
            IsHeart = heartProjectile,
            Speed = Mathf.Lerp(ImpulseSpeed, 22f, charge) + (comboFinisher ? 2f : 0f),
            MaxDistance = maxDistance
        });
    }

    private void UpdateImpulseEffects(float deltaTime)
    {
        for (int i = impulseEffects.Count - 1; i >= 0; i--)
        {
            ImpulseEffect effect = impulseEffects[i];
            if (effect.Transform == null)
            {
                ReleaseImpulseEffect(effect, i);
                continue;
            }

            effect.Age += deltaTime;
            float stepDistance = effect.Speed * deltaTime;

            if (!effect.HitSurface)
            {
                bool hitTarget = TryDamageInSphere(
                    effect.Transform.position,
                    Mathf.Max(0.24f, effect.InitialWidth * 0.5f),
                    effect.Damage,
                    effect.AttackType,
                    effect.ComboFinisher);
                if (hitTarget)
                {
                    effect.HitSurface = true;
                }
                else
                {
                    RaycastHit hit;
                    if (Physics.Raycast(
                        effect.Transform.position,
                        effect.Direction,
                        out hit,
                        stepDistance + 0.08f,
                        Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore)
                        && hit.collider.transform != transform
                        && !hit.collider.transform.IsChildOf(transform))
                    {
                        ApplyDamage(hit.collider, effect.Damage, effect.AttackType, effect.ComboFinisher);
                        effect.Transform.position = hit.point - effect.Direction * 0.04f;
                        effect.HitSurface = true;
                    }
                    else
                    {
                        effect.Transform.position += effect.Direction * stepDistance;
                        effect.Travelled += stepDistance;
                    }
                }
            }

            float progress = Mathf.Clamp01(effect.Travelled / effect.MaxDistance);
            float fade = 1f - progress;
            float width = Mathf.Lerp(effect.InitialWidth, 1.45f + effect.Charge * 0.9f, progress);
            float thickness = Mathf.Lerp(0.12f, 0.22f, effect.Charge);
            effect.Transform.localScale = GetProjectileScale(width, thickness, effect.IsHeart);

            float brightness = 1f + effect.Charge * 1.8f;
            if (effect.Material != null)
            {
                Color projectileColor = effect.IsHeart
                    ? new Color(1f * brightness, 0.27f * brightness, 0.66f * brightness, 0.86f * fade)
                    : new Color(0.32f * brightness, 0.78f * brightness, 1f * brightness, 0.72f * fade);
                Color projectileEmission = effect.IsHeart
                    ? new Color(1.1f * brightness, 0.06f * brightness, 0.48f * brightness, fade)
                    : new Color(0.04f * brightness, 0.42f * brightness, 1f * brightness, fade);
                effect.Material.color = projectileColor;
                effect.Material.SetColor("_EmissionColor", projectileEmission);
            }
            if (effect.Light != null)
            {
                effect.Light.intensity = (1.2f + effect.Charge * 4.5f) * fade;
                effect.Light.range = 2.2f + effect.Charge * 4.8f;
            }

            if (effect.Travelled >= effect.MaxDistance || effect.HitSurface || effect.Age >= 1.1f)
            {
                ReleaseImpulseEffect(effect, i);
            }
        }
    }

    private Vector3 GetProjectileScale(float width, float thickness, bool heartProjectile)
    {
        if (!heartProjectile)
        {
            return new Vector3(width, width, thickness);
        }

        float heartScale = width * 0.52f;
        return new Vector3(heartScale, heartScale, Mathf.Max(thickness, 0.16f));
    }

    private Mesh CreateHeartMesh()
    {
        const int segments = 64;
        const float halfDepth = 0.12f;
        Vector3[] vertices = new Vector3[segments * 2 + 2];
        int frontCenter = segments * 2;
        int backCenter = frontCenter + 1;

        for (int i = 0; i < segments; i++)
        {
            float angle = i * Mathf.PI * 2f / segments;
            float sine = Mathf.Sin(angle);
            float x = 0.95f * sine * sine * sine;
            float heartY = 13f * Mathf.Cos(angle) - 5f * Mathf.Cos(2f * angle) -
                2f * Mathf.Cos(3f * angle) - Mathf.Cos(4f * angle);
            float y = (heartY + 3.5f) * (1.9f / 27f);
            vertices[i] = new Vector3(x, y, halfDepth);
            vertices[i + segments] = new Vector3(x, y, -halfDepth);
        }
        vertices[frontCenter] = new Vector3(0f, 0f, halfDepth);
        vertices[backCenter] = new Vector3(0f, 0f, -halfDepth);

        int[] triangles = new int[segments * 12];
        int triangleIndex = 0;
        for (int i = 0; i < segments; i++)
        {
            int next = (i + 1) % segments;

            // The outline is traced clockwise, so reverse it for the outward-facing front.
            triangles[triangleIndex++] = frontCenter;
            triangles[triangleIndex++] = next;
            triangles[triangleIndex++] = i;

            triangles[triangleIndex++] = backCenter;
            triangles[triangleIndex++] = i + segments;
            triangles[triangleIndex++] = next + segments;

            triangles[triangleIndex++] = i;
            triangles[triangleIndex++] = next;
            triangles[triangleIndex++] = i + segments;
            triangles[triangleIndex++] = next;
            triangles[triangleIndex++] = next + segments;
            triangles[triangleIndex++] = i + segments;
        }

        Mesh mesh = new Mesh { name = "Anna - Pink Heart Spell Mesh" };
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private Vector3 GetAimDirection(Vector3 origin)
    {
        if (mainCamera == null)
        {
            mainCamera = Camera.main;
        }

        Vector3 direction = mainCamera != null ? mainCamera.transform.forward : transform.forward;
        if (!IsUsableDirection(direction))
        {
            direction = transform.forward;
        }
        if (!IsUsableDirection(direction))
        {
            direction = Vector3.forward;
        }

        if (targetLockOn == null)
        {
            targetLockOn = GetComponent<TargetLockOn>();
        }
        if (targetLockOn != null)
        {
            Vector3 assistedDirection = targetLockOn.GetAssistedAimDirection(origin, direction);
            if (IsUsableDirection(assistedDirection))
            {
                direction = assistedDirection;
            }
        }

        return direction.normalized;
    }

    private static bool IsUsableDirection(Vector3 direction)
    {
        float magnitudeSquared = direction.sqrMagnitude;
        return magnitudeSquared > 0.000001f &&
            !float.IsNaN(magnitudeSquared) && !float.IsInfinity(magnitudeSquared);
    }

    private Material CreatePulseMaterial(float charge, bool heartProjectile)
    {
        float brightness = 1f + Mathf.Clamp01(charge) * 1.8f;
        Color color = heartProjectile
            ? new Color(1f * brightness, 0.24f * brightness, 0.62f * brightness, 0.88f)
            : new Color(0.32f * brightness, 0.78f * brightness, 1f * brightness, 0.72f);
        Color emission = heartProjectile
            ? new Color(1.1f * brightness, 0.05f * brightness, 0.46f * brightness, 1f)
            : new Color(0.08f * brightness, 0.48f * brightness, 1f * brightness, 1f);
        Material material = CreateStandardMaterial(
            heartProjectile ? "Anna Pink Heart Material" : "Fairy Impulse Material",
            color,
            emission,
            0f,
            0.6f);
        if (material == null)
        {
            return null;
        }

        if (material.HasProperty("_Mode"))
        {
            material.SetFloat("_Mode", 3f);
            material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite", 0);
            material.DisableKeyword("_ALPHATEST_ON");
            material.EnableKeyword("_ALPHABLEND_ON");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.renderQueue = 3000;
        }

        return material;
    }

    private Material CreateStandardMaterial(string materialName, Color color, Color emission, float metallic, float smoothness)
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
            name = materialName,
            color = color
        };
        if (material.HasProperty("_Metallic"))
        {
            material.SetFloat("_Metallic", metallic);
        }

        if (material.HasProperty("_Glossiness"))
        {
            material.SetFloat("_Glossiness", smoothness);
        }

        if (material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", emission);
        }

        ownedMaterials.Add(material);
        return material;
    }

    private void ReleaseImpulseEffect(ImpulseEffect effect, int index)
    {
        if (effect.Transform != null)
        {
            Destroy(effect.Transform.gameObject);
        }

        if (effect.Material != null)
        {
            ownedMaterials.Remove(effect.Material);
            Destroy(effect.Material);
        }

        impulseEffects.RemoveAt(index);
    }

    private void OnDisable()
    {
        isMouseAttackHeld = false;
        mouseAttackChargeCancelled = false;
        CancelChargedAttack();
    }

    private void OnDestroy()
    {
        for (int i = 0; i < impulseEffects.Count; i++)
        {
            if (impulseEffects[i].Transform != null)
            {
                Destroy(impulseEffects[i].Transform.gameObject);
            }
        }

        for (int i = 0; i < ownedMaterials.Count; i++)
        {
            if (ownedMaterials[i] != null)
            {
                Destroy(ownedMaterials[i]);
            }
        }

        if (heartMesh != null)
        {
            Destroy(heartMesh);
        }
    }
}
