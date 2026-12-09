using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class NPCState : MonoBehaviour
{
    [Serializable]
    private sealed class SavedFlags
    {
        public List<string> flags = new List<string>();
    }

    private const string SaveKeyPrefix = "FAYA.NPC.";

    [SerializeField] private string npcId;
    private readonly HashSet<string> flags = new HashSet<string>(StringComparer.Ordinal);
    private bool initialized;

    public string NpcId => npcId;

    private void Awake()
    {
        if (!string.IsNullOrEmpty(npcId))
        {
            Configure(npcId);
        }
    }

    public void Configure(string id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return;
        }
        if (initialized && string.Equals(npcId, id, StringComparison.Ordinal))
        {
            return;
        }

        npcId = id;
        flags.Clear();
        initialized = true;
        string key = SaveKeyPrefix + npcId;
        if (!PlayerPrefs.HasKey(key))
        {
            return;
        }

        try
        {
            SavedFlags saved = JsonUtility.FromJson<SavedFlags>(PlayerPrefs.GetString(key));
            if (saved == null || saved.flags == null)
            {
                return;
            }
            for (int i = 0; i < saved.flags.Count; i++)
            {
                if (!string.IsNullOrEmpty(saved.flags[i]))
                {
                    flags.Add(saved.flags[i]);
                }
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Could not load saved flags for NPC '" + npcId + "': " + exception.Message, this);
        }
    }

    public bool HasFlag(string flag)
    {
        return !string.IsNullOrEmpty(flag) && flags.Contains(flag);
    }

    public void SetFlag(string flag, bool value = true)
    {
        if (string.IsNullOrEmpty(flag))
        {
            return;
        }

        bool changed = value ? flags.Add(flag) : flags.Remove(flag);
        if (changed)
        {
            Save();
        }
    }

    public void ClearFlags()
    {
        if (flags.Count == 0)
        {
            return;
        }
        flags.Clear();
        Save();
    }

    private void Save()
    {
        if (string.IsNullOrEmpty(npcId))
        {
            return;
        }
        SavedFlags saved = new SavedFlags();
        foreach (string flag in flags)
        {
            saved.flags.Add(flag);
        }
        PlayerPrefs.SetString(SaveKeyPrefix + npcId, JsonUtility.ToJson(saved));
        PlayerPrefs.Save();
    }
}
