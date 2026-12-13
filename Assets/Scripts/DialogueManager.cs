using UnityEngine;

[DefaultExecutionOrder(200)]
public sealed class DialogueManager : MonoBehaviour
{
    public static DialogueManager Instance { get; private set; }

    [Header("First NPC auto-binding")]
    [SerializeField] private string npcObjectName = "charTelimia_007";
    [SerializeField] private string npcId = "charTelimia_007";
    [SerializeField] private string npcDisplayName = "ТЕЛИМИЯ";
    [SerializeField] private string dialogueResourcePath = "Dialogues/TelimiaDialogue";
    [SerializeField, Min(0.5f)] private float defaultInteractionRadius = 2.6f;

    [Header("Anna auto-binding")]
    [SerializeField] private string annaObjectName = "Anna";
    [SerializeField] private string annaNpcId = "anna";
    [SerializeField] private string annaDisplayName = "АННА";
    [SerializeField] private string annaDialogueResourcePath = "Dialogues/AnnaDialogue";

    [Header("Scene systems")]
    [SerializeField] private Player player;
    [SerializeField] private QuestManager questManager;
    [SerializeField] private DialogueUI dialogueUI;
    [SerializeField] private QuestJournalUI questJournalUI;

    private CharacterController playerController;
    private FairyMagic fairyMagic;
    private FairyTransformation fairyTransformation;
    private TargetLockOn targetLockOn;
    private ThirdPersonCamera cameraRig;
    private BattleDirector battleDirector;

    private NPCInteraction nearbyNpc;
    private NPCInteraction activeNpc;
    private DialogueData activeDialogue;
    private DialogueNode activeNode;
    private bool dialogueActive;
    private bool cameraCutsceneOwned;
    private bool playerEnabledBeforeDialogue;
    private bool controllerEnabledBeforeDialogue;
    private bool magicEnabledBeforeDialogue;
    private bool transformationEnabledBeforeDialogue;
    private bool targetLockEnabledBeforeDialogue;
    private bool cursorVisibleBeforeDialogue;
    private CursorLockMode cursorLockBeforeDialogue;

    public bool IsDialogueActive => dialogueActive;
    public NPCInteraction NearbyNpc => nearbyNpc;
    public NPCInteraction ActiveNpc => activeNpc;
    public DialogueNode ActiveNode => activeNode;
    public QuestManager Quests => questManager;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
        CacheSceneSystems();
    }

    private void Start()
    {
        CacheSceneSystems();
        BindTelimiaIfPresent();
        BindAnnaIfPresent();
        AnnaChickenQuest chickenQuest = GetComponent<AnnaChickenQuest>();
        if (chickenQuest == null) chickenQuest = gameObject.AddComponent<AnnaChickenQuest>();
        chickenQuest.Configure(questManager, player, FindSceneTransform(annaObjectName));
    }

    private void Update()
    {
        if (dialogueActive)
        {
            if (dialogueUI != null) dialogueUI.SetInteractionPrompt(null);
            UpdateActiveDialogue();
            return;
        }

        if (questJournalUI != null && questJournalUI.IsOpen)
        {
            nearbyNpc = null;
            if (dialogueUI != null) dialogueUI.SetInteractionPrompt(null);
            return;
        }

        nearbyNpc = FindNearestInteractable();
        if (dialogueUI != null) dialogueUI.SetInteractionPrompt(nearbyNpc);
        if (nearbyNpc != null && Input.GetKeyDown(KeyCode.E) && CanStartDialogue())
        {
            BeginDialogue(nearbyNpc);
        }
    }

    private void OnDisable()
    {
        if (dialogueActive)
        {
            EndDialogue();
        }
    }

    private void OnDestroy()
    {
        if (dialogueActive)
        {
            EndDialogue();
        }
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void CacheSceneSystems()
    {
        if (player == null) player = FindObjectOfType<Player>();
        if (player != null)
        {
            playerController = player.GetComponent<CharacterController>();
            fairyMagic = player.GetComponent<FairyMagic>();
            fairyTransformation = player.GetComponent<FairyTransformation>();
            targetLockOn = player.GetComponent<TargetLockOn>();
        }
        if (questManager == null) questManager = GetComponent<QuestManager>();
        if (questManager == null) questManager = FindObjectOfType<QuestManager>();
        if (dialogueUI == null) dialogueUI = GetComponent<DialogueUI>();
        if (dialogueUI == null) dialogueUI = FindObjectOfType<DialogueUI>();
        if (questJournalUI == null) questJournalUI = GetComponent<QuestJournalUI>();
        if (questJournalUI == null) questJournalUI = FindObjectOfType<QuestJournalUI>();
        if (cameraRig == null) cameraRig = FindObjectOfType<ThirdPersonCamera>();
        if (battleDirector == null) battleDirector = FindObjectOfType<BattleDirector>();
    }

    private void BindTelimiaIfPresent()
    {
        DialogueData data = Resources.Load<DialogueData>(dialogueResourcePath);
        Transform npcRoot = FindSceneTransform(npcObjectName);
        if (npcRoot == null)
        {
            Debug.LogWarning(
                "NPC '" + npcObjectName + "' is not present in the loaded scene. Dialogue and quest systems are ready, but no substitute character will be created.",
                this);
            return;
        }
        if (data == null)
        {
            Debug.LogError("Dialogue asset was not found at Resources/" + dialogueResourcePath + ".asset", this);
            return;
        }

        NPCState state = npcRoot.GetComponent<NPCState>();
        if (state == null)
        {
            state = npcRoot.gameObject.AddComponent<NPCState>();
        }
        state.Configure(npcId);

        NPCInteraction interaction = npcRoot.GetComponent<NPCInteraction>();
        if (interaction == null)
        {
            interaction = npcRoot.gameObject.AddComponent<NPCInteraction>();
        }
        if (!interaction.IsConfigured)
        {
            interaction.Configure(npcId, npcDisplayName, defaultInteractionRadius, data);
        }
    }


    private void BindAnnaIfPresent()
    {
        DialogueData data = Resources.Load<DialogueData>(annaDialogueResourcePath);
        Transform npcRoot = FindSceneTransform(annaObjectName);
        if (npcRoot == null)
        {
            Debug.LogWarning("Anna was not found in the loaded scene. Her dialogue will remain unavailable.", this);
            return;
        }
        if (data == null)
        {
            Debug.LogError("Anna dialogue asset was not found at Resources/" + annaDialogueResourcePath + ".asset", this);
            return;
        }

        NPCState state = npcRoot.GetComponent<NPCState>();
        if (state == null) state = npcRoot.gameObject.AddComponent<NPCState>();
        state.Configure(annaNpcId);

        NPCInteraction interaction = npcRoot.GetComponent<NPCInteraction>();
        if (interaction == null) interaction = npcRoot.gameObject.AddComponent<NPCInteraction>();
        if (!interaction.IsConfigured)
        {
            interaction.Configure(annaNpcId, annaDisplayName, defaultInteractionRadius, data);
        }
    }

    private static Transform FindSceneTransform(string exactName)
    {
        if (string.IsNullOrEmpty(exactName))
        {
            return null;
        }
        GameObject direct = GameObject.Find(exactName);
        if (direct != null)
        {
            return direct.transform;
        }
        Transform[] transforms = FindObjectsOfType<Transform>();
        for (int i = 0; i < transforms.Length; i++)
        {
            if (transforms[i] != null && string.Equals(transforms[i].name, exactName, System.StringComparison.Ordinal))
            {
                return transforms[i];
            }
        }
        return null;
    }

    private NPCInteraction FindNearestInteractable()
    {
        if (player == null || !player.isActiveAndEnabled)
        {
            return null;
        }

        NPCInteraction closest = null;
        float closestSqrDistance = float.MaxValue;
        foreach (NPCInteraction candidate in NPCInteraction.ActiveInstances)
        {
            if (candidate == null || !candidate.isActiveAndEnabled || !candidate.IsConfigured)
            {
                continue;
            }
            float sqrDistance = (candidate.transform.position - player.transform.position).sqrMagnitude;
            float radius = candidate.InteractionRadius;
            if (sqrDistance <= radius * radius && sqrDistance < closestSqrDistance)
            {
                closest = candidate;
                closestSqrDistance = sqrDistance;
            }
        }
        return closest;
    }

    private bool CanStartDialogue()
    {
        if (dialogueActive || player == null || !player.isActiveAndEnabled || !player.gameObject.activeInHierarchy ||
            (questJournalUI != null && questJournalUI.IsOpen))
        {
            return false;
        }
        CombatHealth playerHealth = player.GetComponent<CombatHealth>();
        if (playerHealth != null && !playerHealth.IsAlive)
        {
            return false;
        }
        if (battleDirector != null && (battleDirector.IsCutscenePlaying || battleDirector.IsBattleActive))
        {
            return false;
        }
        DarkFayaEncounter darkEncounter = FindObjectOfType<DarkFayaEncounter>();
        if (darkEncounter != null && (darkEncounter.IsCutscenePlaying || darkEncounter.IsBossFightActive))
        {
            return false;
        }
        return true;
    }

    public bool BeginDialogue(NPCInteraction npc)
    {
        if (npc == null || !npc.isActiveAndEnabled || !npc.gameObject.activeInHierarchy)
        {
            return false;
        }

        CacheSceneSystems();
        if (!npc.IsConfigured || dialogueUI == null || !dialogueUI.CanDisplayConversation || !CanStartDialogue() ||
            player == null || (npc.transform.position - player.transform.position).sqrMagnitude >
            npc.InteractionRadius * npc.InteractionRadius)
        {
            return false;
        }

        activeNpc = npc;
        activeDialogue = npc.Dialogue;
        activeNode = null;
        dialogueActive = true;
        CapturePlayerControl();
        if (dialogueUI != null)
        {
            dialogueUI.BeginConversation();
        }
        if (questJournalUI != null)
        {
            questJournalUI.SynchronizeDialogueVisibility();
        }
        if (cameraRig != null)
        {
            cameraRig.BeginCutscene();
            cameraCutsceneOwned = true;
            UpdateDialogueCamera();
        }

        // This conversation is the real return-to-giver event. Report it before selecting an
        // entry point so the final objective/status update can choose the completion branch now.
        if (questManager != null)
        {
            questManager.ReportNpcConversation(npc.NpcId);
        }
        if (string.Equals(npc.NpcId, "anna", System.StringComparison.Ordinal) &&
            questManager != null && questManager.GetStatus("anna_live_chicken") == QuestStatus.Completed)
        {
            AnnaChickenQuest chickenQuest = GetComponent<AnnaChickenQuest>();
            if (chickenQuest != null) chickenQuest.DeliverChicken();
        }

        if (!dialogueActive || activeNpc != npc || activeNpc == null || !activeNpc.isActiveAndEnabled ||
            !activeNpc.gameObject.activeInHierarchy || activeDialogue == null ||
            dialogueUI == null || !dialogueUI.CanDisplayConversation ||
            player == null || !player.gameObject.activeInHierarchy)
        {
            EndDialogue();
            return false;
        }
        CombatHealth health = player.GetComponent<CombatHealth>();
        if (health != null && !health.IsAlive)
        {
            EndDialogue();
            return false;
        }

        string entryNodeId = activeDialogue.ResolveEntryNode(questManager, npc.State);
        if (string.IsNullOrEmpty(entryNodeId) || activeDialogue.FindNode(entryNodeId) == null)
        {
            Debug.LogError("Dialogue for NPC '" + npc.NpcId + "' has no valid entry node.", npc);
            EndDialogue();
            return false;
        }

        // Set this after entry selection so the first meeting still resolves to the introduction.
        npc.State.SetFlag("met");
        EnterNode(entryNodeId, 0);
        return dialogueActive;
    }

    private void UpdateActiveDialogue()
    {
        if (activeNpc == null || !activeNpc.isActiveAndEnabled || !activeNpc.gameObject.activeInHierarchy ||
            activeDialogue == null || player == null || !player.gameObject.activeInHierarchy ||
            dialogueUI == null || !dialogueUI.CanDisplayConversation)
        {
            EndDialogue();
            return;
        }

        CombatHealth playerHealth = player.GetComponent<CombatHealth>();
        if (playerHealth != null && !playerHealth.IsAlive)
        {
            EndDialogue();
            return;
        }

        UpdateDialogueCamera();
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            EndDialogue();
            return;
        }

        if (activeNode == null || dialogueUI == null || !dialogueUI.IsTextComplete)
        {
            if ((Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return)) && dialogueUI != null)
            {
                dialogueUI.CompleteText();
            }
            return;
        }

        if (activeNode.choices != null && activeNode.choices.Length > 0)
        {
            for (int i = 0; i < activeNode.choices.Length && i < 9; i++)
            {
                if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1 + i)) ||
                    Input.GetKeyDown((KeyCode)((int)KeyCode.Keypad1 + i)))
                {
                    Choose(i);
                    return;
                }
            }
            return;
        }

        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return))
        {
            Advance();
        }
    }

    private void UpdateDialogueCamera()
    {
        if (cameraRig == null || player == null || activeNpc == null)
        {
            return;
        }

        Vector3 playerFocus = player.transform.position + Vector3.up * 1.35f;
        Vector3 npcFocus = activeNpc.FocusPoint;
        Vector3 forward = Vector3.ProjectOnPlane(activeNpc.transform.position - player.transform.position, Vector3.up);
        if (!IsUsableDirection(forward))
        {
            forward = Vector3.ProjectOnPlane(player.transform.forward, Vector3.up);
        }
        if (!IsUsableDirection(forward))
        {
            forward = Vector3.forward;
        }
        forward.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, forward);
        if (!IsUsableDirection(side))
        {
            side = Vector3.right;
        }
        side.Normalize();

        Vector3 center = Vector3.Lerp(playerFocus, npcFocus, 0.5f);
        Vector3 cameraPosition = center - forward * 4.6f + side * 1.0f + Vector3.up * 0.85f;
        Vector3 lookAt = center + Vector3.up * 0.05f;
        cameraRig.SetCutsceneShot(cameraPosition, lookAt);
    }

    private static bool IsUsableDirection(Vector3 direction)
    {
        float magnitudeSquared = direction.sqrMagnitude;
        return magnitudeSquared > 0.000001f && !float.IsNaN(magnitudeSquared) && !float.IsInfinity(magnitudeSquared);
    }

    private void CapturePlayerControl()
    {
        if (player == null)
        {
            return;
        }
        playerEnabledBeforeDialogue = player.enabled;
        controllerEnabledBeforeDialogue = playerController != null && playerController.enabled;
        magicEnabledBeforeDialogue = fairyMagic != null && fairyMagic.enabled;
        transformationEnabledBeforeDialogue = fairyTransformation != null && fairyTransformation.enabled;
        targetLockEnabledBeforeDialogue = targetLockOn != null && targetLockOn.enabled;
        cursorVisibleBeforeDialogue = Cursor.visible;
        cursorLockBeforeDialogue = Cursor.lockState;

        player.enabled = false;
        if (playerController != null) playerController.enabled = false;
        if (fairyMagic != null) fairyMagic.enabled = false;
        if (fairyTransformation != null) fairyTransformation.enabled = false;
        if (targetLockOn != null) targetLockOn.enabled = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void RestorePlayerControl()
    {
        bool playerAlive = player != null;
        CombatHealth health = playerAlive ? player.GetComponent<CombatHealth>() : null;
        playerAlive = playerAlive && (health == null || health.IsAlive);
        if (playerAlive)
        {
            if (playerController != null) playerController.enabled = controllerEnabledBeforeDialogue;
            player.enabled = playerEnabledBeforeDialogue;
            if (fairyMagic != null) fairyMagic.enabled = magicEnabledBeforeDialogue;
            if (fairyTransformation != null) fairyTransformation.enabled = transformationEnabledBeforeDialogue;
            if (targetLockOn != null) targetLockOn.enabled = targetLockEnabledBeforeDialogue;
        }
        Cursor.lockState = cursorLockBeforeDialogue;
        Cursor.visible = cursorVisibleBeforeDialogue;
    }

    private void EnterNode(string nodeId, int depth)
    {
        if (!dialogueActive || activeDialogue == null || depth > 32)
        {
            EndDialogue();
            return;
        }

        DialogueNode node = activeDialogue.FindNode(nodeId);
        if (node == null)
        {
            Debug.LogWarning("Dialogue node '" + nodeId + "' was not found in '" + activeDialogue.name + "'.", activeDialogue);
            EndDialogue();
            return;
        }
        if (node.condition != null && !node.condition.IsSatisfied(questManager, activeNpc != null ? activeNpc.State : null))
        {
            if (!string.IsNullOrEmpty(node.nextNodeId))
            {
                EnterNode(node.nextNodeId, depth + 1);
            }
            else
            {
                EndDialogue();
            }
            return;
        }

        activeNode = node;
        ExecuteAction(node.actionOnEnter);
        if (!dialogueActive)
        {
            return;
        }
        if (dialogueUI != null)
        {
            dialogueUI.ShowNode(node);
        }
    }

    private void Advance()
    {
        if (activeNode == null || !dialogueActive)
        {
            return;
        }
        if (activeNode.choices != null && activeNode.choices.Length > 0)
        {
            return;
        }
        if (string.IsNullOrEmpty(activeNode.nextNodeId))
        {
            EndDialogue();
        }
        else
        {
            EnterNode(activeNode.nextNodeId, 0);
        }
    }

    public void Choose(int choiceIndex)
    {
        if (!dialogueActive || activeNode == null || dialogueUI == null || !dialogueUI.IsTextComplete ||
            activeNode.choices == null || choiceIndex < 0 || choiceIndex >= activeNode.choices.Length)
        {
            return;
        }

        DialogueChoice choice = activeNode.choices[choiceIndex];
        if (choice == null || !ExecuteAction(choice.action))
        {
            return;
        }
        if (string.IsNullOrEmpty(choice.nextNodeId))
        {
            EndDialogue();
        }
        else
        {
            EnterNode(choice.nextNodeId, 0);
        }
    }

    private bool ExecuteAction(DialogueAction action)
    {
        if (action == null || action.type == DialogueActionType.None)
        {
            return true;
        }

        switch (action.type)
        {
            case DialogueActionType.MakeQuestAvailable:
                return questManager != null && questManager.MakeAvailable(action.questId);
            case DialogueActionType.AcceptQuest:
                if (questManager == null || activeNpc == null || !questManager.AcceptQuest(action.questId, activeNpc.NpcId))
                {
                    if (dialogueUI != null) dialogueUI.SetSystemMessage("Это задание уже принято или больше недоступно.");
                    return false;
                }
                if (activeNpc.State != null) activeNpc.State.SetFlag("quest_accepted");
                if (string.Equals(activeNpc.NpcId, "anna", System.StringComparison.Ordinal))
                {
                    AnnaChickenQuest chickenQuest = GetComponent<AnnaChickenQuest>();
                    if (chickenQuest != null) chickenQuest.BeginQuest();
                }
                return true;
            case DialogueActionType.DeclineQuest:
                if (activeNpc != null && activeNpc.State != null && !string.IsNullOrEmpty(action.npcFlag))
                {
                    activeNpc.State.SetFlag(action.npcFlag, action.flagValue);
                }
                return true;
            case DialogueActionType.SetNpcFlag:
                if (activeNpc != null && activeNpc.State != null)
                {
                    activeNpc.State.SetFlag(action.npcFlag, action.flagValue);
                }
                return true;
            case DialogueActionType.CompleteObjective:
                return questManager != null && questManager.CompleteObjective(action.questId, action.objectiveId);
            default:
                return true;
        }
    }

    private void EndDialogue()
    {
        if (!dialogueActive && activeNpc == null)
        {
            return;
        }

        dialogueActive = false;
        activeNode = null;
        activeNpc = null;
        activeDialogue = null;
        if (dialogueUI != null)
        {
            dialogueUI.EndConversation();
        }
        if (questJournalUI != null)
        {
            questJournalUI.SynchronizeDialogueVisibility();
        }

        bool anotherCutsceneOwnsCamera =
            (battleDirector != null && battleDirector.IsCutscenePlaying) ||
            (FindObjectOfType<DarkFayaEncounter>() != null && FindObjectOfType<DarkFayaEncounter>().IsCutscenePlaying);
        if (cameraCutsceneOwned && cameraRig != null && !anotherCutsceneOwnsCamera)
        {
            cameraRig.EndCutscene();
        }
        cameraCutsceneOwned = false;
        RestorePlayerControl();
        nearbyNpc = FindNearestInteractable();
    }
}
