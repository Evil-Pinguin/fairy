using System;
using UnityEngine;

public enum DialogueConditionType
{
    Always,
    NpcFlag,
    QuestStatus,
    QuestObjective,
    QuestStatusAndNpcFlag
}

public enum DialogueActionType
{
    None,
    MakeQuestAvailable,
    AcceptQuest,
    DeclineQuest,
    SetNpcFlag,
    CompleteObjective
}

[Serializable]
public sealed class DialogueCondition
{
    public DialogueConditionType type = DialogueConditionType.Always;
    public string npcFlag;
    public bool requiredFlagValue = true;
    public string questId;
    public QuestStatus requiredQuestStatus = QuestStatus.Locked;
    public string objectiveId;
    public bool requiredObjectiveCompleted = true;

    public bool IsSatisfied(QuestManager questManager, NPCState npcState)
    {
        switch (type)
        {
            case DialogueConditionType.NpcFlag:
                return npcState != null && npcState.HasFlag(npcFlag) == requiredFlagValue;
            case DialogueConditionType.QuestStatus:
                return questManager != null && !string.IsNullOrEmpty(questId) &&
                    questManager.GetStatus(questId) == requiredQuestStatus;
            case DialogueConditionType.QuestObjective:
                return questManager != null && !string.IsNullOrEmpty(questId) &&
                    questManager.IsObjectiveComplete(questId, objectiveId) == requiredObjectiveCompleted;
            case DialogueConditionType.QuestStatusAndNpcFlag:
                return questManager != null && !string.IsNullOrEmpty(questId) && npcState != null &&
                    questManager.GetStatus(questId) == requiredQuestStatus &&
                    npcState.HasFlag(npcFlag) == requiredFlagValue;
            default:
                return true;
        }
    }
}

[Serializable]
public sealed class DialogueAction
{
    public DialogueActionType type = DialogueActionType.None;
    public string questId;
    public string objectiveId;
    public string npcFlag;
    public bool flagValue = true;
}

[Serializable]
public sealed class DialogueChoice
{
    [TextArea(1, 2)] public string text;
    public string nextNodeId;
    public DialogueAction action = new DialogueAction();
}

[Serializable]
public sealed class DialogueNode
{
    public string nodeId;
    public string speakerName;
    [TextArea(2, 8)] public string text;
    public Texture2D portrait;
    public DialogueCondition condition = new DialogueCondition();
    public DialogueAction actionOnEnter = new DialogueAction();
    public string nextNodeId;
    public DialogueChoice[] choices = new DialogueChoice[0];
}
