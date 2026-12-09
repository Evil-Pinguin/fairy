using System;
using UnityEngine;

[Serializable]
public sealed class DialogueEntryPoint
{
    public string nodeId;
    public DialogueCondition condition = new DialogueCondition();
}

[CreateAssetMenu(fileName = "Dialogue", menuName = "FAYA/Dialogue")]
public sealed class DialogueData : ScriptableObject
{
    public string npcId;
    public string defaultEntryNodeId;
    public DialogueEntryPoint[] entryPoints = new DialogueEntryPoint[0];
    public DialogueNode[] nodes = new DialogueNode[0];

    public string ResolveEntryNode(QuestManager questManager, NPCState npcState)
    {
        if (entryPoints != null)
        {
            for (int i = 0; i < entryPoints.Length; i++)
            {
                DialogueEntryPoint entry = entryPoints[i];
                if (entry != null && !string.IsNullOrEmpty(entry.nodeId) &&
                    (entry.condition == null || entry.condition.IsSatisfied(questManager, npcState)))
                {
                    return entry.nodeId;
                }
            }
        }
        return defaultEntryNodeId;
    }

    public DialogueNode FindNode(string nodeId)
    {
        if (string.IsNullOrEmpty(nodeId) || nodes == null)
        {
            return null;
        }
        for (int i = 0; i < nodes.Length; i++)
        {
            if (nodes[i] != null && string.Equals(nodes[i].nodeId, nodeId, StringComparison.Ordinal))
            {
                return nodes[i];
            }
        }
        return null;
    }
}
