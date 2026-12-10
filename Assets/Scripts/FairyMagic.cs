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
    private const float AttackPoseRecoveryDuration = 0.28f;
    private const float ComboWindowSeconds = 3.5f;
    private const float ShieldCapacity = 40f;
    private const float ShieldDuration = 8.5f;
    private const float ShieldCooldown = 10f;

    [Header("Charged attack stages")]
    [SerializeField, Min(0.05f)] private float chargedAttackStartThreshold = 0.30f;
    [SerializeField, Min(0.05f)] private float chargeStageTwoThreshold = 0.70f;
    [SerializeField, Min(0.05f)] private float chargeStageThreeThreshold = 1.50f;
    [SerializeField, Min(0.1f)] private float maximumChargeDuration = 2.50f;

    [Header("Target-aware magic aim")]
    [SerializeField, Min(0.1f), Tooltip("Maximum world-space distance from the camera aim ray for automatic target selection.")]
    private float autoAimRadius = 4.5f;
    [SerializeField, Range(1f, 60f), Tooltip("Maximum camera angle for an automatically selected target.")]
    private float autoAimAngle = 18f;
    [SerializeField, Min(0.1f), Tooltip("Maximum range for automatic target selection; the attack's own range still applies.")]
    private float autoAimMaxDistance = 18.5f;
    [SerializeField, Range(0f, 1f), Tooltip("Weights camera-centre alignment against distance when ranking automatic targets.")]
    private float targetSelectionPriority = 0.78f;
    [SerializeField, Min(1f), Tooltip("Maximum projectile turn rate while tracking a moving target, in degrees per second.")]
    private float projectileHomingTurnSpeed = 240f;

    [Header("Perfect dodge counter")]
    [SerializeField, Range(1f, 2.5f)] private float perfectCounterDamageMultiplier = 1.70f;
    [SerializeField, Min(0.01f)] private float chargedAttackHitStopDuration = 0.075f;
    [SerializeField, Min(0.01f)] private float perfectCounterHitStopDuration = 0.11f;
    [SerializeField, Range(0.01f, 1f)] private float hitStopTimeScale = 0.12f;
    [SerializeField, Min(0f)] private float hitStopFadeOutDuration = 0.045f;

    [Header("Magic audio (optional overrides)")]
    [SerializeField] private AudioClip chargeStageOneClip;
    [SerializeField] private AudioClip chargeStageTwoClip;
    [SerializeField] private AudioClip chargeStageThreeClip;
    [SerializeField] private AudioClip fullChargeClip;
    [SerializeField] private AudioClip perfectDodgeClip;
    [SerializeField] private AudioClip perfectCounterClip;
    [SerializeField] private bool useProceduralChargeAudio = true;

    private enum AttackType
    {
        Impulse,
        EmpoweredStrike,
        PerfectCounter
    }

    private sealed class ImpulseEffect
    {
        public Transform Transform;
        public Transform AimTarget;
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
        public int ChargeStage;
        public AttackType AttackType;
        public bool ComboFinisher;
        public bool IsHeart;
        public bool HitSurface;
    }

    private readonly List<ImpulseEffect> impulseEffects = new List<ImpulseEffect>();
    private readonly List<Material> ownedMaterials = new List<Material>();
    private readonly List<AudioClip> ownedAudioClips = new List<AudioClip>();

    private Mesh heartMesh;
    private Camera mainCamera;
    private Player player;
    private CombatHealth combatHealth;
    private CombatFeedback combatFeedback;
    private ProceduralHeroine heroine;
    private TargetLockOn targetLockOn;
    private DialogueManager dialogueManager;
    private BattleDirector battleDirector;
    private DarkFayaEncounter darkFayaEncounter;
    private AudioSource abilityAudioSource;
    private Transform handAnchor;
    private Transform fallbackHandAnchor;
    private float nextImpulseTime;
    private bool isChargingAttack;
    private bool isMouseAttackHeld;
    private bool mouseAttackChargeCancelled;
    private float mouseAttackStartedAt;
    private float mouseAttackStartedAtUnscaled;
    private float attackChargeStartedAt;
    private float chargeVisualAmount;
    private float currentChargeAmount;
    private float attackPoseCharge;
    private float attackReleasedAt = -1f;
    private int currentChargeStage;
    private bool fullChargeCuePlayed;
    private int comboStep;
    private float comboLastHitAt = -ComboWindowSeconds;
    private float shieldExpiresAt;
    private float nextShieldReadyTime;

    /// <summary>Signals successful player spell or shield use to listeners such as adaptive enemies.</summary>
    public event Action<FairyMagic, string> AbilityUsed;

    public bool IsChargingAttack => isChargingAttack;
    public float ChargeProgress => Mathf.Clamp01(currentChargeAmount);
    public int ChargeStage => isChargingAttack ? currentChargeStage : 0;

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
        combatFeedback = GetComponent<CombatFeedback>();
        heroine = GetComponent<ProceduralHeroine>();
        targetLockOn = GetComponent<TargetLockOn>();
        dialogueManager = DialogueManager.Instance;
        battleDirector = FindObjectOfType<BattleDirector>();
        darkFayaEncounter = FindObjectOfType<DarkFayaEncounter>();
        EnsureAbilityAudio();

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
        if (IsGameplayInputBlocked())
        {
            if (isChargingAttack || isMouseAttackHeld || chargeVisualAmount > 0f || attackReleasedAt >= 0f)
            {
                CancelChargedAttack();
            }
            isMouseAttackHeld = false;
            mouseAttackChargeCancelled = false;
            return;
        }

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

    private bool IsGameplayInputBlocked()
    {
        if (Time.timeScale <= 0.001f)
        {
            return true;
        }

        if (dialogueManager == null)
        {
            dialogueManager = DialogueManager.Instance;
        }
        if (dialogueManager != null && dialogueManager.IsDialogueActive)
        {
            return true;
        }

        if (battleDirector == null)
        {
            battleDirector = FindObjectOfType<BattleDirector>();
        }
        if (battleDirector != null && battleDirector.IsCutscenePlaying)
        {
            return true;
        }

        if (darkFayaEncounter == null)
        {
            darkFayaEncounter = FindObjectOfType<DarkFayaEncounter>();
        }
        return darkFayaEncounter != null && darkFayaEncounter.IsCutscenePlaying;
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
            mouseAttackStartedAtUnscaled = Time.unscaledTime;
            mouseAttackChargeCancelled = TryLaunchPerfectCounter();
        }

        float counterInputBufferDuration = 0.10f;
        if (isMouseAttackHeld && !mouseAttackChargeCancelled &&
            Time.unscaledTime - mouseAttackStartedAtUnscaled <= counterInputBufferDuration &&
            player != null && player.IsPerfectDodgeCounterActive)
        {
            mouseAttackChargeCancelled = TryLaunchPerfectCounter();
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

        float startThreshold = Mathf.Max(0.05f, chargedAttackStartThreshold);
        float heldDuration = isMouseAttackHeld ? Time.time - mouseAttackStartedAt : 0f;
        if (isMouseAttackHeld && canCharge && !mouseAttackChargeCancelled && !isChargingAttack &&
            Time.time >= nextImpulseTime && heldDuration >= startThreshold)
        {
            isChargingAttack = true;
            attackChargeStartedAt = mouseAttackStartedAt + startThreshold;
            chargeVisualAmount = 0f;
            currentChargeAmount = 0f;
            currentChargeStage = 1;
            fullChargeCuePlayed = false;
            attackReleasedAt = -1f;
            PlayChargeStageFeedback(1);
        }

        float charge = 0f;
        if (isChargingAttack)
        {
            float chargeDuration = Mathf.Max(0.1f, maximumChargeDuration);
            float chargeElapsed = Mathf.Max(0f, Time.time - attackChargeStartedAt);
            charge = Mathf.Clamp01(chargeElapsed / chargeDuration);
            currentChargeAmount = charge;

            int stage = GetChargeStage(chargeElapsed, chargeDuration);
            if (stage > currentChargeStage)
            {
                currentChargeStage = stage;
                PlayChargeStageFeedback(stage);
            }
            if (charge >= 0.999f && !fullChargeCuePlayed)
            {
                fullChargeCuePlayed = true;
                PlayFullChargeCue();
            }

            chargeVisualAmount = Mathf.Lerp(0.12f, 1f, charge);
            if (heroine != null)
            {
                heroine.SetAttackCharge(chargeVisualAmount, Time.time, Mathf.Max(1, currentChargeStage));
                heroine.SetAttackPose(charge, 0f);
            }
        }
        else if (chargeVisualAmount > 0f)
        {
            chargeVisualAmount = Mathf.MoveTowards(chargeVisualAmount, 0f, deltaTime * 4.5f);
            if (heroine != null)
            {
                heroine.SetAttackCharge(chargeVisualAmount, Time.time, Mathf.Max(1, currentChargeStage));
            }
            if (chargeVisualAmount <= 0.001f)
            {
                currentChargeAmount = 0f;
                currentChargeStage = 0;
                fullChargeCuePlayed = false;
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

    private bool TryLaunchPerfectCounter()
    {
        if (player == null || !player.TryConsumePerfectDodgeCounter())
        {
            return false;
        }

        CancelChargedAttack();
        attackReleasedAt = -1f;
        attackPoseCharge = 0f;
        CastImpulse(0.90f, true, true);
        PlayPerfectCounterCue();
        return true;
    }

    private int GetChargeStage(float elapsed, float maximumDuration)
    {
        float stageTwoTime = Mathf.Clamp(chargeStageTwoThreshold, 0f, maximumDuration);
        float stageThreeTime = Mathf.Clamp(chargeStageThreeThreshold, stageTwoTime, maximumDuration);
        if (elapsed >= stageThreeTime)
        {
            return 3;
        }
        return elapsed >= stageTwoTime ? 2 : 1;
    }

    private void PlayChargeStageFeedback(int stage)
    {
        if (combatFeedback == null)
        {
            combatFeedback = GetComponent<CombatFeedback>();
        }
        if (combatFeedback != null)
        {
            combatFeedback.PlayChargeStage(stage);
        }

        AudioClip clip = stage <= 1 ? chargeStageOneClip : (stage == 2 ? chargeStageTwoClip : chargeStageThreeClip);
        PlayAudioCue(clip, 0.18f + Mathf.Clamp(stage, 1, 3) * 0.08f);
    }

    private void PlayFullChargeCue()
    {
        if (combatFeedback == null)
        {
            combatFeedback = GetComponent<CombatFeedback>();
        }
        if (combatFeedback != null)
        {
            combatFeedback.PlayFullCharge();
        }
        PlayAudioCue(fullChargeClip, 0.48f);
    }

    public void PlayPerfectDodgeCue()
    {
        PlayAudioCue(perfectDodgeClip, 0.40f);
    }

    private void PlayPerfectCounterCue()
    {
        PlayAudioCue(perfectCounterClip, 0.52f);
    }

    private void EnsureAbilityAudio()
    {
        if (useProceduralChargeAudio)
        {
            if (chargeStageOneClip == null) chargeStageOneClip = CreateMagicTone("FAYA Charge Stage One", 520f, 0.22f);
            if (chargeStageTwoClip == null) chargeStageTwoClip = CreateMagicTone("FAYA Charge Stage Two", 700f, 0.25f);
            if (chargeStageThreeClip == null) chargeStageThreeClip = CreateMagicTone("FAYA Charge Stage Three", 900f, 0.28f);
            if (fullChargeClip == null) fullChargeClip = CreateMagicTone("FAYA Full Charge", 1180f, 0.34f);
            if (perfectDodgeClip == null) perfectDodgeClip = CreateMagicTone("FAYA Perfect Dodge", 1040f, 0.24f);
            if (perfectCounterClip == null) perfectCounterClip = CreateMagicTone("FAYA Perfect Counter", 760f, 0.32f);
        }

        if (chargeStageOneClip == null && chargeStageTwoClip == null && chargeStageThreeClip == null &&
            fullChargeClip == null && perfectDodgeClip == null && perfectCounterClip == null)
        {
            return;
        }

        abilityAudioSource = GetComponent<AudioSource>();
        if (abilityAudioSource == null)
        {
            abilityAudioSource = gameObject.AddComponent<AudioSource>();
            abilityAudioSource.playOnAwake = false;
            abilityAudioSource.spatialBlend = 0f;
            abilityAudioSource.volume = 0.8f;
        }
    }

    private AudioClip CreateMagicTone(string clipName, float frequency, float duration)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.Max(256, Mathf.CeilToInt(sampleRate * duration));
        float[] samples = new float[sampleCount];
        float phase = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float progress = i / (float)(sampleCount - 1);
            float currentFrequency = frequency * (1f + 0.08f * (1f - progress));
            phase += Mathf.PI * 2f * currentFrequency / sampleRate;
            float attack = Mathf.Clamp01(progress / 0.018f);
            float envelope = Mathf.Pow(1f - progress, 2.4f) * attack;
            float tone = Mathf.Sin(phase) + 0.26f * Mathf.Sin(phase * 2.01f + 0.32f) +
                0.08f * Mathf.Sin(phase * 3.97f + 0.7f);
            samples[i] = tone * envelope * 0.24f;
        }

        AudioClip clip = AudioClip.Create(clipName, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        ownedAudioClips.Add(clip);
        return clip;
    }

    private void PlayAudioCue(AudioClip clip, float volume)
    {
        if (abilityAudioSource != null && clip != null)
        {
            abilityAudioSource.PlayOneShot(clip, Mathf.Clamp01(volume));
        }
    }

    private void CancelChargedAttack()
    {
        isChargingAttack = false;
        chargeVisualAmount = 0f;
        currentChargeAmount = 0f;
        currentChargeStage = 0;
        fullChargeCuePlayed = false;
        attackPoseCharge = 0f;
        attackReleasedAt = -1f;
        if (heroine != null)
        {
            heroine.SetAttackCharge(0f, Time.time, 1);
            heroine.SetAttackPose(0f, 0f);
        }
    }

    private bool TryDamageInSphere(Vector3 center, float radius, float damage, AttackType attackType,
        int chargeStage, bool comboFinisher = false)
    {
        Collider[] overlaps = Physics.OverlapSphere(
            center,
            radius,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore);
        CombatHealth ownerHealth = GetComponent<CombatHealth>();
        for (int i = 0; i < overlaps.Length; i++)
        {
            if (ApplyDamage(overlaps[i], damage, ownerHealth, attackType, chargeStage, comboFinisher))
            {
                return true;
            }
        }
        return false;
    }

    private bool ApplyDamage(Collider hitCollider, float damage, AttackType attackType, int chargeStage,
        bool comboFinisher = false)
    {
        return ApplyDamage(hitCollider, damage, GetComponent<CombatHealth>(), attackType, chargeStage, comboFinisher);
    }

    private bool ApplyDamage(Collider hitCollider, float damage, CombatHealth ownerHealth, AttackType attackType,
        int chargeStage, bool comboFinisher = false)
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
            CombatFeedback targetFeedback = targetHealth.GetComponent<CombatFeedback>();
            if (attackType == AttackType.PerfectCounter)
            {
                if (targetFeedback != null)
                {
                    targetFeedback.PlayPerfectCounterImpact();
                }
                CombatTimeEffects.RequestHitStop(
                    this,
                    perfectCounterHitStopDuration,
                    hitStopTimeScale,
                    hitStopFadeOutDuration);
            }
            else if (attackType == AttackType.EmpoweredStrike)
            {
                if (targetFeedback != null)
                {
                    targetFeedback.PlayChargedAttackImpact(chargeStage);
                }
                float stageStrength = Mathf.Clamp01(Mathf.Max(1, chargeStage) / 3f);
                float duration = chargedAttackHitStopDuration * Mathf.Lerp(0.65f, 1.30f, stageStrength);
                CombatTimeEffects.RequestHitStop(this, duration, hitStopTimeScale, hitStopFadeOutDuration);
            }

            if (comboFinisher && targetFeedback != null)
            {
                targetFeedback.PlayMagicBurst(22, true);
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
            case AttackType.PerfectCounter:
                comboStep = 0;
                break;
        }

        comboLastHitAt = Time.time;
    }

    private void CastImpulse(float charge, bool launchFromHand, bool perfectCounter = false)
    {
        if (!perfectCounter && Time.time < nextImpulseTime)
        {
            return;
        }

        charge = Mathf.Clamp01(charge);
        nextImpulseTime = Time.time + ImpulseCooldown;
        bool comboFinisher = !perfectCounter && launchFromHand && IsComboFinisherReady;
        AttackType attackType = perfectCounter
            ? AttackType.PerfectCounter
            : (launchFromHand ? AttackType.EmpoweredStrike : AttackType.Impulse);
        NotifyAbilityUsed(perfectCounter
            ? "PERFECT DODGE COUNTER"
            : (launchFromHand ? "EMPOWERED STRIKE" : "IMPULSE"));

        float visualCharge = perfectCounter ? 1f : (comboFinisher ? Mathf.Max(charge, 0.65f) : charge);
        float initialWidth = Mathf.Lerp(0.68f, 1.4f, visualCharge) * (perfectCounter ? 1.16f : 1f);
        float thickness = Mathf.Lerp(0.12f, 0.22f, visualCharge) + (perfectCounter ? 0.035f : 0f);
        float damage = Mathf.Lerp(18f, 45f, charge);
        float maxDistance = Mathf.Lerp(ImpulseMaxDistance, 15f, charge);
        if (comboFinisher)
        {
            damage *= 1.45f;
            maxDistance = Mathf.Max(maxDistance, 18f);
        }
        if (perfectCounter)
        {
            damage *= Mathf.Max(1f, perfectCounterDamageMultiplier);
            maxDistance = Mathf.Max(maxDistance, 18.5f);
        }

        float chargeElapsed = charge * Mathf.Max(0.1f, maximumChargeDuration);
        int chargeStage = perfectCounter ? 3 : GetChargeStage(chargeElapsed, Mathf.Max(0.1f, maximumChargeDuration));
        Vector3 launchOrigin = launchFromHand && handAnchor != null
            ? handAnchor.position
            : transform.position + Vector3.up * 0.98f;
        Vector3 direction = GetAimDirection();
        if (!IsUsableDirection(direction))
        {
            direction = transform.forward;
        }
        if (!IsUsableDirection(direction))
        {
            direction = Vector3.forward;
        }
        direction.Normalize();

        Transform aimTarget = null;
        Vector3 aimPoint;
        if (targetLockOn == null)
        {
            targetLockOn = GetComponent<TargetLockOn>();
        }
        if (targetLockOn != null && targetLockOn.TryGetMagicAimTarget(
            launchOrigin,
            maxDistance,
            autoAimRadius,
            autoAimAngle,
            autoAimMaxDistance,
            targetSelectionPriority,
            out aimTarget,
            out aimPoint))
        {
            Vector3 targetDirection = aimPoint - launchOrigin;
            if (IsUsableDirection(targetDirection))
            {
                direction = targetDirection.normalized;
            }
            else
            {
                aimTarget = null;
            }
        }

        Vector3 startPosition = launchOrigin + direction * (launchFromHand ? 0.24f : 0.68f);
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

        pulse.name = perfectCounter
            ? (heartProjectile ? "Anna - Perfect Dodge Heart Counter" : "Perfect Dodge Counter")
            : (heartProjectile
                ? (comboFinisher ? "Anna - Heart Combo Finisher" : (launchFromHand ? "Anna - Charged Heart Spell" : "Anna - Heart Spell"))
                : (comboFinisher ? "Fairy Combo Finisher" : (launchFromHand ? "Charged Fairy Strike" : "Fairy Magic Impulse")));
        pulse.transform.position = startPosition;
        pulse.transform.rotation = GetProjectileRotation(direction);
        pulse.transform.localScale = GetProjectileScale(initialWidth, thickness, heartProjectile);

        Collider pulseCollider = pulse.GetComponent<Collider>();
        if (pulseCollider != null)
        {
            pulseCollider.enabled = false;
        }

        Material pulseMaterial = CreatePulseMaterial(visualCharge, heartProjectile, perfectCounter);
        if (pulseRenderer != null && pulseMaterial != null)
        {
            pulseRenderer.sharedMaterial = pulseMaterial;
        }

        Light pulseLight = pulse.AddComponent<Light>();
        pulseLight.type = LightType.Point;
        pulseLight.color = perfectCounter
            ? new Color(0.74f, 0.30f, 1f, 1f)
            : (heartProjectile ? new Color(1f, 0.18f, 0.54f, 1f) : new Color(0.30f, 0.78f, 1f, 1f));
        pulseLight.intensity = 1.2f + visualCharge * 4.5f + (comboFinisher ? 2f : 0f) + (perfectCounter ? 2.5f : 0f);
        pulseLight.range = 2.2f + visualCharge * 4.8f + (comboFinisher ? 2f : 0f) + (perfectCounter ? 1.8f : 0f);
        pulseLight.shadows = LightShadows.None;

        impulseEffects.Add(new ImpulseEffect
        {
            Transform = pulse.transform,
            AimTarget = aimTarget,
            Material = pulseMaterial,
            Light = pulseLight,
            Direction = direction,
            Charge = visualCharge,
            InitialWidth = initialWidth,
            Damage = damage,
            ChargeStage = chargeStage,
            AttackType = attackType,
            ComboFinisher = comboFinisher,
            IsHeart = heartProjectile,
            Speed = Mathf.Lerp(ImpulseSpeed, 22f, charge) + (comboFinisher ? 2f : 0f) + (perfectCounter ? 5f : 0f),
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
                if (effect.AimTarget != null && targetLockOn != null &&
                    targetLockOn.IsValidMagicAimTarget(effect.AimTarget))
                {
                    Vector3 targetPoint = targetLockOn.GetMagicAimPoint(effect.AimTarget);
                    Vector3 toTarget = targetPoint - effect.Transform.position;
                    if (IsUsableDirection(toTarget))
                    {
                        Vector3 desiredDirection = toTarget.normalized;
                        if (Vector3.Dot(effect.Direction, desiredDirection) > 0f)
                        {
                            float maxTurnRadians = Mathf.Max(1f, projectileHomingTurnSpeed) * Mathf.Deg2Rad * deltaTime;
                            effect.Direction = Vector3.RotateTowards(
                                effect.Direction,
                                desiredDirection,
                                maxTurnRadians,
                                0f).normalized;
                        }
                        else
                        {
                            // Do not let a projectile that has passed its target loop back behind itself.
                            effect.AimTarget = null;
                        }
                    }
                }
                else
                {
                    effect.AimTarget = null;
                }

                effect.Transform.rotation = GetProjectileRotation(effect.Direction);
                bool hitTarget = TryDamageInSphere(
                    effect.Transform.position,
                    Mathf.Max(0.24f, effect.InitialWidth * 0.5f),
                    effect.Damage,
                    effect.AttackType,
                    effect.ChargeStage,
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
                        ApplyDamage(hit.collider, effect.Damage, effect.AttackType, effect.ChargeStage, effect.ComboFinisher);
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
            bool perfectCounter = effect.AttackType == AttackType.PerfectCounter;
            if (effect.Material != null)
            {
                Color projectileColor = perfectCounter
                    ? new Color(0.68f * brightness, 0.28f * brightness, 1f * brightness, 0.92f * fade)
                    : (effect.IsHeart
                        ? new Color(1f * brightness, 0.27f * brightness, 0.66f * brightness, 0.86f * fade)
                        : new Color(0.32f * brightness, 0.78f * brightness, 1f * brightness, 0.72f * fade));
                Color projectileEmission = perfectCounter
                    ? new Color(0.46f * brightness, 0.08f * brightness, 1.25f * brightness, fade)
                    : (effect.IsHeart
                        ? new Color(1.1f * brightness, 0.06f * brightness, 0.48f * brightness, fade)
                        : new Color(0.04f * brightness, 0.42f * brightness, 1f * brightness, fade));
                effect.Material.color = projectileColor;
                effect.Material.SetColor("_EmissionColor", projectileEmission);
            }
            if (effect.Light != null)
            {
                effect.Light.intensity = (1.2f + effect.Charge * 4.5f + (perfectCounter ? 2.5f : 0f)) * fade;
                effect.Light.range = 2.2f + effect.Charge * 4.8f + (perfectCounter ? 1.8f : 0f);
                if (perfectCounter)
                {
                    effect.Light.color = new Color(0.74f, 0.30f, 1f, 1f);
                }
            }

            if (effect.Travelled >= effect.MaxDistance || effect.HitSurface || effect.Age >= 1.1f)
            {
                ReleaseImpulseEffect(effect, i);
            }
        }
    }

    private static Quaternion GetProjectileRotation(Vector3 direction)
    {
        if (!IsUsableDirection(direction))
        {
            direction = Vector3.forward;
        }

        Vector3 normalizedDirection = direction.normalized;
        Vector3 up = Mathf.Abs(Vector3.Dot(normalizedDirection, Vector3.up)) > 0.98f
            ? Vector3.forward
            : Vector3.up;
        return Quaternion.LookRotation(normalizedDirection, up);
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

    private Vector3 GetAimDirection()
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

        return direction.normalized;
    }

    private static bool IsUsableDirection(Vector3 direction)
    {
        float magnitudeSquared = direction.sqrMagnitude;
        return magnitudeSquared > 0.000001f &&
            !float.IsNaN(magnitudeSquared) && !float.IsInfinity(magnitudeSquared);
    }

    private Material CreatePulseMaterial(float charge, bool heartProjectile, bool perfectCounter)
    {
        float brightness = 1f + Mathf.Clamp01(charge) * 1.8f;
        Color color = perfectCounter
            ? new Color(0.68f * brightness, 0.26f * brightness, 1f * brightness, 0.92f)
            : (heartProjectile
                ? new Color(1f * brightness, 0.24f * brightness, 0.62f * brightness, 0.88f)
                : new Color(0.32f * brightness, 0.78f * brightness, 1f * brightness, 0.72f));
        Color emission = perfectCounter
            ? new Color(0.42f * brightness, 0.06f * brightness, 1.25f * brightness, 1f)
            : (heartProjectile
                ? new Color(1.1f * brightness, 0.05f * brightness, 0.46f * brightness, 1f)
                : new Color(0.08f * brightness, 0.48f * brightness, 1f * brightness, 1f));
        Material material = CreateStandardMaterial(
            perfectCounter ? "Perfect Dodge Counter Material" :
                (heartProjectile ? "Anna Pink Heart Material" : "Fairy Impulse Material"),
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
        if (abilityAudioSource != null)
        {
            abilityAudioSource.Stop();
        }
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

        for (int i = 0; i < ownedAudioClips.Count; i++)
        {
            if (ownedAudioClips[i] != null)
            {
                Destroy(ownedAudioClips[i]);
            }
        }
    }
}
