using System;
using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(-50)]
public sealed class QuestManager : MonoBehaviour
{
    [Serializable]
    private sealed class QuestProgress
    {
        public QuestStatus status;
        public readonly HashSet<string> completedObjectiveIds = new HashSet<string>(StringComparer.Ordinal);
    }

    [Serializable]
    private sealed class SavedQuestProgress
    {
        public string questId;
        public QuestStatus status;
        public List<string> completedObjectiveIds = new List<string>();
    }

    [Serializable]
    private sealed class SaveCollection
    {
        public List<SavedQuestProgress> quests = new List<SavedQuestProgress>();
    }

    // v2 intentionally starts a clean quest-progress slot. The previous v1 slot may contain
    // a stale MISS GALAXY completion from earlier quest-event logic; loading it would keep
    // Telimia on the completed dialogue branch after the event logic has been corrected.
    private const string SaveKey = "FAYA.QuestProgress.v2";

    public static QuestManager Instance { get; private set; }

    [SerializeField] private QuestData[] questDefinitions = new QuestData[0];

    private readonly Dictionary<string, QuestData> definitionsById = new Dictionary<string, QuestData>(StringComparer.Ordinal);
    private readonly Dictionary<string, QuestProgress> progressById = new Dictionary<string, QuestProgress>(StringComparer.Ordinal);
    private BattleDirector battleDirector;

    public event Action<QuestData, QuestStatus> QuestStatusChanged;
    public event Action<QuestData, QuestObjective> ObjectiveCompleted;
    public event Action<QuestData> QuestCompleted;

    public string NotificationMessage { get; private set; }
    public float NotificationVisibleUntil { get; private set; }
    public IList<QuestData> Definitions => questDefinitions;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
        LoadDefinitions();
        LoadProgress();
    }

    private void OnEnable()
    {
        if (Instance == this)
        {
            BindBattleDirector();
        }
    }

    private void Start()
    {
        BindBattleDirector();
        SyncKnownBattleState();
    }

    private void OnDisable()
    {
        UnbindBattleDirector();
    }

    private void OnDestroy()
    {
        UnbindBattleDirector();
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void LoadDefinitions()
    {
        if (questDefinitions == null || questDefinitions.Length == 0)
        {
            questDefinitions = Resources.LoadAll<QuestData>("Quests");
        }
        if (questDefinitions == null)
        {
            questDefinitions = new QuestData[0];
        }

        definitionsById.Clear();
        for (int i = 0; i < questDefinitions.Length; i++)
        {
            QuestData definition = questDefinitions[i];
            if (definition == null || string.IsNullOrEmpty(definition.questId))
            {
                continue;
            }
            if (definitionsById.ContainsKey(definition.questId))
            {
                Debug.LogWarning("Duplicate quest ID '" + definition.questId + "'. The first definition will be used.", definition);
                continue;
            }
            definitionsById.Add(definition.questId, definition);
        }
    }

    private void LoadProgress()
    {
        progressById.Clear();
        foreach (KeyValuePair<string, QuestData> pair in definitionsById)
        {
            QuestProgress progress = new QuestProgress { status = pair.Value.initialStatus };
            progressById.Add(pair.Key, progress);
        }

        if (!PlayerPrefs.HasKey(SaveKey))
        {
            return;
        }

        try
        {
            SaveCollection save = JsonUtility.FromJson<SaveCollection>(PlayerPrefs.GetString(SaveKey));
            if (save == null || save.quests == null)
            {
                return;
            }
            for (int i = 0; i < save.quests.Count; i++)
            {
                SavedQuestProgress saved = save.quests[i];
                if (saved == null || string.IsNullOrEmpty(saved.questId) || !progressById.ContainsKey(saved.questId))
                {
                    continue;
                }

                QuestProgress progress = progressById[saved.questId];
                progress.status = saved.status;
                progress.completedObjectiveIds.Clear();
                if (saved.completedObjectiveIds == null)
                {
                    continue;
                }
                for (int objectiveIndex = 0; objectiveIndex < saved.completedObjectiveIds.Count; objectiveIndex++)
                {
                    if (!string.IsNullOrEmpty(saved.completedObjectiveIds[objectiveIndex]))
                    {
                        progress.completedObjectiveIds.Add(saved.completedObjectiveIds[objectiveIndex]);
                    }
                }
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Could not load FAYA quest progress: " + exception.Message, this);
        }
    }

    private void SaveProgress()
    {
        SaveCollection save = new SaveCollection();
        foreach (KeyValuePair<string, QuestProgress> pair in progressById)
        {
            SavedQuestProgress saved = new SavedQuestProgress
            {
                questId = pair.Key,
                status = pair.Value.status
            };
            foreach (string objectiveId in pair.Value.completedObjectiveIds)
            {
                saved.completedObjectiveIds.Add(objectiveId);
            }
            save.quests.Add(saved);
        }
        PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(save));
        PlayerPrefs.Save();
    }

    private void BindBattleDirector()
    {
        BattleDirector found = FindObjectOfType<BattleDirector>();
        if (found == battleDirector)
        {
            return;
        }
        UnbindBattleDirector();
        battleDirector = found;
        if (battleDirector != null)
        {
            battleDirector.EnemyDiscovered += HandleEnemyDiscovered;
            battleDirector.EnemyDefeated += HandleEnemyDefeated;
        }
    }

    private void UnbindBattleDirector()
    {
        if (battleDirector != null)
        {
            battleDirector.EnemyDiscovered -= HandleEnemyDiscovered;
            battleDirector.EnemyDefeated -= HandleEnemyDefeated;
        }
        battleDirector = null;
    }

    private void SyncKnownBattleState()
    {
        if (battleDirector == null)
        {
            return;
        }
        if (battleDirector.HasEncounterStarted)
        {
            ReportEvent("battle.enemy.discovered", battleDirector.EncounterEnemyId);
        }
        if (battleDirector.IsEnemyDefeated)
        {
            ReportEvent("battle.enemy.defeated", battleDirector.EncounterEnemyId);
        }
    }

    private void HandleEnemyDiscovered(string enemyId)
    {
        ReportEvent("battle.enemy.discovered", enemyId);
    }

    private void HandleEnemyDefeated(string enemyId)
    {
        ReportEvent("battle.enemy.defeated", enemyId);
    }

    public QuestData FindDefinition(string questId)
    {
        QuestData definition;
        return !string.IsNullOrEmpty(questId) && definitionsById.TryGetValue(questId, out definition)
            ? definition
            : null;
    }

    public QuestStatus GetStatus(string questId)
    {
        QuestProgress progress;
        return !string.IsNullOrEmpty(questId) && progressById.TryGetValue(questId, out progress)
            ? progress.status
            : QuestStatus.Locked;
    }

    public bool IsObjectiveComplete(string questId, string objectiveId)
    {
        QuestProgress progress;
        return !string.IsNullOrEmpty(questId) && !string.IsNullOrEmpty(objectiveId) &&
            progressById.TryGetValue(questId, out progress) && progress.completedObjectiveIds.Contains(objectiveId);
    }

    public int GetCompletedObjectiveCount(string questId)
    {
        QuestProgress progress;
        return !string.IsNullOrEmpty(questId) && progressById.TryGetValue(questId, out progress)
            ? progress.completedObjectiveIds.Count
            : 0;
    }

    public void ReportNpcConversation(string npcId)
    {
        if (!string.IsNullOrEmpty(npcId))
        {
            ReportGameEvent("npc.conversation", npcId);
        }
    }

    /// <summary>Reports a real gameplay event to every active quest objective subscribed to its ID/source pair.</summary>
    public void ReportGameEvent(string eventId, string sourceId)
    {
        ReportEvent(eventId, sourceId);
    }

    public bool MakeAvailable(string questId)
    {
        QuestProgress progress;
        QuestData definition = FindDefinition(questId);
        if (definition == null || !progressById.TryGetValue(questId, out progress))
        {
            return false;
        }

        // Dialogue choices may be revisited after a save or a repeated conversation.
        // Availability is an idempotent state: an already available quest is still a valid result.
        if (progress.status == QuestStatus.Available)
        {
            return true;
        }
        if (progress.status != QuestStatus.Locked)
        {
            return false;
        }

        SetStatus(definition, progress, QuestStatus.Available);
        SetNotification("Новое задание доступно: " + definition.title);
        return true;
    }

    public bool AcceptQuest(string questId, string sourceNpcId)
    {
        QuestProgress progress;
        QuestData definition = FindDefinition(questId);
        if (definition == null || !progressById.TryGetValue(questId, out progress) || progress.status != QuestStatus.Available)
        {
            return false;
        }

        SetStatus(definition, progress, QuestStatus.Active);
        SetNotification("Задание принято: " + definition.title);

        // The acceptance is selected inside a conversation with the giver, so it is a real talk event.
        if (string.Equals(sourceNpcId, definition.giverNpcId, StringComparison.Ordinal))
        {
            ReportNpcConversation(sourceNpcId);
        }
        SyncKnownBattleState();
        SaveProgress();
        return true;
    }

    public bool FailQuest(string questId)
    {
        QuestProgress progress;
        QuestData definition = FindDefinition(questId);
        if (definition == null || !progressById.TryGetValue(questId, out progress) ||
            (progress.status != QuestStatus.Active && progress.status != QuestStatus.Available))
        {
            return false;
        }
        SetStatus(definition, progress, QuestStatus.Failed);
        SetNotification("Задание провалено: " + definition.title);
        SaveProgress();
        return true;
    }

    public bool CompleteObjective(string questId, string objectiveId)
    {
        QuestProgress progress;
        QuestData definition = FindDefinition(questId);
        if (definition == null || !progressById.TryGetValue(questId, out progress) || progress.status != QuestStatus.Active ||
            string.IsNullOrEmpty(objectiveId) || FindObjective(definition, objectiveId) == null ||
            !progress.completedObjectiveIds.Add(objectiveId))
        {
            return false;
        }

        QuestObjective objective = FindObjective(definition, objectiveId);
        Action<QuestData, QuestObjective> objectiveHandler = ObjectiveCompleted;
        if (objectiveHandler != null)
        {
            objectiveHandler(definition, objective);
        }
        SetNotification(objective.description);

        bool allComplete = definition.objectives != null && definition.objectives.Length > 0;
        if (allComplete)
        {
            for (int i = 0; i < definition.objectives.Length; i++)
            {
                QuestObjective required = definition.objectives[i];
                if (required != null && !progress.completedObjectiveIds.Contains(required.objectiveId))
                {
                    allComplete = false;
                    break;
                }
            }
        }
        if (allComplete)
        {
            SetStatus(definition, progress, QuestStatus.Completed);
            SetNotification("ЗАДАНИЕ ВЫПОЛНЕНО  ·  " + definition.title);
            Action<QuestData> completedHandler = QuestCompleted;
            if (completedHandler != null)
            {
                completedHandler(definition);
            }
        }

        SaveProgress();
        return true;
    }

    private QuestObjective FindObjective(QuestData definition, string objectiveId)
    {
        if (definition == null || definition.objectives == null)
        {
            return null;
        }
        for (int i = 0; i < definition.objectives.Length; i++)
        {
            QuestObjective objective = definition.objectives[i];
            if (objective != null && string.Equals(objective.objectiveId, objectiveId, StringComparison.Ordinal))
            {
                return objective;
            }
        }
        return null;
    }

    private void ReportEvent(string eventId, string sourceId)
    {
        if (string.IsNullOrEmpty(eventId))
        {
            return;
        }

        foreach (KeyValuePair<string, QuestData> pair in definitionsById)
        {
            QuestData definition = pair.Value;
            QuestProgress progress = progressById[pair.Key];
            if (progress.status != QuestStatus.Active || definition.objectives == null)
            {
                continue;
            }

            bool changed;
            int pass = 0;
            do
            {
                changed = false;
                pass++;
                for (int i = 0; i < definition.objectives.Length; i++)
                {
                    QuestObjective objective = definition.objectives[i];
                    if (objective == null || string.IsNullOrEmpty(objective.eventId) ||
                        !string.Equals(objective.eventId, eventId, StringComparison.Ordinal) ||
                        (!string.IsNullOrEmpty(objective.eventSourceId) &&
                         !string.Equals(objective.eventSourceId, sourceId, StringComparison.Ordinal)) ||
                        progress.completedObjectiveIds.Contains(objective.objectiveId) ||
                        !ArePrerequisitesComplete(progress, objective.requiredObjectiveIds))
                    {
                        continue;
                    }
                    changed |= CompleteObjective(definition.questId, objective.objectiveId);
                }
            }
            while (changed && pass <= definition.objectives.Length);
        }
    }

    private static bool ArePrerequisitesComplete(QuestProgress progress, string[] requiredObjectiveIds)
    {
        if (requiredObjectiveIds == null)
        {
            return true;
        }
        for (int i = 0; i < requiredObjectiveIds.Length; i++)
        {
            if (!string.IsNullOrEmpty(requiredObjectiveIds[i]) && !progress.completedObjectiveIds.Contains(requiredObjectiveIds[i]))
            {
                return false;
            }
        }
        return true;
    }

    private void SetStatus(QuestData definition, QuestProgress progress, QuestStatus status)
    {
        if (progress.status == status)
        {
            return;
        }
        progress.status = status;
        Action<QuestData, QuestStatus> handler = QuestStatusChanged;
        if (handler != null)
        {
            handler(definition, status);
        }
        SaveProgress();
    }

    private void SetNotification(string message)
    {
        NotificationMessage = message;
        NotificationVisibleUntil = Time.unscaledTime + 4f;
    }
}
