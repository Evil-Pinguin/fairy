using UnityEngine;
using UnityEngine.UI;

public sealed class AbilitySlotUI : MonoBehaviour
{
    private static readonly Color Navy = new Color(16f / 255f, 27f / 255f, 53f / 255f, 0.76f);
    private static readonly Color Blue = new Color(130f / 255f, 155f / 255f, 206f / 255f, 1f);
    private static readonly Color Violet = new Color(185f / 255f, 166f / 255f, 232f / 255f, 1f);

    private sealed class Slot
    {
        public Text key;
        public Text title;
        public Text status;
        public RectTransform fill;
        public Image fillImage;
        public CelestialRingGraphic ring;
    }

    private Player player;
    private FairyMagic magic;
    private StarRiftAbility starRift;
    private Slot[] slots;
    private CanvasGroup group;
    private bool initialized;

    public void Initialize(Transform parent, Player target)
    {
        if (initialized) return;
        initialized = true;
        player = target;
        magic = player != null ? player.GetComponent<FairyMagic>() : null;
        starRift = player != null ? player.GetComponent<StarRiftAbility>() : null;

        RectTransform panel = FayaUIFactory.CreatePanel("Celestial Ability Bar", parent,
            Vector2.one, Vector2.one, Vector2.one, new Vector2(-34f, 30f), new Vector2(444f, 94f), Navy);
        group = panel.gameObject.AddComponent<CanvasGroup>();
        FayaUIFactory.CreateGradientOverlay(panel,
            new Color(0.2f, 0.28f, 0.48f, 0.34f), new Color(0.04f, 0.08f, 0.17f, 0.52f));
        RectTransform topLine = FayaUIFactory.CreatePanel("Ability Bar Silver Line", panel,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            Vector2.zero, new Vector2(-20f, 1f), new Color(0.82f, 0.84f, 0.92f, 0.52f));

        slots = new Slot[5];
        string[] keys = { "LMB", "E", "Q", "F", "R" };
        string[] titles = { "АТАКА", "РАЗЛОМ", "УКЛОН", "ПАРИР", "ЩИТ" };
        for (int i = 0; i < slots.Length; i++)
        {
            float x = 12f + i * 86f;
            RectTransform card = FayaUIFactory.CreatePanel("Ability Slot " + keys[i], panel,
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                new Vector2(x, 0f), new Vector2(78f, 76f),
                new Color(0.12f, 0.18f, 0.32f, 0.58f));
            Slot slot = new Slot();
            slot.key = FayaUIFactory.CreateText("Key " + keys[i], card,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -6f), new Vector2(-8f, 25f), 17, new Color(0.94f, 0.94f, 1f, 1f), TextAnchor.MiddleCenter);
            slot.key.fontStyle = FontStyle.Bold;
            slot.title = FayaUIFactory.CreateText("Title " + keys[i], card,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 9f), new Vector2(-4f, 18f), 9, new Color(0.78f, 0.82f, 0.94f, 1f), TextAnchor.MiddleCenter);
            slot.title.text = titles[i];
            slot.status = FayaUIFactory.CreateText("Status " + keys[i], card,
                new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -1f), new Vector2(-4f, 17f), 9, Blue, TextAnchor.MiddleCenter);

            RectTransform track = FayaUIFactory.CreatePanel("Cooldown Track " + keys[i], card,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 3f), new Vector2(-14f, 2f), new Color(0.42f, 0.48f, 0.63f, 0.4f));
            slot.fill = FayaUIFactory.CreatePanel("Cooldown Fill " + keys[i], track,
                Vector2.zero, new Vector2(1f, 1f), new Vector2(0f, 0.5f),
                Vector2.zero, Vector2.zero, Blue);
            slot.fillImage = slot.fill.GetComponent<Image>();

            if (i == 1)
            {
                GameObject ringObject = new GameObject("Star Rift Cooldown Ring", typeof(RectTransform), typeof(CelestialRingGraphic));
                ringObject.layer = card.gameObject.layer;
                ringObject.transform.SetParent(card, false);
                RectTransform ringRect = ringObject.GetComponent<RectTransform>();
                ringRect.anchorMin = new Vector2(0.5f, 0.5f);
                ringRect.anchorMax = new Vector2(0.5f, 0.5f);
                ringRect.pivot = new Vector2(0.5f, 0.5f);
                ringRect.anchoredPosition = new Vector2(0f, 7f);
                ringRect.sizeDelta = new Vector2(37f, 37f);
                slot.ring = ringObject.GetComponent<CelestialRingGraphic>();
                slot.ring.raycastTarget = false;
                slot.ring.Thickness = 2.2f;
                slot.ring.TrackColor = new Color(0.48f, 0.57f, 0.76f, 0.26f);
                slot.ring.ProgressColor = new Color(0.72f, 0.66f, 0.96f, 1f);
                slot.key.transform.SetAsLastSibling();
            }
            slots[i] = slot;
        }
    }

    public void SetVisible(bool visible)
    {
        if (group != null) group.alpha = visible ? 1f : 0f;
        if (group != null)
        {
            group.interactable = visible;
            group.blocksRaycasts = visible;
        }
    }

    private void Update()
    {
        if (!initialized || player == null || slots == null) return;
        if (magic == null) magic = player.GetComponent<FairyMagic>();
        if (starRift == null) starRift = player.GetComponent<StarRiftAbility>();

        SetSlot(0, magic != null && magic.IsChargingAttack
            ? "ЗАРЯД " + magic.ChargeStage + "/3 · " + Mathf.RoundToInt(magic.ChargeProgress * 100f) + "%"
            : (magic != null ? magic.ComboStatus : "ГОТОВО"),
            magic != null && magic.IsChargingAttack ? magic.ChargeProgress : 1f,
            magic != null && magic.IsChargingAttack);

        bool starReady = starRift == null || starRift.IsReady;
        float starProgress = starRift == null ? 1f : 1f - starRift.CooldownNormalized;
        SetSlot(1, starRift != null && starRift.IsPlaying ? "УДАР" : (starReady ? "ГОТОВО" : starRift.CooldownRemaining.ToString("0.0") + "с"),
            starProgress, starReady || (starRift != null && starRift.IsPlaying));
        if (slots[1].ring != null) slots[1].ring.Progress = starProgress;

        bool dodgeReady = player.IsDodgeReady;
        SetSlot(2, player.IsDodging ? "РЫВОК" : (dodgeReady ? "ГОТОВО" : player.DodgeCooldownRemaining.ToString("0.0") + "с"),
            dodgeReady ? 1f : 0f, dodgeReady || player.IsDodging);

        bool parryReady = player.IsParryReady;
        SetSlot(3, player.IsParrying ? "ОКНО" : (parryReady ? "ГОТОВО" : player.ParryCooldownRemaining.ToString("0.0") + "с"),
            parryReady ? 1f : 0f, parryReady || player.IsParrying);

        bool shieldActive = magic != null && magic.IsShieldActive;
        bool shieldReady = magic == null || magic.IsShieldReady;
        SetSlot(4, shieldActive ? "АКТИВЕН" : (magic != null ? magic.ShieldStatus : (shieldReady ? "ГОТОВО" : "ЗАРЯД")),
            shieldActive || shieldReady ? 1f : 0f, shieldActive || shieldReady);

        Color theme = player.IsAnnaFormActive ? Violet : Blue;
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i].key.color = player.IsAnnaFormActive ? Violet : new Color(0.94f, 0.94f, 1f, 1f);
            if (slots[i].fillImage != null && i != 1) slots[i].fillImage.color = theme;
        }
    }

    private void SetSlot(int index, string status, float progress, bool ready)
    {
        Slot slot = slots[index];
        slot.status.text = status;
        slot.status.color = ready ? Blue : new Color(0.72f, 0.73f, 0.84f, 0.85f);
        if (slot.fill != null)
        {
            slot.fill.anchorMax = new Vector2(Mathf.Clamp01(progress), 1f);
        }
    }
}
