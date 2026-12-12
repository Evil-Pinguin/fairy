using UnityEngine;

/// <summary>
/// Coordinates the modular Celestial UGUI HUD and preserves world-space combat/story overlays.
/// </summary>
public sealed class GameHUD : MonoBehaviour
{
    private const float BattleOutcomeDisplaySeconds = 3f;

    [SerializeField] private Player player;
    [SerializeField] private DialogueManager dialogueManager;

    private BattleDirector battleDirector;
    private DarkFayaEncounter darkFayaEncounter;
    private TargetLockOn targetLockOn;
    private string activeOutcomeKey = string.Empty;
    private float battleOutcomeVisibleUntil;
    private Texture2D panelTexture;
    private Texture2D accentTexture;
    private GUIStyle captionStyle;
    private GUIStyle enemyNameStyle;
    private GUIStyle targetLockStyle;
    private GUIStyle cinematicTitleStyle;

    private AbilitySlotUI abilitySlotUI;
    private UltimateMeterUI ultimateMeterUI;\n    private CharacterProgressionUI progressionUI;

    private void Awake()
    {
        if (player == null) player = FindObjectOfType<Player>();
        if (player != null) targetLockOn = player.GetComponent<TargetLockOn>();

        panelTexture = MakeTexture(new Color(16f / 255f, 27f / 255f, 53f / 255f, 0.78f));
        accentTexture = MakeTexture(new Color(130f / 255f, 155f / 255f, 206f / 255f, 1f));
    }

    private void Start()
    {
        battleDirector = FindObjectOfType<BattleDirector>();
        darkFayaEncounter = FindObjectOfType<DarkFayaEncounter>();
        if (dialogueManager == null) dialogueManager = DialogueManager.Instance;
        if (dialogueManager == null) dialogueManager = FindObjectOfType<DialogueManager>();
        if (player == null) return;

        Canvas effectsCanvas = FayaUIFactory.CreateCanvas("FAYA Celestial Effects Canvas", transform, 90);
        CelestialEffects effects = GetComponent<CelestialEffects>();
        if (effects == null) effects = gameObject.AddComponent<CelestialEffects>();
        effects.Initialize(effectsCanvas.transform, player);

        Canvas hudCanvas = FayaUIFactory.CreateCanvas("FAYA Celestial HUD Canvas", transform, 100);
        HealthBarUI healthUI = GetComponent<HealthBarUI>();
        if (healthUI == null) healthUI = gameObject.AddComponent<HealthBarUI>();
        healthUI.Initialize(hudCanvas.transform, player);

        AbilitySlotUI abilityUI = GetComponent<AbilitySlotUI>();
        if (abilityUI == null) abilityUI = gameObject.AddComponent<AbilitySlotUI>();
        abilityUI.Initialize(hudCanvas.transform, player);
        abilitySlotUI = abilityUI;

        UltimateMeterUI ultimateUI = GetComponent<UltimateMeterUI>();
        if (ultimateUI == null) ultimateUI = gameObject.AddComponent<UltimateMeterUI>();
        ultimateUI.Initialize(hudCanvas.transform, player);
        ultimateMeterUI = ultimateUI;\n\n        progressionUI = GetComponent<CharacterProgressionUI>();\n        if (progressionUI == null) progressionUI = gameObject.AddComponent<CharacterProgressionUI>();\n        progressionUI.Initialize(hudCanvas.transform, player);

        CombatFeedbackUI feedbackUI = GetComponent<CombatFeedbackUI>();
        if (feedbackUI == null) feedbackUI = gameObject.AddComponent<CombatFeedbackUI>();
        feedbackUI.Initialize(hudCanvas.transform, player, battleDirector, darkFayaEncounter, dialogueManager);
    }

    private bool IsDialogueActive
    {
        get
        {
            if (dialogueManager == null) dialogueManager = DialogueManager.Instance;
            return dialogueManager != null && dialogueManager.IsDialogueActive;
        }
    }

    private void Update()
    {
        string nextOutcomeKey = string.Empty;
        if (battleDirector != null && battleDirector.IsPlayerDefeated)
            nextOutcomeKey = "miss-galaxy-player-defeated";
        else if (battleDirector != null && battleDirector.IsEnemyDefeated)
            nextOutcomeKey = "miss-galaxy-defeated";
        else if (darkFayaEncounter != null && darkFayaEncounter.IsOutcomeVisible)
            nextOutcomeKey = darkFayaEncounter.IsBossDefeated ? "dark-faya-defeated" : "dark-faya-player-defeated";

        bool dialogueActive = IsDialogueActive;
        bool cutsceneActive = (battleDirector != null && battleDirector.IsCutscenePlaying) ||
            (darkFayaEncounter != null && darkFayaEncounter.IsCutscenePlaying);
        if (abilitySlotUI != null) abilitySlotUI.SetVisible(!dialogueActive && !cutsceneActive);
        if (ultimateMeterUI != null) ultimateMeterUI.SetVisible(!dialogueActive);\n        if (progressionUI != null) progressionUI.SetHudVisible(!dialogueActive && !cutsceneActive);

        if (nextOutcomeKey != activeOutcomeKey)
        {
            activeOutcomeKey = nextOutcomeKey;
            if (!string.IsNullOrEmpty(activeOutcomeKey))
                battleOutcomeVisibleUntil = Time.unscaledTime + BattleOutcomeDisplaySeconds;
        }
    }

    private void OnGUI()
    {
        if (player == null || IsDialogueActive) return;
        EnsureStyles();
        GUI.depth = 0;

        DrawEnemyHealthBar();
        DrawDarkFayaHealthBar();
        DrawTargetLockMarker();

        bool outcomeVisible = !string.IsNullOrEmpty(activeOutcomeKey) &&
            Time.unscaledTime < battleOutcomeVisibleUntil;
        bool cutscenePlaying = (battleDirector != null && battleDirector.IsCutscenePlaying) ||
            (darkFayaEncounter != null && darkFayaEncounter.IsCutscenePlaying);

        if (cutscenePlaying)
            DrawCutsceneCaption(Mathf.Clamp(Screen.width * 0.03f, 12f, 24f));
        else if (outcomeVisible)
            DrawBattleOutcome(Mathf.Clamp(Screen.width * 0.03f, 12f, 24f));
    }

    private void DrawEnemyHealthBar()
    {
        if (darkFayaEncounter != null && darkFayaEncounter.IsEncounterStarted &&
            (battleDirector == null || !battleDirector.IsBattleActive))
            return;
        if (battleDirector == null || battleDirector.Enemy == null ||
            battleDirector.EnemyHealth == null || !battleDirector.EnemyHealth.IsAlive)
            return;

        Camera viewCamera = Camera.main;
        if (viewCamera == null) return;
        Vector3 screenPoint = viewCamera.WorldToScreenPoint(battleDirector.Enemy.HealthBarAnchor);
        if (screenPoint.z <= 0f || screenPoint.x < 0f || screenPoint.x > Screen.width ||
            screenPoint.y < 0f || screenPoint.y > Screen.height) return;

        float width = Mathf.Min(152f, Mathf.Max(1f, Screen.width - 16f));
        float x = Mathf.Clamp(screenPoint.x - width * 0.5f, 8f, Mathf.Max(8f, Screen.width - width - 8f));
        float y = Mathf.Clamp(Screen.height - screenPoint.y - 38f, 8f, Mathf.Max(8f, Screen.height - 44f));
        Rect panel = new Rect(x, y, width, 36f);
        DrawPanel(panel);
        string title = battleDirector.Enemy.IsPhaseTwo ? "MISS GALAXY  ·  ФАЗА II" : "MISS GALAXY";
        GUI.Label(new Rect(panel.x + 7f, panel.y + 1f, panel.width - 14f, 17f), title, enemyNameStyle);
        DrawHealthTrack(new Rect(panel.x + 10f, panel.y + 22f, panel.width - 20f, 8f),
            battleDirector.EnemyHealth.NormalizedHealth, new Color(0.97f, 0.56f, 0.72f, 1f));
    }

    private void DrawDarkFayaHealthBar()
    {
        DarkFayaAgent boss = darkFayaEncounter != null ? darkFayaEncounter.ActiveBoss : null;
        if (boss == null || boss.Health == null || !boss.Health.IsAlive || !boss.IsCombatActive) return;

        Camera viewCamera = Camera.main;
        if (viewCamera == null) return;
        Vector3 screenPoint = viewCamera.WorldToScreenPoint(boss.HealthBarAnchor);
        if (screenPoint.z <= 0f || screenPoint.x < 0f || screenPoint.x > Screen.width ||
            screenPoint.y < 0f || screenPoint.y > Screen.height) return;

        float width = Mathf.Min(170f, Mathf.Max(1f, Screen.width - 16f));
        float x = Mathf.Clamp(screenPoint.x - width * 0.5f, 8f, Mathf.Max(8f, Screen.width - width - 8f));
        float y = Mathf.Clamp(Screen.height - screenPoint.y - 38f, 8f, Mathf.Max(8f, Screen.height - 44f));
        Rect panel = new Rect(x, y, width, 36f);
        DrawPanel(panel);
        string title = boss.IsPhaseTwo ? "DARK FAYA  ·  ФАЗА II" : "DARK FAYA";
        GUI.Label(new Rect(panel.x + 7f, panel.y + 1f, panel.width - 14f, 17f), title, enemyNameStyle);
        DrawHealthTrack(new Rect(panel.x + 10f, panel.y + 22f, panel.width - 20f, 8f),
            boss.Health.NormalizedHealth, new Color(0.82f, 0.45f, 0.96f, 1f));
    }

    private void DrawTargetLockMarker()
    {
        if (targetLockOn == null && player != null) targetLockOn = player.GetComponent<TargetLockOn>();
        Transform locked = targetLockOn != null ? targetLockOn.CurrentTargetTransform : null;
        bool darkTarget = targetLockOn != null && targetLockOn.CurrentDarkTarget != null;
        Camera viewCamera = Camera.main;
        if (viewCamera == null) return;

        bool battleInProgress = (battleDirector != null && battleDirector.IsBattleActive) ||
            (darkFayaEncounter != null && darkFayaEncounter.IsBossFightActive);
        if (battleInProgress) DrawAimCrosshair(locked != null);
        if (locked == null) return;

        Vector3 screenPoint = viewCamera.WorldToScreenPoint(targetLockOn.CurrentTargetFocusPoint);
        if (screenPoint.z <= 0f || screenPoint.x < 0f || screenPoint.x > Screen.width ||
            screenPoint.y < 0f || screenPoint.y > Screen.height) return;

        float x = screenPoint.x;
        float y = Screen.height - screenPoint.y;
        const float segment = 13f;
        const float thickness = 2.5f;
        const float inset = 8f;
        float pulse = 0.8f + 0.2f * Mathf.Sin(Time.unscaledTime * 8f);
        Color previous = GUI.color;
        GUI.color = darkTarget ? new Color(0.94f, 0.2f, 0.92f, pulse) : new Color(0.72f, 0.82f, 1f, pulse);

        GUI.DrawTexture(new Rect(x - inset - segment, y - inset - thickness * 0.5f, segment, thickness), accentTexture);
        GUI.DrawTexture(new Rect(x - inset - thickness * 0.5f, y - inset, thickness, segment), accentTexture);
        GUI.DrawTexture(new Rect(x + inset, y - inset - thickness * 0.5f, segment, thickness), accentTexture);
        GUI.DrawTexture(new Rect(x + inset - thickness * 0.5f, y - inset, thickness, segment), accentTexture);
        GUI.DrawTexture(new Rect(x - inset - segment, y + inset - thickness * 0.5f, segment, thickness), accentTexture);
        GUI.DrawTexture(new Rect(x - inset - thickness * 0.5f, y + inset - segment, thickness, segment), accentTexture);
        GUI.DrawTexture(new Rect(x + inset, y + inset - thickness * 0.5f, segment, thickness), accentTexture);
        GUI.DrawTexture(new Rect(x + inset - thickness * 0.5f, y + inset - segment, thickness, segment), accentTexture);

        targetLockStyle.fontSize = Screen.height < 420f ? 8 : 10;
        GUI.Label(new Rect(x - 76f, y + inset + segment + 2f, 152f, 18f),
            darkTarget ? "ТЕНЬ ЗАХВАЧЕНА" : "ЦЕЛЬ ЗАХВАЧЕНА", targetLockStyle);
        GUI.color = previous;
    }

    private void DrawAimCrosshair(bool locked)
    {
        const float gap = 4f;
        const float segment = 6f;
        const float thickness = 2f;
        float x = Screen.width * 0.5f;
        float y = Screen.height * 0.5f;
        Color previous = GUI.color;
        GUI.color = locked ? new Color(1f, 0.68f, 0.84f, 0.92f) : new Color(0.72f, 0.84f, 1f, 0.72f);
        GUI.DrawTexture(new Rect(x - gap - segment, y - thickness * 0.5f, segment, thickness), accentTexture);
        GUI.DrawTexture(new Rect(x + gap, y - thickness * 0.5f, segment, thickness), accentTexture);
        GUI.DrawTexture(new Rect(x - thickness * 0.5f, y - gap - segment, thickness, segment), accentTexture);
        GUI.DrawTexture(new Rect(x - thickness * 0.5f, y + gap, thickness, segment), accentTexture);
        GUI.color = previous;
    }

    private void DrawHealthTrack(Rect rect, float amount, Color fillColor)
    {
        GUI.DrawTexture(rect, panelTexture);
        float width = Mathf.Max(0f, (rect.width - 2f) * Mathf.Clamp01(amount));
        if (width <= 0f) return;
        Color previous = GUI.color;
        GUI.color = fillColor;
        GUI.DrawTexture(new Rect(rect.x + 1f, rect.y + 1f, width, rect.height - 2f), accentTexture);
        GUI.color = previous;
    }

    private void DrawCutsceneCaption(float margin)
    {
        cinematicTitleStyle.fontSize = Screen.height < 420f ? 14 : 16;
        bool darkCutscene = darkFayaEncounter != null && darkFayaEncounter.IsCutscenePlaying;
        string caption = darkCutscene ? darkFayaEncounter.CutsceneCaption :
            (battleDirector != null ? battleDirector.CutsceneCaption : string.Empty);
        string subtitle = darkCutscene ? "ТЁМНОЕ ОТРАЖЕНИЕ ПРОБУДИЛОСЬ" :
            (caption == "FAYA" ? "ПРИГОТОВЬСЯ К БОЮ" : "НОВАЯ УГРОЗА");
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
            case "miss-galaxy-player-defeated": title = "FAYA ПОВЕРЖЕНА"; subtitle = "ПОРАЖЕНИЕ"; break;
            case "miss-galaxy-defeated": title = "MISS GALAXY ПОВЕРЖЕНА"; subtitle = "ПОБЕДА"; break;
            case "dark-faya-defeated": title = "DARK FAYA ПОВЕРЖЕНА"; subtitle = "ПОБЕДА"; break;
            case "dark-faya-player-defeated": title = "FAYA ПОВЕРЖЕНА"; subtitle = "ПОРАЖЕНИЕ"; break;
            default: return;
        }

        float width = Mathf.Min(390f, Screen.width - 2f * margin);
        Rect panel = new Rect((Screen.width - width) * 0.5f, Screen.height * 0.5f - 38f, width, 76f);
        cinematicTitleStyle.fontSize = width < 350f ? 12 : 16;
        DrawPanel(panel);
        GUI.Label(new Rect(panel.x + 14f, panel.y + 8f, panel.width - 28f, 30f), title, cinematicTitleStyle);
        GUI.Label(new Rect(panel.x + 14f, panel.y + 41f, panel.width - 28f, 20f), subtitle, captionStyle);
    }

    private void DrawPanel(Rect rect)
    {
        GUI.DrawTexture(rect, panelTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.y, 2f, rect.height), accentTexture);
    }

    private void EnsureStyles()
    {
        if (captionStyle != null) return;
        captionStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 10,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        captionStyle.normal.textColor = new Color(0.82f, 0.84f, 0.94f, 1f);

        enemyNameStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 10,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        enemyNameStyle.normal.textColor = new Color(0.94f, 0.94f, 1f, 1f);

        targetLockStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 10,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        targetLockStyle.normal.textColor = new Color(0.88f, 0.86f, 1f, 0.98f);

        cinematicTitleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        cinematicTitleStyle.normal.textColor = new Color(0.92f, 0.92f, 1f, 1f);
    }

    private Texture2D MakeTexture(Color color)
    {
        Texture2D texture = new Texture2D(1, 1, TextureFormat.RGBA32, false)
        {
            hideFlags = HideFlags.HideAndDontSave,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        texture.SetPixel(0, 0, color);
        texture.Apply();
        return texture;
    }

    private void OnDestroy()
    {
        if (panelTexture != null) Destroy(panelTexture);
        if (accentTexture != null) Destroy(accentTexture);
    }
}
