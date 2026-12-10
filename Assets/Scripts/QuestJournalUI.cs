using System.Text;
using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(100)]
public sealed class QuestJournalUI : MonoBehaviour
{
    [SerializeField] private KeyCode toggleKey = KeyCode.J;
    [SerializeField] private QuestManager questManager;
    [SerializeField] private DialogueManager dialogueManager;

    private Canvas canvas;
    private RectTransform trackerPanel;
    private Text trackerText;
    private RectTransform journalPanel;
    private Text journalText;
    private RectTransform notificationPanel;
    private Text notificationText;
    private float nextRefreshTime;
    private bool isOpen;
    private bool dialogueVisibilitySuppressed;
    private bool trackerVisibleBeforeDialogue;
    private bool notificationVisibleBeforeDialogue;
    private bool journalVisibleBeforeDialogue;

    public bool IsOpen => isOpen;

    private void Awake()
    {
        EnsureUI();
        ResolveSystems();
    }

    private void Start()
    {
        ResolveSystems();
        Refresh();
    }

    private void Update()
    {
        ResolveSystems();
        SynchronizeDialogueVisibility();
        bool dialogueActive = dialogueManager != null && dialogueManager.IsDialogueActive;
        if (!dialogueActive && Input.GetKeyDown(toggleKey))
        {
            SetOpen(!isOpen);
        }

        if (Time.unscaledTime >= nextRefreshTime)
        {
            nextRefreshTime = Time.unscaledTime + 0.25f;
            Refresh();
        }

        if (questManager != null && notificationText != null)
        {
            bool showNotification = !dialogueActive && IsNotificationAvailable();
            if (showNotification)
            {
                notificationText.text = questManager.NotificationMessage;
            }
            notificationPanel.gameObject.SetActive(showNotification);
        }
    }

    public void SetOpen(bool open)
    {
        EnsureUI();
        ResolveSystems();
        if (open && dialogueManager != null && dialogueManager.IsDialogueActive)
        {
            return;
        }

        isOpen = open;
        journalPanel.gameObject.SetActive(isOpen);
        if (isOpen)
        {
            Refresh();
        }
    }

    /// <summary>Hides secondary quest UI during dialogue while preserving its prior visibility.</summary>
    public void SynchronizeDialogueVisibility()
    {
        EnsureUI();
        ResolveSystems();
        bool shouldSuppress = dialogueManager != null && dialogueManager.IsDialogueActive;
        if (shouldSuppress)
        {
            if (!dialogueVisibilitySuppressed)
            {
                trackerVisibleBeforeDialogue = IsActuallyVisible(trackerPanel);
                notificationVisibleBeforeDialogue = IsActuallyVisible(notificationPanel);
                journalVisibleBeforeDialogue = IsActuallyVisible(journalPanel);
                dialogueVisibilitySuppressed = true;
            }

            trackerPanel.gameObject.SetActive(false);
            notificationPanel.gameObject.SetActive(false);
            journalPanel.gameObject.SetActive(false);
            return;
        }

        if (!dialogueVisibilitySuppressed)
        {
            return;
        }

        Refresh();
        trackerPanel.gameObject.SetActive(
            trackerVisibleBeforeDialogue && questManager != null && trackerText != null &&
            !string.IsNullOrEmpty(trackerText.text));
        notificationPanel.gameObject.SetActive(notificationVisibleBeforeDialogue && IsNotificationAvailable());
        journalPanel.gameObject.SetActive(journalVisibleBeforeDialogue);
        isOpen = journalVisibleBeforeDialogue;
        dialogueVisibilitySuppressed = false;
    }

    private bool IsActuallyVisible(RectTransform panel)
    {
        return panel != null && panel.gameObject.activeInHierarchy && canvas != null && canvas.isActiveAndEnabled;
    }

    private bool IsNotificationAvailable()
    {
        return questManager != null && !string.IsNullOrEmpty(questManager.NotificationMessage) &&
            Time.unscaledTime < questManager.NotificationVisibleUntil;
    }

    private void ResolveSystems()
    {
        if (questManager == null)
        {
            questManager = QuestManager.Instance != null ? QuestManager.Instance : FindObjectOfType<QuestManager>();
        }
        if (dialogueManager == null)
        {
            dialogueManager = DialogueManager.Instance != null ? DialogueManager.Instance : FindObjectOfType<DialogueManager>();
        }
    }

    private void Refresh()
    {
        if (trackerText == null || journalText == null)
        {
            return;
        }
        if (questManager == null)
        {
            trackerPanel.gameObject.SetActive(false);
            journalText.text = "Система заданий не настроена.";
            return;
        }

        trackerText.text = BuildTrackerText();
        if (dialogueManager == null || !dialogueManager.IsDialogueActive)
        {
            trackerPanel.gameObject.SetActive(!string.IsNullOrEmpty(trackerText.text));
        }
        journalText.text = BuildJournalText();
    }

    private string BuildTrackerText()
    {
        StringBuilder builder = new StringBuilder();
        for (int i = 0; i < questManager.Definitions.Count; i++)
        {
            QuestData quest = questManager.Definitions[i];
            if (quest == null)
            {
                continue;
            }
            QuestStatus status = questManager.GetStatus(quest.questId);
            if (status != QuestStatus.Active && status != QuestStatus.Available)
            {
                continue;
            }

            if (builder.Length > 0)
            {
                builder.Append("\n\n");
            }
            builder.Append("<b>").Append(quest.title).Append("</b>\n");
            if (status == QuestStatus.Available)
            {
                builder.Append("Поговорите с ").Append(quest.giverDisplayName).Append(" и примите задание.");
                continue;
            }

            if (quest.objectives != null)
            {
                for (int objectiveIndex = 0; objectiveIndex < quest.objectives.Length; objectiveIndex++)
                {
                    QuestObjective objective = quest.objectives[objectiveIndex];
                    if (objective == null)
                    {
                        continue;
                    }
                    bool complete = questManager.IsObjectiveComplete(quest.questId, objective.objectiveId);
                    builder.Append(complete ? "<color=#73D6A2>✓</color> " : "<color=#8492A6>•</color> ")
                        .Append(objective.description).Append('\n');
                }
            }
        }
        return builder.ToString().TrimEnd();
    }

    private string BuildJournalText()
    {
        StringBuilder builder = new StringBuilder();
        builder.Append("<size=30><b>ЖУРНАЛ ЗАДАНИЙ</b></size>\n")
            .Append("<color=#84A0B8>J — закрыть</color>\n\n");

        bool hasVisibleQuest = false;
        for (int i = 0; i < questManager.Definitions.Count; i++)
        {
            QuestData quest = questManager.Definitions[i];
            if (quest == null)
            {
                continue;
            }
            QuestStatus status = questManager.GetStatus(quest.questId);
            if (status == QuestStatus.Locked)
            {
                continue;
            }

            hasVisibleQuest = true;
            string statusLabel = status == QuestStatus.Available ? "ДОСТУПНО" :
                status == QuestStatus.Active ? "ВЫПОЛНЯЕТСЯ" :
                status == QuestStatus.Completed ? "ВЫПОЛНЕНО" : "ПРОВАЛЕНО";
            builder.Append("<color=#72DDF2><b>").Append(quest.title).Append("</b></color>  ")
                .Append("<color=#E8B95D>").Append(statusLabel).Append("</color>\n");
            if (!string.IsNullOrEmpty(quest.description))
            {
                builder.Append("<color=#C0CBD8>").Append(quest.description).Append("</color>\n");
            }

            if (status == QuestStatus.Available)
            {
                builder.Append("  Поговорите с ").Append(quest.giverDisplayName).Append(" и выберите «Принять задание».\n");
            }
            else if (quest.objectives != null)
            {
                for (int objectiveIndex = 0; objectiveIndex < quest.objectives.Length; objectiveIndex++)
                {
                    QuestObjective objective = quest.objectives[objectiveIndex];
                    if (objective == null)
                    {
                        continue;
                    }
                    bool complete = questManager.IsObjectiveComplete(quest.questId, objective.objectiveId);
                    string marker = complete ? "<color=#73D6A2>✓</color>" : "<color=#8492A6>○</color>";
                    builder.Append("  ").Append(marker).Append("  ").Append(objective.description).Append('\n');
                }
            }
            builder.Append('\n');
        }

        if (!hasVisibleQuest)
        {
            builder.Append("Пока нет доступных заданий. Исследуйте мир и поговорите с персонажами.");
        }
        return builder.ToString();
    }

    private void EnsureUI()
    {
        if (canvas != null)
        {
            return;
        }

        canvas = FayaUIFactory.CreateCanvas("FAYA Quest Journal Canvas", transform, 180);
        Color panelColor = new Color(0.025f, 0.045f, 0.09f, 0.91f);
        trackerPanel = FayaUIFactory.CreatePanel(
            "Quest Tracker Panel", canvas.transform,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-28f, -174f), new Vector2(420f, 250f), panelColor);
        trackerText = FayaUIFactory.CreateText(
            "Quest Tracker Text", trackerPanel,
            Vector2.zero, Vector2.one, new Vector2(0f, 1f),
            new Vector2(18f, -14f), new Vector2(-36f, -28f), 18, new Color(0.91f, 0.95f, 1f, 1f), TextAnchor.UpperLeft);

        notificationPanel = FayaUIFactory.CreatePanel(
            "Quest Notification Panel", canvas.transform,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -34f), new Vector2(820f, 54f), new Color(0.035f, 0.13f, 0.17f, 0.96f));
        notificationText = FayaUIFactory.CreateText(
            "Quest Notification", notificationPanel,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(-28f, -8f), 19, new Color(0.48f, 0.92f, 1f, 1f), TextAnchor.MiddleCenter);
        notificationPanel.gameObject.SetActive(false);

        journalPanel = FayaUIFactory.CreatePanel(
            "Quest Journal Panel", canvas.transform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(1200f, 780f), new Color(0.02f, 0.04f, 0.075f, 0.97f));
        journalText = FayaUIFactory.CreateText(
            "Quest Journal Text", journalPanel,
            Vector2.zero, Vector2.one, new Vector2(0f, 1f),
            new Vector2(42f, -34f), new Vector2(-84f, -68f), 22, new Color(0.91f, 0.95f, 1f, 1f), TextAnchor.UpperLeft);
        journalPanel.gameObject.SetActive(false);
    }
}
