using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Fairy spells and combat abilities: an orb, combo-linked impulses, a chargeable strike, and a temporary barrier.
/// </summary>
public sealed class FairyMagic : MonoBehaviour
{
    private const float OrbRadius = 0.18f;
    private const float OrbThrowSpeed = 13f;
    private const float OrbMaxTravelDistance = 18f;
    private const float OrbReturnSpeed = 10f;
    private const float OrbHitDamage = 22f;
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
        MagicBall,
        Impulse,
        EmpoweredStrike
    }

    private enum OrbMode
    {
        Hidden,
        FollowingHand,
        Flying,
        Hovering,
        Returning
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
        public bool HitSurface;
    }

    private readonly List<ImpulseEffect> impulseEffects = new List<ImpulseEffect>();
    private readonly List<Material> ownedMaterials = new List<Material>();

    private Camera mainCamera;
    private Player player;
    private CombatHealth combatHealth;
    private ProceduralHeroine heroine;
    private TargetLockOn targetLockOn;
    private Transform handAnchor;
    private Transform fallbackHandAnchor;
    private GameObject orbObject;
    private Light orbLight;
    private TrailRenderer orbTrail;
    private OrbMode orbMode = OrbMode.Hidden;
    private bool orbSummoned;
    private Vector3 orbDirection;
    private Vector3 orbHoverPosition;
    private float orbTravelled;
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

    public string OrbStatus
    {
        get
        {
            switch (orbMode)
            {
                case OrbMode.FollowingHand: return "у ладони";
                case OrbMode.Flying: return "летит";
                case OrbMode.Hovering: return "парит";
                case OrbMode.Returning: return "возвращается";
                default: return "не призван";
            }
        }
    }

    private void Awake()
    {
        mainCamera = Camera.main;
        player = GetComponent<Player>();
        combatHealth = GetComponent<CombatHealth>();
        heroine = GetComponent<ProceduralHeroine>();
        targetLockOn = GetComponent<TargetLockOn>();

        GameObject anchorObject = new GameObject("Fairy Orb Hand Anchor");
        fallbackHandAnchor = anchorObject.transform;
        fallbackHandAnchor.SetParent(transform, false);
        fallbackHandAnchor.localPosition = new Vector3(0.72f, 1.08f, 0.08f);
        handAnchor = fallbackHandAnchor;

        CreateOrb();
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

    public void SummonOrb()
    {
        if (!orbSummoned && orbObject != null)
        {
            ToggleOrb();
        }
    }

    public void HideOrb()
    {
        orbSummoned = false;
        orbMode = OrbMode.Hidden;
        if (orbTrail != null)
        {
            orbTrail.emitting = false;
            orbTrail.Clear();
        }
        if (orbObject != null)
        {
            orbObject.transform.SetParent(transform, true);
            orbObject.SetActive(false);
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

        if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2))
        {
            ToggleOrb();
        }

        UpdatePrimaryAttack(Time.deltaTime);

        if (!isChargingAttack && (Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4)))
        {
            CastImpulse(0f, false);
        }

        UpdateOrb(Time.deltaTime);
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
                if (orbSummoned)
                {
                    LaunchOrRedirectOrb();
                }
                else
                {
                    CastImpulse(0f, false);
                }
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

    private void ToggleOrb()
    {
        if (!orbSummoned)
        {
            orbSummoned = true;
            orbMode = OrbMode.FollowingHand;
            orbObject.transform.SetParent(transform, true);
            orbObject.SetActive(true);
            orbObject.transform.position = handAnchor.position;
            return;
        }

        orbSummoned = false;
        orbMode = OrbMode.Returning;
        if (orbTrail != null)
        {
            orbTrail.emitting = false;
        }
    }

    private void LaunchOrRedirectOrb()
    {
        Vector3 launchOrigin = orbMode == OrbMode.FollowingHand
            ? handAnchor.position
            : orbObject.transform.position;
        orbObject.transform.SetParent(null, true);
        orbDirection = GetAimDirection(launchOrigin);
        orbTravelled = 0f;
        orbMode = OrbMode.Flying;
        orbObject.transform.position = launchOrigin + orbDirection * 0.28f;

        if (orbTrail != null)
        {
            orbTrail.Clear();
            orbTrail.emitting = true;
        }
    }

    private void UpdateOrb(float deltaTime)
    {
        if (orbMode == OrbMode.Hidden || orbObject == null)
        {
            return;
        }

        switch (orbMode)
        {
            case OrbMode.FollowingHand:
                orbObject.transform.position = handAnchor.position
                    + Vector3.up * (Mathf.Sin(Time.time * 4f) * 0.055f);
                break;

            case OrbMode.Flying:
                MoveOrbForward(deltaTime);
                break;

            case OrbMode.Hovering:
                orbObject.transform.position = orbHoverPosition
                    + Vector3.up * (Mathf.Sin(Time.time * 2.5f) * 0.07f);
                break;

            case OrbMode.Returning:
                orbObject.transform.position = Vector3.MoveTowards(
                    orbObject.transform.position,
                    handAnchor.position,
                    OrbReturnSpeed * deltaTime);

                if ((orbObject.transform.position - handAnchor.position).sqrMagnitude < 0.04f)
                {
                    orbObject.transform.SetParent(transform, true);
                    orbMode = OrbMode.Hidden;
                    orbObject.SetActive(false);
                }
                break;
        }

        if (orbMode != OrbMode.Hidden)
        {
            orbObject.transform.Rotate(0f, 65f * deltaTime, 0f, Space.Self);
        }
    }

    private void MoveOrbForward(float deltaTime)
    {
        if (TryDamageInSphere(orbObject.transform.position, OrbRadius, OrbHitDamage, AttackType.MagicBall))
        {
            StopOrbAtCurrentPosition();
            return;
        }

        float stepDistance = OrbThrowSpeed * deltaTime;
        RaycastHit hit;
        if (Physics.Raycast(
            orbObject.transform.position,
            orbDirection,
            out hit,
            stepDistance + OrbRadius,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore)
            && hit.collider.transform != transform
            && !hit.collider.transform.IsChildOf(transform))
        {
            ApplyDamage(hit.collider, OrbHitDamage, AttackType.MagicBall);
            orbObject.transform.position = hit.point + hit.normal * (OrbRadius + 0.025f);
            StopOrbAtCurrentPosition();
            return;
        }

        orbObject.transform.position += orbDirection * stepDistance;
        orbTravelled += stepDistance;
        if (orbTravelled >= OrbMaxTravelDistance)
        {
            StopOrbAtCurrentPosition();
        }
    }

    private void StopOrbAtCurrentPosition()
    {
        orbHoverPosition = orbObject.transform.position;
        orbMode = OrbMode.Hovering;
        if (orbTrail != null)
        {
            orbTrail.emitting = false;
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
            case AttackType.MagicBall:
                comboStep = 1;
                break;
            case AttackType.Impulse:
                comboStep = comboStep == 1 ? 2 : 0;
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

        GameObject pulse = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        pulse.name = comboFinisher ? "Fairy Combo Finisher" : (launchFromHand ? "Charged Fairy Strike" : "Fairy Magic Impulse");
        pulse.transform.position = startPosition;
        pulse.transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
        pulse.transform.localScale = new Vector3(initialWidth, initialWidth, thickness);

        Collider pulseCollider = pulse.GetComponent<Collider>();
        if (pulseCollider != null)
        {
            pulseCollider.enabled = false;
        }

        Material pulseMaterial = CreatePulseMaterial(visualCharge);
        Renderer pulseRenderer = pulse.GetComponent<Renderer>();
        if (pulseRenderer != null && pulseMaterial != null)
        {
            pulseRenderer.sharedMaterial = pulseMaterial;
        }

        Light pulseLight = pulse.AddComponent<Light>();
        pulseLight.type = LightType.Point;
        pulseLight.color = new Color(0.30f, 0.78f, 1f, 1f);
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
            effect.Transform.localScale = new Vector3(width, width, thickness);

            float brightness = 1f + effect.Charge * 1.8f;
            if (effect.Material != null)
            {
                effect.Material.color = new Color(0.32f * brightness, 0.78f * brightness, 1f * brightness, 0.72f * fade);
                effect.Material.SetColor("_EmissionColor", new Color(0.04f * brightness, 0.42f * brightness, 1f * brightness, fade));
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

    private void CreateOrb()
    {
        orbObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        orbObject.name = "Fairy Magic Orb";
        orbObject.transform.SetParent(transform, false);
        orbObject.transform.localScale = Vector3.one * (OrbRadius * 2f);

        Collider orbCollider = orbObject.GetComponent<Collider>();
        if (orbCollider != null)
        {
            orbCollider.enabled = false;
        }

        Renderer orbRenderer = orbObject.GetComponent<Renderer>();
        Material orbMaterial = CreateStandardMaterial(
            "Fairy Orb Material",
            new Color(0.38f, 0.86f, 1f, 1f),
            new Color(0.08f, 0.72f, 1.35f, 1f),
            0.08f,
            0.82f);
        if (orbRenderer != null && orbMaterial != null)
        {
            orbRenderer.sharedMaterial = orbMaterial;
        }

        orbLight = orbObject.AddComponent<Light>();
        orbLight.type = LightType.Point;
        orbLight.color = new Color(0.30f, 0.82f, 1f, 1f);
        orbLight.intensity = 2.1f;
        orbLight.range = 7.5f;
        orbLight.shadows = LightShadows.None;

        orbTrail = orbObject.AddComponent<TrailRenderer>();
        orbTrail.time = 0.34f;
        orbTrail.minVertexDistance = 0.035f;
        orbTrail.startWidth = 0.14f;
        orbTrail.endWidth = 0f;
        orbTrail.startColor = new Color(0.45f, 0.9f, 1f, 0.85f);
        orbTrail.endColor = new Color(0.35f, 0.7f, 1f, 0f);
        orbTrail.emitting = false;

        Shader trailShader = Shader.Find("Sprites/Default");
        if (trailShader != null)
        {
            Material trailMaterial = new Material(trailShader)
            {
                name = "Fairy Orb Trail Material",
                color = new Color(0.35f, 0.82f, 1f, 0.8f)
            };
            ownedMaterials.Add(trailMaterial);
            orbTrail.sharedMaterial = trailMaterial;
        }

        orbObject.SetActive(false);
    }

    private Material CreatePulseMaterial(float charge)
    {
        float brightness = 1f + Mathf.Clamp01(charge) * 1.8f;
        Material material = CreateStandardMaterial(
            "Fairy Impulse Material",
            new Color(0.32f * brightness, 0.78f * brightness, 1f * brightness, 0.72f),
            new Color(0.08f * brightness, 0.48f * brightness, 1f * brightness, 1f),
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
        if (orbObject != null)
        {
            Destroy(orbObject);
        }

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
    }
}
