using UnityEngine;
using UnityEngine.UI;

public sealed class AbilitySlotUI : MonoBehaviour
{
    private static readonly Color Blue = new Color(0.68f, 0.79f, 0.96f, 1f);
    private static readonly Color Violet = new Color(0.76f, 0.66f, 0.96f, 1f);
    private static readonly Color Muted = new Color(0.55f, 0.63f, 0.76f, 0.72f);

    private sealed class Slot
    {
        public Text key;
        public Text glyph;
        public Text status;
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

        RectTransform root = FayaUIFactory.CreatePanel("FAYA Minimal Ability Bar", parent,
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-34f, 34f), new Vector2(390f, 82f),
            new Color(0.025f, 0.045f, 0.09f, 0.12f));
        root.GetComponent<Image>().color = new Color(0.025f, 0.045f, 0.09f, 0.12f);
        group = root.gameObject.AddComponent<CanvasGroup>();

        string[] keys = { "LMB", "E", "Q", "F", "R" };
        string[] glyphs = { "✦", "✧", "◇", "⌁", "⬡" };
        slots = new Slot[keys.Length];

        for (int i = 0; i < slots.Length; i++)
        {
            float x = 35f + i * 78f;
            RectTransform holder = FayaUIFactory.CreatePanel("Ability " + keys[i], root,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(x, 0f), new Vector2(62f, 62f), new Color(0.08f, 0.12f, 0.2f, 0f));
            Image holderImage = holder.GetComponent<Image>();
            holderImage.color = new Color(0.08f, 0.12f, 0.2f, 0f);

            GameObject ringObject = new GameObject("Cooldown Ring " + keys[i], typeof(RectTransform), typeof(CelestialRingGraphic));
            ringObject.layer = holder.gameObject.layer;
            ringObject.transform.SetParent(holder, false);
            RectTransform ringRect = ringObject.GetComponent<RectTransform>();
            ringRect.anchorMin = Vector2.zero;
            ringRect.anchorMax = Vector2.one;
            ringRect.offsetMin = Vector2.zero;
            ringRect.offsetMax = Vector2.zero;
            Slot slot = new Slot();
            slot.ring = ringObject.GetComponent<CelestialRingGraphic>();
            slot.ring.raycastTarget = false;
            slot.ring.Thickness = 2.1f;
            slot.ring.TrackColor = new Color(0.55f, 0.66f, 0.84f, 0.25f);
            slot.ring.ProgressColor = Blue;

            slot.glyph = FayaUIFactory.CreateText("Ability Glyph " + keys[i], holder,
                Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 1f),
                new Vector2(-8f, -8f), 27, new Color(0.9f, 0.94f, 1f, 1f), TextAnchor.MiddleCenter);
            slot.glyph.text = glyphs[i];
            slot.glyph.fontStyle = FontStyle.Bold;

            slot.key = FayaUIFactory.CreateText("Ability Key " + keys[i], holder,
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(4f, -1f), new Vector2(28f, 18f), 10,
                new Color(0.93f, 0.95f, 1f, 1f), TextAnchor.MiddleCenter);
            slot.key.text = keys[i];
            slot.key.fontStyle = FontStyle.Bold;

            slot.status = FayaUIFactory.CreateText("Ability Status " + keys[i], holder,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(58f, 18f), 10, Blue, TextAnchor.MiddleCenter);
            slot.status.fontStyle = FontStyle.Bold;
            slot.status.gameObject.SetActive(false);
            slots[i] = slot;
        }
    }

    public void SetVisible(bool visible)
    {
        if (group == null) return;
        group.alpha = visible ? 1f : 0f;
        group.interactable = visible;
        group.blocksRaycasts = visible;
    }

    private void Update()
    {
        if (!initialized || player == null || slots == null) return;
        if (magic == null) magic = player.GetComponent<FairyMagic>();
        if (starRift == null) starRift = player.GetComponent<StarRiftAbility>();

        SetSlot(0, magic != null && magic.IsChargingAttack
            ? magic.ChargeProgress : 1f,
            magic != null && magic.IsChargingAttack
                ? Mathf.RoundToInt(magic.ChargeProgress * 100f) + "%" : string.Empty,
            magic == null || !magic.IsChargingAttack);

        bool starReady = starRift == null || starRift.IsReady;
        float starProgress = starRift == null ? 1f : 1f - starRift.CooldownNormalized;
        SetSlot(1, starProgress,
            starRift != null && starRift.IsPlaying ? "✦" :
            (starReady ? string.Empty : starRift.CooldownRemaining.ToString("0.0")),
            starReady || (starRift != null && starRift.IsPlaying));

        bool dodgeReady = player.IsDodgeReady;
        SetSlot(2, dodgeReady ? 1f : 0f,
            player.IsDodging ? "◇" : (dodgeReady ? string.Empty : player.DodgeCooldownRemaining.ToString("0.0")),
            dodgeReady || player.IsDodging);

        bool parryReady = player.IsParryReady;
        SetSlot(3, parryReady ? 1f : 0f,
            player.IsParrying ? "!" : (parryReady ? string.Empty : player.ParryCooldownRemaining.ToString("0.0")),
            parryReady || player.IsParrying);

        bool shieldActive = magic != null && magic.IsShieldActive;
        bool shieldReady = magic == null || magic.IsShieldReady;
        SetSlot(4, shieldActive || shieldReady ? 1f : 0f,
            shieldActive ? "●" : (shieldReady ? string.Empty : magic.ShieldStatus),
            shieldActive || shieldReady);

        Color accent = player.IsAnnaFormActive ? Violet : Blue;
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i].ring.ProgressColor = accent;
            slots[i].glyph.color = (i == 1 && starRift != null && starRift.IsPlaying)
                ? new Color(1f, 0.94f, 1f, 1f) : (i == 3 && player.IsParrying ? Violet : Color.Lerp(Muted, Color.white, 0.82f));
            slots[i].key.color = accent;
        }
    }

    private void SetSlot(int index, float progress, string status, bool ready)
    {
        Slot slot = slots[index];
        slot.ring.Progress = Mathf.Clamp01(progress);
        slot.status.text = status;
        slot.status.gameObject.SetActive(!string.IsNullOrEmpty(status));
        slot.status.color = ready ? Blue : new Color(1f, 1f, 1f, 0.95f);
        slot.glyph.color = ready ? Color.white : new Color(0.62f, 0.68f, 0.79f, 0.58f);
    }
}
