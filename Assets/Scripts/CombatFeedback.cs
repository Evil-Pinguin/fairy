using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Runtime hit flashes, magic impact particles, camera shake, and the enemy's death dissolve.
/// </summary>
public sealed class CombatFeedback : MonoBehaviour
{
    private const float HitFlashDuration = 0.24f;
    // The shield sheet contains four progressively thinner wear rows; it stays static in time.
    private const int ShieldRingDamageTierCount = 4;
    private const int ShieldGlassShardAtlasTiles = 4;
    private const float DodgePrismFadeInDuration = 0.14f;
    private const float DodgePrismHoldDuration = 0.18f;
    private const float DodgePrismFadeOutDuration = 0.14f;
    private const float DodgePrismPeakAlpha = 0.78f;
    private const float DeathSlowMotionScale = 0.22f;
    private const float DeathSlowMotionDuration = 1.05f;
    private static readonly Color[] ChargeParticlePalette =
    {
        new Color(0.34f, 0.88f, 1f, 1f),
        new Color(0.66f, 0.66f, 1f, 1f),
        new Color(0.88f, 0.78f, 1f, 1f)
    };
    private static readonly Color[] PerfectDodgeParticlePalette =
    {
        new Color(0.72f, 0.30f, 1f, 1f),
        new Color(0.90f, 0.72f, 1f, 1f),
        new Color(0.48f, 0.70f, 1f, 1f)
    };
    private static readonly Color[] CounterParticlePalette =
    {
        new Color(0.80f, 0.24f, 1f, 1f),
        new Color(1f, 0.52f, 0.92f, 1f),
        new Color(0.56f, 0.72f, 1f, 1f)
    };
    private static readonly Color[] ShieldGlassShardPalette =
    {
        Color.white,
        new Color(0.82f, 0.94f, 1f, 1f),
        new Color(1f, 0.88f, 0.97f, 1f),
        new Color(1f, 0.96f, 0.82f, 1f)
    };

    private sealed class RendererTintState
    {
        public Renderer Renderer;
        public Material[] Materials;
        public int[] ColorProperties;
        public bool[] HasEmission;
        public Color[] BaseColors;
        public Color[] BaseEmissionColors;
    }

    private sealed class DodgePrismFlash
    {
        public GameObject Visual;
        public Material Material;
        public Vector3 BaseScale;
        public float StartedAt;
    }

    private readonly List<RendererTintState> rendererStates = new List<RendererTintState>();
    private readonly List<DodgePrismFlash> dodgePrismFlashes = new List<DodgePrismFlash>();
    private readonly List<Renderer> bodyRenderers = new List<Renderer>();
    private readonly List<LineRenderer> shieldCrackLines = new List<LineRenderer>();
    private MaterialPropertyBlock propertyBlock;

    private CombatHealth health;
    private GameObject shieldObject;
    private Renderer shieldRenderer;
    private Material shieldMaterial;
    private GameObject shieldRingObject;
    private Mesh shieldRingMesh;
    private Vector2[] shieldRingBaseUvs;
    private Vector2[] shieldRingUvs;
    private Material shieldRingMaterial;
    private Texture2D shieldRingAtlas;
    private GameObject shieldShatterParticleObject;
    private ParticleSystem shieldShatterParticles;
    private Material shieldShatterMaterial;
    private Texture2D dodgePrismTexture;
    private int shieldRingCurrentDamageTier = -1;
    private Vector3 shieldVisualCenter;
    private float shieldVisualRadius;
    private Material shieldCrackMaterial;
    private float shieldVisualIntegrity;
    private float shieldVisualCapacity;
    private float shieldBreakEndsAt;
    private int shieldCrackCount;
    private ThirdPersonCamera cameraRig;
    private ParticleSystem impactParticles;
    private ParticleSystemRenderer impactParticleRenderer;
    private GameObject particleObject;
    private Material particleMaterial;
    private bool dissolveOnDeath;
    private bool deathStarted;
    private bool renderersHidden;
    private CombatTimeEffects.Handle deathTimeEffectHandle;
    private float hitFlashEndsAt;
    private float perfectDodgeFlashEndsAt;
    private float warningGlow;
    private Color warningGlowColor = new Color(1f, 0.035f, 0.10f, 1f);

    private void Awake()
    {
        propertyBlock = new MaterialPropertyBlock();
        health = GetComponent<CombatHealth>();
        CacheRenderers();
        CreateParticleEmitter();
        CreateShieldShatterEmitter();
    }

    private void OnEnable()
    {
        BindHealth();
    }

    private void Start()
    {
        // Some characters build their renderers during Awake, so refresh after every Awake has run.
        CacheRenderers();
        if (cameraRig == null)
        {
            cameraRig = FindObjectOfType<ThirdPersonCamera>();
        }
    }

    private void Update()
    {
        if (cameraRig == null)
        {
            cameraRig = FindObjectOfType<ThirdPersonCamera>();
        }

        float hitStrength = Mathf.Clamp01((hitFlashEndsAt - Time.unscaledTime) / HitFlashDuration);
        float dodgeFlashStrength = Mathf.Clamp01((perfectDodgeFlashEndsAt - Time.unscaledTime) / 0.32f);
        float pulse = 0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 15f);
        float warningStrength = deathStarted ? 0f : warningGlow * pulse;
        if (dodgeFlashStrength >= hitStrength && dodgeFlashStrength >= warningStrength)
        {
            ApplyTint(dodgeFlashStrength, new Color(0.74f, 0.34f, 1f, 1f));
        }
        else if (hitStrength >= warningStrength)
        {
            ApplyTint(hitStrength, new Color(1f, 0.78f, 0.92f, 1f));
        }
        else
        {
            ApplyTint(warningStrength, warningGlowColor);
        }

        UpdateDodgePrismFlashes();
        UpdateShieldVisual();
    }

    public void ConfigureDeathEffect(bool shouldDissolve)
    {
        dissolveOnDeath = shouldDissolve;
    }

    public void RefreshRendererCache()
    {
        CacheRenderers();
    }

    public void SetWarningGlow(float strength, Color color)
    {
        warningGlow = deathStarted ? 0f : Mathf.Clamp01(strength);
        warningGlowColor = color;
    }

    public void PlayMagicBurst(int particleCount, bool stronger, float shakeMagnitude = 0f, float shakeDuration = 0f)
    {
        EmitImpactBurst(particleCount, stronger);
        EnsureCameraRig();
        if (cameraRig != null && shakeMagnitude > 0f && shakeDuration > 0f)
        {
            cameraRig.AddCameraShake(shakeMagnitude, shakeDuration);
        }
    }

    public void PlayPerfectDodge(float shakeMagnitude, float shakeDuration)
    {
        perfectDodgeFlashEndsAt = Time.unscaledTime + 0.32f;
        EmitImpactBurst(22, true, PerfectDodgeParticlePalette);
        EnsureCameraRig();
        if (cameraRig != null && shakeMagnitude > 0f && shakeDuration > 0f)
        {
            cameraRig.AddCameraShake(shakeMagnitude, shakeDuration);
        }
    }

    public void PlayDodgePrism(Vector3 dodgeDirection)
    {
        if (!isActiveAndEnabled)
        {
            return;
        }

        if (dodgePrismTexture == null)
        {
            dodgePrismTexture = Resources.Load<Texture2D>("Combat/Dodge_Prism_Flash");
        }
        if (dodgePrismTexture == null)
        {
            Debug.LogWarning("[Combat Feedback] Missing Resources/Combat/Dodge_Prism_Flash.png; skipping the dodge prism effect.", this);
            return;
        }

        Shader prismShader = Shader.Find("Sprites/Default");
        if (prismShader == null)
        {
            prismShader = Shader.Find("Particles/Standard Unlit");
        }
        if (prismShader == null)
        {
            prismShader = Shader.Find("Unlit/Transparent");
        }
        if (prismShader == null)
        {
            Debug.LogWarning("[Combat Feedback] No transparent shader is available for the dodge prism effect.", this);
            return;
        }

        Vector3 direction = Vector3.ProjectOnPlane(dodgeDirection, Vector3.up);
        if (direction.sqrMagnitude < 0.001f)
        {
            direction = transform.forward;
        }
        direction.Normalize();

        Bounds bodyBounds = GetBodyBounds();
        Camera viewCamera = Camera.main;
        Vector3 effectPosition = bodyBounds.center - direction * 0.42f;
        Quaternion effectRotation = Quaternion.LookRotation(-transform.forward, Vector3.up);
        if (viewCamera != null)
        {
            Vector3 cameraForward = viewCamera.transform.forward;
            float depthBehindCharacter = Vector3.Dot(effectPosition - bodyBounds.center, cameraForward);
            if (depthBehindCharacter < 0.36f)
            {
                effectPosition += cameraForward * (0.36f - depthBehindCharacter);
            }
            effectRotation = Quaternion.LookRotation(-cameraForward, viewCamera.transform.up);
        }

        GameObject effectObject = GameObject.CreatePrimitive(PrimitiveType.Quad);
        effectObject.name = "Q Dodge - Prism Afterimage";
        effectObject.layer = gameObject.layer;
        effectObject.transform.position = effectPosition;
        effectObject.transform.rotation = effectRotation;

        Collider effectCollider = effectObject.GetComponent<Collider>();
        if (effectCollider != null)
        {
            effectCollider.enabled = false;
        }

        float effectHeight = Mathf.Max(1.8f, bodyBounds.size.y * 1.14f);
        float aspect = dodgePrismTexture.width / (float)Mathf.Max(1, dodgePrismTexture.height);
        Vector3 baseScale = new Vector3(effectHeight * aspect, effectHeight, 1f);
        effectObject.transform.localScale = baseScale * 0.97f;

        MeshRenderer effectRenderer = effectObject.GetComponent<MeshRenderer>();
        if (effectRenderer == null)
        {
            Destroy(effectObject);
            return;
        }

        Material effectMaterial = new Material(prismShader)
        {
            name = "Q Dodge - Prism Afterimage Material",
            mainTexture = dodgePrismTexture,
            color = new Color(1f, 1f, 1f, 0f),
            renderQueue = (int)RenderQueue.Transparent
        };
        if (effectMaterial.HasProperty("_MainTex"))
        {
            effectMaterial.SetTexture("_MainTex", dodgePrismTexture);
        }
        if (effectMaterial.HasProperty("_BaseMap"))
        {
            effectMaterial.SetTexture("_BaseMap", dodgePrismTexture);
        }
        if (effectMaterial.HasProperty("_BaseColor"))
        {
            effectMaterial.SetColor("_BaseColor", new Color(1f, 1f, 1f, 0f));
        }
        if (effectMaterial.HasProperty("_Surface"))
        {
            effectMaterial.SetFloat("_Surface", 1f);
        }
        if (effectMaterial.HasProperty("_ZWrite"))
        {
            effectMaterial.SetFloat("_ZWrite", 0f);
        }
        if (effectMaterial.HasProperty("_Cull"))
        {
            effectMaterial.SetFloat("_Cull", 0f);
        }
        effectMaterial.SetOverrideTag("RenderType", "Transparent");
        if (effectMaterial.HasProperty("_Mode"))
        {
            ConfigureTransparentMaterial(effectMaterial);
        }
        effectMaterial.renderQueue = (int)RenderQueue.Transparent;
        effectRenderer.sharedMaterial = effectMaterial;
        effectRenderer.shadowCastingMode = ShadowCastingMode.Off;
        effectRenderer.receiveShadows = false;

        dodgePrismFlashes.Add(new DodgePrismFlash
        {
            Visual = effectObject,
            Material = effectMaterial,
            BaseScale = baseScale,
            StartedAt = Time.unscaledTime
        });
    }

    public void PlayChargeStage(int stage)
    {
        int safeStage = Mathf.Clamp(stage, 1, 3);
        EmitImpactBurst(2 + safeStage * 3, true, ChargeParticlePalette);
        EnsureCameraRig();
        if (cameraRig != null && safeStage >= 2)
        {
            cameraRig.AddCameraShake(0.012f * safeStage, 0.08f + safeStage * 0.015f);
        }
    }

    public void PlayChargedAttackImpact(int stage)
    {
        int safeStage = Mathf.Clamp(stage, 1, 3);
        EmitImpactBurst(12 + safeStage * 6, true, ChargeParticlePalette);
        EnsureCameraRig();
        if (cameraRig != null)
        {
            cameraRig.AddCameraShake(0.07f + safeStage * 0.025f, 0.13f + safeStage * 0.025f);
        }
    }

    public void PlayFullCharge()
    {
        EmitImpactBurst(18, true, ChargeParticlePalette);
        EnsureCameraRig();
        if (cameraRig != null)
        {
            cameraRig.AddCameraShake(0.045f, 0.12f);
        }
    }

    public void PlayPerfectCounterImpact()
    {
        EmitImpactBurst(28, true, CounterParticlePalette);
        EnsureCameraRig();
        if (cameraRig != null)
        {
            cameraRig.AddCameraShake(0.15f, 0.20f);
        }
    }

    private void EnsureCameraRig()
    {
        if (cameraRig == null)
        {
            cameraRig = FindObjectOfType<ThirdPersonCamera>();
        }
    }

    private void BindHealth()
    {
        CombatHealth currentHealth = GetComponent<CombatHealth>();
        if (health != currentHealth)
        {
            if (health != null)
            {
                health.Damaged -= HandleDamaged;
                health.Shielded -= HandleShielded;
                health.ShieldChanged -= HandleShieldChanged;
                health.Depleted -= HandleDepleted;
            }

            health = currentHealth;
        }

        if (health != null)
        {
            health.Damaged -= HandleDamaged;
            health.Damaged += HandleDamaged;
            health.Shielded -= HandleShielded;
            health.Shielded += HandleShielded;
            health.ShieldChanged -= HandleShieldChanged;
            health.ShieldChanged += HandleShieldChanged;
            health.Depleted -= HandleDepleted;
            health.Depleted += HandleDepleted;
        }
    }

    private void CacheRenderers()
    {
        rendererStates.Clear();
        bodyRenderers.Clear();
        Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer targetRenderer = renderers[i];
            if (targetRenderer == null || targetRenderer is ParticleSystemRenderer || targetRenderer.gameObject == particleObject)
            {
                continue;
            }
            bodyRenderers.Add(targetRenderer);

            Material[] materials = targetRenderer.sharedMaterials;
            if (materials == null || materials.Length == 0)
            {
                continue;
            }

            RendererTintState state = new RendererTintState
            {
                Renderer = targetRenderer,
                Materials = materials,
                ColorProperties = new int[materials.Length],
                HasEmission = new bool[materials.Length],
                BaseColors = new Color[materials.Length],
                BaseEmissionColors = new Color[materials.Length]
            };

            bool hasUsableProperty = false;
            for (int materialIndex = 0; materialIndex < materials.Length; materialIndex++)
            {
                Material material = materials[materialIndex];
                if (material == null)
                {
                    continue;
                }

                if (material.HasProperty("_BaseColor"))
                {
                    state.ColorProperties[materialIndex] = Shader.PropertyToID("_BaseColor");
                    state.BaseColors[materialIndex] = material.GetColor("_BaseColor");
                    hasUsableProperty = true;
                }
                else if (material.HasProperty("_Color"))
                {
                    state.ColorProperties[materialIndex] = Shader.PropertyToID("_Color");
                    state.BaseColors[materialIndex] = material.GetColor("_Color");
                    hasUsableProperty = true;
                }

                if (material.HasProperty("_EmissionColor"))
                {
                    state.HasEmission[materialIndex] = true;
                    state.BaseEmissionColors[materialIndex] = material.GetColor("_EmissionColor");
                    hasUsableProperty = true;
                }
            }

            if (hasUsableProperty)
            {
                rendererStates.Add(state);
            }
        }
    }

    private void ApplyTint(float strength, Color tint)
    {
        if (propertyBlock == null)
        {
            propertyBlock = new MaterialPropertyBlock();
        }
        if (renderersHidden)
        {
            return;
        }

        for (int rendererIndex = 0; rendererIndex < rendererStates.Count; rendererIndex++)
        {
            RendererTintState state = rendererStates[rendererIndex];
            if (state.Renderer == null)
            {
                continue;
            }

            for (int materialIndex = 0; materialIndex < state.Materials.Length; materialIndex++)
            {
                if (state.ColorProperties[materialIndex] == 0 && !state.HasEmission[materialIndex])
                {
                    continue;
                }

                propertyBlock.Clear();
                state.Renderer.GetPropertyBlock(propertyBlock, materialIndex);
                if (state.ColorProperties[materialIndex] != 0)
                {
                    Color color = Color.Lerp(state.BaseColors[materialIndex], tint, strength * 0.92f);
                    propertyBlock.SetColor(state.ColorProperties[materialIndex], color);
                }

                if (state.HasEmission[materialIndex])
                {
                    Color emission = state.BaseEmissionColors[materialIndex] + tint * (strength * 1.8f);
                    propertyBlock.SetColor("_EmissionColor", emission);
                }

                state.Renderer.SetPropertyBlock(propertyBlock, materialIndex);
            }
        }
    }

    private void HandleDamaged(CombatHealth damagedHealth, float amount)
    {
        if (deathStarted)
        {
            return;
        }

        hitFlashEndsAt = Time.unscaledTime + HitFlashDuration;
        Player playerActor = GetComponent<Player>();
        if (playerActor != null)
        {
            playerActor.ReactToDamage(amount);
        }
        EnemyAgent enemyActor = GetComponent<EnemyAgent>();
        if (enemyActor != null)
        {
            enemyActor.ReactToDamage(amount);
        }

        EmitImpactBurst(14, false);
        if (cameraRig != null)
        {
            cameraRig.AddCameraShake(0.14f, 0.18f);
        }
    }

    private void HandleShielded(CombatHealth shieldedHealth, float amount, float remainingIntegrity)
    {
        if (deathStarted)
        {
            return;
        }

        bool shieldBroke = remainingIntegrity <= 0.001f;
        shieldVisualIntegrity = remainingIntegrity;
        shieldVisualCapacity = shieldedHealth != null ? shieldedHealth.ShieldCapacity : 0f;
        shieldBreakEndsAt = Time.unscaledTime + 0.72f;
        if (shieldVisualCapacity > 0f)
        {
            float damageFraction = 1f - Mathf.Clamp01(remainingIntegrity / shieldVisualCapacity);
            shieldCrackCount = Mathf.Max(shieldCrackCount,
                Mathf.Clamp(Mathf.CeilToInt(damageFraction * 8f), 1, 8));
        }
        EnsureShieldVisual();
        UpdateShieldCrackLines();
        if (shieldBroke)
        {
            EmitShieldGlassShatterBurst();
        }
        else
        {
            EmitImpactBurst(10, false);
        }
        if (cameraRig == null)
        {
            cameraRig = FindObjectOfType<ThirdPersonCamera>();
        }
        if (cameraRig != null)
        {
            cameraRig.AddCameraShake(shieldBroke ? 0.16f : 0.08f, shieldBroke ? 0.24f : 0.11f);
        }
    }

    private void HandleShieldChanged(CombatHealth changedHealth, float integrity, float capacity)
    {
        shieldVisualIntegrity = integrity;
        shieldVisualCapacity = capacity;
        if (capacity > 0f && integrity >= capacity - 0.001f)
        {
            shieldCrackCount = 0;
            shieldBreakEndsAt = 0f;
            UpdateShieldCrackLines();
        }
        else if (capacity <= 0f)
        {
            shieldBreakEndsAt = 0f;
            shieldCrackCount = 0;
            UpdateShieldCrackLines();
        }

        UpdateShieldVisual();
    }

    private void EnsureShieldVisual()
    {
        if (shieldObject != null)
        {
            return;
        }

        CharacterController characterController = GetComponent<CharacterController>();
        CapsuleCollider capsule = GetComponent<CapsuleCollider>();
        float height = characterController != null
            ? characterController.height
            : (capsule != null ? capsule.height : 1.8f);
        float radius = characterController != null
            ? characterController.radius
            : (capsule != null ? capsule.radius : 0.42f);
        Vector3 center = characterController != null
            ? characterController.center
            : (capsule != null ? capsule.center : Vector3.up * height * 0.5f);
        shieldVisualCenter = center;
        shieldVisualRadius = radius;

        shieldObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        shieldObject.name = "Arcane Shield Barrier";
        shieldObject.transform.SetParent(transform, false);
        shieldObject.transform.localPosition = center;
        float diameter = Mathf.Max(1.25f, radius * 3.8f);
        shieldObject.transform.localScale = new Vector3(diameter, height * 1.12f, diameter);

        Collider shieldCollider = shieldObject.GetComponent<Collider>();
        if (shieldCollider != null)
        {
            shieldCollider.enabled = false;
        }

        shieldRenderer = shieldObject.GetComponent<Renderer>();
        Shader shieldShader = Shader.Find("Standard");
        if (shieldShader == null)
        {
            shieldShader = Shader.Find("Legacy Shaders/Transparent/Diffuse");
        }
        if (shieldRenderer != null && shieldShader != null)
        {
            shieldMaterial = new Material(shieldShader)
            {
                name = "Arcane Shield Bubble Material",
                color = new Color(0.24f, 0.88f, 1f, 0.15f)
            };
            ConfigureTransparentMaterial(shieldMaterial);
            if (shieldMaterial.HasProperty("_EmissionColor"))
            {
                shieldMaterial.EnableKeyword("_EMISSION");
                shieldMaterial.SetColor("_EmissionColor", new Color(0.08f, 0.66f, 1f, 1f));
            }
            shieldRenderer.sharedMaterial = shieldMaterial;
        }
        else if (shieldRenderer != null)
        {
            shieldRenderer.enabled = false;
        }

        CreateShieldRingVisual(center, diameter, height);

        Shader crackShader = Shader.Find("Sprites/Default");
        if (crackShader != null)
        {
            shieldCrackMaterial = new Material(crackShader)
            {
                name = "Arcane Shield Crack Material",
                color = new Color(0.82f, 1f, 1f, 0.98f)
            };
        }

        for (int i = 0; i < 8; i++)
        {
            GameObject crackObject = new GameObject("Shield Crack " + (i + 1));
            crackObject.transform.SetParent(shieldObject.transform, false);
            LineRenderer crack = crackObject.AddComponent<LineRenderer>();
            crack.useWorldSpace = false;
            crack.positionCount = 5;
            crack.startWidth = 0.018f;
            crack.endWidth = 0.008f;
            crack.numCapVertices = 2;
            crack.numCornerVertices = 2;
            crack.shadowCastingMode = ShadowCastingMode.Off;
            crack.receiveShadows = false;
            if (shieldCrackMaterial != null)
            {
                crack.sharedMaterial = shieldCrackMaterial;
            }
            crack.startColor = new Color(0.88f, 1f, 1f, 1f);
            crack.endColor = new Color(0.35f, 0.85f, 1f, 0.75f);
            crack.enabled = false;
            shieldCrackLines.Add(crack);
        }

        BuildShieldCrackPatterns();
        shieldObject.SetActive(false);
    }

    private void CreateShieldRingVisual(Vector3 center, float diameter, float height)
    {
        shieldRingAtlas = Resources.Load<Texture2D>("Combat/Shield_Light_Ring_Sheet");
        if (shieldRingAtlas == null)
        {
            Debug.LogWarning("[Combat Feedback] Missing Resources/Combat/Shield_Light_Ring_Sheet.png; using the fallback shield bubble.", this);
            return;
        }

        Shader ringShader = Shader.Find("Sprites/Default");
        if (ringShader == null)
        {
            ringShader = Shader.Find("Particles/Standard Unlit");
        }
        if (ringShader == null)
        {
            ringShader = Shader.Find("Unlit/Transparent");
        }
        if (ringShader == null)
        {
            Debug.LogWarning("[Combat Feedback] No transparent shader is available for the shield ring; using the fallback shield bubble.", this);
            return;
        }

        shieldRingObject = GameObject.CreatePrimitive(PrimitiveType.Quad);
        shieldRingObject.name = "Arcane Shield - Animated Light Ring";
        shieldRingObject.transform.SetParent(transform, false);
        shieldRingObject.transform.localPosition = center;
        float ringDiameter = Mathf.Max(diameter * 1.12f, height * 1.16f);
        shieldRingObject.transform.localScale = new Vector3(ringDiameter, ringDiameter, 1f);

        Collider ringCollider = shieldRingObject.GetComponent<Collider>();
        if (ringCollider != null)
        {
            ringCollider.enabled = false;
        }

        MeshFilter ringMeshFilter = shieldRingObject.GetComponent<MeshFilter>();
        if (ringMeshFilter != null)
        {
            shieldRingMesh = ringMeshFilter.mesh;
            shieldRingBaseUvs = shieldRingMesh.uv;
            shieldRingUvs = new Vector2[shieldRingBaseUvs.Length];
        }

        MeshRenderer ringRenderer = shieldRingObject.GetComponent<MeshRenderer>();
        if (ringRenderer != null)
        {
            ringRenderer.shadowCastingMode = ShadowCastingMode.Off;
            ringRenderer.receiveShadows = false;
            ringRenderer.sortingOrder = 1;

            shieldRingMaterial = new Material(ringShader)
            {
                name = "Arcane Shield - Animated Light Ring Material",
                mainTexture = shieldRingAtlas,
                color = Color.white,
                renderQueue = (int)RenderQueue.Transparent
            };
            if (shieldRingMaterial.HasProperty("_MainTex"))
            {
                shieldRingMaterial.SetTexture("_MainTex", shieldRingAtlas);
            }
            if (shieldRingMaterial.HasProperty("_BaseMap"))
            {
                shieldRingMaterial.SetTexture("_BaseMap", shieldRingAtlas);
            }
            if (shieldRingMaterial.HasProperty("_BaseColor"))
            {
                shieldRingMaterial.SetColor("_BaseColor", Color.white);
            }
            if (shieldRingMaterial.HasProperty("_Surface"))
            {
                shieldRingMaterial.SetFloat("_Surface", 1f);
            }
            if (shieldRingMaterial.HasProperty("_ZWrite"))
            {
                shieldRingMaterial.SetFloat("_ZWrite", 0f);
            }
            if (shieldRingMaterial.HasProperty("_Cull"))
            {
                shieldRingMaterial.SetFloat("_Cull", 0f);
            }
            shieldRingMaterial.SetOverrideTag("RenderType", "Transparent");
            if (shieldRingMaterial.HasProperty("_Mode"))
            {
                ConfigureTransparentMaterial(shieldRingMaterial);
            }
            shieldRingMaterial.renderQueue = (int)RenderQueue.Transparent;
            ringRenderer.sharedMaterial = shieldRingMaterial;
        }
        else
        {
            shieldRingObject.SetActive(false);
        }

        shieldRingObject.SetActive(false);
    }

    private void UpdateShieldRingWearTier(int damageTier)
    {
        if (shieldRingMesh == null || shieldRingBaseUvs == null || shieldRingUvs == null
            || shieldRingBaseUvs.Length != shieldRingUvs.Length)
        {
            return;
        }

        damageTier = Mathf.Clamp(damageTier, 0, ShieldRingDamageTierCount - 1);
        if (damageTier == shieldRingCurrentDamageTier)
        {
            return;
        }

        float tierHeight = 1f / ShieldRingDamageTierCount;
        int atlasRowFromBottom = ShieldRingDamageTierCount - 1 - damageTier;
        for (int i = 0; i < shieldRingBaseUvs.Length; i++)
        {
            Vector2 baseUv = shieldRingBaseUvs[i];
            shieldRingUvs[i] = new Vector2(
                baseUv.x,
                (atlasRowFromBottom + baseUv.y) * tierHeight);
        }

        shieldRingMesh.uv = shieldRingUvs;
        shieldRingCurrentDamageTier = damageTier;
    }

    private void PositionShieldRing(Vector3 localCenter, float radius)
    {
        if (shieldRingObject == null)
        {
            return;
        }

        Vector3 centerWorld = transform.TransformPoint(localCenter);
        Camera viewCamera = Camera.main;
        Vector3 towardCamera = viewCamera != null
            ? viewCamera.transform.position - centerWorld
            : transform.forward;
        if (towardCamera.sqrMagnitude < 0.001f)
        {
            towardCamera = transform.forward;
        }
        towardCamera.Normalize();

        Vector3 up = viewCamera != null ? viewCamera.transform.up : Vector3.up;
        if (Vector3.Cross(towardCamera, up).sqrMagnitude < 0.001f)
        {
            up = Vector3.right;
        }
        shieldRingObject.transform.position = centerWorld + towardCamera * Mathf.Clamp(radius * 0.62f, 0.08f, 0.34f);
        shieldRingObject.transform.rotation = Quaternion.LookRotation(towardCamera, up);
    }

    private void BuildShieldCrackPatterns()
    {
        if (shieldObject == null || shieldCrackLines.Count == 0)
        {
            return;
        }

        Camera viewCamera = Camera.main;
        Vector3 facing = viewCamera != null
            ? shieldObject.transform.InverseTransformDirection(viewCamera.transform.position - transform.position)
            : Vector3.forward;
        if (facing.sqrMagnitude < 0.001f)
        {
            facing = Vector3.forward;
        }
        facing.Normalize();

        Vector3 tangent = Vector3.Cross(facing, Vector3.up);
        if (tangent.sqrMagnitude < 0.001f)
        {
            tangent = Vector3.Cross(facing, Vector3.right);
        }
        tangent.Normalize();
        Vector3 bitangent = Vector3.Cross(facing, tangent).normalized;

        for (int i = 0; i < shieldCrackLines.Count; i++)
        {
            float angle = (i / (float)shieldCrackLines.Count) * Mathf.PI * 2f;
            Vector3 radial = tangent * Mathf.Cos(angle) + bitangent * Mathf.Sin(angle);
            LineRenderer crack = shieldCrackLines[i];
            for (int point = 0; point < crack.positionCount; point++)
            {
                float progress = point / (float)(crack.positionCount - 1);
                float jag = (point % 2 == 0 ? -1f : 1f) * 0.025f;
                Vector3 surfaceDirection = facing * (0.98f - progress * 0.13f)
                    + radial * (0.10f + progress * 0.50f)
                    + tangent * jag;
                crack.SetPosition(point, surfaceDirection.normalized * 0.505f);
            }
        }
    }

    private void UpdateShieldCrackLines()
    {
        float integrityRatio = shieldVisualCapacity > 0f
            ? Mathf.Clamp01(shieldVisualIntegrity / shieldVisualCapacity)
            : 0f;
        float widthScale = Mathf.Lerp(0.45f, 1f, integrityRatio);
        for (int i = 0; i < shieldCrackLines.Count; i++)
        {
            LineRenderer crack = shieldCrackLines[i];
            if (crack != null)
            {
                crack.startWidth = 0.018f * widthScale;
                crack.endWidth = 0.008f * widthScale;
                crack.enabled = shieldObject != null && shieldObject.activeSelf && i < shieldCrackCount;
            }
        }
    }

    private void UpdateDodgePrismFlashes()
    {
        if (dodgePrismFlashes.Count == 0)
        {
            return;
        }

        Camera viewCamera = Camera.main;
        float duration = DodgePrismFadeInDuration + DodgePrismHoldDuration + DodgePrismFadeOutDuration;
        for (int i = dodgePrismFlashes.Count - 1; i >= 0; i--)
        {
            DodgePrismFlash flash = dodgePrismFlashes[i];
            if (flash.Visual == null || flash.Material == null)
            {
                DestroyDodgePrismFlash(flash);
                dodgePrismFlashes.RemoveAt(i);
                continue;
            }

            float elapsed = Time.unscaledTime - flash.StartedAt;
            if (elapsed >= duration)
            {
                DestroyDodgePrismFlash(flash);
                dodgePrismFlashes.RemoveAt(i);
                continue;
            }

            float fadeInProgress = Mathf.Clamp01(elapsed / DodgePrismFadeInDuration);
            float fadeIn = Mathf.SmoothStep(0f, 1f, fadeInProgress);
            float fadeOutProgress = Mathf.Clamp01(
                (elapsed - DodgePrismFadeInDuration - DodgePrismHoldDuration) / DodgePrismFadeOutDuration);
            float fadeOut = 1f - Mathf.SmoothStep(0f, 1f, fadeOutProgress);
            float opacity = Mathf.Min(fadeIn, fadeOut);
            Color tint = new Color(1f, 1f, 1f, DodgePrismPeakAlpha * opacity);
            flash.Material.color = tint;
            if (flash.Material.HasProperty("_Color"))
            {
                flash.Material.SetColor("_Color", tint);
            }
            if (flash.Material.HasProperty("_BaseColor"))
            {
                flash.Material.SetColor("_BaseColor", tint);
            }

            flash.Visual.transform.localScale = flash.BaseScale * Mathf.Lerp(0.97f, 1f, fadeIn);
            if (viewCamera != null)
            {
                flash.Visual.transform.rotation = Quaternion.LookRotation(
                    -viewCamera.transform.forward,
                    viewCamera.transform.up);
            }
        }
    }

    private void DestroyDodgePrismFlash(DodgePrismFlash flash)
    {
        if (flash == null)
        {
            return;
        }
        if (flash.Visual != null)
        {
            Destroy(flash.Visual);
        }
        if (flash.Material != null)
        {
            Destroy(flash.Material);
        }
    }

    private void ClearDodgePrismFlashes()
    {
        for (int i = dodgePrismFlashes.Count - 1; i >= 0; i--)
        {
            DestroyDodgePrismFlash(dodgePrismFlashes[i]);
        }
        dodgePrismFlashes.Clear();
    }

    private void UpdateShieldVisual()
    {
        bool stillBreaking = shieldVisualIntegrity <= 0f && shieldBreakEndsAt > Time.unscaledTime;
        bool shouldShow = shieldVisualIntegrity > 0f || stillBreaking;
        if (shieldObject == null)
        {
            if (!shouldShow)
            {
                return;
            }
            EnsureShieldVisual();
        }

        if (shieldObject == null)
        {
            return;
        }

        shieldObject.SetActive(shouldShow);
        if (shieldRingObject != null)
        {
            shieldRingObject.SetActive(shouldShow);
        }
        if (!shouldShow)
        {
            shieldCrackCount = 0;
            UpdateShieldCrackLines();
            return;
        }

        float integrityRatio = shieldVisualCapacity > 0f
            ? Mathf.Clamp01(shieldVisualIntegrity / shieldVisualCapacity)
            : 0f;
        float breakFade = Mathf.Clamp01((shieldBreakEndsAt - Time.unscaledTime) / 0.72f);
        Color shieldColor = Color.Lerp(
            new Color(1f, 0.38f, 0.58f, 1f),
            new Color(0.24f, 0.90f, 1f, 1f),
            integrityRatio);

        if (shieldMaterial != null)
        {
            float shellAlpha = stillBreaking
                ? 0.12f * breakFade
                : Mathf.Lerp(0.025f, 0.075f, integrityRatio);
            shieldMaterial.color = new Color(shieldColor.r, shieldColor.g, shieldColor.b, shellAlpha);
            if (shieldMaterial.HasProperty("_EmissionColor"))
            {
                shieldMaterial.SetColor("_EmissionColor", shieldColor * Mathf.Lerp(0.18f, 0.44f, integrityRatio));
            }
        }

        if (shieldRingMaterial != null)
        {
            int damageTier = Mathf.Clamp(
                Mathf.RoundToInt((1f - integrityRatio) * (ShieldRingDamageTierCount - 1)),
                0,
                ShieldRingDamageTierCount - 1);
            UpdateShieldRingWearTier(damageTier);

            float ringAlpha = stillBreaking ? 0.95f * breakFade : Mathf.Lerp(0.62f, 0.95f, integrityRatio);
            shieldRingMaterial.color = new Color(1f, 1f, 1f, ringAlpha);
            if (shieldRingMaterial.HasProperty("_EmissionColor"))
            {
                shieldRingMaterial.SetColor("_EmissionColor", Color.white * ringAlpha);
            }
        }

        PositionShieldRing(shieldVisualCenter, shieldVisualRadius);
        UpdateShieldCrackLines();
    }

    private static void ConfigureTransparentMaterial(Material material)
    {
        if (material == null || !material.HasProperty("_Mode"))
        {
            return;
        }

        material.SetFloat("_Mode", 3f);
        material.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        material.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        material.SetInt("_ZWrite", 0);
        material.DisableKeyword("_ALPHATEST_ON");
        material.EnableKeyword("_ALPHABLEND_ON");
        material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        material.renderQueue = 3000;
    }

    private void HandleDepleted(CombatHealth depletedHealth)
    {
        if (deathStarted)
        {
            return;
        }

        deathStarted = true;
        warningGlow = 0f;
        shieldVisualIntegrity = 0f;
        shieldBreakEndsAt = 0f;
        UpdateShieldVisual();
        hitFlashEndsAt = Time.unscaledTime + 0.35f;

        if (cameraRig != null)
        {
            cameraRig.AddCameraShake(dissolveOnDeath ? 0.30f : 0.18f, dissolveOnDeath ? 0.42f : 0.25f);
        }

        if (dissolveOnDeath)
        {
            StartCoroutine(PlayDeathSequence());
        }
        else
        {
            EmitImpactBurst(24, true);
        }
    }

    private IEnumerator PlayDeathSequence()
    {
        deathTimeEffectHandle = CombatTimeEffects.RequestSlowMotion(
            this,
            DeathSlowMotionScale,
            DeathSlowMotionDuration,
            0.04f,
            0.20f);

        EmitDeathBurst();
        yield return new WaitForSecondsRealtime(0.28f);

        HideBody();
        yield return new WaitForSecondsRealtime(DeathSlowMotionDuration - 0.28f);

        RestoreTimeScale();
        yield return new WaitForSecondsRealtime(1.4f);
        if (particleObject != null)
        {
            Destroy(particleObject);
            particleObject = null;
            impactParticles = null;
            impactParticleRenderer = null;
            if (particleMaterial != null)
            {
                Destroy(particleMaterial);
                particleMaterial = null;
            }
        }
    }

    private void EmitImpactBurst(int particleCount, bool stronger, Color[] customPalette = null)
    {
        if (impactParticles == null)
        {
            return;
        }

        Bounds bounds = GetBodyBounds();
        Vector3 extents = bounds.extents;
        Color[] palette = customPalette ?? (stronger
            ? new[]
            {
                new Color(1f, 0.30f, 0.57f, 1f),
                new Color(0.49f, 0.82f, 1f, 1f),
                new Color(0.88f, 0.69f, 1f, 1f)
            }
            : new[]
            {
                new Color(1f, 0.58f, 0.77f, 1f),
                new Color(0.56f, 0.87f, 1f, 1f)
            });

        impactParticles.transform.position = bounds.center;
        for (int i = 0; i < particleCount; i++)
        {
            Vector3 offset = new Vector3(
                Random.Range(-extents.x * 0.65f, extents.x * 0.65f),
                Random.Range(-extents.y * 0.6f, extents.y * 0.6f),
                Random.Range(-extents.z * 0.65f, extents.z * 0.65f));
            Vector3 direction = Random.insideUnitSphere;
            if (direction.sqrMagnitude < 0.001f)
            {
                direction = Vector3.up;
            }
            direction.y = Mathf.Abs(direction.y) + 0.18f;
            direction.Normalize();

            ParticleSystem.EmitParams emit = new ParticleSystem.EmitParams
            {
                position = bounds.center + offset,
                velocity = direction * Random.Range(stronger ? 1.8f : 1.1f, stronger ? 4.2f : 2.5f),
                startSize = Random.Range(stronger ? 0.07f : 0.045f, stronger ? 0.15f : 0.10f),
                startLifetime = Random.Range(stronger ? 0.55f : 0.30f, stronger ? 1.15f : 0.62f),
                startColor = palette[Random.Range(0, palette.Length)]
            };
            impactParticles.Emit(emit, 1);
        }

        impactParticles.Play(false);
    }

    private void EmitShieldGlassShatterBurst()
    {
        if (shieldShatterParticles == null)
        {
            EmitImpactBurst(28, true, ShieldGlassShardPalette);
            return;
        }

        Vector3 center = shieldObject != null
            ? shieldObject.transform.position
            : transform.TransformPoint(shieldVisualCenter);
        const int shardCount = 32;
        const int glintCount = 14;
        for (int i = 0; i < shardCount + glintCount; i++)
        {
            Vector3 direction = Random.onUnitSphere;
            Vector3 position = shieldObject != null
                ? shieldObject.transform.TransformPoint(direction * 0.52f)
                : center;
            Vector3 outward = position - center;
            if (outward.sqrMagnitude < 0.0001f)
            {
                outward = direction;
            }
            outward.Normalize();

            bool isGlint = i >= shardCount;
            float speed = Random.Range(isGlint ? 1.2f : 2.2f, isGlint ? 3.2f : 5.1f);
            ParticleSystem.EmitParams emit = new ParticleSystem.EmitParams
            {
                position = position,
                velocity = outward * speed + Vector3.up * Random.Range(0.25f, 1.35f)
                    + Random.insideUnitSphere * 0.45f,
                startSize = isGlint
                    ? Random.Range(0.025f, 0.065f)
                    : Random.Range(0.075f, 0.18f),
                startLifetime = isGlint
                    ? Random.Range(0.35f, 0.85f)
                    : Random.Range(0.72f, 1.45f),
                startColor = ShieldGlassShardPalette[Random.Range(0, ShieldGlassShardPalette.Length)],
                rotation = Random.Range(0f, Mathf.PI * 2f)
            };
            shieldShatterParticles.Emit(emit, 1);
        }

        shieldShatterParticles.Play(false);
    }

    private void EmitDeathBurst()
    {
        if (impactParticles == null)
        {
            return;
        }

        Bounds bounds = GetBodyBounds();
        Vector3 extents = bounds.extents;
        impactParticles.transform.SetParent(null, true);
        impactParticles.transform.position = bounds.center;

        Color[] palette =
        {
            new Color(0.38f, 0.88f, 1f, 1f),
            new Color(0.76f, 0.56f, 1f, 1f),
            new Color(1f, 0.53f, 0.73f, 1f),
            new Color(1f, 0.83f, 0.48f, 1f)
        };

        for (int i = 0; i < 110; i++)
        {
            Vector3 position = bounds.center + new Vector3(
                Random.Range(-extents.x * 0.85f, extents.x * 0.85f),
                Random.Range(-extents.y * 0.85f, extents.y * 0.85f),
                Random.Range(-extents.z * 0.85f, extents.z * 0.85f));
            Vector3 direction = Random.insideUnitSphere;
            if (direction.sqrMagnitude < 0.001f)
            {
                direction = Vector3.up;
            }
            direction.y = Mathf.Abs(direction.y) + 0.35f;
            direction.Normalize();

            ParticleSystem.EmitParams emit = new ParticleSystem.EmitParams
            {
                position = position,
                velocity = direction * Random.Range(1.8f, 5.0f) + Vector3.up * Random.Range(0.5f, 2.0f),
                startSize = Random.Range(0.055f, 0.16f),
                startLifetime = Random.Range(0.65f, 1.45f),
                startColor = palette[Random.Range(0, palette.Length)]
            };
            impactParticles.Emit(emit, 1);
        }

        impactParticles.Play(false);
    }

    private Bounds GetBodyBounds()
    {
        bool foundBounds = false;
        Bounds bounds = new Bounds(transform.position + Vector3.up, Vector3.zero);
        for (int i = 0; i < bodyRenderers.Count; i++)
        {
            Renderer bodyRenderer = bodyRenderers[i];
            if (bodyRenderer == null || !bodyRenderer.enabled)
            {
                continue;
            }

            if (!foundBounds)
            {
                bounds = bodyRenderer.bounds;
                foundBounds = true;
            }
            else
            {
                bounds.Encapsulate(bodyRenderer.bounds);
            }
        }

        if (!foundBounds)
        {
            bounds = new Bounds(transform.position + Vector3.up, new Vector3(0.9f, 1.8f, 0.9f));
        }

        return bounds;
    }

    private void CreateShieldShatterEmitter()
    {
        Texture2D atlas = Resources.Load<Texture2D>("Combat/Shield_Glass_Shard_Sheet");
        if (atlas == null)
        {
            Debug.LogWarning("[Combat Feedback] Missing Resources/Combat/Shield_Glass_Shard_Sheet.png; shield breaks will use the fallback burst.", this);
            return;
        }

        shieldShatterParticleObject = new GameObject("Shield Glass Shatter Particles");
        shieldShatterParticleObject.transform.SetParent(transform, false);
        shieldShatterParticles = shieldShatterParticleObject.AddComponent<ParticleSystem>();

        ParticleSystem.MainModule main = shieldShatterParticles.main;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        main.maxParticles = 72;
        main.startLifetime = 1.1f;
        main.startSpeed = 0f;
        main.startSize = 0.14f;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = 0.9f;
        main.startColor = Color.white;

        ParticleSystem.EmissionModule emission = shieldShatterParticles.emission;
        emission.enabled = false;

        ParticleSystem.ColorOverLifetimeModule colorOverLifetime = shieldShatterParticles.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient colorGradient = new Gradient();
        colorGradient.SetKeys(
            new[]
            {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(Color.white, 1f)
            },
            new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(0.92f, 0.16f),
                new GradientAlphaKey(0f, 1f)
            });
        colorOverLifetime.color = new ParticleSystem.MinMaxGradient(colorGradient);

        ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = shieldShatterParticles.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.58f),
            new Keyframe(0.14f, 1f),
            new Keyframe(0.72f, 0.82f),
            new Keyframe(1f, 0.12f)));

        ParticleSystem.RotationOverLifetimeModule rotationOverLifetime = shieldShatterParticles.rotationOverLifetime;
        rotationOverLifetime.enabled = true;
        rotationOverLifetime.z = new ParticleSystem.MinMaxCurve(-8f, 8f);

        // Each atlas cell is one shard variant; keep the random birth frame while the particle tumbles.
        ParticleSystem.TextureSheetAnimationModule textureSheet = shieldShatterParticles.textureSheetAnimation;
        textureSheet.enabled = true;
        textureSheet.mode = ParticleSystemAnimationMode.Grid;
        textureSheet.numTilesX = ShieldGlassShardAtlasTiles;
        textureSheet.numTilesY = ShieldGlassShardAtlasTiles;
        textureSheet.animation = ParticleSystemAnimationType.WholeSheet;
        textureSheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.9375f);
        textureSheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
        textureSheet.cycleCount = 1;

        ParticleSystemRenderer particleRenderer = shieldShatterParticleObject.GetComponent<ParticleSystemRenderer>();
        if (particleRenderer != null)
        {
            particleRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            particleRenderer.alignment = ParticleSystemRenderSpace.View;
            particleRenderer.sortMode = ParticleSystemSortMode.Distance;
            particleRenderer.sortingFudge = 0.2f;
            particleRenderer.shadowCastingMode = ShadowCastingMode.Off;
            particleRenderer.receiveShadows = false;
        }

        Shader particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (particleShader == null) particleShader = Shader.Find("Particles/Standard Unlit");
        if (particleShader == null) particleShader = Shader.Find("Sprites/Default");
        if (particleShader == null) particleShader = Shader.Find("Unlit/Transparent");
        if (particleShader == null)
        {
            Debug.LogWarning("[Combat Feedback] No transparent shader is available for shield glass shards.", this);
            Destroy(shieldShatterParticleObject);
            shieldShatterParticleObject = null;
            shieldShatterParticles = null;
            return;
        }

        shieldShatterMaterial = new Material(particleShader)
        {
            name = "Shield Glass Shards - Refractive Atlas",
            mainTexture = atlas,
            color = Color.white
        };
        if (shieldShatterMaterial.HasProperty("_MainTex"))
            shieldShatterMaterial.SetTexture("_MainTex", atlas);
        if (shieldShatterMaterial.HasProperty("_BaseMap"))
            shieldShatterMaterial.SetTexture("_BaseMap", atlas);
        if (shieldShatterMaterial.HasProperty("_Color"))
            shieldShatterMaterial.SetColor("_Color", Color.white);
        if (shieldShatterMaterial.HasProperty("_BaseColor"))
            shieldShatterMaterial.SetColor("_BaseColor", Color.white);
        if (shieldShatterMaterial.HasProperty("_Surface"))
            shieldShatterMaterial.SetFloat("_Surface", 1f);
        if (shieldShatterMaterial.HasProperty("_Blend"))
            shieldShatterMaterial.SetFloat("_Blend", 0f);
        if (shieldShatterMaterial.HasProperty("_ZWrite"))
            shieldShatterMaterial.SetFloat("_ZWrite", 0f);
        if (shieldShatterMaterial.HasProperty("_SrcBlend"))
            shieldShatterMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (shieldShatterMaterial.HasProperty("_DstBlend"))
            shieldShatterMaterial.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        shieldShatterMaterial.SetOverrideTag("RenderType", "Transparent");
        shieldShatterMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        shieldShatterMaterial.EnableKeyword("_ALPHABLEND_ON");
        shieldShatterMaterial.renderQueue = (int)RenderQueue.Transparent;
        ConfigureTransparentMaterial(shieldShatterMaterial);
        if (particleRenderer != null)
        {
            particleRenderer.sharedMaterial = shieldShatterMaterial;
        }
    }

    private void CreateParticleEmitter()
    {
        particleObject = new GameObject("Combat Magic Particles");
        particleObject.transform.SetParent(transform, false);
        impactParticles = particleObject.AddComponent<ParticleSystem>();
        impactParticleRenderer = particleObject.GetComponent<ParticleSystemRenderer>();

        ParticleSystem.MainModule main = impactParticles.main;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.maxParticles = 180;
        main.startLifetime = 1.1f;
        main.startSpeed = 0f;
        main.startSize = 0.09f;
        main.gravityModifier = -0.12f;
        main.startColor = Color.white;

        ParticleSystem.EmissionModule emission = impactParticles.emission;
        emission.enabled = false;

        ParticleSystem.ColorOverLifetimeModule colorOverLifetime = impactParticles.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient colorGradient = new Gradient();
        colorGradient.SetKeys(
            new[]
            {
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(Color.white, 1f)
            },
            new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(0f, 1f)
            });
        colorOverLifetime.color = new ParticleSystem.MinMaxGradient(colorGradient);

        ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = impactParticles.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 1f),
            new Keyframe(1f, 0f)));

        if (impactParticleRenderer != null)
        {
            impactParticleRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            impactParticleRenderer.sortingFudge = 0.15f;
        }

        Shader particleShader = Shader.Find("Particles/Standard Unlit");
        if (particleShader == null)
        {
            particleShader = Shader.Find("Sprites/Default");
        }
        if (particleShader == null)
        {
            particleShader = Shader.Find("Unlit/Color");
        }

        if (particleShader != null)
        {
            particleMaterial = new Material(particleShader)
            {
                name = "Combat Magic Particle Material",
                color = Color.white
            };
            if (impactParticleRenderer != null)
            {
                impactParticleRenderer.sharedMaterial = particleMaterial;
            }
        }
    }

    private void HideBody()
    {
        renderersHidden = true;
        for (int i = 0; i < bodyRenderers.Count; i++)
        {
            if (bodyRenderers[i] != null)
            {
                bodyRenderers[i].enabled = false;
            }
        }

        Collider[] colliders = GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i] != null)
            {
                colliders[i].enabled = false;
            }
        }
    }

    private void RestoreTimeScale()
    {
        CombatTimeEffects.Release(deathTimeEffectHandle);
        deathTimeEffectHandle = new CombatTimeEffects.Handle();
    }

    private void OnDisable()
    {
        ClearDodgePrismFlashes();
        if (shieldShatterParticles != null)
        {
            shieldShatterParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        if (health != null)
        {
            health.Damaged -= HandleDamaged;
            health.Shielded -= HandleShielded;
            health.ShieldChanged -= HandleShieldChanged;
            health.Depleted -= HandleDepleted;
        }

        RestoreTimeScale();
    }

    private void OnDestroy()
    {
        ClearDodgePrismFlashes();
        RestoreTimeScale();
        if (shieldShatterParticleObject != null)
        {
            Destroy(shieldShatterParticleObject);
        }
        if (shieldShatterMaterial != null)
        {
            Destroy(shieldShatterMaterial);
        }
        if (particleObject != null)
        {
            Destroy(particleObject);
        }
        if (particleMaterial != null)
        {
            Destroy(particleMaterial);
        }
        if (shieldObject != null)
        {
            Destroy(shieldObject);
        }
        if (shieldRingObject != null)
        {
            Destroy(shieldRingObject);
        }
        if (shieldRingMesh != null)
        {
            Destroy(shieldRingMesh);
        }
        if (shieldMaterial != null)
        {
            Destroy(shieldMaterial);
        }
        if (shieldRingMaterial != null)
        {
            Destroy(shieldRingMaterial);
        }
        if (shieldCrackMaterial != null)
        {
            Destroy(shieldCrackMaterial);
        }
    }
}
