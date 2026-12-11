using UnityEngine;
using UnityEngine.UI;

public sealed class CombatFeedbackUI : MonoBehaviour
{
    private Player player;
    private BattleDirector battleDirector;
    private DarkFayaEncounter darkEncounter;
    private DialogueManager dialogueManager;
    private RectTransform warningPanel;
    private Text warningText;
    private Text perfectText;
    private Text counterText;
    private CanvasGroup perfectGroup;
    private CanvasGroup counterGroup;
    private bool initialized;

    public void Initialize(Transform parent, Player target, BattleDirector battle, DarkFayaEncounter dark, DialogueManager dialogue)
    {
        if (initialized) return;
        initialized = true;
        player = target;
        battleDirector = battle;
        darkEncounter = dark;
        dialogueManager = dialogue;

        warningPanel = FayaUIFactory.CreatePanel("Combat Warning Panel", parent,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -142f), new Vector2(510f, 44f), new Color(16f / 255f, 27f / 255f, 53f / 255f, 0.72f));
        FayaUIFactory.CreateGradientOverlay(warningPanel,
            new Color(0.27f, 0.22f, 0.42f, 0.36f), new Color(0.05f, 0.07f, 0.17f, 0.58f));
        warningText = FayaUIFactory.CreateText("Combat Warning Text", warningPanel,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-22f, -8f),
            13, new Color(1f, 0.78f, 0.82f, 1f), TextAnchor.MiddleCenter);
        warningText.fontStyle = FontStyle.Bold;

        perfectText = FayaUIFactory.CreateText("Perfect Dodge Feedback", parent,
            new Vector2(0.5f, 0.66f), new Vector2(0.5f, 0.66f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 0f), new Vector2(440f, 42f), 25, new Color(0.85f, 0.76f, 1f, 1f), TextAnchor.MiddleCenter);
        perfectText.text = "PERFECT DODGE";
        perfectText.fontStyle = FontStyle.Bold;
        counterText = FayaUIFactory.CreateText("Perfect Dodge Counter Hint", parent,
            new Vector2(0.5f, 0.66f), new Vector2(0.5f, 0.66f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, -27f), new Vector2(440f, 22f), 12, new Color(0.78f, 0.72f, 1f, 1f), TextAnchor.MiddleCenter);
        perfectGroup = perfectText.gameObject.AddComponent<CanvasGroup>();
        counterGroup = counterText.gameObject.AddComponent<CanvasGroup>();
        counterGroup.alpha = 0f;
        perfectGroup.alpha = 0f;
        warningPanel.gameObject.SetActive(false);
        perfectText.gameObject.SetActive(false);
        counterText.gameObject.SetActive(false);
    }

    public void SetVisible(bool visible)
    {
        if (warningPanel != null) warningPanel.gameObject.SetActive(visible);
        if (perfectText != null) perfectText.gameObject.SetActive(visible && player != null && player.PerfectDodgeFeedbackStrength > 0f);
    }

    private void Update()
    {
        if (!initialized || player == null) return;
        bool dialogue = dialogueManager != null && dialogueManager.IsDialogueActive;
        bool cutscene = (battleDirector != null && battleDirector.IsCutscenePlaying) ||
            (darkEncounter != null && darkEncounter.IsCutscenePlaying);
        if (dialogue)
        {
            warningPanel.gameObject.SetActive(false);
            perfectText.gameObject.SetActive(false);
            counterText.gameObject.SetActive(false);
            return;
        }

        EnemyAgent enemy = battleDirector != null ? battleDirector.Enemy : null;
        DarkFayaAgent boss = darkEncounter != null ? darkEncounter.ActiveBoss : null;
        bool darkWarning = !cutscene && boss != null && boss.IsAttackWarning;
        bool enemyWarning = !cutscene && enemy != null && enemy.IsAreaAttackWarning;
        warningPanel.gameObject.SetActive(darkWarning || enemyWarning);
        if (darkWarning)
        {
            warningText.text = boss.AttackWarningName + " · УКЛОНИТЕСЬ  " + boss.AttackWarningRemaining.ToString("0.0") + "с";
            warningText.color = new Color(1f, 0.68f, 0.94f, 0.9f + Mathf.Sin(Time.unscaledTime * 12f) * 0.1f);
        }
        else if (enemyWarning)
        {
            warningText.text = "МОЩНЫЙ УДАР · ВЫЙДИТЕ ИЗ КРАСНОЙ ЗОНЫ  " + enemy.AreaAttackWarningRemaining.ToString("0.0") + "с";
            warningText.color = new Color(1f, 0.72f, 0.7f, 0.9f + Mathf.Sin(Time.unscaledTime * 12f) * 0.1f);
        }

        float strength = player.PerfectDodgeFeedbackStrength;
        bool showPerfect = !cutscene && strength > 0.01f;
        perfectText.gameObject.SetActive(showPerfect);
        counterText.gameObject.SetActive(showPerfect && player.IsPerfectDodgeCounterActive);
        perfectGroup.alpha = strength;
        counterGroup.alpha = strength;
        if (player.IsPerfectDodgeCounterActive)
            counterText.text = "ЛКМ · КОНТРАТАКА · " + player.PerfectDodgeCounterRemaining.ToString("0.0") + "с";
    }
}
