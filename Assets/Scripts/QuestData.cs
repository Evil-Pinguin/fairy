using System;
using UnityEngine;

public enum QuestStatus
{
    Locked,
    Available,
    Active,
    Completed,
    Failed
}

public enum QuestRewardType
{
    Narrative,
    Experience,
    Artifact
}

[Serializable]
public sealed class QuestReward
{
    public QuestRewardType rewardType;
    [TextArea(1, 3)] public string description;
    [Min(0)] public int amount;
    public string artifactId;
}

[CreateAssetMenu(fileName = "Quest", menuName = "FAYA/Quest")]
public sealed class QuestData : ScriptableObject
{
    public string questId;
    public string title;
    [TextArea(3, 8)] public string description;
    public string giverNpcId;
    public string giverDisplayName;
    public QuestStatus initialStatus = QuestStatus.Locked;
    public QuestObjective[] objectives = new QuestObjective[0];
    public QuestReward[] rewards = new QuestReward[0];
}
