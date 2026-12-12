using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Starts the encounter when the player enters Miss Galaxy's reaction radius, runs the two-shot intro,
/// and hands control over to the pursuit fight.
/// </summary>
public sealed class BattleDirector : MonoBehaviour
{
    [Header("Encounter")]
    [SerializeField] private Player player;
    [SerializeField] private AnimationClip enemyWalkClip;
    [SerializeField, Min(0.1f)] private float reactionRadius = 3f;
    [SerializeField, Min(1f)] private float playerMaxHealth = 100f;
    [SerializeField, Min(1f)] private float enemyMaxHealth = 100f;
    [SerializeField] private string encounterEnemyId = "miss_galaxy";

    [Header("Intro shots")]
    [SerializeField, Min(0.1f)] private float enemyCloseupDuration = 2f;
    [SerializeField, Min(0.1f)] private float playerCloseupDuration = 3f;
    [SerializeField, Min(0.5f)] private float enemyShotDistance = 3.25f;
    [SerializeField, Min(0.5f)] private float playerShotDistance = 2.65f;
    [SerializeField, Range(25f, 60f)] private float closeupFieldOfView = 43f;

    private EnemyAgent enemy;
    private CombatHealth playerHealth;
    private CombatHealth enemyHealth;
    private CharacterController playerController;
    private FairyMagic fairyMagic;
    private FairyTransformation fairyTransformation;
    private ThirdPersonCamera cameraRig;
    private TargetLockOn targetLockOn;
    private Camera viewCamera;

    private bool encounterTriggered;
    private bool introPlaying;
    private bool battleActive;
    private bool playerDefeated;
    private bool enemyDefeated;
    private bool playerWasEnabled;
    private bool controllerWasEnabled;
    private bool magicWasEnabled;
    private bool transformationWasEnabled;
    private float originalFieldOfView;
    private string cutsceneCaption = string.Empty;

    public EnemyAgent Enemy => enemy;
    public CombatHealth PlayerHealth => playerHealth;
    public CombatHealth EnemyHealth => enemyHealth;
    public bool IsCutscenePlaying => introPlaying;
    public bool IsBattleActive => battleActive;
    public bool IsPlayerDefeated => playerDefeated;
    public bool IsEnemyDefeated => enemyDefeated;
    public string CutsceneCaption => cutsceneCaption;
    public string EncounterEnemyId => string.IsNullOrEmpty(encounterEnemyId) ? "miss_galaxy" : encounterEnemyId;
    public bool HasEncounterStarted => encounterTriggered;

    public event Action<string> EnemyDiscovered;
    public event Action<string> EnemyDefeated;

    public bool SuspendBattle()
    {
        if (!battleActive || enemy == null || enemyHealth == null || !enemyHealth.IsAlive ||
            playerHealth == null || !playerHealth.IsAlive)
        {
            return false;
        }

        battleActive = false;
        enemy.SetCombatActive(false);
        enemyHealth.SetDamageEnabled(false);
        return true;
    }

    public void ResumeBattle()
    {
        if (enemy == null || enemyHealth == null || !enemyHealth.IsAlive ||
            playerHealth == null || !playerHealth.IsAlive || enemyDefeated || playerDefeated)
        {
            return;
        }

        enemyHealth.SetDamageEnabled(true);
        battleActive = true;
        enemy.SetCombatActive(true);
    }

    private void Awake()
    {
        if (player == null)
        {
            player = FindObjectOfType<Player>();
        }

        if (player == null)
        {
            Debug.LogError("BattleDirector could not find the Player component.", this);
            enabled = false;
            return;
        }

        playerController = player.GetComponent<CharacterController>();
        fairyMagic = player.GetComponent<FairyMagic>();
        fairyTransformation = player.GetComponent<FairyTransformation>();
        cameraRig = FindObjectOfType<ThirdPersonCamera>();
        viewCamera = Camera.main;
        originalFieldOfView = viewCamera != null ? viewCamera.fieldOfView : 60f;

        playerHealth = player.GetComponent<CombatHealth>();
        if (playerHealth == null)
        {
            playerHealth = player.gameObject.AddComponent<CombatHealth>();
        }
        playerHealth.SetMaxHealth(playerMaxHealth, true);
        playerHealth.Depleted += HandlePlayerDefeated;
        EnsureCombatFeedback(player.gameObject, false);

        Transform enemyRoot = FindEnemyRoot();
        if (enemyRoot == null)
        {
            Debug.LogWarning("BattleDirector could not find the Miss Galaxy scene character.", this);
            return;
        }

        enemyHealth = enemyRoot.GetComponent<CombatHealth>();
        if (enemyHealth == null)
        {
            enemyHealth = enemyRoot.gameObject.AddComponent<CombatHealth>();
        }
        enemyHealth.SetMaxHealth(enemyMaxHealth, true);
        enemyHealth.Depleted += HandleEnemyDefeated;
        EnsureCombatFeedback(enemyRoot.gameObject, true);

        enemy = enemyRoot.GetComponent<EnemyAgent>();
        if (enemy == null)
        {
            enemy = enemyRoot.gameObject.AddComponent<EnemyAgent>();
        }
        enemy.Initialize(player, playerHealth, enemyHealth, enemyWalkClip);
        enemy.SetCombatActive(false);

        targetLockOn = player.GetComponent<TargetLockOn>();
        if (targetLockOn == null)
        {
            targetLockOn = player.gameObject.AddComponent<TargetLockOn>();
        }
        targetLockOn.Initialize(this, cameraRig);
    }

    private void EnsureCombatFeedback(GameObject actor, bool dissolveOnDeath)
    {
        CombatFeedback feedback = actor.GetComponent<CombatFeedback>();
        if (feedback == null)
        {
            feedback = actor.AddComponent<CombatFeedback>();
        }
        feedback.ConfigureDeathEffect(dissolveOnDeath);
    }

    private void Update()
    {
        if (encounterTriggered || enemy == null || player == null || playerHealth == null || !playerHealth.IsAlive || enemyHealth == null || !enemyHealth.IsAlive)
        {
            return;
        }

        if (Vector3.Distance(player.transform.position, enemy.transform.position) <= reactionRadius)
        {
            StartCoroutine(PlayEncounterIntro());
        }
    }

    private Transform FindEnemyRoot()
    {
        GameObject character = GameObject.Find("Catwalk Walk Forward HighKnees");
        if (character == null)
        {
            character = GameObject.Find("Miss Galaxy");
        }
        return character != null ? character.transform : null;
    }

    private IEnumerator PlayEncounterIntro()
    {
        encounterTriggered = true;
        Action<string> discoveredHandler = EnemyDiscovered;
        if (discoveredHandler != null)
        {
            discoveredHandler(EncounterEnemyId);
        }
        introPlaying = true;
        battleActive = false;
        cutsceneCaption = "МИСС ГАЛАКТИКА";

        playerWasEnabled = player.enabled;
        controllerWasEnabled = playerController != null && playerController.enabled;
        magicWasEnabled = fairyMagic != null && fairyMagic.enabled;
        transformationWasEnabled = fairyTransformation != null && fairyTransformation.enabled;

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

        enemy.SetCombatActive(false);
        enemy.FaceTargetInstantly();
        if (cameraRig != null)
        {
            cameraRig.BeginCutscene();
        }

        yield return PlayCloseup(enemy.transform, enemyCloseupDuration, enemyShotDistance, closeupFieldOfView);

        cutsceneCaption = "FAYA";
        yield return PlayCloseup(player.transform, playerCloseupDuration, playerShotDistance, closeupFieldOfView + 3f);

        if (viewCamera != null)
        {
            viewCamera.fieldOfView = originalFieldOfView;
        }
        if (cameraRig != null)
        {
            cameraRig.EndCutscene();
        }

        if (playerHealth != null && playerHealth.IsAlive)
        {
            player.enabled = playerWasEnabled;
            if (playerController != null)
            {
                playerController.enabled = controllerWasEnabled;
            }
            if (fairyMagic != null)
            {
                fairyMagic.enabled = magicWasEnabled;
            }
            if (fairyTransformation != null)
            {
                fairyTransformation.enabled = transformationWasEnabled;
            }
        }

        introPlaying = false;
        cutsceneCaption = string.Empty;
        if (playerHealth != null && playerHealth.IsAlive && enemyHealth != null && enemyHealth.IsAlive)
        {
            battleActive = true;
            enemy.SetCombatActive(true);
        }
    }

    private IEnumerator PlayCloseup(Transform subject, float duration, float distance, float targetFieldOfView)
    {
        float elapsed = 0f;
        float shotStartFieldOfView = viewCamera != null ? viewCamera.fieldOfView : originalFieldOfView;
        float shotDuration = Mathf.Max(0.1f, duration);

        while (elapsed < shotDuration)
        {
            float progress = Mathf.SmoothStep(0f, 1f, elapsed / shotDuration);
            Vector3 focusPoint = GetFocusPoint(subject);
            Vector3 forward = subject != null ? subject.forward : Vector3.forward;
            forward.y = 0f;
            Vector3 normalizedForward;
            if (TryNormalizeDirection(forward, out normalizedForward))
            {
                forward = normalizedForward;
            }
            else
            {
                forward = Vector3.forward;
            }

            float dollyDistance = Mathf.Lerp(distance + 0.55f, distance, progress);
            Vector3 cameraPosition = focusPoint + forward * dollyDistance + Vector3.up * 0.12f;
            SetCutsceneCamera(cameraPosition, focusPoint);

            if (viewCamera != null)
            {
                viewCamera.fieldOfView = Mathf.Lerp(shotStartFieldOfView, targetFieldOfView, progress);
            }

            elapsed += Time.deltaTime;
            yield return null;
        }
    }

    private Vector3 GetFocusPoint(Transform subject)
    {
        if (subject == null)
        {
            return Vector3.zero;
        }

        if (enemy != null && subject == enemy.transform)
        {
            return enemy.FocusPoint;
        }

        Transform visualRoot = player != null ? player.VisualRoot : null;
        if (visualRoot != null)
        {
            Transform[] modelParts = visualRoot.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < modelParts.Length; i++)
            {
                string nodeName = modelParts[i].name;
                int separator = Mathf.Max(nodeName.LastIndexOf(':'), nodeName.LastIndexOf('_'));
                string shortName = separator >= 0 ? nodeName.Substring(separator + 1) : nodeName;
                if (string.Equals(shortName, "Head", System.StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(shortName, "Face", System.StringComparison.OrdinalIgnoreCase))
                {
                    return modelParts[i].position;
                }
            }
        }

        return subject.position + Vector3.up * 1.55f;
    }

    private void SetCutsceneCamera(Vector3 position, Vector3 lookAt)
    {
        if (cameraRig != null)
        {
            cameraRig.SetCutsceneShot(position, lookAt);
            return;
        }

        if (viewCamera != null)
        {
            Transform cameraTransform = viewCamera.transform;
            cameraTransform.position = Vector3.Lerp(cameraTransform.position, position, Time.deltaTime * 8f);
            Vector3 lookDirection = lookAt - cameraTransform.position;
            Vector3 normalizedLookDirection;
            if (TryNormalizeDirection(lookDirection, out normalizedLookDirection))
            {
                cameraTransform.rotation = Quaternion.LookRotation(normalizedLookDirection, Vector3.up);
            }
        }
    }

    private static bool TryNormalizeDirection(Vector3 direction, out Vector3 normalizedDirection)
    {
        float magnitudeSquared = direction.sqrMagnitude;
        if (magnitudeSquared <= 0.000001f || float.IsNaN(magnitudeSquared) || float.IsInfinity(magnitudeSquared))
        {
            normalizedDirection = Vector3.zero;
            return false;
        }

        normalizedDirection = direction / Mathf.Sqrt(magnitudeSquared);
        return true;
    }

    private void HandlePlayerDefeated(CombatHealth depletedHealth)
    {
        playerDefeated = true;
        battleActive = false;
        if (player != null)
        {
            player.enabled = false;
        }
        if (fairyMagic != null)
        {
            fairyMagic.enabled = false;
        }
        if (enemy != null)
        {
            enemy.SetCombatActive(false);
        }
        if (targetLockOn != null)
        {
            targetLockOn.ClearTarget();
        }
    }

    private void HandleEnemyDefeated(CombatHealth depletedHealth)
    {
        enemyDefeated = true;
        battleActive = false;
        Action<string> defeatedHandler = EnemyDefeated;
        if (defeatedHandler != null)
        {
            defeatedHandler(EncounterEnemyId);
        }
        if (enemy != null)
        {
            enemy.SetCombatActive(false);
        }
        if (targetLockOn != null)
        {
            targetLockOn.ClearTarget();
        }
    }

    private void OnDestroy()
    {
        if (playerHealth != null)
        {
            playerHealth.Depleted -= HandlePlayerDefeated;
        }
        if (enemyHealth != null)
        {
            enemyHealth.Depleted -= HandleEnemyDefeated;
        }
    }
}
