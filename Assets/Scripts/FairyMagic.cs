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
    private const float ImpulseMaxDistance = 13.5f;
    private const float ImpulseCooldown = 0.65f;
    private const float AttackPoseRecoveryDuration = 0.28f;
    private const float ComboWindowSeconds = 3.5f;
    private const float ShieldCapacity = 40f;
    private const float ShieldDuration = 8.5f;
    private const float ShieldCooldown = 10f;
    private const float PearlSlashCooldown = 0.40f;
    private const float PearlSlashLifetime = 0.65f;
    private const float PearlSlashImpactTime = 0.23f;
    private const float PearlSlashDamage = 22f;
    private const float PearlSlashReach = 3.55f;
    private const float PearlSlashHitRadius = 0.98f;

    [Header("Charged attack stages")]
    [SerializeField, Min(0.05f)] private float chargedAttackStartThreshold = 0.30f;
    [SerializeField, Min(0.05f)] private float chargeStageTwoThreshold = 0.70f;
    [SerializeField, Min(0.05f)] private float chargeStageThreeThreshold = 1.50f;
    [SerializeField, Min(0.1f)] private float maximumChargeDuration = 2.50f;

    [Header("Target-aware magic aim")]
    [SerializeField, Min(0.1f), Tooltip("Maximum world-space distance from the camera aim ray for automatic target selection.")]
    private float autoAimRadius = 7.0f;
    [SerializeField, Range(1f, 60f), Tooltip("Maximum camera angle for an automatically selected target.")]
    private float autoAimAngle = 25f;
    [SerializeField, Min(0.1f), Tooltip("Maximum range for automatic target selection; the attack's own range still applies.")]
    private float autoAimMaxDistance = 24f;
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

    private enum ProjectileStyle
    {
        Starfall,
        TwinComet,
        AstralNova,
        CrescentArc,
        PrismLance,
        ChargedStrike,
        PerfectCounter
    }

    private sealed class ComboAttackGroup
    {
        public int Stage;
        public int Generation;
        public bool ComboHitRegistered;
        public Vector3 LaunchOrigin;
        public Vector3 Direction;
        public Vector3 SideDirection;
        public Vector3 AimPoint;
        public Transform AimTarget;
        public float Damage;
        public float MaxDistance;
        public bool IsHeartProjectile;
    }

    private sealed class ProjectileVisual
    {
        public GameObject Root;
        public Transform Core;
        public MeshFilter MeshFilter;
        public MeshRenderer Renderer;
        public TrailRenderer Trail;
        public Light Light;
        public LineRenderer[] OrbitRings;
    }

    private sealed class PearlSlashVisual
    {
        public GameObject Root;
        public SpriteRenderer MainArc;
        public SpriteRenderer SecondaryArc;
        public SpriteRenderer EnergyTrail;
        public SpriteRenderer ImpactFlash;
        public SpriteRenderer Sparks;
        public SpriteRenderer Shockwave;
        public SpriteRenderer Glyphs;
        public Light ImpactLight;
        public Vector3 LocalDirection;
        public float Age;
        public float SwingSign;
        public bool DamageResolved;
        public readonly HashSet<CombatHealth> HitTargets = new HashSet<CombatHealth>();
    }

    private sealed class ImpulseEffect
    {
        public ProjectileVisual Visual;
        public Transform AimTarget;
        public Vector3 Direction;
        public Vector3 AimOffset;
        public float Travelled;
        public float Age;
        public float Charge;
        public float InitialWidth;
        public float MaxWidth;
        public float HitRadius;
        public float Speed;
        public float MaxDistance;
        public float Damage;
        public int ChargeStage;
        public int ShotIndex;
        public AttackType AttackType;
        public ProjectileStyle Style;
        public ComboAttackGroup ComboGroup;
        public float DissipateAge;
        public float DissipateDuration;
        public bool ComboFinisher;
        public bool IsHeart;
        public bool UsesComboBeam;
        public bool IsDissipating;
        public bool HitSurface;
    }

    private const int MaximumPooledProjectiles = 10;
    private const float TwinCometInterval = 0.16f;
    private const float ProjectileTrailDuration = 0.24f;

    private readonly List<ImpulseEffect> impulseEffects = new List<ImpulseEffect>();
    private readonly Stack<ProjectileVisual> projectileVisualPool = new Stack<ProjectileVisual>();
    private readonly List<GameObject> projectileVisualObjects = new List<GameObject>();
    private readonly List<Material> ownedMaterials = new List<Material>();
    private readonly List<AudioClip> ownedAudioClips = new List<AudioClip>();

    private Sprite pearlSlashMainSprite;
    private Sprite pearlSlashSecondarySprite;
    private Sprite pearlEnergyTrailSprite;
    private Sprite pearlImpactFlashSprite;
    private Sprite pearlSparksSprite;
    private Sprite pearlShockwaveSprite;
    private Sprite pearlMagicGlyphsSprite;
    private PearlSlashVisual activePearlSlash;
    private float nextPearlSlashTime;

    private Mesh heartMesh;
    private Mesh projectileMesh;
    private Mesh twinCometMesh;
    private Mesh astralNovaMesh;
    private Mesh crescentArcMesh;
    private Mesh prismLanceMesh;
    private Material projectileMaterial;
    private Material projectileTrailMaterial;
    private Material attackSlashMaterial;
    private Material comboBeamMaterial;
    private Material comboMuzzleMaterial;
    private MaterialPropertyBlock projectilePropertyBlock;
    private ParticleSystem projectileParticles;
    private ParticleSystem attackSlashParticles;
    private ParticleSystem comboMuzzleParticles;
    private ComboAttackGroup pendingTwinCometGroup;
    private float pendingTwinCometAt;
    private int comboGeneration;
    private bool gameplayInputWasBlocked;
    private bool wasPlayerDodging;
    private Camera mainCamera;
    private Player player;
    private TrueAwakening trueAwakening;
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
    public bool IsShieldActive => combatHealth != null && combatHealth.HasShield && (shieldExpiresAt <= 0f || Time.time < shieldExpiresAt);
    public bool IsShieldReady => Time.time >= nextShieldReadyTime;
    public float ShieldCooldownRemaining => Mathf.Max(0f, nextShieldReadyTime - Time.time);

    public string ChargeStageName
    {
        get
        {
            switch (ChargeStage)
            {
                case 1: return "ПРОБУЖДЕНИЕ";
                case 2: return "РЕЗОНАНС";
                case 3: return "ВОЗНЕСЕНИЕ";
                default: return string.Empty;
            }
        }
    }

    public string ComboStatus
    {
        get
        {
            if (comboStep == 0 || Time.time - comboLastHitAt >= ComboWindowSeconds)
            {
                return "—";
            }
            return comboStep + "/5";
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
        trueAwakening = GetComponent<TrueAwakening>();
        combatHealth = GetComponent<CombatHealth>();
        combatFeedback = GetComponent<CombatFeedback>();
        heroine = GetComponent<ProceduralHeroine>();
        targetLockOn = GetComponent<TargetLockOn>();
        dialogueManager = DialogueManager.Instance;
        battleDirector = FindObjectOfType<BattleDirector>();
        darkFayaEncounter = FindObjectOfType<DarkFayaEncounter>();
        EnsureAbilityAudio();
        LoadPearlSlashSprites();

        heartMesh = CreateHeartMesh();
        projectileMesh = CreateArcaneProjectileMesh();
        twinCometMesh = CreateTwinCometMesh();
        astralNovaMesh = CreateAstralNovaMesh();
        crescentArcMesh = CreateCrescentArcMesh();
        prismLanceMesh = CreatePrismLanceMesh();
        projectileMaterial = CreateArcaneProjectileMaterial();
        projectileTrailMaterial = CreateProjectileTrailMaterial();
        comboBeamMaterial = CreateCombatFxTextureMaterial(
            "FAYA Prismatic Combo Beam Material", "Combat/Prism_Lance_Beam");
        comboMuzzleMaterial = CreateCombatFxTextureMaterial(
            "FAYA Prismatic Combo Muzzle Material", "Combat/Prism_Lance_Muzzle");
        attackSlashMaterial = CreateAttackSlashMaterial();
        projectilePropertyBlock = new MaterialPropertyBlock();
        projectileParticles = CreateProjectileParticleSystem();
        attackSlashParticles = CreateAttackSlashParticleSystem();
        comboMuzzleParticles = CreateComboMuzzleParticleSystem();

        GameObject anchorObject = new GameObject("Fairy Magic Hand Anchor");
        fallbackHandAnchor = anchorObject.transform;
        fallbackHandAnchor.SetParent(transform, false);
        fallbackHandAnchor.localPosition = new Vector3(0.72f, 1.08f, 0.08f);
        handAnchor = fallbackHandAnchor;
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
        if (trueAwakening == null) trueAwakening = GetComponent<TrueAwakening>();
        UpdatePearlSlashEffect(Time.unscaledDeltaTime);
        if (IsGameplayInputBlocked())
        {
            if (!gameplayInputWasBlocked)
            {
                ResetComboState();
                CancelPendingTwinComet();
            }
            gameplayInputWasBlocked = true;
            if (isChargingAttack || isMouseAttackHeld || chargeVisualAmount > 0f || attackReleasedAt >= 0f)
            {
                CancelChargedAttack();
            }
            isMouseAttackHeld = false;
            mouseAttackChargeCancelled = false;
            return;
        }
        gameplayInputWasBlocked = false;

        if (mainCamera == null)
        {
            mainCamera = Camera.main;
        }
        if (combatHealth == null)
        {
            combatHealth = GetComponent<CombatHealth>();
        }
        if (comboStep > 0 && Time.time - comboLastHitAt >= ComboWindowSeconds)
        {
            ResetComboState();
        }

        bool playerDodging = player != null && player.IsDodging;
        if (playerDodging && !wasPlayerDodging)
        {
            ResetComboState();
            CancelPendingTwinComet();
        }
        wasPlayerDodging = playerDodging;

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
            CastComboAttack();
        }

        UpdatePendingTwinComet();
        UpdateImpulseEffects(Time.deltaTime);
    }

    private bool IsGameplayInputBlocked()
    {
        if (Time.timeScale <= 0.001f)
        {
            return true;
        }
        if (player != null && (!player.isActiveAndEnabled || player.IsClimbing ||
            player.IsAerialDashing || player.IsDiveStriking || player.IsUltimateCinematicLocked))
        {
            return true;
        }
        if (combatHealth != null && !combatHealth.IsAlive)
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

        if (player != null && player.IsDodging)
        {
            if (isChargingAttack || chargeVisualAmount > 0f || attackReleasedAt >= 0f)
            {
                if (isChargingAttack)
                {
                    mouseAttackChargeCancelled = true;
                }
                CancelChargedAttack();
            }
            CancelPendingTwinComet();
            isMouseAttackHeld = false;
            mouseAttackChargeCancelled = false;
            return;
        }

        // Faya and Anna both cast magic, but only Faya's fairy form unlocks flight.
        bool canCharge = player != null && player.isActiveAndEnabled &&
            (player.IsFairyFormActive || player.IsAnnaFormActive) &&
            !player.IsDodging && !player.IsClimbing && !player.IsAerialDashing &&
            !player.IsDiveStriking && !player.IsUltimateCinematicLocked &&
            (combatHealth == null || combatHealth.IsAlive);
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
            if (player != null)
            {
                player.SetMagicCastPose(charge, 0f);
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
                if (player != null)
                {
                    player.SetMagicCastPose(charge, 1f);
                }
                CastImpulse(Mathf.Lerp(0.25f, 1f, charge), true);
            }
            else if (!mouseAttackChargeCancelled)
            {
                CastPearlMagicSlash();
            }

            isMouseAttackHeld = false;
            mouseAttackChargeCancelled = false;
        }

        if (!isChargingAttack)
        {
            if (attackReleasedAt >= 0f)
            {
                float progress = Mathf.Clamp01((Time.time - attackReleasedAt) / AttackPoseRecoveryDuration);
                float returningCharge = Mathf.Lerp(attackPoseCharge, 0f, progress);
                float strike = 1f - Mathf.SmoothStep(0f, 1f, progress);
                if (heroine != null)
                {
                    heroine.SetAttackPose(returningCharge, strike);
                }
                if (player != null)
                {
                    player.SetMagicCastPose(returningCharge, strike);
                }
                if (progress >= 1f)
                {
                    attackReleasedAt = -1f;
                    attackPoseCharge = 0f;
                    if (heroine != null)
                    {
                        heroine.SetAttackPose(0f, 0f);
                    }
                    if (player != null)
                    {
                        player.SetMagicCastPose(0f, 0f);
                    }
                }
            }
            else
            {
                if (heroine != null)
                {
                    heroine.SetAttackPose(0f, 0f);
                }
                if (player != null)
                {
                    player.SetMagicCastPose(0f, 0f);
                }
            }
        }
    }

    private void LoadPearlSlashSprites()
    {
        pearlSlashMainSprite = Resources.Load<Sprite>("Combat/Pearl_Slash_Main");
        pearlSlashSecondarySprite = Resources.Load<Sprite>("Combat/Pearl_Slash_Secondary");
        pearlEnergyTrailSprite = Resources.Load<Sprite>("Combat/Pearl_Energy_Trail");
        pearlImpactFlashSprite = Resources.Load<Sprite>("Combat/Pearl_Impact_Flash");
        pearlSparksSprite = Resources.Load<Sprite>("Combat/Pearl_Sparks");
        pearlShockwaveSprite = Resources.Load<Sprite>("Combat/Pearl_Shockwave");
        pearlMagicGlyphsSprite = Resources.Load<Sprite>("Combat/Pearl_Magic_Glyphs");

        if (pearlSlashMainSprite == null || pearlSlashSecondarySprite == null ||
            pearlEnergyTrailSprite == null || pearlImpactFlashSprite == null ||
            pearlSparksSprite == null || pearlShockwaveSprite == null || pearlMagicGlyphsSprite == null)
        {
            Debug.LogWarning("[Pearl Slash] One or more transparent sprites are missing under Resources/Combat; the remaining layers will still play.", this);
        }
    }

    private bool CanCastPearlMagicSlash()
    {
        if (IsGameplayInputBlocked() || player == null || !player.isActiveAndEnabled || !gameObject.activeInHierarchy ||
            (!player.IsFairyFormActive && !player.IsAnnaFormActive) || player.IsDodging ||
            player.IsClimbing || player.IsAerialDashing || player.IsDiveStriking ||
            player.IsUltimateCinematicLocked)
        {
            return false;
        }

        if (combatHealth == null)
        {
            combatHealth = GetComponent<CombatHealth>();
        }
        return combatHealth == null || combatHealth.IsAlive;
    }

    private void CastPearlMagicSlash()
    {
        if (!CanCastPearlMagicSlash() || Time.time < nextPearlSlashTime)
        {
            return;
        }

        Vector3 direction = GetAimDirection();
        if (!IsUsableDirection(direction))
        {
            direction = transform.forward;
        }

        Vector3 launchOrigin = handAnchor != null
            ? handAnchor.position
            : transform.position + Vector3.up * 1.0f;
        Transform aimTarget;
        Vector3 aimPoint;
        ResolveMagicAim(launchOrigin, PearlSlashReach + 0.9f, ref direction, out aimTarget, out aimPoint);
        direction = Vector3.ProjectOnPlane(direction, Vector3.up);
        if (!IsUsableDirection(direction))
        {
            Player.MotionSnapshot motion = player.CaptureMotionSnapshot();
            direction = Vector3.ProjectOnPlane(motion.Velocity, Vector3.up);
        }
        if (!IsUsableDirection(direction))
        {
            direction = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        }
        if (!IsUsableDirection(direction))
        {
            direction = Vector3.forward;
        }
        direction.Normalize();

        Vector3 localDirection = transform.InverseTransformDirection(direction);
        localDirection.y = 0f;
        if (!IsUsableDirection(localDirection))
        {
            localDirection = Vector3.forward;
        }
        localDirection.Normalize();

        ClearPearlSlashEffect();
        activePearlSlash = CreatePearlSlashVisual(localDirection);
        float cooldownMultiplier = FairyDomain.GetAttackCooldownMultiplier(transform.position);
        nextPearlSlashTime = Time.time + Mathf.Clamp(PearlSlashCooldown * cooldownMultiplier, 0.35f, 0.45f);

        attackPoseCharge = 0.16f;
        attackReleasedAt = Time.time;
        if (heroine != null)
        {
            heroine.SetAttackPose(0.16f, 1f, 1);
        }
        player.SetMagicCastPose(0.16f, 1f);
        FairyDomain.TriggerAttackPulse(transform.position, 1);
        NotifyAbilityUsed("PEARL MAGIC SLASH");
    }

    private PearlSlashVisual CreatePearlSlashVisual(Vector3 localDirection)
    {
        GameObject root = new GameObject("FAYA Pearl Magic Slash");
        root.transform.SetParent(transform, false);
        root.transform.localScale = Vector3.one;

        Vector3 positionDirection = localDirection;
        positionDirection.y = 0f;
        if (!IsUsableDirection(positionDirection)) positionDirection = Vector3.forward;
        positionDirection.Normalize();
        root.transform.localPosition = positionDirection * 0.82f + Vector3.up * (player != null && player.IsFlying ? 1.08f : 0.98f);

        PearlSlashVisual effect = new PearlSlashVisual
        {
            Root = root,
            LocalDirection = positionDirection,
            SwingSign = Mathf.Abs(positionDirection.x) > 0.2f
                ? Mathf.Sign(positionDirection.x)
                : (positionDirection.z >= 0f ? 1f : -1f)
        };
        effect.MainArc = CreatePearlSlashLayer(root.transform, "Pearl slash - main arc",
            pearlSlashMainSprite, 32, 4.55f, 4.55f, 0.00f);
        effect.SecondaryArc = CreatePearlSlashLayer(root.transform, "Pearl slash - secondary arc",
            pearlSlashSecondarySprite, 33, 3.55f, 3.55f, 0.025f);
        effect.EnergyTrail = CreatePearlSlashLayer(root.transform, "Pearl slash - energy trail",
            pearlEnergyTrailSprite, 31, 4.60f, 1.65f, 0.04f);
        effect.Shockwave = CreatePearlSlashLayer(root.transform, "Pearl slash - shockwave",
            pearlShockwaveSprite, 30, 4.20f, 4.20f, 0.015f);
        effect.Glyphs = CreatePearlSlashLayer(root.transform, "Pearl slash - glyphs",
            pearlMagicGlyphsSprite, 34, 4.45f, 3.90f, 0.05f);
        effect.Sparks = CreatePearlSlashLayer(root.transform, "Pearl slash - sparks",
            pearlSparksSprite, 35, 3.65f, 3.20f, 0.065f);
        effect.ImpactFlash = CreatePearlSlashLayer(root.transform, "Pearl slash - impact flash",
            pearlImpactFlashSprite, 36, 1.95f, 1.95f, 0.08f);

        Light impactLight = root.AddComponent<Light>();
        impactLight.type = LightType.Point;
        impactLight.color = new Color(0.66f, 0.88f, 1f, 1f);
        impactLight.range = 3.8f;
        impactLight.intensity = 0f;
        impactLight.shadows = LightShadows.None;
        effect.ImpactLight = impactLight;
        return effect;
    }

    private SpriteRenderer CreatePearlSlashLayer(Transform parent, string layerName, Sprite sprite,
        int sortingOrder, float width, float height, float depth)
    {
        if (sprite == null)
        {
            return null;
        }

        GameObject layer = new GameObject(layerName);
        layer.transform.SetParent(parent, false);
        layer.transform.localPosition = new Vector3(0f, 0f, depth);
        SpriteRenderer renderer = layer.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.color = new Color(1f, 1f, 1f, 0f);
        renderer.sortingOrder = sortingOrder;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        SetPearlSlashSpriteSize(renderer, width, height);
        return renderer;
    }

    private void UpdatePearlSlashEffect(float deltaTime)
    {
        PearlSlashVisual effect = activePearlSlash;
        if (effect == null)
        {
            return;
        }
        if (effect.Root == null)
        {
            activePearlSlash = null;
            return;
        }

        effect.Age += Mathf.Max(0f, deltaTime);
        float age = effect.Age;
        Vector3 direction = transform.TransformDirection(effect.LocalDirection);
        direction = Vector3.ProjectOnPlane(direction, Vector3.up);
        if (!IsUsableDirection(direction)) direction = transform.forward;
        direction.Normalize();

        float height = player != null && player.IsFlying ? 1.08f : 0.98f;
        effect.Root.transform.localPosition = effect.LocalDirection * 0.82f + Vector3.up * height;
        if (mainCamera == null) mainCamera = Camera.main;
        if (mainCamera != null && IsUsableDirection(mainCamera.transform.forward))
        {
            Vector3 facing = -mainCamera.transform.forward;
            Vector3 up = mainCamera.transform.up;
            if (Mathf.Abs(Vector3.Dot(facing.normalized, up.normalized)) > 0.985f) up = Vector3.up;
            effect.Root.transform.rotation = Quaternion.LookRotation(facing, up);
        }
        else
        {
            effect.Root.transform.rotation = Quaternion.LookRotation(-direction, Vector3.up);
        }

        float mainIn = PearlSlashEase(age / 0.085f);
        float mainOut = 1f - PearlSlashEase((age - 0.385f) / 0.265f);
        float mainScale = Mathf.Lerp(0.52f, 1.02f, PearlSlashEase(age / 0.24f));
        SetPearlSlashAlpha(effect.MainArc, mainIn * mainOut * 0.96f);
        SetPearlSlashSpriteSize(effect.MainArc, 4.55f * mainScale, 4.55f * mainScale);
        SetPearlSlashRotation(effect.MainArc, effect.SwingSign * Mathf.Lerp(-38f, 25f, PearlSlashEase(age / 0.29f)));

        float secondaryIn = PearlSlashEase((age - 0.045f) / 0.13f);
        float secondaryOut = 1f - PearlSlashEase((age - 0.345f) / 0.29f);
        float secondaryScale = Mathf.Lerp(0.58f, 1.04f, PearlSlashEase((age - 0.035f) / 0.24f));
        SetPearlSlashAlpha(effect.SecondaryArc, secondaryIn * secondaryOut * 0.78f);
        SetPearlSlashSpriteSize(effect.SecondaryArc, 3.55f * secondaryScale, 3.55f * secondaryScale);
        SetPearlSlashRotation(effect.SecondaryArc,
            effect.SwingSign * (Mathf.Lerp(24f, -20f, PearlSlashEase(age / 0.31f))));

        float trailIn = PearlSlashEase(age / 0.055f);
        float trailOut = 1f - PearlSlashEase((age - 0.17f) / 0.22f);
        float trailScale = Mathf.Lerp(0.52f, 1.08f, PearlSlashEase(age / 0.20f));
        SetPearlSlashAlpha(effect.EnergyTrail, trailIn * trailOut * 0.82f);
        SetPearlSlashSpriteSize(effect.EnergyTrail, 4.60f * trailScale, 1.65f * trailScale);
        SetPearlSlashRotation(effect.EnergyTrail, effect.SwingSign * Mathf.Lerp(-18f, 14f, PearlSlashEase(age / 0.22f)));

        float flashIn = PearlSlashEase((age - 0.155f) / 0.075f);
        float flashOut = 1f - PearlSlashEase((age - 0.315f) / 0.22f);
        float flashScale = Mathf.Lerp(0.32f, 1.08f, PearlSlashEase((age - 0.14f) / 0.13f));
        SetPearlSlashAlpha(effect.ImpactFlash, flashIn * flashOut * 0.96f);
        SetPearlSlashSpriteSize(effect.ImpactFlash, 1.95f * flashScale, 1.95f * flashScale);

        float sparksIn = PearlSlashEase((age - 0.18f) / 0.085f);
        float sparksOut = 1f - PearlSlashEase((age - 0.355f) / 0.285f);
        float sparksScale = Mathf.Lerp(0.62f, 1.12f, PearlSlashEase((age - 0.15f) / 0.17f));
        SetPearlSlashAlpha(effect.Sparks, sparksIn * sparksOut * 0.96f);
        SetPearlSlashSpriteSize(effect.Sparks, 3.65f * sparksScale, 3.20f * sparksScale);

        float shockwaveIn = PearlSlashEase((age - 0.20f) / 0.12f);
        float shockwaveOut = 1f - PearlSlashEase((age - 0.485f) / 0.165f);
        float shockwaveScale = Mathf.Lerp(0.42f, 1.25f, PearlSlashEase((age - 0.20f) / 0.42f));
        SetPearlSlashAlpha(effect.Shockwave, shockwaveIn * shockwaveOut * 0.72f);
        SetPearlSlashSpriteSize(effect.Shockwave, 4.20f * shockwaveScale, 4.20f * shockwaveScale);
        SetPearlSlashRotation(effect.Shockwave, effect.SwingSign * age * 72f);

        float glyphIn = PearlSlashEase(age / 0.075f);
        float glyphOut = 1f - PearlSlashEase((age - 0.205f) / 0.22f);
        float glyphScale = Mathf.Lerp(0.76f, 1.06f, PearlSlashEase(age / 0.22f));
        SetPearlSlashAlpha(effect.Glyphs, glyphIn * glyphOut * 0.62f);
        SetPearlSlashSpriteSize(effect.Glyphs, 4.45f * glyphScale, 3.90f * glyphScale);
        SetPearlSlashRotation(effect.Glyphs, -effect.SwingSign * age * 44f);

        if (effect.ImpactLight != null)
        {
            effect.ImpactLight.intensity = 2.1f * PearlSlashEase((age - 0.16f) / 0.075f) *
                (1f - PearlSlashEase((age - 0.32f) / 0.27f));
        }

        if (!effect.DamageResolved && age >= PearlSlashImpactTime)
        {
            effect.DamageResolved = true;
            ResolvePearlSlashDamage(effect, direction);
        }

        if (age >= PearlSlashLifetime)
        {
            ClearPearlSlashEffect();
        }
    }

    private void ResolvePearlSlashDamage(PearlSlashVisual effect, Vector3 direction)
    {
        if (effect == null || !CanCastPearlMagicSlash())
        {
            return;
        }

        Vector3 attackOrigin = transform.position + Vector3.up * (player != null && player.IsFlying ? 1.12f : 0.98f);
        Vector3 capsuleStart = attackOrigin + direction * 0.48f;
        Vector3 capsuleEnd = attackOrigin + direction * PearlSlashReach;
        Collider[] overlaps = Physics.OverlapCapsule(
            capsuleStart,
            capsuleEnd,
            PearlSlashHitRadius,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore);
        CombatHealth ownerHealth = combatHealth != null ? combatHealth : GetComponent<CombatHealth>();
        int hitCount = 0;

        for (int i = 0; i < overlaps.Length; i++)
        {
            Collider hitCollider = overlaps[i];
            if (hitCollider == null)
            {
                continue;
            }

            CombatHealth targetHealth = hitCollider.GetComponentInParent<CombatHealth>();
            if (targetHealth == null || targetHealth == ownerHealth || !targetHealth.IsAlive ||
                effect.HitTargets.Contains(targetHealth))
            {
                continue;
            }

            Vector3 hitPoint = hitCollider.bounds.center;
            float verticalReach = player != null && player.IsFlying ? 1.8f : 1.55f;
            if (Mathf.Abs(hitPoint.y - attackOrigin.y) > verticalReach)
            {
                continue;
            }

            Vector3 toTarget = hitPoint - attackOrigin;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude > 0.001f && Vector3.Dot(direction, toTarget.normalized) < 0.10f)
            {
                continue;
            }

            effect.HitTargets.Add(targetHealth);
            float damage = PearlSlashDamage;
            if (trueAwakening != null && trueAwakening.IsAwakened)
            {
                damage *= 1.38f;
            }
            if (!ApplyDamage(hitCollider, damage, ownerHealth, AttackType.Impulse,
                1, false, null, ProjectileStyle.CrescentArc))
            {
                continue;
            }

            CombatFeedback targetFeedback = targetHealth.GetComponent<CombatFeedback>();
            if (targetFeedback != null)
            {
                targetFeedback.PlayMagicBurst(10, true);
            }
            hitCount++;
        }

        if (hitCount > 0)
        {
            if (combatFeedback == null) combatFeedback = GetComponent<CombatFeedback>();
            if (combatFeedback != null)
            {
                combatFeedback.PlayMagicBurst(8, true, 0.055f, 0.12f);
            }
            CombatTimeEffects.RequestHitStop(this, 0.032f, hitStopTimeScale, hitStopFadeOutDuration);
        }
    }

    private void ClearPearlSlashEffect()
    {
        if (activePearlSlash != null && activePearlSlash.Root != null)
        {
            Destroy(activePearlSlash.Root);
        }
        activePearlSlash = null;
    }

    private static float PearlSlashEase(float value)
    {
        float t = Mathf.Clamp01(value);
        return t * t * (3f - 2f * t);
    }

    private static void SetPearlSlashAlpha(SpriteRenderer renderer, float alpha)
    {
        if (renderer == null) return;
        Color tint = renderer.color;
        tint.a = Mathf.Clamp01(alpha);
        renderer.color = tint;
    }

    private static void SetPearlSlashSpriteSize(SpriteRenderer renderer, float width, float height)
    {
        if (renderer == null || renderer.sprite == null) return;
        Vector2 baseSize = renderer.sprite.bounds.size;
        renderer.transform.localScale = new Vector3(
            width / Mathf.Max(0.001f, baseSize.x),
            height / Mathf.Max(0.001f, baseSize.y),
            1f);
    }

    private static void SetPearlSlashRotation(SpriteRenderer renderer, float angle)
    {
        if (renderer != null)
        {
            renderer.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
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

    public void PlayPerfectParryCue()
    {
        PlayAudioCue(perfectCounterClip, 0.58f);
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
        if (player != null)
        {
            player.SetMagicCastPose(0f, 0f);
        }
    }

    private bool TryDamageInSphere(Vector3 center, float radius, float damage, AttackType attackType,
        int chargeStage, bool comboFinisher, ComboAttackGroup comboGroup, ProjectileStyle style)
    {
        Collider[] overlaps = Physics.OverlapSphere(
            center,
            radius,
            Physics.DefaultRaycastLayers,
            QueryTriggerInteraction.Ignore);
        CombatHealth ownerHealth = GetComponent<CombatHealth>();
        for (int i = 0; i < overlaps.Length; i++)
        {
            if (ApplyDamage(overlaps[i], damage, ownerHealth, attackType, chargeStage,
                comboFinisher, comboGroup, style))
            {
                return true;
            }
        }
        return false;
    }

    private bool ApplyDamage(Collider hitCollider, float damage, AttackType attackType, int chargeStage,
        bool comboFinisher, ComboAttackGroup comboGroup, ProjectileStyle style)
    {
        return ApplyDamage(hitCollider, damage, GetComponent<CombatHealth>(), attackType,
            chargeStage, comboFinisher, comboGroup, style);
    }

    private bool ApplyDamage(Collider hitCollider, float damage, CombatHealth ownerHealth, AttackType attackType,
        int chargeStage, bool comboFinisher, ComboAttackGroup comboGroup, ProjectileStyle style)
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

        float domainMultiplier = FairyDomain.GetPlayerDamageMultiplier(transform.position);
        bool hit = targetHealth.TakeDamage(damage * domainMultiplier);
        if (hit)
        {
            FairyDomain.AddResonance(comboGroup != null && comboGroup.Stage == 5 ? 16f : 9f, transform.position);
            if (comboGroup != null)
            {
                RegisterComboAttackHit(comboGroup);
            }
            else
            {
                RegisterComboHit(attackType);
            }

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

            if (style == ProjectileStyle.AstralNova || style == ProjectileStyle.PrismLance)
            {
                if (targetFeedback != null)
                {
                    targetFeedback.PlayMagicBurst(style == ProjectileStyle.PrismLance ? 18 : 10, true, 0.055f, 0.09f);
                }
                CombatTimeEffects.RequestHitStop(
                    this,
                    style == ProjectileStyle.PrismLance ? 0.085f : 0.05f,
                    hitStopTimeScale,
                    hitStopFadeOutDuration);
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
            return comboStep == 4 && Time.time - comboLastHitAt < ComboWindowSeconds;
        }
    }

    private void RegisterComboHit(AttackType attackType)
    {
        if (comboStep > 0 && Time.time - comboLastHitAt >= ComboWindowSeconds)
        {
            ResetComboState();
        }

        switch (attackType)
        {
            case AttackType.Impulse:
                comboStep = Mathf.Min(comboStep + 1, 4);
                comboLastHitAt = Time.time;
                break;
            case AttackType.EmpoweredStrike:
            case AttackType.PerfectCounter:
                ResetComboState();
                break;
        }
    }

    private void RegisterComboAttackHit(ComboAttackGroup group)
    {
        if (group == null || group.ComboHitRegistered)
        {
            return;
        }
        group.ComboHitRegistered = true;
        if (group.Generation != comboGeneration)
        {
            return;
        }

        if (group.Stage == 1)
        {
            comboStep = Mathf.Max(comboStep, 1);
            comboLastHitAt = Time.time;
        }
        else if (group.Stage == 2)
        {
            if (comboStep == 1)
            {
                comboStep = 2;
                comboLastHitAt = Time.time;
            }
        }
        else if (group.Stage == 3 && comboStep == 2)
        {
            comboStep = 3;
            comboLastHitAt = Time.time;
        }
        else if (group.Stage == 4 && comboStep == 3)
        {
            comboStep = 4;
            comboLastHitAt = Time.time;
        }
        else if (group.Stage == 5 && comboStep == 4)
        {
            ResetComboState();
        }
    }

    private void ResetComboState()
    {
        comboStep = 0;
        comboLastHitAt = -ComboWindowSeconds;
        comboGeneration++;
    }

    private void CastImpulse(float charge, bool launchFromHand, bool perfectCounter = false)
    {
        if (!perfectCounter && Time.time < nextImpulseTime)
        {
            return;
        }
        ClearPearlSlashEffect();

        charge = Mathf.Clamp01(charge);
        nextImpulseTime = Time.time + ImpulseCooldown * FairyDomain.GetAttackCooldownMultiplier(transform.position);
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
        FairyDomain.TriggerAttackPulse(transform.position, comboFinisher ? 5 : chargeStage);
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

        Transform aimTarget;
        Vector3 aimPoint;
        ResolveMagicAim(launchOrigin, maxDistance, ref direction, out aimTarget, out aimPoint);
        bool heartProjectile = player != null && player.IsAnnaFormActive && heartMesh != null;
        ProjectileStyle style = perfectCounter ? ProjectileStyle.PerfectCounter : ProjectileStyle.ChargedStrike;
        float maxWidth = 1.45f + visualCharge * 0.9f;
        LaunchProjectile(
            launchOrigin,
            direction,
            aimTarget,
            aimPoint,
            Vector3.zero,
            visualCharge,
            initialWidth,
            maxWidth,
            Mathf.Max(0.24f, initialWidth * 0.5f),
            (Mathf.Lerp(ImpulseSpeed, 22f, charge) + (comboFinisher ? 2f : 0f) + (perfectCounter ? 5f : 0f)) * FairyDomain.GetProjectileSpeedMultiplier(transform.position),
            maxDistance,
            damage,
            chargeStage,
            attackType,
            style,
            comboFinisher,
            heartProjectile,
            null,
            0,
            launchFromHand ? 0.24f : 0.68f);
    }

    private void CastComboAttack()
    {
        if (isChargingAttack || Time.time < nextImpulseTime || (player != null && player.IsDodging))
        {
            return;
        }
        ClearPearlSlashEffect();

        if (comboStep > 0 && Time.time - comboLastHitAt >= ComboWindowSeconds)
        {
            ResetComboState();
        }

        int stage = Mathf.Clamp(comboStep + 1, 1, 5);
        ProjectileStyle style = GetComboProjectileStyle(stage);
        nextImpulseTime = Time.time + ImpulseCooldown * FairyDomain.GetAttackCooldownMultiplier(transform.position);
        FairyDomain.TriggerAttackPulse(transform.position, stage);
        NotifyAbilityUsed("IMPULSE");

        attackPoseCharge = 0f;
        attackReleasedAt = Time.time;
        if (heroine != null)
        {
            heroine.SetAttackPose(0f, 1f, stage);
        }
        if (player != null)
        {
            player.SetMagicCastPose(0f, 1f);
        }

        float maxDistance = stage >= 4 ? 16.5f : ImpulseMaxDistance;
        Vector3 launchOrigin = handAnchor != null
            ? handAnchor.position
            : transform.position + Vector3.up * 1.08f;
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

        Transform aimTarget;
        Vector3 aimPoint;
        ResolveMagicAim(launchOrigin, maxDistance, ref direction, out aimTarget, out aimPoint);
        bool heartProjectile = player != null && player.IsAnnaFormActive && heartMesh != null;
        ComboAttackGroup group = new ComboAttackGroup
        {
            Stage = stage,
            Generation = comboGeneration,
            LaunchOrigin = launchOrigin,
            Direction = direction,
            SideDirection = GetProjectileSide(direction),
            AimPoint = aimPoint,
            AimTarget = aimTarget,
            Damage = stage == 5 ? 34f : (stage == 4 ? 22f : 18f),
            MaxDistance = maxDistance,
            IsHeartProjectile = heartProjectile
        };

        if (style == ProjectileStyle.TwinComet)
        {
            LaunchComboProjectile(group, 0);
            pendingTwinCometGroup = group;
            pendingTwinCometAt = Time.time + TwinCometInterval;
        }
        else
        {
            LaunchComboProjectile(group, 0);
        }
    }

    private void UpdatePendingTwinComet()
    {
        if (pendingTwinCometGroup == null)
        {
            return;
        }
        if (player != null && player.IsDodging)
        {
            CancelPendingTwinComet();
            return;
        }
        if (Time.time < pendingTwinCometAt)
        {
            return;
        }

        ComboAttackGroup group = pendingTwinCometGroup;
        pendingTwinCometGroup = null;
        LaunchComboProjectile(group, 1);
    }

    private void CancelPendingTwinComet()
    {
        pendingTwinCometGroup = null;
        pendingTwinCometAt = 0f;
    }

    private void LaunchComboProjectile(ComboAttackGroup group, int shotIndex)
    {
        int sideSign = shotIndex == 0 ? -1 : 1;
        Vector3 aimOffset = group.Stage == 2
            ? group.SideDirection * (sideSign * 0.26f) + Vector3.up * (sideSign * 0.055f)
            : Vector3.zero;
        Vector3 launchOrigin = group.LaunchOrigin +
            (group.Stage == 2 ? group.SideDirection * (sideSign * 0.14f) : Vector3.zero);
        Vector3 targetPoint = group.AimPoint + aimOffset;
        if (group.AimTarget != null && targetLockOn != null &&
            targetLockOn.IsValidMagicAimTarget(group.AimTarget))
        {
            targetPoint = targetLockOn.GetMagicAimPoint(group.AimTarget) + aimOffset;
        }

        Vector3 direction = targetPoint - launchOrigin;
        if (!IsUsableDirection(direction))
        {
            direction = group.Direction + aimOffset;
        }
        if (!IsUsableDirection(direction))
        {
            direction = group.Direction;
        }
        direction.Normalize();

        float initialWidth = group.Stage == 5 ? 1.16f :
            (group.Stage == 4 ? 0.82f : (group.Stage == 3 ? 1.02f : (group.Stage == 2 ? 0.62f : 0.68f)));
        float maxWidth = group.Stage == 5 ? 1.55f :
            (group.Stage == 4 ? 1.08f : (group.Stage == 3 ? 1.30f : (group.Stage == 2 ? 0.82f : 0.94f)));
        float damage = group.Stage == 2 ? group.Damage * 0.5f : group.Damage;
        bool comboFinisher = group.Stage == 5;
        if (comboFinisher && FairyDomain.GetPlayerDamageMultiplier(transform.position) > 1f)
            damage *= 1.5f;
        LaunchProjectile(
            launchOrigin,
            direction,
            group.AimTarget,
            targetPoint,
            group.Stage == 2 ? aimOffset : Vector3.zero,
            0f,
            initialWidth,
            maxWidth,
            0.34f,
            ImpulseSpeed * FairyDomain.GetProjectileSpeedMultiplier(transform.position),
            group.MaxDistance,
            damage,
            1,
            AttackType.Impulse,
            GetComboProjectileStyle(group.Stage),
            comboFinisher,
            group.IsHeartProjectile,
            group,
            shotIndex,
            0.24f);
    }

    private void ResolveMagicAim(Vector3 launchOrigin, float maxDistance, ref Vector3 direction,
        out Transform aimTarget, out Vector3 aimPoint)
    {
        aimTarget = null;
        Vector3 fallbackAimPoint = launchOrigin + direction * maxDistance;
        aimPoint = fallbackAimPoint;
        if (targetLockOn == null)
        {
            targetLockOn = GetComponent<TargetLockOn>();
        }
        if (targetLockOn == null)
        {
            return;
        }

        Vector3 selectedAimPoint;
        if (!targetLockOn.TryGetMagicAimTarget(
            launchOrigin,
            maxDistance,
            autoAimRadius,
            autoAimAngle,
            autoAimMaxDistance,
            targetSelectionPriority,
            out aimTarget,
            out selectedAimPoint))
        {
            aimTarget = null;
            aimPoint = fallbackAimPoint;
            return;
        }
        aimPoint = selectedAimPoint;

        Vector3 targetDirection = aimPoint - launchOrigin;
        if (IsUsableDirection(targetDirection))
        {
            direction = targetDirection.normalized;
        }
        else
        {
            aimTarget = null;
            aimPoint = launchOrigin + direction * maxDistance;
        }
    }

    private Vector3 GetProjectileSide(Vector3 direction)
    {
        Vector3 side = Vector3.Cross(Vector3.up, direction);
        if (!IsUsableDirection(side) && mainCamera != null)
        {
            side = mainCamera.transform.right;
        }
        if (!IsUsableDirection(side))
        {
            side = transform.right;
        }
        if (!IsUsableDirection(side))
        {
            side = Vector3.right;
        }
        return side.normalized;
    }

    private void LaunchProjectile(Vector3 launchOrigin, Vector3 direction, Transform aimTarget, Vector3 aimPoint,
        Vector3 aimOffset, float charge, float initialWidth, float maxWidth, float hitRadius, float speed,
        float maxDistance, float damage, int chargeStage, AttackType attackType, ProjectileStyle style,
        bool comboFinisher, bool isHeart, ComboAttackGroup comboGroup, int shotIndex, float startForwardOffset)
    {
        if (!IsUsableDirection(direction))
        {
            direction = transform.forward;
        }
        if (!IsUsableDirection(direction))
        {
            direction = Vector3.forward;
        }
        direction.Normalize();

        if (trueAwakening != null && trueAwakening.IsAwakened)
        {
            damage *= 1.38f;
            speed *= 1.20f;
            initialWidth *= 1.16f;
            maxWidth *= 1.20f;
            hitRadius *= 1.12f;
        }

        bool hasComboBeam = comboGroup != null && comboBeamMaterial != null;
        int comboStage = comboGroup != null ? Mathf.Clamp(comboGroup.Stage, 1, 5) : 0;
        ProjectileVisual visual = AcquireProjectileVisual();
        Vector3 startPosition = launchOrigin + direction * startForwardOffset;
        visual.Root.name = GetProjectileName(style, isHeart, comboFinisher);
        visual.Root.transform.position = startPosition;
        visual.Root.transform.rotation = GetProjectileRotation(direction);
        visual.Root.transform.localScale = Vector3.one;
        visual.Core.localPosition = Vector3.zero;
        visual.Core.localRotation = Quaternion.identity;
        visual.MeshFilter.sharedMesh = isHeart
            ? heartMesh
            : (style == ProjectileStyle.TwinComet
                ? twinCometMesh
                : (style == ProjectileStyle.AstralNova
                    ? astralNovaMesh
                    : (style == ProjectileStyle.CrescentArc
                        ? crescentArcMesh
                        : (style == ProjectileStyle.PrismLance ? prismLanceMesh : projectileMesh))));
        visual.Renderer.sharedMaterial = projectileMaterial;
        visual.Renderer.enabled = true;
        visual.Trail.Clear();
        visual.Trail.sharedMaterial = hasComboBeam ? comboBeamMaterial : projectileTrailMaterial;
        visual.Trail.time = hasComboBeam
            ? Mathf.Clamp(maxDistance / Mathf.Max(0.1f, speed) + 0.42f, 0.52f, 1.65f)
            : ProjectileTrailDuration;
        visual.Trail.minVertexDistance = 0.035f;
        float comboBeamWidth = hasComboBeam
            ? Mathf.Lerp(0.88f, 2.35f, Mathf.InverseLerp(1f, 5f, comboStage))
            : 0f;
        if (hasComboBeam && comboStage == 2)
        {
            comboBeamWidth *= 0.76f;
        }
        visual.Trail.startWidth = hasComboBeam ? comboBeamWidth :
            (style == ProjectileStyle.PrismLance ? 0.24f :
            (style == ProjectileStyle.AstralNova ? 0.20f :
            (style == ProjectileStyle.CrescentArc ? 0.16f :
            (style == ProjectileStyle.TwinComet ? 0.095f : 0.13f))));
        visual.Trail.endWidth = hasComboBeam
            ? comboBeamWidth * Mathf.Lerp(0.50f, 0.66f, Mathf.InverseLerp(1f, 5f, comboStage))
            : 0.006f;
        Color trailColor = GetProjectileColor(style, isHeart, shotIndex);
        visual.Trail.startColor = hasComboBeam
            ? new Color(1f, 1f, 1f, 0.96f)
            : new Color(trailColor.r, trailColor.g, trailColor.b, 0.88f);
        visual.Trail.endColor = hasComboBeam
            ? Color.white
            : new Color(trailColor.r, trailColor.g, trailColor.b, 0f);
        visual.Trail.emitting = true;
        visual.Trail.enabled = true;

        Color projectileColor = GetProjectileColor(style, isHeart, shotIndex);
        visual.Light.color = projectileColor;
        visual.Light.range = style == ProjectileStyle.PrismLance
            ? 5.2f
            : (style == ProjectileStyle.AstralNova ? 4.2f
            : 2.2f + charge * 4.8f + (comboFinisher ? 2f : 0f) +
                (style == ProjectileStyle.PerfectCounter ? 1.8f : 0f));
        visual.Light.intensity = style == ProjectileStyle.PrismLance
            ? 4.2f
            : (style == ProjectileStyle.AstralNova ? 3.0f
            : 1.2f + charge * 4.5f + (comboFinisher ? 2f : 0f) +
                (style == ProjectileStyle.PerfectCounter ? 2.5f : 0f));
        visual.Light.enabled = true;

        for (int i = 0; i < visual.OrbitRings.Length; i++)
        {
            LineRenderer ring = visual.OrbitRings[i];
            bool showRing = (trueAwakening != null && trueAwakening.IsAwakened) ||
                style == ProjectileStyle.AstralNova || style == ProjectileStyle.PrismLance;
            ring.enabled = showRing;
            if (!showRing)
            {
                continue;
            }
            ring.startWidth = trueAwakening != null && trueAwakening.IsAwakened
                ? (i == 0 ? 0.042f : 0.026f)
                : (i == 0 ? 0.026f : 0.016f);
            ring.endWidth = ring.startWidth * 0.72f;
            Color ringColor = i == 0 ? new Color(1f, 0.62f, 0.88f, 0.86f) :
                new Color(0.72f, 0.53f, 1f, 0.72f);
            ring.startColor = ringColor;
            ring.endColor = new Color(ringColor.r, ringColor.g, ringColor.b, ringColor.a * 0.48f);
            ring.transform.localRotation = Quaternion.Euler(i == 0 ? 0f : (i == 1 ? 52f : -38f), 0f, shotIndex * 24f);
        }

        ImpulseEffect effect = new ImpulseEffect
        {
            Visual = visual,
            AimTarget = aimTarget,
            Direction = direction,
            AimOffset = aimOffset,
            Charge = Mathf.Clamp01(charge),
            InitialWidth = initialWidth,
            MaxWidth = Mathf.Max(initialWidth, maxWidth),
            HitRadius = Mathf.Max(0.18f, hitRadius),
            Speed = Mathf.Max(0.1f, speed),
            MaxDistance = Mathf.Max(0.1f, maxDistance),
            Damage = Mathf.Max(0f, damage),
            ChargeStage = chargeStage,
            ShotIndex = shotIndex,
            AttackType = attackType,
            Style = style,
            ComboGroup = comboGroup,
            ComboFinisher = comboFinisher,
            IsHeart = isHeart,
            UsesComboBeam = hasComboBeam
        };
        UpdateProjectileAppearance(effect);
        impulseEffects.Add(effect);
        if (hasComboBeam)
        {
            EmitComboMuzzle(startPosition, comboStage);
        }
        EmitAttackSlash(startPosition, direction, Mathf.Lerp(0.72f, 1.28f, Mathf.Clamp01(charge)));
        Color launchSparkColor = hasComboBeam
            ? new Color(0.70f, 0.88f, 1f, 1f)
            : projectileColor;
        int launchSparkCount = hasComboBeam
            ? 4 + comboStage * 4
            : (style == ProjectileStyle.PrismLance ? 14 : (style == ProjectileStyle.AstralNova ? 8 : 4));
        EmitArcaneSparks(startPosition, launchSparkColor, launchSparkCount, direction);
    }

    private ProjectileVisual AcquireProjectileVisual()
    {
        while (projectileVisualPool.Count > 0)
        {
            ProjectileVisual pooled = projectileVisualPool.Pop();
            if (pooled != null && pooled.Root != null)
            {
                pooled.Root.SetActive(true);
                return pooled;
            }
        }

        GameObject root = new GameObject("FAYA Arcane Projectile");
        GameObject coreObject = new GameObject("Faceted crystal core");
        Transform core = coreObject.transform;
        core.SetParent(root.transform, false);
        coreObject.AddComponent<MeshFilter>().sharedMesh = projectileMesh;
        MeshRenderer coreRenderer = coreObject.AddComponent<MeshRenderer>();
        coreRenderer.sharedMaterial = projectileMaterial;
        coreRenderer.shadowCastingMode = ShadowCastingMode.Off;
        coreRenderer.receiveShadows = false;

        TrailRenderer trail = root.AddComponent<TrailRenderer>();
        trail.time = ProjectileTrailDuration;
        trail.minVertexDistance = 0.035f;
        trail.alignment = LineAlignment.View;
        trail.textureMode = LineTextureMode.Stretch;
        trail.shadowCastingMode = ShadowCastingMode.Off;
        trail.receiveShadows = false;
        trail.sharedMaterial = projectileTrailMaterial;
        trail.emitting = false;

        Light light = root.AddComponent<Light>();
        light.type = LightType.Point;
        light.shadows = LightShadows.None;
        light.range = 2.8f;
        light.intensity = 0f;

        LineRenderer[] rings = new LineRenderer[3];
        for (int i = 0; i < rings.Length; i++)
        {
            GameObject ringObject = new GameObject("Nova orbit " + i);
            ringObject.transform.SetParent(root.transform, false);
            ringObject.transform.localPosition = new Vector3(0f, 0f, i == 0 ? 0.05f : (i == 1 ? -0.04f : 0.02f));
            LineRenderer ring = ringObject.AddComponent<LineRenderer>();
            ring.useWorldSpace = false;
            ring.loop = true;
            ring.positionCount = 25;
            ring.sharedMaterial = projectileTrailMaterial;
            ring.shadowCastingMode = ShadowCastingMode.Off;
            ring.receiveShadows = false;
            ring.enabled = false;
            float radius = i == 0 ? 0.43f : (i == 1 ? 0.52f : 0.61f);
            for (int point = 0; point < ring.positionCount; point++)
            {
                float angle = point * Mathf.PI * 2f / (ring.positionCount - 1);
                ring.SetPosition(point, new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f));
            }
            rings[i] = ring;
        }

        ProjectileVisual visual = new ProjectileVisual
        {
            Root = root,
            Core = core,
            MeshFilter = coreObject.GetComponent<MeshFilter>(),
            Renderer = coreRenderer,
            Trail = trail,
            Light = light,
            OrbitRings = rings
        };
        projectileVisualObjects.Add(root);
        return visual;
    }

    private void ReturnProjectileVisual(ProjectileVisual visual)
    {
        if (visual == null || visual.Root == null)
        {
            return;
        }

        visual.Trail.emitting = false;
        visual.Trail.Clear();
        visual.Renderer.enabled = false;
        visual.Light.enabled = false;
        for (int i = 0; i < visual.OrbitRings.Length; i++)
        {
            visual.OrbitRings[i].enabled = false;
        }
        visual.Root.SetActive(false);
        if (projectileVisualPool.Count < MaximumPooledProjectiles)
        {
            projectileVisualPool.Push(visual);
        }
        else
        {
            projectileVisualObjects.Remove(visual.Root);
            Destroy(visual.Root);
        }
    }

    private string GetProjectileName(ProjectileStyle style, bool isHeart, bool comboFinisher)
    {
        if (style == ProjectileStyle.PerfectCounter)
        {
            return isHeart ? "Anna - Perfect Dodge Heart Counter" : "Perfect Dodge Arcane Counter";
        }
        if (style == ProjectileStyle.AstralNova)
        {
            return isHeart ? "Anna - Astral Nova Heart" : "Astral Nova";
        }
        if (style == ProjectileStyle.CrescentArc)
        {
            return isHeart ? "Anna - Crescent Arc Heart" : "Crescent Arc";
        }
        if (style == ProjectileStyle.PrismLance)
        {
            return isHeart ? "Anna - Prism Lance Heart" : "Prism Lance Finisher";
        }
        if (style == ProjectileStyle.TwinComet)
        {
            return isHeart ? "Anna - Twin Comet Heart" : "Twin Comet";
        }
        if (style == ProjectileStyle.Starfall)
        {
            return isHeart ? "Anna - Starfall Heart" : "Starfall";
        }
        if (isHeart)
        {
            return comboFinisher ? "Anna - Heart Combo Finisher" : "Anna - Charged Heart Spell";
        }
        return comboFinisher ? "Fairy Combo Finisher" : "Charged Fairy Strike";
    }

    private Color GetProjectileColor(ProjectileStyle style, bool isHeart, int shotIndex)
    {
        if (style == ProjectileStyle.PrismLance)
        {
            return new Color(0.62f, 0.88f, 1f, 1f);
        }
        if (trueAwakening != null && trueAwakening.IsAwakened)
            return shotIndex == 0 ? new Color(0.72f, 0.38f, 1f, 1f) : new Color(1f, 0.78f, 0.48f, 1f);
        if (style == ProjectileStyle.PerfectCounter)
        {
            return new Color(0.78f, 0.34f, 1f, 1f);
        }
        if (style == ProjectileStyle.AstralNova)
        {
            return new Color(1f, 0.72f, 0.94f, 1f);
        }
        if (style == ProjectileStyle.CrescentArc)
        {
            return new Color(0.42f, 0.88f, 1f, 1f);
        }
        if (style == ProjectileStyle.TwinComet)
        {
            return shotIndex == 0
                ? new Color(0.96f, 0.46f, 0.78f, 1f)
                : new Color(0.70f, 0.52f, 1f, 1f);
        }
        if (style == ProjectileStyle.Starfall)
        {
            return new Color(1f, 0.58f, 0.83f, 1f);
        }
        return isHeart ? new Color(1f, 0.30f, 0.67f, 1f) : new Color(0.82f, 0.50f, 1f, 1f);
    }

    private Color GetProjectileEmission(ProjectileStyle style, bool isHeart, int shotIndex)
    {
        Color color = GetProjectileColor(style, isHeart, shotIndex);
        if (trueAwakening != null && trueAwakening.IsAwakened) return color * 2.15f;
        if (style == ProjectileStyle.PerfectCounter)
        {
            return color * 1.8f;
        }
        if (style == ProjectileStyle.AstralNova)
        {
            return new Color(1.25f, 0.30f, 1.55f, 1f);
        }
        if (style == ProjectileStyle.CrescentArc)
        {
            return color * 1.55f;
        }
        if (style == ProjectileStyle.PrismLance)
        {
            return color * 1.9f;
        }
        if (style == ProjectileStyle.TwinComet)
        {
            return color * 1.35f;
        }
        if (style == ProjectileStyle.Starfall)
        {
            return color * 1.25f;
        }
        return color * (isHeart ? 1.6f : 1.35f);
    }

    private void UpdateProjectileAppearance(ImpulseEffect effect)
    {
        if (effect.Visual == null || effect.Visual.Root == null)
        {
            return;
        }

        float travelProgress = Mathf.Clamp01(effect.Travelled / Mathf.Max(0.1f, effect.MaxDistance));
        float fade = effect.IsDissipating
            ? 1f - Mathf.Clamp01(effect.DissipateAge / Mathf.Max(0.01f, effect.DissipateDuration))
            : 1f - travelProgress * 0.16f;
        if (effect.UsesComboBeam && effect.Visual.Trail != null)
        {
            effect.Visual.Trail.startColor = new Color(1f, 1f, 1f, fade * 0.96f);
            effect.Visual.Trail.endColor = new Color(1f, 1f, 1f, fade);
        }
        float width = Mathf.Lerp(effect.InitialWidth, effect.MaxWidth, travelProgress);
        effect.Visual.Core.localScale = GetProjectileScale(width, 0.16f + effect.Charge * 0.06f, effect.IsHeart);

        Color color = GetProjectileColor(effect.Style, effect.IsHeart, effect.ShotIndex);
        float brightness = (1f + effect.Charge * 0.8f) *
            ((effect.Style == ProjectileStyle.AstralNova || effect.Style == ProjectileStyle.PrismLance)
                ? 1f + 0.10f * Mathf.Sin(Time.time * 15f) : 1f);
        projectilePropertyBlock.Clear();
        projectilePropertyBlock.SetColor("_Color", new Color(
            color.r * brightness,
            color.g * brightness,
            color.b * brightness,
            color.a * fade));
        Color emission = GetProjectileEmission(effect.Style, effect.IsHeart, effect.ShotIndex) *
            (brightness * fade);
        projectilePropertyBlock.SetColor("_EmissionColor", emission);
        effect.Visual.Renderer.SetPropertyBlock(projectilePropertyBlock);

        if (effect.Visual.Light != null)
        {
            float baseIntensity = effect.Style == ProjectileStyle.PrismLance
                ? 4.2f
                : (effect.Style == ProjectileStyle.AstralNova ? 3.0f
                : 1.2f + effect.Charge * 4.5f + (effect.ComboFinisher ? 2f : 0f) +
                    (effect.Style == ProjectileStyle.PerfectCounter ? 2.5f : 0f));
            effect.Visual.Light.intensity = baseIntensity * brightness * fade;
            effect.Visual.Light.range = effect.Style == ProjectileStyle.PrismLance
                ? 5.2f
                : (effect.Style == ProjectileStyle.AstralNova ? 4.2f
                : 2.2f + effect.Charge * 4.8f + (effect.ComboFinisher ? 2f : 0f) +
                    (effect.Style == ProjectileStyle.PerfectCounter ? 1.8f : 0f));
        }
        for (int i = 0; i < effect.Visual.OrbitRings.Length; i++)
        {
            LineRenderer ring = effect.Visual.OrbitRings[i];
            if (!ring.enabled)
            {
                continue;
            }
            Color ringColor = i == 0 ? new Color(1f, 0.65f, 0.90f, 0.88f * fade) :
                new Color(0.72f, 0.55f, 1f, 0.72f * fade);
            ring.startColor = ringColor;
            ring.endColor = new Color(ringColor.r, ringColor.g, ringColor.b, ringColor.a * 0.48f);
            float orbitSpeed = i == 0 ? 112f : (i == 1 ? -86f : 58f);
            ring.transform.localRotation *= Quaternion.Euler(0f, 0f, orbitSpeed * Time.deltaTime);
        }
    }

    private void EmitArcaneSparks(Vector3 position, Color color, int count, Vector3 forward, bool radialBurst = false)
    {
        if (projectileParticles == null || count <= 0)
        {
            return;
        }
        if (!IsUsableDirection(forward))
        {
            forward = Vector3.up;
        }
        forward.Normalize();
        projectileParticles.transform.position = position;
        if (!projectileParticles.isPlaying)
        {
            projectileParticles.Play(false);
        }

        Vector3 radialRight = Vector3.Cross(forward, Vector3.up);
        if (!IsUsableDirection(radialRight)) radialRight = Vector3.Cross(forward, Vector3.right);
        radialRight.Normalize();
        Vector3 radialUp = Vector3.Cross(forward, radialRight).normalized;
        for (int i = 0; i < count; i++)
        {
            Vector3 randomDirection;
            if (radialBurst)
            {
                float angle = (i / (float)count) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.12f, 0.12f);
                randomDirection = radialRight * Mathf.Cos(angle) + radialUp * Mathf.Sin(angle) +
                    forward * UnityEngine.Random.Range(-0.12f, 0.12f);
            }
            else
            {
                randomDirection = UnityEngine.Random.insideUnitSphere;
            }
            if (!IsUsableDirection(randomDirection))
            {
                randomDirection = forward;
            }
            Vector3 direction = radialBurst ? randomDirection.normalized : randomDirection * 0.72f + forward * 0.28f;
            if (!IsUsableDirection(direction))
            {
                direction = forward;
            }
            direction.Normalize();

            Vector3 velocityDirection = direction + forward * 0.25f;
            if (!IsUsableDirection(velocityDirection))
            {
                velocityDirection = forward;
            }
            velocityDirection.Normalize();
            float particleSpeed = radialBurst
                ? UnityEngine.Random.Range(1.8f, 3.6f)
                : UnityEngine.Random.Range(1.2f, 2.8f);
            ParticleSystem.EmitParams emit = new ParticleSystem.EmitParams
            {
                position = position + UnityEngine.Random.insideUnitSphere * 0.06f,
                velocity = velocityDirection * particleSpeed,
                startSize = UnityEngine.Random.Range(0.035f, 0.085f),
                startLifetime = UnityEngine.Random.Range(0.24f, 0.48f),
                startColor = color
            };
            projectileParticles.Emit(emit, 1);
        }
    }

    private void UpdateImpulseEffects(float deltaTime)
    {
        for (int i = impulseEffects.Count - 1; i >= 0; i--)
        {
            ImpulseEffect effect = impulseEffects[i];
            if (effect.Visual == null || effect.Visual.Root == null)
            {
                ReleaseImpulseEffect(effect, i);
                continue;
            }

            effect.Age += deltaTime;
            if (effect.IsDissipating)
            {
                effect.DissipateAge += deltaTime;
                UpdateProjectileAppearance(effect);
                if (effect.DissipateAge >= effect.DissipateDuration)
                {
                    ReleaseImpulseEffect(effect, i);
                }
                continue;
            }

            float stepDistance = effect.Speed * deltaTime;
            Transform projectileTransform = effect.Visual.Root.transform;
            if (!IsUsableDirection(effect.Direction))
            {
                effect.Direction = Vector3.forward;
            }
            else
            {
                effect.Direction.Normalize();
            }

            if (effect.AimTarget != null && targetLockOn != null &&
                targetLockOn.IsValidMagicAimTarget(effect.AimTarget))
            {
                Vector3 targetPoint = targetLockOn.GetMagicAimPoint(effect.AimTarget) + effect.AimOffset;
                Vector3 toTarget = targetPoint - projectileTransform.position;
                if (IsUsableDirection(toTarget))
                {
                    Vector3 desiredDirection = toTarget.normalized;
                    if (Vector3.Dot(effect.Direction, desiredDirection) > 0f)
                    {
                        float maxTurnRadians = Mathf.Max(1f, projectileHomingTurnSpeed) * Mathf.Deg2Rad * deltaTime;
                        Vector3 turnedDirection = Vector3.RotateTowards(
                            effect.Direction,
                            desiredDirection,
                            maxTurnRadians,
                            0f);
                        if (IsUsableDirection(turnedDirection))
                        {
                            effect.Direction = turnedDirection.normalized;
                        }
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
                // Keep the last heading; losing or changing lock never teleports or reverses a spell.
                effect.AimTarget = null;
            }

            projectileTransform.rotation = GetProjectileRotation(effect.Direction);
            bool hitTarget = TryDamageInSphere(
                projectileTransform.position,
                effect.HitRadius,
                effect.Damage,
                effect.AttackType,
                effect.ChargeStage,
                effect.ComboFinisher,
                effect.ComboGroup,
                effect.Style);
            if (hitTarget)
            {
                BeginProjectileDissipation(effect, projectileTransform.position, true);
            }
            else
            {
                RaycastHit hit;
                if (Physics.Raycast(
                    projectileTransform.position,
                    effect.Direction,
                    out hit,
                    stepDistance + 0.08f,
                    Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore)
                    && hit.collider.transform != transform
                    && !hit.collider.transform.IsChildOf(transform))
                {
                    ApplyDamage(hit.collider, effect.Damage, effect.AttackType, effect.ChargeStage,
                        effect.ComboFinisher, effect.ComboGroup, effect.Style);
                    projectileTransform.position = hit.point - effect.Direction * 0.04f;
                    BeginProjectileDissipation(effect, hit.point, true);
                }
                else
                {
                    projectileTransform.position += effect.Direction * stepDistance;
                    effect.Travelled += stepDistance;
                    if (effect.Travelled >= effect.MaxDistance || effect.Age >= 1.1f)
                    {
                        BeginProjectileDissipation(effect, projectileTransform.position, false);
                    }
                }
            }

            UpdateProjectileAppearance(effect);
        }
    }

    private void BeginProjectileDissipation(ImpulseEffect effect, Vector3 position, bool impact)
    {
        if (effect == null || effect.IsDissipating)
        {
            return;
        }

        effect.IsDissipating = true;
        effect.HitSurface = impact;
        effect.DissipateAge = 0f;
        float remainingTrailTime = effect.Visual.Trail != null
            ? Mathf.Max(0.01f, effect.Visual.Trail.time - effect.Age)
            : ProjectileTrailDuration + 0.025f;
        effect.DissipateDuration = effect.UsesComboBeam
            ? Mathf.Clamp(remainingTrailTime, 0.28f, 0.55f)
            : ProjectileTrailDuration + 0.025f;
        effect.Visual.Root.transform.position = position;
        effect.Visual.Trail.emitting = false;
        if (impact)
        {
            EmitAttackSlash(position, effect.Direction,
                Mathf.Lerp(0.78f, 1.38f, Mathf.Clamp01(effect.Charge)));
            bool comboBeam = effect.ComboGroup != null;
            bool novaImpact = effect.Style == ProjectileStyle.AstralNova || effect.IsHeart;
            int sparkCount = comboBeam
                ? 12 + effect.ComboGroup.Stage * 5
                : (novaImpact ? 30 : (effect.Style == ProjectileStyle.TwinComet ? 10 : 6));
            Color impactColor = comboBeam
                ? new Color(0.70f, 0.88f, 1f, 1f)
                : GetProjectileColor(effect.Style, effect.IsHeart, effect.ShotIndex);
            EmitArcaneSparks(position, impactColor, sparkCount, effect.Direction, novaImpact || comboBeam);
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
            return new Vector3(width * 1.25f, width * 1.25f, width * 1.30f + thickness);
        }

        float heartScale = width * 0.52f;
        return new Vector3(heartScale, heartScale, Mathf.Max(thickness, 0.16f));
    }

    private Mesh CreateCrescentArcMesh()
    {
        const int segments = 20;
        const float startAngle = -2.35f;
        const float endAngle = 2.35f;
        Vector3[] vertices = new Vector3[(segments + 1) * 2];
        int[] triangles = new int[segments * 12];
        for (int i = 0; i <= segments; i++)
        {
            float t = i / (float)segments;
            float angle = Mathf.Lerp(startAngle, endAngle, t);
            float outerRadius = 0.62f;
            float innerRadius = 0.36f;
            vertices[i * 2] = new Vector3(Mathf.Cos(angle) * outerRadius, Mathf.Sin(angle) * outerRadius, 0.06f);
            vertices[i * 2 + 1] = new Vector3(0.13f + Mathf.Cos(angle) * innerRadius,
                Mathf.Sin(angle) * innerRadius, -0.06f);
        }

        int index = 0;
        for (int i = 0; i < segments; i++)
        {
            int a = i * 2;
            int b = a + 1;
            int c = a + 2;
            int d = a + 3;
            triangles[index++] = a; triangles[index++] = c; triangles[index++] = b;
            triangles[index++] = b; triangles[index++] = c; triangles[index++] = d;
            triangles[index++] = b; triangles[index++] = c; triangles[index++] = a;
            triangles[index++] = d; triangles[index++] = c; triangles[index++] = b;
        }

        Mesh mesh = new Mesh { name = "FAYA Crescent Arc" };
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private Mesh CreatePrismLanceMesh()
    {
        Vector3[] vertices =
        {
            new Vector3(0f, 0f, 0.92f),
            new Vector3(0.30f, 0f, 0.08f),
            new Vector3(0f, 0.22f, 0.08f),
            new Vector3(-0.30f, 0f, 0.08f),
            new Vector3(0f, -0.22f, 0.08f),
            new Vector3(0f, 0f, -0.72f),
            new Vector3(0f, 0.10f, 0.0f)
        };
        int[] triangles =
        {
            0,1,6, 0,2,6, 0,3,6, 0,4,6,
            5,6,1, 5,6,2, 5,6,3, 5,6,4,
            0,2,1, 0,3,2, 0,4,3, 0,1,4,
            5,1,2, 5,2,3, 5,3,4, 5,4,1
        };
        Mesh mesh = new Mesh { name = "FAYA Prism Lance" };
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static ProjectileStyle GetComboProjectileStyle(int stage)
    {
        switch (Mathf.Clamp(stage, 1, 5))
        {
            case 1: return ProjectileStyle.Starfall;
            case 2: return ProjectileStyle.TwinComet;
            case 3: return ProjectileStyle.AstralNova;
            case 4: return ProjectileStyle.CrescentArc;
            default: return ProjectileStyle.PrismLance;
        }
    }

    private Mesh CreateArcaneProjectileMesh()
    {
        Vector3 front = new Vector3(0f, 0f, 0.72f);
        Vector3 back = new Vector3(0f, 0f, -0.50f);
        Vector3 right = new Vector3(0.42f, 0f, 0f);
        Vector3 top = new Vector3(0f, 0.42f, 0f);
        Vector3 left = new Vector3(-0.42f, 0f, 0f);
        Vector3 bottom = new Vector3(0f, -0.42f, 0f);
        Vector3[] vertices =
        {
            front, right, top,    front, top, left,
            front, left, bottom,  front, bottom, right,
            back, top, right,     back, left, top,
            back, bottom, left,   back, right, bottom
        };
        int[] triangles = new int[vertices.Length];
        Vector3[] normals = new Vector3[vertices.Length];
        for (int i = 0; i < vertices.Length; i += 3)
        {
            Vector3 normal = Vector3.Cross(vertices[i + 1] - vertices[i], vertices[i + 2] - vertices[i]).normalized;
            normals[i] = normal;
            normals[i + 1] = normal;
            normals[i + 2] = normal;
            triangles[i] = i;
            triangles[i + 1] = i + 1;
            triangles[i + 2] = i + 2;
        }

        Mesh mesh = new Mesh { name = "FAYA Faceted Arcane Crystal" };
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.normals = normals;
        mesh.RecalculateBounds();
        return mesh;
    }


    private Mesh CreateTwinCometMesh()
    {
        const int longitudeSegments = 12;
        const int latitudeSegments = 8;
        Vector3[] vertices = new Vector3[(longitudeSegments + 1) * (latitudeSegments + 1)];
        int[] triangles = new int[longitudeSegments * latitudeSegments * 6];
        int vertexIndex = 0;
        for (int latitude = 0; latitude <= latitudeSegments; latitude++)
        {
            float v = latitude / (float)latitudeSegments;
            float phi = v * Mathf.PI;
            for (int longitude = 0; longitude <= longitudeSegments; longitude++)
            {
                float u = longitude / (float)longitudeSegments;
                float theta = u * Mathf.PI * 2f;
                float sinPhi = Mathf.Sin(phi);
                vertices[vertexIndex++] = new Vector3(
                    Mathf.Cos(theta) * sinPhi * 0.43f,
                    Mathf.Cos(phi) * 0.43f,
                    Mathf.Sin(theta) * sinPhi * 0.43f);
            }
        }

        int triangleIndex = 0;
        for (int latitude = 0; latitude < latitudeSegments; latitude++)
        {
            for (int longitude = 0; longitude < longitudeSegments; longitude++)
            {
                int current = latitude * (longitudeSegments + 1) + longitude;
                int next = current + longitudeSegments + 1;
                triangles[triangleIndex++] = current;
                triangles[triangleIndex++] = next;
                triangles[triangleIndex++] = current + 1;
                triangles[triangleIndex++] = current + 1;
                triangles[triangleIndex++] = next;
                triangles[triangleIndex++] = next + 1;
            }
        }

        Mesh mesh = new Mesh { name = "FAYA Twin Comet Luminous Orb" };
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private Mesh CreateAstralNovaMesh()
    {
        const int points = 8;
        Vector3[] vertices = new Vector3[points * 2 + 2];
        int frontCenter = points * 2;
        int backCenter = frontCenter + 1;
        const float depth = 0.15f;
        for (int i = 0; i < points; i++)
        {
            float angle = i * Mathf.PI * 2f / points;
            float radius = i % 2 == 0 ? 0.62f : 0.28f;
            float x = Mathf.Cos(angle) * radius;
            float y = Mathf.Sin(angle) * radius;
            vertices[i] = new Vector3(x, y, depth);
            vertices[i + points] = new Vector3(x, y, -depth);
        }
        vertices[frontCenter] = new Vector3(0f, 0f, depth);
        vertices[backCenter] = new Vector3(0f, 0f, -depth);

        int[] triangles = new int[points * 12];
        int index = 0;
        for (int i = 0; i < points; i++)
        {
            int next = (i + 1) % points;
            triangles[index++] = frontCenter;
            triangles[index++] = i;
            triangles[index++] = next;
            triangles[index++] = backCenter;
            triangles[index++] = next + points;
            triangles[index++] = i + points;
            triangles[index++] = i;
            triangles[index++] = i + points;
            triangles[index++] = next;
            triangles[index++] = next;
            triangles[index++] = i + points;
            triangles[index++] = next + points;
        }

        Mesh mesh = new Mesh { name = "FAYA Astral Nova Eight Point Star" };
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private Material CreateArcaneProjectileMaterial()
    {
        Material material = CreateStandardMaterial(
            "FAYA Arcane Projectile Material",
            Color.white,
            Color.white,
            0.12f,
            0.82f);
        if (material == null || !material.HasProperty("_Mode"))
        {
            return material;
        }

        material.SetFloat("_Mode", 3f);
        material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        material.SetInt("_ZWrite", 0);
        material.DisableKeyword("_ALPHATEST_ON");
        material.EnableKeyword("_ALPHABLEND_ON");
        material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        material.renderQueue = 3000;
        return material;
    }

    private Material CreateProjectileTrailMaterial()
    {
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null)
        {
            shader = Shader.Find("Particles/Standard Unlit");
        }
        if (shader == null)
        {
            shader = Shader.Find("Unlit/Color");
        }
        if (shader == null)
        {
            return null;
        }

        Material material = new Material(shader)
        {
            name = "FAYA Arcane Trail Material",
            color = Color.white
        };
        ownedMaterials.Add(material);
        return material;
    }

    private Material CreateCombatFxTextureMaterial(string materialName, string resourcePath)
    {
        Texture2D texture = Resources.Load<Texture2D>(resourcePath);
        if (texture == null)
        {
            Debug.LogWarning("[Fairy Magic] Missing Resources/" + resourcePath + ".png.", this);
            return null;
        }

        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Transparent");
        if (shader == null)
        {
            Debug.LogWarning("[Fairy Magic] No transparent shader is available for " + materialName + ".", this);
            return null;
        }

        Material material = new Material(shader)
        {
            name = materialName,
            mainTexture = texture,
            color = Color.white,
            renderQueue = (int)RenderQueue.Transparent
        };
        if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
        if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
        if (material.HasProperty("_Mode")) material.SetFloat("_Mode", 2f);
        if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
        if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 0f);
        if (material.HasProperty("_SrcBlend")) material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (material.HasProperty("_DstBlend")) material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (material.HasProperty("_Cull")) material.SetFloat("_Cull", 0f);
        material.SetOverrideTag("RenderType", "Transparent");
        material.EnableKeyword("_ALPHABLEND_ON");
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        ownedMaterials.Add(material);
        return material;
    }

    private Material CreateAttackSlashMaterial()
    {
        Texture2D slashTexture = Resources.Load<Texture2D>("Combat/Fairy_Attack_Slash");
        if (slashTexture == null)
        {
            Debug.LogWarning("[Fairy Magic] Missing Resources/Combat/Fairy_Attack_Slash.png.", this);
            return null;
        }

        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Transparent");
        if (shader == null)
        {
            Debug.LogWarning("[Fairy Magic] No transparent shader is available for the strike sprite.", this);
            return null;
        }

        Material material = new Material(shader)
        {
            name = "FAYA - Generated Fairy Strike Sprite",
            mainTexture = slashTexture,
            color = Color.white,
            renderQueue = (int)RenderQueue.Transparent
        };
        if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", slashTexture);
        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", slashTexture);
        if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
        if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
        if (material.HasProperty("_Blend")) material.SetFloat("_Blend", 0f);
        if (material.HasProperty("_Mode")) material.SetFloat("_Mode", 2f);
        if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 0f);
        if (material.HasProperty("_SrcBlend")) material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (material.HasProperty("_DstBlend"))
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (material.HasProperty("_Cull")) material.SetFloat("_Cull", 0f);
        material.SetOverrideTag("RenderType", "Transparent");
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.EnableKeyword("_ALPHABLEND_ON");
        ownedMaterials.Add(material);
        return material;
    }

    private ParticleSystem CreateAttackSlashParticleSystem()
    {
        GameObject particleObject = new GameObject("FAYA Generated Strike Slash");
        particleObject.transform.SetParent(transform, false);
        ParticleSystem particles = particleObject.AddComponent<ParticleSystem>();
        var main = particles.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 0.38f;
        main.startLifetime = 0.3f;
        main.startSpeed = 0f;
        main.startSize = 1f;
        main.startColor = Color.white;
        main.maxParticles = 12;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        var emission = particles.emission;
        emission.enabled = false;
        var shape = particles.shape;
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
                new GradientAlphaKey(0.92f, 0f),
                new GradientAlphaKey(0.88f, 0.16f),
                new GradientAlphaKey(0f, 1f)
            });
        var colorOverLifetime = particles.colorOverLifetime;
        colorOverLifetime.enabled = true;
        colorOverLifetime.color = new ParticleSystem.MinMaxGradient(fade);
        var sizeOverLifetime = particles.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.74f), new Keyframe(0.14f, 1f),
            new Keyframe(0.68f, 0.76f), new Keyframe(1f, 0f)));

        var renderer = particles.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = attackSlashMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        return particles;
    }

    private void EmitAttackSlash(Vector3 position, Vector3 direction, float size)
    {
        if (attackSlashParticles == null || attackSlashMaterial == null)
            return;

        if (!attackSlashParticles.isPlaying)
            attackSlashParticles.Play(false);

        if (mainCamera == null)
            mainCamera = Camera.main;
        float rotation = UnityEngine.Random.Range(-Mathf.PI, Mathf.PI);
        if (mainCamera != null && IsUsableDirection(direction))
        {
            Vector3 normalized = direction.normalized;
            float screenX = Vector3.Dot(normalized, mainCamera.transform.right);
            float screenY = Vector3.Dot(normalized, mainCamera.transform.up);
            if (screenX * screenX + screenY * screenY > 0.001f)
                rotation = Mathf.Atan2(screenY, screenX) - Mathf.PI * 0.25f;
        }

        ParticleSystem.EmitParams emit = new ParticleSystem.EmitParams
        {
            position = position,
            velocity = Vector3.zero,
            startSize = Mathf.Clamp(size, 0.65f, 1.45f),
            startLifetime = 0.31f,
            startColor = Color.white,
            rotation = rotation
        };
        attackSlashParticles.Emit(emit, 1);
    }

    private ParticleSystem CreateComboMuzzleParticleSystem()
    {
        if (comboMuzzleMaterial == null)
        {
            return null;
        }

        GameObject particleObject = new GameObject("FAYA Prismatic Combo Muzzle");
        particleObject.transform.SetParent(transform, false);
        ParticleSystem particles = particleObject.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = particles.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 0.48f;
        main.startLifetime = 0.38f;
        main.startSpeed = 0f;
        main.startSize = 1f;
        main.startColor = Color.white;
        main.maxParticles = 32;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = particles.shape;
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
                new GradientAlphaKey(0.92f, 0f),
                new GradientAlphaKey(0.82f, 0.18f),
                new GradientAlphaKey(0f, 1f)
            });
        ParticleSystem.ColorOverLifetimeModule colorOverLifetime = particles.colorOverLifetime;
        colorOverLifetime.enabled = true;
        colorOverLifetime.color = new ParticleSystem.MinMaxGradient(fade);

        ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = particles.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.72f), new Keyframe(0.24f, 1.10f),
            new Keyframe(0.68f, 1.02f), new Keyframe(1f, 0f)));

        ParticleSystemRenderer renderer = particles.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = comboMuzzleMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        return particles;
    }

    private void EmitComboMuzzle(Vector3 position, int stage)
    {
        if (comboMuzzleParticles == null || comboMuzzleMaterial == null)
        {
            return;
        }
        if (!comboMuzzleParticles.isPlaying)
        {
            comboMuzzleParticles.Play(false);
        }

        float strength = Mathf.InverseLerp(1f, 5f, Mathf.Clamp(stage, 1, 5));
        float size = Mathf.Lerp(0.92f, 1.72f, strength);
        float lifetime = Mathf.Lerp(0.28f, 0.42f, strength);
        ParticleSystem.EmitParams mainRing = new ParticleSystem.EmitParams
        {
            position = position,
            velocity = Vector3.zero,
            startSize = size,
            startLifetime = lifetime,
            startColor = Color.white,
            rotation = UnityEngine.Random.Range(-Mathf.PI, Mathf.PI)
        };
        comboMuzzleParticles.Emit(mainRing, 1);

        ParticleSystem.EmitParams echoRing = new ParticleSystem.EmitParams
        {
            position = position,
            velocity = Vector3.zero,
            startSize = size * 0.58f,
            startLifetime = lifetime * 0.74f,
            startColor = new Color(0.76f, 0.92f, 1f, 0.72f),
            rotation = UnityEngine.Random.Range(-Mathf.PI, Mathf.PI)
        };
        comboMuzzleParticles.Emit(echoRing, 1);
    }

    private ParticleSystem CreateProjectileParticleSystem()
    {
        GameObject particleObject = new GameObject("FAYA Projectile Sparks");
        particleObject.transform.SetParent(transform, false);
        ParticleSystem particles = particleObject.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = particles.main;
        // Prevent the new system from starting before its settings are initialized.
        main.playOnAwake = false;
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        main.loop = false;
        main.duration = 0.8f;
        main.startLifetime = 0.36f;
        main.startSpeed = 0f;
        main.startSize = 0.07f;
        main.maxParticles = 160;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.playOnAwake = false;
        ParticleSystem.EmissionModule emission = particles.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = particles.shape;
        shape.enabled = false;
        ParticleSystemRenderer renderer = particles.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = projectileTrailMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        return particles;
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
        if (effect.Visual != null)
        {
            ReturnProjectileVisual(effect.Visual);
        }
        impulseEffects.RemoveAt(index);
    }

    private void ClearImpulseEffects()
    {
        for (int i = impulseEffects.Count - 1; i >= 0; i--)
        {
            ReleaseImpulseEffect(impulseEffects[i], i);
        }
    }

    private void OnDisable()
    {
        isMouseAttackHeld = false;
        mouseAttackChargeCancelled = false;
        CancelChargedAttack();
        CancelPendingTwinComet();
        ResetComboState();
        ClearPearlSlashEffect();
        ClearImpulseEffects();
        if (projectileParticles != null)
        {
            projectileParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        if (attackSlashParticles != null)
            attackSlashParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (comboMuzzleParticles != null)
            comboMuzzleParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (abilityAudioSource != null)
        {
            abilityAudioSource.Stop();
        }
    }

    private void OnDestroy()
    {
        ClearPearlSlashEffect();
        ClearImpulseEffects();
        for (int i = 0; i < projectileVisualObjects.Count; i++)
        {
            if (projectileVisualObjects[i] != null)
            {
                Destroy(projectileVisualObjects[i]);
            }
        }
        projectileVisualObjects.Clear();
        projectileVisualPool.Clear();
        if (projectileParticles != null)
        {
            Destroy(projectileParticles.gameObject);
        }
        if (attackSlashParticles != null)
            Destroy(attackSlashParticles.gameObject);
        if (comboMuzzleParticles != null)
            Destroy(comboMuzzleParticles.gameObject);

        for (int i = 0; i < ownedMaterials.Count; i++)
        {
            if (ownedMaterials[i] != null)
            {
                Destroy(ownedMaterials[i]);
            }
        }

        if (crescentArcMesh != null) Destroy(crescentArcMesh);
        if (prismLanceMesh != null) Destroy(prismLanceMesh);
        if (heartMesh != null)
        {
            Destroy(heartMesh);
        }
        if (projectileMesh != null)
        {
            Destroy(projectileMesh);
        }
        if (twinCometMesh != null)
        {
            Destroy(twinCometMesh);
        }
        if (astralNovaMesh != null)
        {
            Destroy(astralNovaMesh);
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
