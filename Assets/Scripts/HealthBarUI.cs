using UnityEngine;
using UnityEngine.UI;

public sealed class HealthBarUI : MonoBehaviour
{
    private static readonly Color Blue = new Color(0.69f, 0.81f, 0.98f, 1f);
    private static readonly Color Violet = new Color(0.78f, 0.67f, 0.97f, 1f);
    private Player player;
    private CombatHealth health;
    private FairyMagic magic;
    private Text portraitInitial;
    private Text nameText;
    private Text formText;
    private Text healthText;
    private Text shieldText;
    private RectTransform healthFill;
    private CelestialRingGraphic portraitRing;
    private float displayedHealth = 1f;
    private bool initialized;

    public void Initialize(Transform parent, Player target)
    {
        if (initialized) return;
        initialized = true;
        player = target;

        RectTransform root = FayaUIFactory.CreatePanel("FAYA Player Portrait HUD", parent,
            Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(34f, 34f), new Vector2(292f, 82f),
            new Color(0.025f, 0.045f, 0.09f, 0f));
        root.GetComponent<Image>().color = new Color(0.025f, 0.045f, 0.09f, 0f);

        RectTransform portrait = FayaUIFactory.CreatePanel("FAYA Portrait Frame", root,
            new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(0f, 0f), new Vector2(72f, 72f), new Color(0.35f, 0.48f, 0.7f, 0f));
        portrait.GetComponent<Image>().color = new Color(0.35f, 0.48f, 0.7f, 0f);
        GameObject portraitRingObject = new GameObject("Portrait Celestial Frame", typeof(RectTransform), typeof(CelestialRingGraphic));
        portraitRingObject.layer = portrait.gameObject.layer;
        portraitRingObject.transform.SetParent(portrait, false);
        RectTransform portraitRingRect = portraitRingObject.GetComponent<RectTransform>();
        portraitRingRect.anchorMin = Vector2.zero;
        portraitRingRect.anchorMax = Vector2.one;
        portraitRingRect.offsetMin = Vector2.zero;
        portraitRingRect.offsetMax = Vector2.zero;
        portraitRing = portraitRingObject.GetComponent<CelestialRingGraphic>();
        portraitRing.Progress = 1f;
        portraitRing.Thickness = 2.8f;
        portraitRing.TrackColor = new Color(0.55f, 0.65f, 0.82f, 0.35f);
        portraitRing.ProgressColor = Blue;
        portraitRing.raycastTarget = false;

        RectTransform inner = FayaUIFactory.CreatePanel("FAYA Portrait Placeholder", portrait,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(-6f, -6f), new Color(0.08f, 0.13f, 0.23f, 0.12f));
        portraitInitial = FayaUIFactory.CreateText("FAYA Portrait Initial", inner,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero,
            Vector2.zero, 30, new Color(0.9f, 0.94f, 1f, 1f), TextAnchor.MiddleCenter);
        portraitInitial.text = "F";
        portraitInitial.fontStyle = FontStyle.Bold;

        nameText = FayaUIFactory.CreateText("Character Name", root,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            new Vector2(84f, -8f), new Vector2(-92f, 22f), 17,
            new Color(0.95f, 0.96f, 1f, 1f), TextAnchor.MiddleLeft);
        nameText.fontStyle = FontStyle.Bold;

        formText = FayaUIFactory.CreateText("Character Form", root,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-4f, -9f), new Vector2(112f, 18f), 9,
            new Color(0.7f, 0.8f, 0.96f, 0.9f), TextAnchor.MiddleRight);

        healthText = FayaUIFactory.CreateText("Health Value", root,
            new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(84f, -1f), new Vector2(-92f, 18f), 11,
            new Color(0.88f, 0.92f, 1f, 0.95f), TextAnchor.MiddleLeft);
        healthText.fontStyle = FontStyle.Bold;

        RectTransform track = FayaUIFactory.CreatePanel("Health Track", root,
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
            new Vector2(84f, 19f), new Vector2(-92f, 5f), new Color(0.38f, 0.46f, 0.62f, 0.48f));
        healthFill = FayaUIFactory.CreatePanel("Health Fill", track,
            Vector2.zero, new Vector2(1f, 1f), new Vector2(0f, 0.5f),
            Vector2.zero, Vector2.zero, Blue);

        shieldText = FayaUIFactory.CreateText("Shield Status", root,
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
            new Vector2(84f, 3f), new Vector2(-92f, 15f), 9,
            new Color(0.72f, 0.77f, 0.9f, 0.82f), TextAnchor.MiddleLeft);
    }

    private void Update()
    {
        if (player == null || !initialized) return;
        if (health == null) health = player.GetComponent<CombatHealth>();
        if (magic == null) magic = player.GetComponent<FairyMagic>();

        Color accent = player.IsAnnaFormActive ? Violet : Blue;
        portraitRing.ProgressColor = accent;
        portraitInitial.color = new Color(accent.r, accent.g, accent.b, 1f);

        if (health != null)
        {
            float target = health.NormalizedHealth;
            displayedHealth = Mathf.Lerp(displayedHealth, target, 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime));
            healthFill.anchorMax = new Vector2(displayedHealth, 1f);
            healthFill.GetComponent<Image>().color = health.NormalizedHealth <= 0.25f
                ? new Color(0.96f, 0.48f, 0.58f, 1f) : accent;
            healthText.text = Mathf.CeilToInt(health.CurrentHealth) + " / " + Mathf.CeilToInt(health.MaxHealth) + " HP";
        }

        nameText.text = string.IsNullOrWhiteSpace(player.CharacterName) ? "FAYA" : player.CharacterName.ToUpperInvariant();
        if (player.IsAnnaFormActive)
            formText.text = "ANNA";
        else if (player.IsFlying)
            formText.text = "В ПОЛЁТЕ";
        else if (player.IsFairyFormActive)
            formText.text = "ФОРМА ФЕИ";
        else
            formText.text = "ЧЕЛОВЕК";

        shieldText.text = magic != null && magic.IsShieldActive ? "ЩИТ АКТИВЕН" :
            (magic != null ? magic.ShieldStatus : string.Empty);
    }
}
