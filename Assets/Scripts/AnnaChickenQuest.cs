using UnityEngine;

[DisallowMultipleComponent]
public sealed class AnnaChickenQuest : MonoBehaviour
{
    private const string QuestId = "anna_live_chicken";
    private const string ObjectiveId = "find_live_chicken";
    private const string PickupEvent = "item.live_chicken.picked_up";
    private const string PickupSource = "live_chicken";
    private const string CarrySaveKey = "FAYA.AnnaChicken.Carried";

    public static AnnaChickenQuest Instance { get; private set; }

    [SerializeField] private GameObject chickenPrefab;
    [SerializeField, Min(0.5f)] private float pickupRadius = 1.7f;
    [SerializeField] private Vector3 chickenSpawnOffset = new Vector3(4.2f, 0f, 1.2f);
    [SerializeField] private Vector3 carryOffset = new Vector3(0.62f, 0.15f, 0.42f);

    private QuestManager questManager;
    private Player player;
    private Transform anna;
    private GameObject chicken;
    private bool carrying;
    private bool configured;
    private bool pickupHintShown;
    private Vector3 chickenHomePosition;
    private Vector3 chickenWanderTarget;
    private float nextWanderTime;

    public bool IsCarryingChicken => carrying;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
        if (chickenPrefab == null) chickenPrefab = Resources.Load<GameObject>("LiveChicken");
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public void Configure(QuestManager manager, Player playerCharacter, Transform annaTransform)
    {
        questManager = manager;
        player = playerCharacter;
        anna = annaTransform;
        configured = questManager != null && player != null && anna != null;
        if (!configured)
        {
            Debug.LogWarning("Anna's chicken quest could not bind all scene references.", this);
            return;
        }

        carrying = PlayerPrefs.GetInt(CarrySaveKey, 0) == 1 &&
            questManager.IsObjectiveComplete(QuestId, ObjectiveId) &&
            questManager.GetStatus(QuestId) == QuestStatus.Active;
        if (questManager.GetStatus(QuestId) == QuestStatus.Active)
        {
            EnsureChicken();
            if (carrying) AttachChickenToPlayer();
        }
    }

    public void BeginQuest()
    {
        if (!configured || questManager == null ||
            questManager.GetStatus(QuestId) != QuestStatus.Active)
        {
            return;
        }
        if (questManager.IsObjectiveComplete(QuestId, ObjectiveId))
        {
            carrying = PlayerPrefs.GetInt(CarrySaveKey, 0) == 1;
            EnsureChicken();
            if (carrying) AttachChickenToPlayer();
            return;
        }

        carrying = false;
        PlayerPrefs.SetInt(CarrySaveKey, 0);
        PlayerPrefs.Save();
        EnsureChicken();
    }

    private void Update()
    {
        if (!configured || questManager == null || player == null ||
            questManager.GetStatus(QuestId) != QuestStatus.Active)
        {
            return;
        }

        if (carrying)
        {
            if (chicken == null) EnsureChicken();
            if (chicken != null)
            {
                chicken.transform.localPosition = carryOffset;
                chicken.transform.localRotation = Quaternion.Euler(0f, 18f, 0f);
            }
            return;
        }

        if (chicken == null) EnsureChicken();
        if (chicken == null)
        {
            return;
        }

        UpdateChickenWander();
        if (!Input.GetKeyDown(KeyCode.E))
        {
            return;
        }

        float distance = Vector3.Distance(player.transform.position, chicken.transform.position);
        if (distance <= pickupRadius && !pickupHintShown)
        {
            DialogueUI promptUi = FindObjectOfType<DialogueUI>();
            if (promptUi != null) promptUi.SetSystemMessage("Нажмите E, чтобы забрать живую курицу.");
            pickupHintShown = true;
        }
        else if (distance > pickupRadius * 1.5f)
        {
            pickupHintShown = false;
        }

        if (distance > pickupRadius)
        {
            return;
        }

        carrying = true;
        PlayerPrefs.SetInt(CarrySaveKey, 1);
        PlayerPrefs.Save();
        AttachChickenToPlayer();
        if (questManager != null)
        {
            questManager.ReportGameEvent(PickupEvent, PickupSource);
        }
        DialogueUI ui = FindObjectOfType<DialogueUI>();
        if (ui != null) ui.SetSystemMessage("Живая курица теперь с тобой. Постарайся не уронить её.");
    }

    private void EnsureChicken()
    {
        if (chicken != null || anna == null || chickenPrefab == null)
        {
            return;
        }

        chicken = Instantiate(chickenPrefab);
        chicken.name = "Anna's Live Chicken";
        chicken.transform.position = anna.position + anna.right * chickenSpawnOffset.x +
            anna.forward * chickenSpawnOffset.z + Vector3.up * chickenSpawnOffset.y;
        chickenHomePosition = chicken.transform.position;
        chickenWanderTarget = chickenHomePosition;
        nextWanderTime = Time.time + 1f;
        chicken.transform.rotation = Quaternion.LookRotation(-anna.right, Vector3.up);
        chicken.transform.localScale *= 0.65f;

        Collider[] colliders = chicken.GetComponentsInChildren<Collider>(true);
        if (colliders.Length == 0)
        {
            BoxCollider pickupCollider = chicken.AddComponent<BoxCollider>();
            pickupCollider.center = new Vector3(0f, 0.45f, 0f);
            pickupCollider.size = new Vector3(0.9f, 0.9f, 1.2f);
            pickupCollider.isTrigger = true;
        }
        SetChickenColliders(!carrying);
    }


    private void UpdateChickenWander()
    {
        if (chicken == null || carrying) return;
        if (Time.time >= nextWanderTime)
        {
            Vector2 offset = Random.insideUnitCircle * 1.35f;
            chickenWanderTarget = chickenHomePosition + new Vector3(offset.x, 0f, offset.y);
            nextWanderTime = Time.time + Random.Range(2.2f, 4.2f);
        }

        Vector3 current = chicken.transform.position;
        Vector3 target = new Vector3(chickenWanderTarget.x, chickenHomePosition.y, chickenWanderTarget.z);
        Vector3 next = Vector3.MoveTowards(current, target, 0.58f * Time.deltaTime);
        Vector3 direction = next - current;
        chicken.transform.position = next;
        if (direction.sqrMagnitude > 0.0004f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
            chicken.transform.rotation = Quaternion.Slerp(chicken.transform.rotation, targetRotation, 5f * Time.deltaTime);
        }
    }

    private void AttachChickenToPlayer()
    {
        if (chicken == null || player == null) return;
        chicken.transform.SetParent(player.transform, false);
        chicken.transform.localPosition = carryOffset;
        chicken.transform.localRotation = Quaternion.Euler(0f, 18f, 0f);
        SetChickenColliders(false);
    }

    private void SetChickenColliders(bool enabledState)
    {
        if (chicken == null) return;
        Collider[] colliders = chicken.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
        {
            colliders[i].enabled = enabledState;
        }
    }

    public void DeliverChicken()
    {
        if (!carrying) return;
        carrying = false;
        PlayerPrefs.SetInt(CarrySaveKey, 0);
        PlayerPrefs.Save();
        if (chicken != null) Destroy(chicken);
        chicken = null;
    }
}
