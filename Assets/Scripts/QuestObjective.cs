using System;
using UnityEngine;

[Serializable]
public sealed class QuestObjective
{
    public string objectiveId;
    [TextArea(2, 4)] public string description;
    [Tooltip("Optional event name that completes this objective, such as npc.conversation or battle.enemy.defeated.")]
    public string eventId;
    [Tooltip("Optional subject ID used to filter the event, such as charTelimia_007 or miss_galaxy.")]
    public string eventSourceId;
    [Tooltip("All listed objectives must already be complete before this event can complete the objective.")]
    public string[] requiredObjectiveIds = new string[0];
}
