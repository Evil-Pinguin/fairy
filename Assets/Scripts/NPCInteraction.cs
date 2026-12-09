using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(NPCState))]
public sealed class NPCInteraction : MonoBehaviour
{
    private static readonly HashSet<NPCInteraction> Registered = new HashSet<NPCInteraction>();

    [SerializeField] private string npcId;
    [SerializeField] private string displayName;
    [SerializeField, Min(0.5f)] private float interactionRadius = 2.6f;
    [SerializeField] private DialogueData dialogueData;

    private NPCState npcState;

    public string NpcId => npcId;
    public string DisplayName => string.IsNullOrEmpty(displayName) ? npcId : displayName;
    public float InteractionRadius => Mathf.Max(0.5f, interactionRadius);
    public DialogueData Dialogue => dialogueData;
    public NPCState State => npcState;
    public bool IsConfigured => !string.IsNullOrEmpty(npcId) && dialogueData != null && npcState != null;
    public Vector3 FocusPoint
    {
        get
        {
            Renderer modelRenderer = GetComponentInChildren<Renderer>(true);
            return modelRenderer != null
                ? modelRenderer.bounds.center + Vector3.up * 0.25f
                : transform.position + Vector3.up * 1.35f;
        }
    }

    public static IEnumerable<NPCInteraction> ActiveInstances => Registered;

    private void Awake()
    {
        npcState = GetComponent<NPCState>();
        if (npcState == null)
        {
            npcState = gameObject.AddComponent<NPCState>();
        }
        if (!string.IsNullOrEmpty(npcId))
        {
            npcState.Configure(npcId);
        }
    }

    private void OnEnable()
    {
        Registered.Add(this);
    }

    private void OnDisable()
    {
        Registered.Remove(this);
    }

    private void OnDestroy()
    {
        Registered.Remove(this);
    }

    public void Configure(string id, string name, float radius, DialogueData data)
    {
        if (string.IsNullOrEmpty(id) || data == null)
        {
            return;
        }

        npcId = id;
        displayName = name;
        interactionRadius = Mathf.Max(0.5f, radius);
        dialogueData = data;
        if (npcState == null)
        {
            npcState = GetComponent<NPCState>();
        }
        if (npcState == null)
        {
            npcState = gameObject.AddComponent<NPCState>();
        }
        npcState.Configure(npcId);
        Registered.Add(this);
    }
}
