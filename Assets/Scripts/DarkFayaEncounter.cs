using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// One-shot story trigger for DARK FAYA. It records FAYA's movement, reveals a clone of her
/// current VisualRoot, replays delayed motion, stages the moment of free will, and starts the boss fight.
/// </summary>
[DefaultExecutionOrder(100)]
[RequireComponent(typeof(Collider))]
public sealed class DarkFayaEncounter : MonoBehaviour
{
    private struct TimedMotionSnapshot
    {
        public float Time;
        public Player.MotionSnapshot Motion;
    }

    [Header("Trigger area")]
    [SerializeField] private Collider encounterArea;
    [SerializeField] private Player player;

    [Header("Appearance and mirror")]
    [SerializeField, Min(0.1f)] private float spawnDistance = 7.5f;
    [SerializeField, Min(-5f)] private float spawnLateralOffset = 1.2f;
    [SerializeField] private float spawnHeight = 0.05f;
    [SerializeField, Min(0.1f)] private float appearanceDuration = 1.1f;
    [SerializeField, Min(0f)] private float observationDuration = 1.15f;
    [SerializeField, Min(0.1f)] private float mirrorDuration = 5f;
    [SerializeField, Min(0.05f)] private float mirrorDelay = 0.42f;
    [SerializeField, Min(0.1f)] private float freeWillDuration = 1.8f;
    [SerializeField, Min(1f)] private float darkFayaMaxHealth = 260f;
    [SerializeField] private DarkFayaAgent.Tuning bossTuning = new DarkFayaAgent.Tuning();

    [Header("Cutscene")]
    [SerializeField, Min(0.5f)] private float cutsceneDuration = 4.6f;
    [SerializeField, Min(0.1f)] private float cutsceneTwoShotDuration = 1.25f;
    [SerializeField, Min(0.1f)] private float cutsceneChargeDuration = 1.20f;
    [SerializeField, Min(0f)] private float cutscenePauseDuration = 0.62f;
    [SerializeField, Min(0.1f)] private float cutsceneLungeDuration = 0.58f;
    [SerializeField, Min(0f)] private float cutsceneRecoveryDuration = 0.50f;
    [SerializeField, Min(0.8f)] private float cutsceneLungeStopDistance = 1.7f;
    [SerializeField, Range(30f, 70f)] private float cutsceneFieldOfView = 46f;
    [SerializeField, Min(0.1f)] private float victorySequenceDuration = 2.6f;

    [Header("Corrupted grove")]
    [SerializeField, Min(1f)] private float corruptionRadius = 11f;

    private readonly List<TimedMotionSnapshot> motionHistory = new List<TimedMotionSnapshot>();

    private DarkFayaAgent darkFaya;
    private Coroutine storySequenceRoutine;
    private Coroutine victorySequenceRoutine;
    private CombatHealth playerHealth;
    private CharacterController playerController;
    private FairyMagic fairyMagic;
    private FairyTransformation fairyTransformation;
    private BattleDirector battleDirector;
    private ThirdPersonCamera cameraRig;
    private Camera viewCamera;
    private FairyWorld fairyWorld;

    private bool encounterAttempted;
    private bool encounterStarted;
    private bool mirrorPhaseStarted;
    private bool cutscenePlaying;
    private bool bossDefeated;
    private bool playerDefeated;
    private bool playerWasEnabled;
    private bool controllerWasEnabled;
    private bool magicWasEnabled;
    private bool transformationWasEnabled;
    private bool cursorWasVisible;
    private bool playerControlCaptured;
    private bool atmosphereCaptured;
    private bool battleWasSuspended;
    private bool battleResumePending;
    private bool originalFogEnabled;
    private FogMode originalFogMode;
    private float originalFogStartDistance;
    private float originalFogEndDistance;
    private Color originalFogColor;
    private AmbientMode originalAmbientMode;
    private Color originalAmbientSkyColor;
    private Color originalAmbientEquatorColor;
    private Color originalAmbientGroundColor;
    private float originalAmbientIntensity;
    private float originalFieldOfView;
    private float darknessStrength;
    private float darknessTarget;
    private float darknessFadeSpeed;
    private int lastMotionRecordFrame = -1;
    private Vector3 mirrorOffset;
    private Vector3 corruptionCenter;
    private float outcomeVisibleUntil;
    private string cutsceneCaption = string.Empty;

    public DarkFayaAgent ActiveBoss => darkFaya;
    public CombatHealth BossHealth => darkFaya != null ? darkFaya.Health : null;
    public bool IsEncounterStarted => encounterStarted;
    public bool IsBossFightActive => darkFaya != null && darkFaya.IsCombatActive;
    public bool IsCutscenePlaying => cutscenePlaying;
    public bool IsBossDefeated => bossDefeated;
    public bool IsPlayerDefeated => playerDefeated;
    public bool IsOutcomeVisible => outcomeVisibleUntil > Time.unscaledTime;
    public string CutsceneCaption => cutsceneCaption;

    private void Awake()
    {
        if (encounterArea == null)
        {
            encounterArea = GetComponent<Collider>();
        }
        if (encounterArea != null)
        {
            encounterArea.isTrigger = true;
        }
        if (player == null)
        {
            player = FindObjectOfType<Player>();
        }
        battleDirector = FindObjectOfType<BattleDirector>();
        cameraRig = FindObjectOfType<ThirdPersonCamera>();
        viewCamera = Camera.main;
        fairyWorld = FindObjectOfType<FairyWorld>();
    }

    private void Start()
    {
        CachePlayerSystems();
    }

    private void Update()
    {
        if (!encounterAttempted && !encounterStarted && player != null && IsPlayerInsideArea())
        {
            TryStartEncounter();
        }

        if (encounterStarted)
        {
            UpdateDarkAtmosphere();
            if (!bossDefeated && !playerDefeated && playerHealth != null && !playerHealth.IsAlive)
            {
                HandlePlayerDefeated(playerHealth);
            }
            if (battleResumePending && Time.unscaledTime >= outcomeVisibleUntil)
            {
                battleResumePending = false;
                if (battleWasSuspended && battleDirector != null)
                {
                    battleDirector.ResumeBattle();
                }
                battleWasSuspended = false;
            }
        }
    }

    private void LateUpdate()
    {
        if (!encounterStarted || darkFaya == null || cutscenePlaying || bossDefeated || playerDefeated)
        {
            return;
        }

        RecordPlayerMotion();
        if (!mirrorPhaseStarted)
        {
            return;
        }

        float requestedTime = Time.unscaledTime - mirrorDelay;
        darkFaya.SetMirrorOffset(mirrorOffset);
        darkFaya.SetMirroredMotion(SampleMotionAt(requestedTime));
    }

    private void OnTriggerEnter(Collider other)
    {
        if (encounterAttempted || encounterStarted || other == null)
        {
            return;
        }
        Player enteringPlayer = other.GetComponentInParent<Player>();
        if (enteringPlayer != null && (player == null || enteringPlayer == player))
        {
            if (player == null)
            {
                player = enteringPlayer;
            }
            TryStartEncounter();
        }
    }

    private bool IsPlayerInsideArea()
    {
        if (encounterArea == null || !encounterArea.enabled || player == null)
        {
            return false;
        }
        Vector3 position = player.transform.position;
        Vector3 closest = encounterArea.ClosestPoint(position);
        return (closest - position).sqrMagnitude <= 0.0004f;
    }

    private void CachePlayerSystems()
    {
        if (player == null)
        {
            player = FindObjectOfType<Player>();
        }
        if (player == null)
        {
            return;
        }

        playerController = player.GetComponent<CharacterController>();
        playerHealth = player.GetComponent<CombatHealth>();
        if (playerHealth == null)
        {
            playerHealth = player.gameObject.AddComponent<CombatHealth>();
        }
        fairyMagic = player.GetComponent<FairyMagic>();
        fairyTransformation = player.GetComponent<FairyTransformation>();
        battleDirector = battleDirector != null ? battleDirector : FindObjectOfType<BattleDirector>();
        cameraRig = cameraRig != null ? cameraRig : FindObjectOfType<ThirdPersonCamera>();
        viewCamera = viewCamera != null ? viewCamera : Camera.main;
        fairyWorld = fairyWorld != null ? fairyWorld : FindObjectOfType<FairyWorld>();
    }

    private void TryStartEncounter()
    {
        if (encounterAttempted)
        {
            return;
        }
        CachePlayerSystems();
        // Let FAYA's transformation finish before this encounter takes ownership of the camera.
        if (fairyTransformation != null && fairyTransformation.IsPlaying)
        {
            return;
        }
        encounterAttempted = true;
        if (player == null || playerHealth == null || !playerHealth.IsAlive)
        {
            return;
        }

        Transform sourceVisual = player.VisualRoot;
        if (sourceVisual == null)
        {
            ProceduralHeroine heroine = player.GetComponent<ProceduralHeroine>();
            sourceVisual = heroine != null ? heroine.VisualRoot : null;
        }
        if (sourceVisual == null)
        {
            Debug.LogError("DARK FAYA could not clone FAYA's VisualRoot. No substitute character model will be created.", this);
            return;
        }

        if (fairyWorld == null)
        {
            fairyWorld = FindObjectOfType<FairyWorld>();
        }
        if (cameraRig == null)
        {
            cameraRig = FindObjectOfType<ThirdPersonCamera>();
        }
        if (viewCamera == null)
        {
            viewCamera = Camera.main;
        }

        SpawnDarkFaya(sourceVisual);
        if (darkFaya == null)
        {
            return;
        }

        battleDirector = battleDirector != null ? battleDirector : FindObjectOfType<BattleDirector>();
        battleWasSuspended = battleDirector != null && battleDirector.SuspendBattle();
        encounterStarted = true;
        playerDefeated = false;
        bossDefeated = false;
        motionHistory.Clear();
        RecordPlayerMotion();
        CaptureAtmosphere();
        corruptionCenter = encounterArea != null ? encounterArea.bounds.center : player.transform.position;
        corruptionCenter.y = player.transform.position.y + 0.045f;
        SetDarknessTarget(0.78f, 2.6f);
        if (playerHealth != null)
        {
            playerHealth.Depleted -= HandlePlayerDefeated;
            playerHealth.Depleted += HandlePlayerDefeated;
        }
        darkFaya.Defeated += HandleBossDefeated;
        storySequenceRoutine = StartCoroutine(PlayStorySequence());
    }

    private void SpawnDarkFaya(Transform sourceVisual)
    {
        Vector3 toEncounterCenter = encounterArea != null
            ? encounterArea.bounds.center - player.transform.position
            : player.transform.forward;
        toEncounterCenter.y = 0f;
        Vector3 forward = IsUsableDirection(toEncounterCenter)
            ? toEncounterCenter.normalized
            : Vector3.ProjectOnPlane(player.transform.forward, Vector3.up).normalized;
        if (!IsUsableDirection(forward))
        {
            forward = Vector3.forward;
        }
        Vector3 lateral = Vector3.Cross(Vector3.up, forward);
        if (!IsUsableDirection(lateral))
        {
            lateral = Vector3.right;
        }
        lateral.Normalize();

        Vector3 playerStartPosition = player.transform.position;
        Vector3 spawnPosition = playerStartPosition + forward * spawnDistance + lateral * spawnLateralOffset;
        spawnPosition.y += spawnHeight;
        Vector3 towardPlayer = playerStartPosition - spawnPosition;
        towardPlayer.y = 0f;
        Quaternion spawnRotation = IsUsableDirection(towardPlayer)
            ? Quaternion.LookRotation(towardPlayer.normalized, Vector3.up)
            : player.transform.rotation;

        GameObject actor = new GameObject("DARK FAYA - Shadow Doppelganger");
        actor.transform.SetPositionAndRotation(spawnPosition, spawnRotation);
        CharacterController controller = actor.AddComponent<CharacterController>();
        controller.height = 1.8f;
        controller.radius = 0.40f;
        controller.center = new Vector3(0f, 0.9f, 0f);
        controller.slopeLimit = 45f;
        controller.stepOffset = 0.30f;
        controller.skinWidth = 0.08f;
        controller.minMoveDistance = 0f;

        GameObject clonedModel = Instantiate(sourceVisual.gameObject, actor.transform, false);
        clonedModel.name = "FAYA model clone - original rig and mesh";
        Transform cloneRoot = clonedModel.transform;
        cloneRoot.localPosition = Vector3.zero;
        cloneRoot.localRotation = Quaternion.identity;
        cloneRoot.localScale = sourceVisual.localScale;
        MonoBehaviour[] clonedScripts = cloneRoot.GetComponentsInChildren<MonoBehaviour>(true);
        for (int i = 0; i < clonedScripts.Length; i++)
        {
            if (clonedScripts[i] != null)
            {
                clonedScripts[i].enabled = false;
            }
        }
        Collider[] clonedColliders = cloneRoot.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < clonedColliders.Length; i++)
        {
            if (clonedColliders[i] != null)
            {
                clonedColliders[i].enabled = false;
            }
        }
        DarkFayaAgent.ApplyShadowAppearance(cloneRoot);

        CombatHealth health = actor.AddComponent<CombatHealth>();
        health.SetMaxHealth(darkFayaMaxHealth, true);
        CombatFeedback feedback = actor.AddComponent<CombatFeedback>();
        feedback.ConfigureDeathEffect(true);
        darkFaya = actor.AddComponent<DarkFayaAgent>();
        darkFaya.Configure(bossTuning);
        darkFaya.Initialize(player, cloneRoot, darkFayaMaxHealth, appearanceDuration);

        mirrorOffset = spawnPosition - playerStartPosition;
        darkFaya.SetMirrorOffset(mirrorOffset);
    }

    private IEnumerator PlayStorySequence()
    {
        // The player remains in control while the distant silhouette forms and watches.
        yield return WaitUnscaled(appearanceDuration + observationDuration);
        if (!CanContinueStory())
        {
            yield break;
        }

        mirrorPhaseStarted = true;
        darkFaya.BeginMirroring();
        float mirrorStartedAt = Time.unscaledTime;
        while (Time.unscaledTime - mirrorStartedAt < mirrorDuration && CanContinueStory())
        {
            float progress = Mathf.Clamp01((Time.unscaledTime - mirrorStartedAt) / mirrorDuration);
            SetDarknessTarget(Mathf.Lerp(0.78f, 0.96f, progress), 0.8f);
            yield return null;
        }
        if (!CanContinueStory())
        {
            yield break;
        }

        // Her movement stops first; only then does she slowly turn toward the player.
        darkFaya.BeginFreeWill(freeWillDuration);
        SetDarknessTarget(1f, 0.55f);
        yield return WaitUnscaled(freeWillDuration);
        if (!CanContinueStory())
        {
            yield break;
        }

        // Do not let the encounter cutscene take camera control while FAYA is transforming.
        // The encounter may have started before the player pressed T, so the initial trigger
        // guard alone is not sufficient.
        while (fairyTransformation != null && fairyTransformation.IsPlaying && CanContinueStory())
        {
            yield return null;
        }
        if (!CanContinueStory())
        {
            yield break;
        }

        yield return PlayRevealCutscene();
        if (!CanContinueStory())
        {
            yield break;
        }

        cutsceneCaption = string.Empty;
        cutscenePlaying = false;
        RestorePlayerControl();
        darkFaya.ActivateBossFight();
        SetDarknessTarget(1f, 0.5f);
        storySequenceRoutine = null;
    }

    private IEnumerator PlayRevealCutscene()
    {
        cutscenePlaying = true;
        cutsceneCaption = "DARK FAYA";
        CapturePlayerControl();
        if (cameraRig != null)
        {
            cameraRig.BeginCutscene();
            cameraRig.AddCameraShake(0.06f, 0.24f);
        }
        originalFieldOfView = viewCamera != null ? viewCamera.fieldOfView : 60f;

        float openingEnd = Mathf.Max(0.1f, cutsceneTwoShotDuration);
        float chargeEnd = openingEnd + Mathf.Max(0.1f, cutsceneChargeDuration);
        float pauseEnd = chargeEnd + Mathf.Max(0f, cutscenePauseDuration);
        float lungeEnd = pauseEnd + Mathf.Max(0.1f, cutsceneLungeDuration);
        float beatTotal = lungeEnd + Mathf.Max(0f, cutsceneRecoveryDuration);
        float totalDuration = Mathf.Max(cutsceneDuration, beatTotal);
        bool impactShakePlayed = false;

        if (darkFaya != null)
        {
            darkFaya.BeginRevealCutsceneLunge(cutsceneLungeStopDistance);
            darkFaya.SetRevealCutscenePose(0f);
        }

        float elapsed = 0f;
        while (elapsed < totalDuration && playerHealth != null && playerHealth.IsAlive &&
            darkFaya != null && darkFaya.Health != null && darkFaya.Health.IsAlive)
        {
            float framingBlend;
            bool frameBothCharacters = false;
            float charge;
            float lungeProgress = 0f;

            if (elapsed < openingEnd)
            {
                float openingProgress = Mathf.Clamp01(elapsed / openingEnd);
                charge = Mathf.Lerp(0.04f, 0.16f, Mathf.SmoothStep(0f, 1f, openingProgress));
                framingBlend = 0.06f;
                cutsceneCaption = "Я ПОВТОРЯЛА КАЖДОЕ ТВОЁ ДВИЖЕНИЕ.";
            }
            else if (elapsed < chargeEnd)
            {
                float chargeProgress = Mathf.Clamp01((elapsed - openingEnd) / Mathf.Max(0.1f, chargeEnd - openingEnd));
                charge = Mathf.Lerp(0.16f, 1f, Mathf.SmoothStep(0f, 1f, chargeProgress));
                framingBlend = Mathf.Lerp(0.08f, 0.70f, Mathf.SmoothStep(0f, 1f, chargeProgress));
                cutsceneCaption = "НО Я — НЕ ТВОЁ ОТРАЖЕНИЕ.";
            }
            else if (elapsed < pauseEnd)
            {
                charge = 1f;
                framingBlend = 0.72f;
                cutsceneCaption = "ТЕПЕРЬ Я ВЫБИРАЮ САМА.";
            }
            else if (elapsed < lungeEnd)
            {
                lungeProgress = Mathf.Clamp01((elapsed - pauseEnd) / Mathf.Max(0.1f, lungeEnd - pauseEnd));
                charge = Mathf.Lerp(1f, 0.82f, lungeProgress);
                framingBlend = 0.42f;
                frameBothCharacters = true;
                cutsceneCaption = "";
                darkFaya.UpdateRevealCutsceneLunge(lungeProgress);
                if (!impactShakePlayed && lungeProgress >= 0.76f)
                {
                    impactShakePlayed = true;
                    if (cameraRig != null)
                    {
                        cameraRig.AddCameraShake(0.20f, 0.32f);
                    }
                    CombatFeedback feedback = darkFaya.GetComponent<CombatFeedback>();
                    if (feedback != null)
                    {
                        feedback.PlayMagicBurst(18, true, 0.06f, 0.10f);
                    }
                }
            }
            else
            {
                charge = 0.72f;
                framingBlend = 0.60f;
                darkFaya.UpdateRevealCutsceneLunge(1f);
                cutsceneCaption = "ТЕПЕРЬ Я ВЫБИРАЮ САМА.";
            }

            darkFaya.SetRevealCutscenePose(charge);
            UpdateCutsceneCamera(framingBlend, frameBothCharacters);
            if (viewCamera != null)
            {
                float targetFov = frameBothCharacters
                    ? Mathf.Lerp(cutsceneFieldOfView, cutsceneFieldOfView + 6f, lungeProgress)
                    : Mathf.Lerp(originalFieldOfView, cutsceneFieldOfView, framingBlend);
                viewCamera.fieldOfView = Mathf.Lerp(viewCamera.fieldOfView, targetFov, Time.unscaledDeltaTime * 2.8f);
            }

            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        EndCutscenePresentation();
    }

    private void UpdateCutsceneCamera(float framingBlend, bool frameBothCharacters)
    {
        if (cameraRig == null || player == null || darkFaya == null)
        {
            return;
        }
        Vector3 playerFocus = player.transform.position + Vector3.up * 1.25f;
        Vector3 bossFocus = darkFaya.FocusPoint;
        Vector3 between = bossFocus - playerFocus;
        between.y = 0f;
        Vector3 forward = IsUsableDirection(between) ? between.normalized : player.transform.forward;
        Vector3 side = Vector3.Cross(Vector3.up, forward);
        if (!IsUsableDirection(side))
        {
            side = Vector3.right;
        }
        side.Normalize();

        Vector3 center = Vector3.Lerp(playerFocus, bossFocus, 0.50f);
        Vector3 twoShotPosition = center - forward * 6.0f + side * 3.1f + Vector3.up * 1.35f;
        Vector3 closePosition = bossFocus - forward * 3.35f + side * 1.30f + Vector3.up * 0.72f;
        Vector3 cameraPosition = frameBothCharacters
            ? center - forward * 6.25f + side * 2.8f + Vector3.up * 1.55f
            : Vector3.Lerp(twoShotPosition, closePosition, Mathf.SmoothStep(0f, 1f, framingBlend));
        Vector3 lookAt = frameBothCharacters
            ? Vector3.Lerp(center, bossFocus, 0.34f)
            : Vector3.Lerp(center, bossFocus, Mathf.Clamp01(framingBlend * 0.78f));
        cameraRig.SetCutsceneShot(cameraPosition, lookAt);
    }

    private void EndCutscenePresentation()
    {
        bool wasCutsceneActive = cutscenePlaying || playerControlCaptured;
        cutscenePlaying = false;
        cutsceneCaption = string.Empty;
        if (wasCutsceneActive && cameraRig != null)
        {
            cameraRig.EndCutscene();
        }
        if (wasCutsceneActive && viewCamera != null)
        {
            viewCamera.fieldOfView = originalFieldOfView;
        }
        if (wasCutsceneActive && darkFaya != null)
        {
            darkFaya.EndRevealCutscene();
        }
        RestorePlayerControl();
    }

    private void CapturePlayerControl()
    {
        if (playerControlCaptured)
        {
            return;
        }
        playerControlCaptured = true;
        playerWasEnabled = player != null && player.enabled;
        controllerWasEnabled = playerController != null && playerController.enabled;
        magicWasEnabled = fairyMagic != null && fairyMagic.enabled;
        transformationWasEnabled = fairyTransformation != null && fairyTransformation.enabled;
        cursorWasVisible = Cursor.visible;

        if (player != null)
        {
            player.enabled = false;
        }
        if (playerController != null)
        {
            playerController.enabled = false;
        }
        if (fairyMagic != null)
        {
            fairyMagic.enabled = false;
        }
        if (fairyTransformation != null)
        {
            fairyTransformation.enabled = false;
        }
        Cursor.visible = false;
    }

    private void RestorePlayerControl()
    {
        if (!playerControlCaptured)
        {
            return;
        }
        playerControlCaptured = false;
        if (playerHealth != null && !playerHealth.IsAlive)
        {
            Cursor.visible = cursorWasVisible;
            return;
        }
        if (playerController != null)
        {
            playerController.enabled = controllerWasEnabled;
        }
        if (player != null)
        {
            player.enabled = playerWasEnabled;
        }
        if (fairyMagic != null)
        {
            fairyMagic.enabled = magicWasEnabled;
        }
        if (fairyTransformation != null)
        {
            fairyTransformation.enabled = transformationWasEnabled;
        }
        Cursor.visible = cursorWasVisible;
    }

    private bool CanContinueStory()
    {
        return playerHealth != null && playerHealth.IsAlive && darkFaya != null &&
            darkFaya.Health != null && darkFaya.Health.IsAlive && !playerDefeated;
    }

    private IEnumerator WaitUnscaled(float duration)
    {
        float elapsed = 0f;
        float safeDuration = Mathf.Max(0f, duration);
        while (elapsed < safeDuration)
        {
            if (!CanContinueStory())
            {
                yield break;
            }
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    private void RecordPlayerMotion()
    {
        if (player == null || lastMotionRecordFrame == Time.frameCount)
        {
            return;
        }
        lastMotionRecordFrame = Time.frameCount;
        motionHistory.Add(new TimedMotionSnapshot
        {
            Time = Time.unscaledTime,
            Motion = player.CaptureMotionSnapshot()
        });

        float oldestAllowed = Time.unscaledTime - 8f;
        int removeCount = 0;
        while (removeCount < motionHistory.Count - 2 && motionHistory[removeCount].Time < oldestAllowed)
        {
            removeCount++;
        }
        if (removeCount > 0)
        {
            motionHistory.RemoveRange(0, removeCount);
        }
    }

    private Player.MotionSnapshot SampleMotionAt(float requestedTime)
    {
        if (motionHistory.Count == 0)
        {
            return player != null ? player.CaptureMotionSnapshot() : new Player.MotionSnapshot();
        }
        if (requestedTime <= motionHistory[0].Time)
        {
            return motionHistory[0].Motion;
        }
        int lastIndex = motionHistory.Count - 1;
        if (requestedTime >= motionHistory[lastIndex].Time)
        {
            return motionHistory[lastIndex].Motion;
        }

        for (int i = 1; i < motionHistory.Count; i++)
        {
            TimedMotionSnapshot upper = motionHistory[i];
            if (upper.Time < requestedTime)
            {
                continue;
            }
            TimedMotionSnapshot lower = motionHistory[i - 1];
            float duration = Mathf.Max(0.0001f, upper.Time - lower.Time);
            float blend = Mathf.Clamp01((requestedTime - lower.Time) / duration);
            return InterpolateMotion(lower.Motion, upper.Motion, blend);
        }
        return motionHistory[lastIndex].Motion;
    }

    private static Player.MotionSnapshot InterpolateMotion(Player.MotionSnapshot from, Player.MotionSnapshot to, float blend)
    {
        bool useLaterState = blend >= 0.5f;
        return new Player.MotionSnapshot
        {
            Position = Vector3.Lerp(from.Position, to.Position, blend),
            Rotation = Quaternion.Slerp(from.Rotation, to.Rotation, blend),
            Velocity = Vector3.Lerp(from.Velocity, to.Velocity, blend),
            VisualLocalPosition = Vector3.Lerp(from.VisualLocalPosition, to.VisualLocalPosition, blend),
            VisualLocalRotation = Quaternion.Slerp(from.VisualLocalRotation, to.VisualLocalRotation, blend),
            IsFlying = useLaterState ? to.IsFlying : from.IsFlying,
            IsFairyFormActive = useLaterState ? to.IsFairyFormActive : from.IsFairyFormActive,
            IsGrounded = useLaterState ? to.IsGrounded : from.IsGrounded,
            IsWalking = useLaterState ? to.IsWalking : from.IsWalking,
            IsSprinting = useLaterState ? to.IsSprinting : from.IsSprinting,
            IsJumping = useLaterState ? to.IsJumping : from.IsJumping,
            IsDodging = useLaterState ? to.IsDodging : from.IsDodging,
            LocomotionCycle = Mathf.LerpAngle(from.LocomotionCycle * 360f, to.LocomotionCycle * 360f, blend) / 360f,
            LocomotionSpeed = Mathf.Lerp(from.LocomotionSpeed, to.LocomotionSpeed, blend),
            FlightPoseBlend = Mathf.Lerp(from.FlightPoseBlend, to.FlightPoseBlend, blend)
        };
    }

    private void CaptureAtmosphere()
    {
        if (atmosphereCaptured)
        {
            return;
        }
        atmosphereCaptured = true;
        originalFogEnabled = RenderSettings.fog;
        originalFogMode = RenderSettings.fogMode;
        originalFogStartDistance = RenderSettings.fogStartDistance;
        originalFogEndDistance = RenderSettings.fogEndDistance;
        originalFogColor = RenderSettings.fogColor;
        originalAmbientMode = RenderSettings.ambientMode;
        originalAmbientSkyColor = RenderSettings.ambientSkyColor;
        originalAmbientEquatorColor = RenderSettings.ambientEquatorColor;
        originalAmbientGroundColor = RenderSettings.ambientGroundColor;
        originalAmbientIntensity = RenderSettings.ambientIntensity;
    }

    private void SetDarknessTarget(float targetStrength, float duration)
    {
        darknessTarget = Mathf.Clamp01(targetStrength);
        darknessFadeSpeed = Mathf.Abs(darknessTarget - darknessStrength) / Mathf.Max(0.01f, duration);
    }

    private void UpdateDarkAtmosphere()
    {
        darknessStrength = Mathf.MoveTowards(darknessStrength, darknessTarget, darknessFadeSpeed * Time.unscaledDeltaTime);
        if (fairyWorld != null)
        {
            fairyWorld.SetDarkFayaCorruption(darknessStrength, corruptionCenter, corruptionRadius);
        }
        if (!atmosphereCaptured)
        {
            return;
        }

        float darkness = Mathf.Clamp01(darknessStrength);
        Color shadowFog = new Color(0.032f, 0.012f, 0.075f, 1f);
        RenderSettings.fog = darkness > 0.01f || originalFogEnabled;
        RenderSettings.fogMode = originalFogMode;
        RenderSettings.fogStartDistance = originalFogStartDistance;
        RenderSettings.fogEndDistance = Mathf.Lerp(originalFogEndDistance, 62f, darkness * 0.72f);
        RenderSettings.fogColor = Color.Lerp(originalFogColor, shadowFog, darkness * 0.82f);
        RenderSettings.ambientMode = originalAmbientMode;
        RenderSettings.ambientSkyColor = Color.Lerp(originalAmbientSkyColor, new Color(0.075f, 0.025f, 0.12f, 1f), darkness * 0.76f);
        RenderSettings.ambientEquatorColor = Color.Lerp(originalAmbientEquatorColor, new Color(0.055f, 0.018f, 0.09f, 1f), darkness * 0.76f);
        RenderSettings.ambientGroundColor = Color.Lerp(originalAmbientGroundColor, new Color(0.025f, 0.012f, 0.04f, 1f), darkness * 0.7f);
        RenderSettings.ambientIntensity = Mathf.Lerp(originalAmbientIntensity, 0.62f, darkness * 0.68f);
    }

    private void HandleBossDefeated(DarkFayaAgent defeatedBoss)
    {
        bossDefeated = true;
        outcomeVisibleUntil = Time.unscaledTime + 5f;
        battleResumePending = battleWasSuspended;
        SetDarknessTarget(0f, 3.2f);
        if (cameraRig != null)
        {
            cameraRig.AddCameraShake(0.24f, 0.5f);
        }
        if (playerHealth != null && playerHealth.IsAlive && isActiveAndEnabled && victorySequenceRoutine == null)
        {
            victorySequenceRoutine = StartCoroutine(PlayVictorySequence());
        }
    }

    private IEnumerator PlayVictorySequence()
    {
        cutscenePlaying = true;
        cutsceneCaption = "ТЕНЬ РАССЫПАЕТСЯ НА СВЕТУ.";
        CapturePlayerControl();
        originalFieldOfView = viewCamera != null ? viewCamera.fieldOfView : 60f;
        if (cameraRig != null)
        {
            cameraRig.BeginCutscene();
            cameraRig.AddCameraShake(0.15f, 0.34f);
        }

        float elapsed = 0f;
        float duration = Mathf.Max(0.1f, victorySequenceDuration);
        while (elapsed < duration && playerHealth != null && playerHealth.IsAlive)
        {
            float progress = Mathf.Clamp01(elapsed / duration);
            cutsceneCaption = progress < 0.62f
                ? "ТЕНЬ РАССЫПАЕТСЯ НА СВЕТУ."
                : "ЭТОТ ВЫБОР — ТВОЙ.";
            UpdateCutsceneCamera(Mathf.Lerp(0.30f, 0.50f, progress), true);
            if (viewCamera != null)
            {
                float fov = Mathf.Lerp(originalFieldOfView, cutsceneFieldOfView + 2f, Mathf.SmoothStep(0f, 1f, progress));
                viewCamera.fieldOfView = Mathf.Lerp(viewCamera.fieldOfView, fov, Time.unscaledDeltaTime * 2.2f);
            }
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        EndCutscenePresentation();
        victorySequenceRoutine = null;
    }

    private void HandlePlayerDefeated(CombatHealth defeatedHealth)
    {
        if (playerDefeated)
        {
            return;
        }
        playerDefeated = true;
        battleResumePending = false;
        battleWasSuspended = false;
        if (storySequenceRoutine != null)
        {
            StopCoroutine(storySequenceRoutine);
            storySequenceRoutine = null;
        }
        EndCutscenePresentation();
        if (darkFaya != null)
        {
            darkFaya.CancelStoryMotion();
        }
        outcomeVisibleUntil = Time.unscaledTime + 5f;
        SetDarknessTarget(0.35f, 2f);
    }

    private static bool IsUsableDirection(Vector3 direction)
    {
        float magnitudeSquared = direction.sqrMagnitude;
        return magnitudeSquared > 0.000001f && !float.IsNaN(magnitudeSquared) && !float.IsInfinity(magnitudeSquared);
    }

    private void RestoreAtmosphere()
    {
        if (!atmosphereCaptured)
        {
            return;
        }
        RenderSettings.fog = originalFogEnabled;
        RenderSettings.fogMode = originalFogMode;
        RenderSettings.fogStartDistance = originalFogStartDistance;
        RenderSettings.fogEndDistance = originalFogEndDistance;
        RenderSettings.fogColor = originalFogColor;
        RenderSettings.ambientMode = originalAmbientMode;
        RenderSettings.ambientSkyColor = originalAmbientSkyColor;
        RenderSettings.ambientEquatorColor = originalAmbientEquatorColor;
        RenderSettings.ambientGroundColor = originalAmbientGroundColor;
        RenderSettings.ambientIntensity = originalAmbientIntensity;
        if (fairyWorld != null)
        {
            fairyWorld.SetDarkFayaCorruption(0f, corruptionCenter, corruptionRadius);
        }
        atmosphereCaptured = false;
    }

    private void OnDisable()
    {
        if (storySequenceRoutine != null)
        {
            StopCoroutine(storySequenceRoutine);
            storySequenceRoutine = null;
        }
        if (victorySequenceRoutine != null)
        {
            StopCoroutine(victorySequenceRoutine);
            victorySequenceRoutine = null;
        }
        if (cutscenePlaying || playerControlCaptured)
        {
            EndCutscenePresentation();
        }
        if (encounterStarted && darkFaya != null && !bossDefeated && !playerDefeated)
        {
            darkFaya.CancelStoryMotion();
        }
        if (battleWasSuspended)
        {
            if (battleDirector != null)
            {
                battleDirector.ResumeBattle();
            }
            battleWasSuspended = false;
        }
        battleResumePending = false;
        RestoreAtmosphere();
        encounterStarted = false;
    }

    private void OnDestroy()
    {
        if (storySequenceRoutine != null)
        {
            StopCoroutine(storySequenceRoutine);
            storySequenceRoutine = null;
        }
        if (victorySequenceRoutine != null)
        {
            StopCoroutine(victorySequenceRoutine);
            victorySequenceRoutine = null;
        }
        if (playerHealth != null)
        {
            playerHealth.Depleted -= HandlePlayerDefeated;
        }
        if (darkFaya != null)
        {
            darkFaya.Defeated -= HandleBossDefeated;
        }
        if (cutscenePlaying || playerControlCaptured)
        {
            EndCutscenePresentation();
        }
        if (encounterStarted && darkFaya != null && !bossDefeated && !playerDefeated)
        {
            darkFaya.CancelStoryMotion();
        }
        if (battleWasSuspended)
        {
            if (battleDirector != null)
            {
                battleDirector.ResumeBattle();
            }
            battleWasSuspended = false;
        }
        battleResumePending = false;
        RestoreAtmosphere();
    }
}
