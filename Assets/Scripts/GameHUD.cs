using UnityEngine;

/// <summary>
/// Lightweight in-game help and flight/magic status display, drawn with Unity's built-in IMGUI.
/// </summary>
public sealed class GameHUD : MonoBehaviour
{
    private const float BattleOutcomeDisplaySeconds = 3f;

    [SerializeField] private Player player;
    [SerializeField] private DialogueManager dialogueManager;

    private FairyMagic abilities;
    private BattleDirector battleDirector;
    private DarkFayaEncounter darkFayaEncounter;
    private TargetLockOn targetLockOn;
    private CombatHealth playerHealth;
    private UltimateEnergy ultimateEnergy;
    private UltimateController ultimateController;
    private StarRiftAbility starRiftAbility;
    private float battleOutcomeVisibleUntil;
    private Texture2D panelTexture;
    private Texture2D accentTexture;
    private Texture2D perfectDodgeVignetteTexture;
    private GUIStyle titleStyle;
    private GUIStyle captionStyle;
    private GUIStyle panelTitleStyle;
    private GUIStyle keyStyle;
    private GUIStyle valueStyle;
    private GUIStyle statusStyle;
    private GUIStyle healthLabelStyle;
    private GUIStyle healthValueStyle;
    private GUIStyle enemyNameStyle;
    private GUIStyle targetLockStyle;
    private GUIStyle cinematicTitleStyle;
    private GUIStyle perfectDodgeStyle;
    private GUIStyle perfectDodgeHintStyle;

    private void Awake()
    {
        if (player == null)
        {
            player = FindObjectOfType<Player>();
        }

        if (player != null)
        {
            abilities = player.GetComponent<FairyMagic>();
            ultimateEnergy = player.GetComponent<UltimateEnergy>();
            ultimateController = player.GetComponent<UltimateController>();
            starRiftAbility = player.GetComponent<StarRiftAbility>();
        }

        panelTexture = MakeTexture(new Color(0.035f, 0.065f, 0.085f, 0.88f));
        accentTexture = MakeTexture(new Color(0.40f, 0.91f, 0.81f, 1f));
        perfectDodgeVignetteTexture = MakePerfectDodgeVignette();
    }

    private void Start()
    {
        if (player != null)
        {
            playerHealth = player.GetComponent<CombatHealth>();
            targetLockOn = player.GetComponent<TargetLockOn>();
            ultimateEnergy = player.GetComponent<UltimateEnergy>();
            ultimateController = player.GetComponent<UltimateController>();
            starRiftAbility = player.GetComponent<StarRiftAbility>();
        }
        battleDirector = FindObjectOfType<BattleDirector>();
        darkFayaEncounter = FindObjectOfType<DarkFayaEncounter>();
        if (dialogueManager == null)
        {
            dialogueManager = DialogueManager.Instance != null
                ? DialogueManager.Instance
                : FindObjectOfType<DialogueManager>();
        }
    }

    private bool IsDialogueActive
    {
        get
        {
            if (dialogueManager == null)
            {
                dialogueManager = DialogueManager.Instance != null
                    ? DialogueManager.Instance
                    : FindObjectOfType<DialogueManager>();
            }
            return dialogueManager != null && dialogueManager.IsDialogueActive;
        }
    }

    private string activeOutcomeKey = string.Empty;

    private void Update()
    {
        if (darkFayaEncounter == null)
        {
            darkFayaEncounter = FindObjectOfType<DarkFayaEncounter>();
        }
        if (battleDirector == null)
        {
            battleDirector = FindObjectOfType<BattleDirector>();
        }

        // A later MISS GALAXY result must replace an earlier DARK FAYA result.
        string nextOutcomeKey = string.Empty;
        if (battleDirector != null && battleDirector.IsPlayerDefeated)
        {
            nextOutcomeKey = "miss-galaxy-player-defeated";
        }
        else if (battleDirector != null && battleDirector.IsEnemyDefeated)
        {
            nextOutcomeKey = "miss-galaxy-defeated";
        }
        else if (darkFayaEncounter != null && darkFayaEncounter.IsOutcomeVisible)
        {
            nextOutcomeKey = darkFayaEncounter.IsBossDefeated
                ? "dark-faya-defeated"
                : "dark-faya-player-defeated";
        }

        if (nextOutcomeKey != activeOutcomeKey)
        {
            activeOutcomeKey = nextOutcomeKey;
            if (!string.IsNullOrEmpty(activeOutcomeKey))
            {
                battleOutcomeVisibleUntil = Time.unscaledTime + BattleOutcomeDisplaySeconds;
            }
        }
    }

    private void OnGUI()
    {
        if (player == null)
        {
            return;
        }

        EnsureStyles();
        GUI.depth = 0;

        float margin = Mathf.Clamp(Screen.width * 0.03f, 12f, 24f);
        bool compactLayout = Screen.height < 420f;
        float identityHeight = compactLayout ? 56f : 72f;
        float healthOffset = compactLayout ? 64f : 82f;
        float healthHeight = compactLayout ? 46f : 58f;
        float statusHeight = compactLayout ? 76f : 94f;
        float availableSideWidth = Mathf.Max(1f, (Screen.width - 3f * margin - 16f) * 0.5f);
        float sideCardWidth = Mathf.Min(250f, availableSideWidth);
        bool narrowTopCards = sideCardWidth < 190f;
        titleStyle.fontSize = compactLayout ? 18 : (narrowTopCards ? 16 : 23);
        captionStyle.fontSize = compactLayout || narrowTopCards ? 8 : 10;
        statusStyle.fontSize = compactLayout ? 11 : (narrowTopCards ? 9 : 14);
        string identityCaption = narrowTopCards ? "ДОЛИНА ИСКР" : "ДОЛИНА ИСКР  /  ПРОТОТИП";

        Rect identityRect = new Rect(margin, margin, sideCardWidth, identityHeight);
        DrawPanel(identityRect);
        GUI.Label(new Rect(identityRect.x + 16f, identityRect.y + (compactLayout ? 3f : 7f), identityRect.width - 28f, 31f), "F A Y A", titleStyle);
        GUI.Label(new Rect(identityRect.x + 17f, identityRect.y + (compactLayout ? 31f : 39f), identityRect.width - 30f, 20f), identityCaption, captionStyle);
        DrawPlayerHealthPanel(margin, margin + healthOffset, sideCardWidth, healthHeight);

        float statusWidth = Mathf.Min(270f, Mathf.Max(1f, Screen.width - 3f * margin - 16f - sideCardWidth));
        Rect statusRect = new Rect(Screen.width - margin - statusWidth, margin, statusWidth, statusHeight);
        DrawPanel(statusRect);
        Color stateColor = player.IsAnnaFormActive
            ? new Color(1f, 0.48f, 0.72f, 1f)
            : (player.IsFlying || player.IsFairyFormActive
                ? new Color(0.43f, 0.96f, 0.84f, 1f)
                : new Color(0.83f, 0.88f, 0.88f, 1f));
        GUI.color = stateColor;
        GUI.DrawTexture(new Rect(statusRect.x + 14f, statusRect.y + (compactLayout ? 12f : 17f), 9f, 9f), accentTexture);
        GUI.color = Color.white;
        string characterName = string.IsNullOrWhiteSpace(player.CharacterName)
            ? "ФАЯ"
            : player.CharacterName.ToUpperInvariant();
        string formStatus = player.IsFlying
            ? characterName + " · В ПОЛЁТЕ"
            : (player.IsFairyFormActive
                ? characterName + " · ФОРМА ФЕИ"
                : characterName + " · ФОРМА ЧЕЛОВЕКА");
        GUI.Label(new Rect(statusRect.x + 32f, statusRect.y + (compactLayout ? 4f : 9f), statusRect.width - 42f, compactLayout ? 20f : 26f), formStatus, statusStyle);
        GUI.Label(new Rect(statusRect.x + 32f, statusRect.y + (compactLayout ? 29f : 39f), statusRect.width - 42f, compactLayout ? 16f : 20f),
            abilities != null ? "ЩИТ [R]: " + abilities.ShieldStatus : "ЩИТ [R]", captionStyle);
        string combatStatus = abilities != null && abilities.IsChargingAttack
            ? "ЗАРЯД " + abilities.ChargeStage + "/3 · " + abilities.ChargeStageName + " · " +
                Mathf.RoundToInt(abilities.ChargeProgress * 100f) + "%"
            : (abilities != null ? "КОМБО " + abilities.ComboStatus + "  ·  УКЛОН Q" : "УКЛОН Q  ·  ЩИТ [R]");
        GUI.Label(new Rect(statusRect.x + 32f, statusRect.y + (compactLayout ? 48f : 64f), statusRect.width - 42f, compactLayout ? 16f : 20f),
            combatStatus,
            captionStyle);
        if (abilities != null && abilities.IsChargingAttack)
        {
            DrawChargeMeter(statusRect, abilities.ChargeProgress, abilities.ChargeStage);
        }

        // Keep the top health and character-status cards visible; hide only secondary HUD while speaking.
        if (IsDialogueActive)
        {
            return;
        }

        DrawEnemyHealthBar();
        DrawDarkFayaHealthBar();
        DrawTargetLockMarker();
        DrawCombatWarning();
        bool outcomeVisible = !string.IsNullOrEmpty(activeOutcomeKey) &&
            Time.unscaledTime < battleOutcomeVisibleUntil;
        bool cutscenePlaying = (battleDirector != null && battleDirector.IsCutscenePlaying) ||
            (darkFayaEncounter != null && darkFayaEncounter.IsCutscenePlaying);
        if (cutscenePlaying)
        {
            DrawCutsceneCaption(margin);
        }
        else if (outcomeVisible)
        {
            DrawBattleOutcome(margin);
        }

        if (!cutscenePlaying && !outcomeVisible)
        {
            DrawControlPanels(margin);
        }

        DrawPerfectDodgeFeedback();
        DrawUltimateMeter();
    }

    private void DrawUltimateMeter()
    {
        if (ultimateEnergy == null && player != null)
            ultimateEnergy = player.GetComponent<UltimateEnergy>();
        if (ultimateEnergy == null) return;

        float width = Mathf.Min(300f, Screen.width * 0.42f);
        float x = (Screen.width - width) * 0.5f;
        bool domainActive = FairyDomain.IsActive;
        float y = Screen.height - (domainActive ? 76f : 42f);
        Rect panel = new Rect(x, y, width, 28f);
        DrawPanel(panel);
        Rect track = new Rect(x + 10f, y + 15f, width - 20f, 7f);
        GUI.DrawTexture(track, panelTexture);
        GUI.color = ultimateEnergy.IsFull
            ? new Color(0.72f, 0.84f, 1f, 1f)
            : new Color(0.43f, 0.66f, 1f, 0.95f);
        GUI.DrawTexture(new Rect(track.x, track.y, track.width * ultimateEnergy.NormalizedEnergy, track.height), accentTexture);
        GUI.color = Color.white;
        string status = ultimateController != null && ultimateController.IsPlaying
            ? "ЭДЕМ · ПРОБУЖДЕНИЕ"
            : (domainActive ? "ЭДЕМ · АКТИВЕН" : (ultimateController != null && ultimateController.FreeActivationForBeta ? "G · ТЕСТ УЛЬТЫ" : (ultimateEnergy.IsFull ? "G · ЭДЕМ ГОТОВ" : "ЭДЕМ · " + Mathf.RoundToInt(ultimateEnergy.Energy) + " / 100")));
        GUI.Label(new Rect(x + 10f, y - 2f, width - 20f, 17f), status, captionStyle);

        if (domainActive)
        {
            float resonanceY = Screen.height - 42f;
            Rect resonancePanel = new Rect(x, resonanceY, width, 28f);
            DrawPanel(resonancePanel);
            Rect resonanceTrack = new Rect(x + 10f, resonanceY + 15f, width - 20f, 7f);
            GUI.DrawTexture(resonanceTrack, panelTexture);
            bool surge = FairyDomain.IsResonanceSurgeActive;
            float amount = surge ? 1f : FairyDomain.ResonanceNormalized;
            GUI.color = surge ? new Color(1f, 0.84f, 0.48f, 1f) : new Color(0.62f, 0.86f, 1f, 0.98f);
            GUI.DrawTexture(new Rect(resonanceTrack.x, resonanceTrack.y, resonanceTrack.width * amount, resonanceTrack.height), accentTexture);
            GUI.color = Color.white;
            string resonanceStatus = surge
                ? "АБСОЛЮТНЫЙ РЕЗОНАНС · " + FairyDomain.ResonanceSurgeRemaining.ToString("0.0") + "с"
                : "РЕЗОНАНС ЭДЕМА · " + Mathf.RoundToInt(FairyDomain.ResonanceNormalized * 100f) + "%";
            GUI.Label(new Rect(x + 10f, resonanceY - 2f, width - 20f, 17f), resonanceStatus, captionStyle);
        }
    }

    private void DrawPlayerHealthPanel(float x, float y, float width, float height)
    {
        if (playerHealth == null)
        {
            return;
        }

        Rect panel = new Rect(x, y, width, height);
        DrawPanel(panel);
        float contentWidth = Mathf.Max(0f, panel.width - 28f);
        float labelWidth = contentWidth * 0.54f;
        float labelY = height < 55f ? 2f : 5f;
        float trackY = height < 55f ? 25f : 31f;
        float trackHeight = height < 55f ? 10f : 12f;
        healthLabelStyle.fontSize = width < 190f ? 8 : (height < 55f ? 9 : 10);
        healthValueStyle.fontSize = width < 190f ? 8 : (height < 55f ? 9 : 10);
        GUI.Label(new Rect(panel.x + 14f, panel.y + labelY, labelWidth, 18f), "ЗДОРОВЬЕ", healthLabelStyle);
        GUI.Label(new Rect(panel.x + 14f + labelWidth, panel.y + labelY, contentWidth - labelWidth, 18f),
            Mathf.CeilToInt(playerHealth.CurrentHealth) + " / " + Mathf.CeilToInt(playerHealth.MaxHealth),
            healthValueStyle);
        DrawHealthTrack(new Rect(panel.x + 14f, panel.y + trackY, contentWidth, trackHeight), playerHealth.NormalizedHealth,
            new Color(0.34f, 0.90f, 0.76f, 1f));
    }

    private void DrawChargeMeter(Rect statusRect, float amount, int stage)
    {
        Rect track = new Rect(statusRect.x + 32f, statusRect.y + statusRect.height - 8f,
            Mathf.Max(1f, statusRect.width - 44f), 4f);
        GUI.DrawTexture(track, panelTexture);
        Color fillColor = stage == 1
            ? new Color(0.36f, 0.84f, 1f, 1f)
            : (stage == 2 ? new Color(0.65f, 0.58f, 1f, 1f) : new Color(0.88f, 0.44f, 1f, 1f));
        Color previousColor = GUI.color;
        GUI.color = fillColor;
        float fillWidth = Mathf.Max(0f, (track.width - 2f) * Mathf.Clamp01(amount));
        if (fillWidth > 0f)
        {
            GUI.DrawTexture(new Rect(track.x + 1f, track.y + 1f, fillWidth, track.height - 2f), accentTexture);
        }
        GUI.color = previousColor;
    }

    private void DrawEnemyHealthBar()
    {
        if (darkFayaEncounter != null && darkFayaEncounter.IsEncounterStarted &&
            (battleDirector == null || !battleDirector.IsBattleActive))
        {
            return;
        }
        if (battleDirector == null || battleDirector.Enemy == null || battleDirector.EnemyHealth == null || !battleDirector.EnemyHealth.IsAlive)
        {
            return;
        }

        Camera viewCamera = Camera.main;
        if (viewCamera == null)
        {
            return;
        }

        Vector3 screenPoint = viewCamera.WorldToScreenPoint(battleDirector.Enemy.HealthBarAnchor);
        if (screenPoint.z <= 0f || screenPoint.x < 0f || screenPoint.x > Screen.width ||
            screenPoint.y < 0f || screenPoint.y > Screen.height)
        {
            return;
        }

        float panelWidth = Mathf.Min(152f, Mathf.Max(1f, Screen.width - 16f));
        float panelX = Mathf.Clamp(screenPoint.x - panelWidth * 0.5f, 8f, Mathf.Max(8f, Screen.width - panelWidth - 8f));
        float panelY = Mathf.Clamp(Screen.height - screenPoint.y - 38f, 8f, Mathf.Max(8f, Screen.height - 44f));
        Rect panel = new Rect(panelX, panelY, panelWidth, 36f);
        DrawPanel(panel);
        string enemyTitle = battleDirector.Enemy.IsPhaseTwo ? "MISS GALAXY  ·  ФАЗА II" : "MISS GALAXY";
        GUI.Label(new Rect(panel.x + 7f, panel.y + 1f, Mathf.Max(0f, panel.width - 14f), 17f), enemyTitle, enemyNameStyle);
        DrawHealthTrack(new Rect(panel.x + 10f, panel.y + 22f, Mathf.Max(0f, panel.width - 20f), 8f),
            battleDirector.EnemyHealth.NormalizedHealth, new Color(0.97f, 0.40f, 0.61f, 1f));
    }

    private void DrawDarkFayaHealthBar()
    {
        DarkFayaAgent darkBoss = darkFayaEncounter != null ? darkFayaEncounter.ActiveBoss : null;
        if (darkBoss == null || darkBoss.Health == null || !darkBoss.Health.IsAlive || !darkBoss.IsCombatActive)
        {
            return;
        }

        Camera viewCamera = Camera.main;
        if (viewCamera == null)
        {
            return;
        }
        Vector3 screenPoint = viewCamera.WorldToScreenPoint(darkBoss.HealthBarAnchor);
        if (screenPoint.z <= 0f || screenPoint.x < 0f || screenPoint.x > Screen.width ||
            screenPoint.y < 0f || screenPoint.y > Screen.height)
        {
            return;
        }

        float panelWidth = Mathf.Min(170f, Mathf.Max(1f, Screen.width - 16f));
        float panelX = Mathf.Clamp(screenPoint.x - panelWidth * 0.5f, 8f, Mathf.Max(8f, Screen.width - panelWidth - 8f));
        float panelY = Mathf.Clamp(Screen.height - screenPoint.y - 38f, 8f, Mathf.Max(8f, Screen.height - 44f));
        Rect panel = new Rect(panelX, panelY, panelWidth, 36f);
        DrawPanel(panel);
        string title = darkBoss.IsPhaseTwo ? "DARK FAYA  ·  ФАЗА II" : "DARK FAYA";
        GUI.Label(new Rect(panel.x + 7f, panel.y + 1f, Mathf.Max(0f, panel.width - 14f), 17f), title, enemyNameStyle);
        DrawHealthTrack(new Rect(panel.x + 10f, panel.y + 22f, Mathf.Max(0f, panel.width - 20f), 8f),
            darkBoss.Health.NormalizedHealth, new Color(0.80f, 0.17f, 0.92f, 1f));
    }

    private void DrawTargetLockMarker()
    {
        if (targetLockOn == null && player != null)
        {
            targetLockOn = player.GetComponent<TargetLockOn>();
        }

        Transform lockedTransform = targetLockOn != null ? targetLockOn.CurrentTargetTransform : null;
        DarkFayaAgent lockedDarkBoss = targetLockOn != null ? targetLockOn.CurrentDarkTarget : null;
        bool isDarkTarget = lockedDarkBoss != null;
        Camera viewCamera = Camera.main;
        if (viewCamera == null)
        {
            return;
        }

        bool battleInProgress = (battleDirector != null && battleDirector.IsBattleActive) ||
            (darkFayaEncounter != null && darkFayaEncounter.IsBossFightActive);
        if (battleInProgress)
        {
            DrawAimCrosshair(lockedTransform != null);
        }
        if (lockedTransform == null)
        {
            return;
        }

        Vector3 focusPoint = targetLockOn.CurrentTargetFocusPoint;
        Vector3 screenPoint = viewCamera.WorldToScreenPoint(focusPoint);
        if (screenPoint.z <= 0f || screenPoint.x < 0f || screenPoint.x > Screen.width ||
            screenPoint.y < 0f || screenPoint.y > Screen.height)
        {
            return;
        }

        float x = screenPoint.x;
        float y = Screen.height - screenPoint.y;
        const float segmentLength = 13f;
        const float thickness = 2.5f;
        const float inset = 8f;
        float pulse = 0.80f + 0.20f * Mathf.Sin(Time.unscaledTime * 8f);
        Color previousColor = GUI.color;
        GUI.color = isDarkTarget
            ? new Color(0.94f, 0.20f, 0.92f, pulse)
            : new Color(1f, 0.40f, 0.61f, pulse);

        GUI.DrawTexture(new Rect(x - inset - segmentLength, y - inset - thickness * 0.5f, segmentLength, thickness), accentTexture);
        GUI.DrawTexture(new Rect(x - inset - thickness * 0.5f, y - inset, thickness, segmentLength), accentTexture);
        GUI.DrawTexture(new Rect(x + inset, y - inset - thickness * 0.5f, segmentLength, thickness), accentTexture);
        GUI.DrawTexture(new Rect(x + inset - thickness * 0.5f, y - inset, thickness, segmentLength), accentTexture);
        GUI.DrawTexture(new Rect(x - inset - segmentLength, y + inset - thickness * 0.5f, segmentLength, thickness), accentTexture);
        GUI.DrawTexture(new Rect(x - inset - thickness * 0.5f, y + inset - segmentLength, thickness, segmentLength), accentTexture);
        GUI.DrawTexture(new Rect(x + inset, y + inset - thickness * 0.5f, segmentLength, thickness), accentTexture);
        GUI.DrawTexture(new Rect(x + inset - thickness * 0.5f, y + inset - segmentLength, thickness, segmentLength), accentTexture);

        targetLockStyle.fontSize = Screen.height < 420f ? 8 : 10;
        GUI.Label(new Rect(x - 76f, y + inset + segmentLength + 2f, 152f, 18f),
            isDarkTarget ? "ТЕНЬ ЗАХВАЧЕНА" : "ЦЕЛЬ ЗАХВАЧЕНА", targetLockStyle);
        GUI.color = previousColor;
    }

    private void DrawCombatWarning()
    {
        EnemyAgent enemy = battleDirector != null ? battleDirector.Enemy : null;
        DarkFayaAgent darkBoss = darkFayaEncounter != null ? darkFayaEncounter.ActiveBoss : null;
        bool darkWarning = darkBoss != null && darkBoss.IsAttackWarning;
        bool enemyWarning = enemy != null && enemy.IsAreaAttackWarning;
        if (!darkWarning && !enemyWarning)
        {
            return;
        }

        float width = Mathf.Min(460f, Screen.width - 24f);
        float height = 42f;
        float y = Mathf.Clamp(Screen.height * 0.20f, 88f, Mathf.Max(88f, Screen.height - height - 16f));
        Rect panel = new Rect((Screen.width - width) * 0.5f, y, width, height);
        DrawPanel(panel);
        cinematicTitleStyle.fontSize = width < 340f ? 10 : 14;
        Color previousTextColor = cinematicTitleStyle.normal.textColor;
        cinematicTitleStyle.normal.textColor = darkWarning
            ? new Color(1f, 0.45f, 0.92f, 1f)
            : new Color(1f, 0.52f, 0.48f, 1f);
        float pulse = 0.82f + 0.18f * Mathf.Sin(Time.unscaledTime * 12f);
        Color previousColor = GUI.color;
        GUI.color = darkWarning
            ? new Color(1f, 0.78f, 1f, pulse)
            : new Color(1f, 0.78f, 0.74f, pulse);
        string warning = darkWarning
            ? darkBoss.AttackWarningName + " — УКЛОНИТЕСЬ ИЛИ ВЫЙДИТЕ ИЗ ЗОНЫ  " + darkBoss.AttackWarningRemaining.ToString("0.0") + "с"
            : "МОЩНЫЙ УДАР — ВЫЙДИТЕ ИЗ КРАСНОЙ ЗОНЫ  " + enemy.AreaAttackWarningRemaining.ToString("0.0") + "с";
        GUI.Label(new Rect(panel.x + 10f, panel.y + 4f, panel.width - 20f, panel.height - 8f), warning, cinematicTitleStyle);
        GUI.color = previousColor;
        cinematicTitleStyle.normal.textColor = previousTextColor;
    }

    private void DrawPerfectDodgeFeedback()
    {
        if (player == null)
        {
            return;
        }

        float strength = player.PerfectDodgeFeedbackStrength;
        if (strength <= 0f)
        {
            return;
        }

        EnsureStyles();
        Color previousColor = GUI.color;
        if (perfectDodgeVignetteTexture != null)
        {
            GUI.color = new Color(1f, 1f, 1f, strength * 0.82f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), perfectDodgeVignetteTexture);
        }

        perfectDodgeStyle.fontSize = Screen.height < 420f ? 18 : 24;
        perfectDodgeStyle.normal.textColor = new Color(0.85f, 0.66f, 1f, strength);
        GUI.color = new Color(1f, 1f, 1f, strength);
        float bannerY = Screen.height * 0.30f;
        GUI.Label(new Rect(0f, bannerY, Screen.width, 38f), "PERFECT DODGE", perfectDodgeStyle);

        if (player.IsPerfectDodgeCounterActive)
        {
            perfectDodgeHintStyle.fontSize = Screen.height < 420f ? 10 : 12;
            perfectDodgeHintStyle.normal.textColor = new Color(0.78f, 0.68f, 1f, strength);
            string hint = "ЛКМ · КОНТРАТАКА · " + player.PerfectDodgeCounterRemaining.ToString("0.0") + "с";
            GUI.Label(new Rect(0f, bannerY + 34f, Screen.width, 20f), hint, perfectDodgeHintStyle);
        }
        GUI.color = previousColor;
    }

    private void DrawAimCrosshair(bool locked)
    {
        const float gap = 4f;
        const float segment = 6f;
        const float thickness = 2f;
        float centerX = Screen.width * 0.5f;
        float centerY = Screen.height * 0.5f;
        Color previousColor = GUI.color;
        GUI.color = locked
            ? new Color(1f, 0.40f, 0.61f, 0.92f)
            : new Color(0.66f, 0.94f, 0.88f, 0.72f);

        GUI.DrawTexture(new Rect(centerX - gap - segment, centerY - thickness * 0.5f, segment, thickness), accentTexture);
        GUI.DrawTexture(new Rect(centerX + gap, centerY - thickness * 0.5f, segment, thickness), accentTexture);
        GUI.DrawTexture(new Rect(centerX - thickness * 0.5f, centerY - gap - segment, thickness, segment), accentTexture);
        GUI.DrawTexture(new Rect(centerX - thickness * 0.5f, centerY + gap, thickness, segment), accentTexture);
        GUI.color = previousColor;
    }

    private void DrawHealthTrack(Rect rect, float amount, Color fillColor)
    {
        GUI.DrawTexture(rect, panelTexture);
        float fillWidth = Mathf.Max(0f, (rect.width - 2f) * Mathf.Clamp01(amount));
        if (fillWidth <= 0f)
        {
            return;
        }

        Color previousColor = GUI.color;
        GUI.color = fillColor;
        GUI.DrawTexture(new Rect(rect.x + 1f, rect.y + 1f, fillWidth, rect.height - 2f), accentTexture);
        GUI.color = previousColor;
    }

    private void DrawCutsceneCaption(float margin)
    {
        cinematicTitleStyle.fontSize = Screen.height < 420f ? 14 : 16;
        bool darkCutscene = darkFayaEncounter != null && darkFayaEncounter.IsCutscenePlaying;
        string caption = darkCutscene
            ? darkFayaEncounter.CutsceneCaption
            : (battleDirector != null ? battleDirector.CutsceneCaption : string.Empty);
        string subtitle = darkCutscene
            ? "ТЁМНОЕ ОТРАЖЕНИЕ ПРОБУДИЛОСЬ"
            : (caption == "FAYA" ? "ПРИГОТОВЬСЯ К БОЮ" : "НОВАЯ УГРОЗА");
        float width = Mathf.Min(390f, Screen.width - 2f * margin);
        Rect panel = new Rect((Screen.width - width) * 0.5f, Screen.height - 91f, width, 58f);
        DrawPanel(panel);
        GUI.Label(new Rect(panel.x + 12f, panel.y + 4f, panel.width - 24f, 27f), caption, cinematicTitleStyle);
        GUI.Label(new Rect(panel.x + 12f, panel.y + 32f, panel.width - 24f, 18f), subtitle, captionStyle);
    }

    private void DrawBattleOutcome(float margin)
    {
        string title;
        string subtitle;
        switch (activeOutcomeKey)
        {
            case "miss-galaxy-player-defeated":
                title = "FAYA ПОВЕРЖЕНА";
                subtitle = "ПОРАЖЕНИЕ";
                break;
            case "miss-galaxy-defeated":
                title = "MISS GALAXY ПОВЕРЖЕНА";
                subtitle = "ПОБЕДА";
                break;
            case "dark-faya-defeated":
                title = "DARK FAYA ПОВЕРЖЕНА";
                subtitle = "ПОБЕДА";
                break;
            case "dark-faya-player-defeated":
                title = "FAYA ПОВЕРЖЕНА";
                subtitle = "ПОРАЖЕНИЕ";
                break;
            default:
                return;
        }

        float width = Mathf.Min(390f, Screen.width - 2f * margin);
        Rect panel = new Rect((Screen.width - width) * 0.5f, Screen.height * 0.5f - 38f, width, 76f);
        cinematicTitleStyle.fontSize = width < 350f ? 12 : 16;
        DrawPanel(panel);
        GUI.Label(new Rect(panel.x + 14f, panel.y + 8f, panel.width - 28f, 30f), title, cinematicTitleStyle);
        GUI.Label(new Rect(panel.x + 14f, panel.y + 41f, panel.width - 28f, 20f), subtitle, captionStyle);
    }

    private void DrawControlPanels(float margin)
    {
        const float gap = 16f;
        const float maxPanelWidth = 340f;
        float compactTopHeight = Screen.height < 420f ? 64f + 46f : 82f + 58f;
        float topContentBottom = margin + compactTopHeight;
        float availableBottomHeight = Screen.height - margin - topContentBottom - 8f;
        bool stackVertically = Screen.width < 420f && Screen.height >= 420f;
        float panelWidth;
        float panelHeight;
        float leftPanelY;
        float rightPanelY;

        if (stackVertically)
        {
            panelWidth = Screen.width - 2f * margin;
            panelHeight = Mathf.Min(204f, (availableBottomHeight - 8f) * 0.5f);
            leftPanelY = Screen.height - margin - panelHeight * 2f - 8f;
            rightPanelY = leftPanelY + panelHeight + 8f;
        }
        else
        {
            panelWidth = Mathf.Min(maxPanelWidth, (Screen.width - 2f * margin - gap) * 0.5f);
            panelHeight = Mathf.Min(204f, availableBottomHeight);
            leftPanelY = Screen.height - panelHeight - margin;
            rightPanelY = leftPanelY;
        }

        if (panelHeight < 154f || panelWidth <= 0f)
        {
            return;
        }

        bool compactRows = panelHeight < 194f;
        float rowStart = compactRows ? 24f : 34f;
        float rowSpacing = compactRows ? 16f : 20f;

        Rect leftPanel = new Rect(margin, leftPanelY, panelWidth, panelHeight);
        float rightPanelX = stackVertically ? margin : Screen.width - margin - panelWidth;
        Rect rightPanel = new Rect(rightPanelX, rightPanelY, panelWidth, panelHeight);
        int rowFontSize = panelWidth < 220f ? 9 : (panelWidth < 300f ? 10 : 12);
        if (compactRows)
        {
            rowFontSize = Mathf.Min(rowFontSize, 9);
        }
        keyStyle.fontSize = rowFontSize;
        valueStyle.fontSize = rowFontSize;
        panelTitleStyle.fontSize = compactRows || panelWidth < 220f ? 9 : (panelWidth < 300f ? 11 : 13);

        DrawPanel(leftPanel);
        DrawPanel(rightPanel);
        GUI.Label(new Rect(leftPanel.x + 14f, leftPanel.y + (compactRows ? 3f : 7f), leftPanel.width - 24f, compactRows ? 18f : 22f), "ДВИЖЕНИЕ", panelTitleStyle);
        GUI.Label(new Rect(rightPanel.x + 14f, rightPanel.y + (compactRows ? 3f : 7f), rightPanel.width - 24f, compactRows ? 18f : 22f), "МАГИЯ И БОЙ", panelTitleStyle);

        DrawControlRow(leftPanel, rowStart, "W A S D", "передвижение");
        DrawControlRow(leftPanel, rowStart + rowSpacing, "SHIFT", "бег · анимация");
        DrawControlRow(leftPanel, rowStart + rowSpacing * 2f, "ПКМ + мышь", "обзор камеры");
        DrawControlRow(leftPanel, rowStart + rowSpacing * 3f, "TAB", "переключить полёт");
        DrawControlRow(leftPanel, rowStart + rowSpacing * 4f, "SPACE / CTRL", "держать: вверх / вниз в полёте");
        DrawControlRow(leftPanel, rowStart + rowSpacing * 5f, "SPACE", "прыжок на земле");
        string dodgeStatus = player.IsPerfectDodgeCounterActive
            ? "PERFECT DODGE · ЛКМ (" + player.PerfectDodgeCounterRemaining.ToString("0.0") + "с)"
            : (player.IsDodging
                ? (player.IsFairyFormActive ? "рывок феи" : "короткий рывок")
                : (!player.IsDodgeReady
                    ? "готов через " + player.DodgeCooldownRemaining.ToString("0.0") + "с"
                    : (player.IsFairyFormActive ? "рывок феи · perfect тайминг" : "уклон · perfect тайминг")));
        DrawControlRow(leftPanel, rowStart + rowSpacing * 6f, "Q", dodgeStatus);

        DrawControlRow(rightPanel, rowStart, "1 / 2", "1 = Фая · 2 = Анна");
        DrawControlRow(rightPanel, rowStart + rowSpacing, "T", "трансформация Фаи в фею");
        DrawControlRow(rightPanel, rowStart + rowSpacing * 2f, "ЛКМ", "атака / быстрый импульс");
        DrawControlRow(rightPanel, rowStart + rowSpacing * 3f, "4", "альтернативный импульс / комбо");
        string chargeStatus = abilities != null && abilities.IsChargingAttack
            ? "стадия " + abilities.ChargeStage + "/3 · " + abilities.ChargeStageName + " · " +
                Mathf.RoundToInt(abilities.ChargeProgress * 100f) + "%"
            : (player.IsFairyFormActive ? "заряд до 3 стадий · макс. 2,5 с" : "заряд доступен в форме феи");
        DrawControlRow(rightPanel, rowStart + rowSpacing * 4f, "УДЕРЖАТЬ ЛКМ", chargeStatus);
        DrawControlRow(rightPanel, rowStart + rowSpacing * 5f, "КОМБО", "Starfall → Twin → Astral Nova");
        DrawControlRow(rightPanel, rowStart + rowSpacing * 6f, "R", "щит: 40 прочности, 8,5 с");
        string starRiftStatus = starRiftAbility == null || starRiftAbility.IsReady
            ? "Звёздный разлом · ГОТОВ"
            : "перезарядка · " + starRiftAbility.CooldownRemaining.ToString("0.0") + "с";
        DrawControlRow(rightPanel, rowStart + rowSpacing * 7f, "E", starRiftStatus);
        DrawControlRow(rightPanel, rowStart + rowSpacing * 8f, "LEFT ALT", "воздушный рывок");
    }

    private void DrawPanel(Rect rect)
    {
        GUI.DrawTexture(rect, panelTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.y, 3f, rect.height), accentTexture);
    }

    private void DrawControlRow(Rect panel, float y, string key, string description)
    {
        float keyWidth = Mathf.Min(Mathf.Clamp(panel.width * 0.31f, 68f, 112f), Mathf.Max(0f, panel.width - 28f));
        float keyX = panel.x + 14f;
        float descriptionX = keyX + keyWidth + 4f;
        float descriptionWidth = Mathf.Max(0f, panel.x + panel.width - 12f - descriptionX);
        float rowHeight = panel.height < 160f ? 14f : 19f;
        GUI.Label(new Rect(keyX, panel.y + y, keyWidth, rowHeight), key, keyStyle);
        GUI.Label(new Rect(descriptionX, panel.y + y, descriptionWidth, rowHeight), description, valueStyle);
    }

    private void EnsureStyles()
    {
        if (titleStyle != null)
        {
            return;
        }

        titleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 23,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };
        titleStyle.normal.textColor = new Color(0.91f, 0.99f, 0.96f, 1f);

        captionStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 10,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };
        captionStyle.normal.textColor = new Color(0.58f, 0.77f, 0.77f, 1f);

        panelTitleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };
        panelTitleStyle.normal.textColor = new Color(0.60f, 0.94f, 0.85f, 1f);

        keyStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };
        keyStyle.normal.textColor = new Color(0.77f, 0.94f, 0.91f, 1f);

        valueStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            alignment = TextAnchor.MiddleLeft
        };
        valueStyle.normal.textColor = new Color(0.84f, 0.89f, 0.88f, 1f);

        statusStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };
        statusStyle.normal.textColor = new Color(0.88f, 0.94f, 0.92f, 1f);

        healthLabelStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 10,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleLeft
        };
        healthLabelStyle.normal.textColor = new Color(0.62f, 0.83f, 0.82f, 1f);

        healthValueStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 10,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleRight
        };
        healthValueStyle.normal.textColor = new Color(0.91f, 0.98f, 0.96f, 1f);

        enemyNameStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 10,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        enemyNameStyle.normal.textColor = new Color(1f, 0.91f, 0.95f, 1f);

        targetLockStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 10,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        targetLockStyle.normal.textColor = new Color(1f, 0.72f, 0.84f, 0.98f);

        cinematicTitleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        cinematicTitleStyle.normal.textColor = new Color(0.91f, 0.99f, 0.96f, 1f);

        perfectDodgeStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 24,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        perfectDodgeStyle.normal.textColor = new Color(0.85f, 0.66f, 1f, 1f);

        perfectDodgeHintStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        perfectDodgeHintStyle.normal.textColor = new Color(0.78f, 0.68f, 1f, 1f);
    }

    private Texture2D MakePerfectDodgeVignette()
    {
        const int size = 64;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "FAYA Perfect Dodge Vignette",
            hideFlags = HideFlags.HideAndDontSave,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            float normalizedY = Mathf.Abs(((y + 0.5f) / size) * 2f - 1f);
            for (int x = 0; x < size; x++)
            {
                float normalizedX = Mathf.Abs(((x + 0.5f) / size) * 2f - 1f);
                float edge = Mathf.Max(normalizedX, normalizedY);
                float alpha = Mathf.SmoothStep(0.32f, 1f, edge) * 0.14f;
                pixels[y * size + x] = new Color(0.36f, 0.10f, 0.70f, alpha);
            }
        }
        texture.SetPixels(pixels);
        texture.Apply();
        return texture;
    }

    private Texture2D MakeTexture(Color color)
    {
        Texture2D texture = new Texture2D(1, 1, TextureFormat.RGBA32, false)
        {
            hideFlags = HideFlags.HideAndDontSave
        };
        texture.SetPixel(0, 0, color);
        texture.Apply();
        return texture;
    }

    private void OnDestroy()
    {
        if (panelTexture != null)
        {
            Destroy(panelTexture);
        }

        if (accentTexture != null)
        {
            Destroy(accentTexture);
        }

        if (perfectDodgeVignetteTexture != null)
        {
            Destroy(perfectDodgeVignetteTexture);
        }
    }
}
