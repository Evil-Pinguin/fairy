using UnityEngine;

/// <summary>
/// Lightweight in-game help and flight/magic status display, drawn with Unity's built-in IMGUI.
/// </summary>
public sealed class GameHUD : MonoBehaviour
{
    [SerializeField] private Player player;

    private FairyMagic abilities;
    private BattleDirector battleDirector;
    private CombatHealth playerHealth;
    private Texture2D panelTexture;
    private Texture2D accentTexture;
    private GUIStyle titleStyle;
    private GUIStyle captionStyle;
    private GUIStyle panelTitleStyle;
    private GUIStyle keyStyle;
    private GUIStyle valueStyle;
    private GUIStyle statusStyle;
    private GUIStyle healthLabelStyle;
    private GUIStyle healthValueStyle;
    private GUIStyle enemyNameStyle;
    private GUIStyle cinematicTitleStyle;

    private void Awake()
    {
        if (player == null)
        {
            player = FindObjectOfType<Player>();
        }

        if (player != null)
        {
            abilities = player.GetComponent<FairyMagic>();
        }

        panelTexture = MakeTexture(new Color(0.035f, 0.065f, 0.085f, 0.88f));
        accentTexture = MakeTexture(new Color(0.40f, 0.91f, 0.81f, 1f));
    }

    private void Start()
    {
        if (player != null)
        {
            playerHealth = player.GetComponent<CombatHealth>();
        }
        battleDirector = FindObjectOfType<BattleDirector>();
    }

    private void OnGUI()
    {
        if (player == null)
        {
            return;
        }

        EnsureStyles();
        GUI.depth = 0;

        const float margin = 24f;
        Rect identityRect = new Rect(margin, margin, 250f, 72f);
        DrawPanel(identityRect);
        GUI.Label(new Rect(identityRect.x + 16f, identityRect.y + 7f, 220f, 31f), "F A Y A", titleStyle);
        GUI.Label(new Rect(identityRect.x + 17f, identityRect.y + 39f, 224f, 20f), "ДОЛИНА ИСКР  /  ПРОТОТИП", captionStyle);
        DrawPlayerHealthPanel(margin, margin + 82f);

        Rect statusRect = new Rect(Screen.width - 244f, margin, 220f, 74f);
        DrawPanel(statusRect);
        Color stateColor = player.IsFlying || player.IsFairyFormActive
            ? new Color(0.43f, 0.96f, 0.84f, 1f)
            : new Color(0.83f, 0.88f, 0.88f, 1f);
        GUI.color = stateColor;
        GUI.DrawTexture(new Rect(statusRect.x + 16f, statusRect.y + 17f, 9f, 9f), accentTexture);
        GUI.color = Color.white;
        string formStatus = player.IsFlying
            ? "В ПОЛЁТЕ"
            : player.IsFairyFormActive ? "ФОРМА ФЕИ" : "ФОРМА ЧЕЛОВЕКА";
        GUI.Label(new Rect(statusRect.x + 36f, statusRect.y + 9f, 170f, 26f), formStatus, statusStyle);
        GUI.Label(new Rect(statusRect.x + 36f, statusRect.y + 40f, 172f, 20f),
            "ШАР: " + (abilities != null ? abilities.OrbStatus : "—"), captionStyle);

        DrawEnemyHealthBar();
        if (battleDirector != null && battleDirector.IsCutscenePlaying)
        {
            DrawCutsceneCaption();
        }
        else if (battleDirector != null && (battleDirector.IsPlayerDefeated || battleDirector.IsEnemyDefeated))
        {
            DrawBattleOutcome();
        }

        if (battleDirector == null || (!battleDirector.IsCutscenePlaying &&
            !battleDirector.IsPlayerDefeated && !battleDirector.IsEnemyDefeated))
        {
            const float controlsWidth = 420f;
            const float controlsHeight = 245f;
            Rect controlsRect = new Rect(margin, Screen.height - controlsHeight - margin, controlsWidth, controlsHeight);
            DrawPanel(controlsRect);
            GUI.Label(new Rect(controlsRect.x + 17f, controlsRect.y + 9f, 350f, 24f), "УПРАВЛЕНИЕ И МАГИЯ", panelTitleStyle);

            DrawControlRow(controlsRect, 40f, "W A S D", "передвижение");
            DrawControlRow(controlsRect, 59f, "SHIFT", "ускорение / лёгкий бег");
            DrawControlRow(controlsRect, 78f, "TAB", "полёт доступен только фее");
            DrawControlRow(controlsRect, 97f, "E / CTRL", "вверх / вниз в полёте");
            DrawControlRow(controlsRect, 116f, "SPACE", "прыжок / держать, отпустить — удар");
            DrawControlRow(controlsRect, 135f, "ПКМ + мышь", "обзор камеры");
            DrawControlRow(controlsRect, 154f, "2", "призвать / убрать шар");
            DrawControlRow(controlsRect, 173f, "ЛКМ", "бросить / направить шар");
            DrawControlRow(controlsRect, 192f, "4", "магический импульс");
            DrawControlRow(controlsRect, 211f, "T", "превращение в фею");
        }
    }

    private void DrawPlayerHealthPanel(float x, float y)
    {
        if (playerHealth == null)
        {
            return;
        }

        Rect panel = new Rect(x, y, 250f, 58f);
        DrawPanel(panel);
        GUI.Label(new Rect(panel.x + 14f, panel.y + 5f, 120f, 18f), "ЗДОРОВЬЕ", healthLabelStyle);
        GUI.Label(new Rect(panel.x + 138f, panel.y + 5f, 96f, 18f),
            Mathf.CeilToInt(playerHealth.CurrentHealth) + " / " + Mathf.CeilToInt(playerHealth.MaxHealth),
            healthValueStyle);
        DrawHealthTrack(new Rect(panel.x + 14f, panel.y + 31f, 220f, 12f), playerHealth.NormalizedHealth,
            new Color(0.34f, 0.90f, 0.76f, 1f));
    }

    private void DrawEnemyHealthBar()
    {
        if (battleDirector == null || battleDirector.Enemy == null || battleDirector.EnemyHealth == null)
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

        Rect panel = new Rect(screenPoint.x - 76f, Screen.height - screenPoint.y - 38f, 152f, 36f);
        DrawPanel(panel);
        GUI.Label(new Rect(panel.x + 7f, panel.y + 1f, panel.width - 14f, 17f), "MISS GALAXY", enemyNameStyle);
        DrawHealthTrack(new Rect(panel.x + 10f, panel.y + 22f, panel.width - 20f, 8f),
            battleDirector.EnemyHealth.NormalizedHealth, new Color(0.97f, 0.40f, 0.61f, 1f));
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

    private void DrawCutsceneCaption()
    {
        string caption = battleDirector.CutsceneCaption;
        string subtitle = caption == "FAYA" ? "ПРИГОТОВЬСЯ К БОЮ" : "НОВАЯ УГРОЗА";
        Rect panel = new Rect(Screen.width * 0.5f - 175f, Screen.height - 91f, 350f, 58f);
        DrawPanel(panel);
        GUI.Label(new Rect(panel.x + 12f, panel.y + 4f, panel.width - 24f, 27f), caption, cinematicTitleStyle);
        GUI.Label(new Rect(panel.x + 12f, panel.y + 32f, panel.width - 24f, 18f), subtitle, captionStyle);
    }

    private void DrawBattleOutcome()
    {
        string title = battleDirector.IsEnemyDefeated ? "MISS GALAXY ПОВЕРЖЕНА" : "FAYA ПОВЕРЖЕНА";
        string subtitle = battleDirector.IsEnemyDefeated ? "ПОБЕДА" : "БОЙ ОКОНЧЕН";
        Rect panel = new Rect(Screen.width * 0.5f - 195f, Screen.height * 0.5f - 38f, 390f, 76f);
        DrawPanel(panel);
        GUI.Label(new Rect(panel.x + 14f, panel.y + 8f, panel.width - 28f, 30f), title, cinematicTitleStyle);
        GUI.Label(new Rect(panel.x + 14f, panel.y + 41f, panel.width - 28f, 20f), subtitle, captionStyle);
    }

    private void DrawPanel(Rect rect)
    {
        GUI.DrawTexture(rect, panelTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.y, 3f, rect.height), accentTexture);
    }

    private void DrawControlRow(Rect panel, float y, string key, string description)
    {
        GUI.Label(new Rect(panel.x + 18f, panel.y + y, 115f, 20f), key, keyStyle);
        GUI.Label(new Rect(panel.x + 133f, panel.y + y, 275f, 20f), description, valueStyle);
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

        cinematicTitleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 16,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        cinematicTitleStyle.normal.textColor = new Color(0.91f, 0.99f, 0.96f, 1f);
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
    }
}
