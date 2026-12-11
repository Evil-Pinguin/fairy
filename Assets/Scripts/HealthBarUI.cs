using UnityEngine;
using UnityEngine.UI;

public sealed class HealthBarUI : MonoBehaviour
{
    private static readonly Color Navy = new Color(16f / 255f, 27f / 255f, 53f / 255f, 0.76f);
    private static readonly Color Blue = new Color(130f / 255f, 155f / 255f, 206f / 255f, 1f);
    private static readonly Color Violet = new Color(185f / 255f, 166f / 255f, 232f / 255f, 1f);
    private Player player;
    private CombatHealth health;
    private FairyMagic magic;
    private Text nameText;
    private Text formText;
    private Text healthText;
    private Text shieldText;
    private RectTransform healthFill;
    private float displayedHealth = 1f;
    private bool initialized;

    public void Initialize(Transform parent, Player target)
    {
        if (initialized) return;
        initialized = true;
        player = target;

        RectTransform panel = FayaUIFactory.CreatePanel("Celestial Player Status", parent,
            Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(34f, 30f), new Vector2(350f, 108f), Navy);
        Image panelImage = panel.GetComponent<Image>();
        panelImage.color = Navy;
        FayaUIFactory.CreateGradientOverlay(panel,
            new Color(0.22f, 0.31f, 0.52f, 0.38f), new Color(0.04f, 0.08f, 0.17f, 0.52f));

        RectTransform edge = FayaUIFactory.CreatePanel("Silver Edge", panel,
            new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
            new Vector2(0f, 0f), new Vector2(2f, 0f), new Color(0.82f, 0.84f, 0.92f, 0.7f));

        nameText = FayaUIFactory.CreateText("Character Name", panel,
            new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(18f, -12f), new Vector2(170f, 26f), 23, new Color(0.93f, 0.94f, 1f, 1f), TextAnchor.MiddleLeft);
        nameText.fontStyle = FontStyle.Bold;

        formText = FayaUIFactory.CreateText("Form State", panel,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-16f, -14f), new Vector2(145f, 22f), 11, Blue, TextAnchor.MiddleRight);

        healthText = FayaUIFactory.CreateText("Health Value", panel,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            new Vector2(18f, -48f), new Vector2(-36f, 18f), 12, new Color(0.88f, 0.9f, 0.97f, 1f), TextAnchor.MiddleLeft);
        healthText.fontStyle = FontStyle.Bold;

        RectTransform track = FayaUIFactory.CreatePanel("Health Track", panel,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            new Vector2(18f, -70f), new Vector2(-36f, 9f), new Color(0.34f, 0.39f, 0.52f, 0.58f));
        healthFill = FayaUIFactory.CreatePanel("Health Fill", track,
            Vector2.zero, new Vector2(1f, 1f), new Vector2(0f, 0.5f),
            Vector2.zero, Vector2.zero, new Color(0.68f, 0.82f, 1f, 1f));

        shieldText = FayaUIFactory.CreateText("Shield Status", panel,
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
            new Vector2(18f, 8f), new Vector2(-36f, 17f), 10, new Color(0.74f, 0.72f, 0.93f, 1f), TextAnchor.MiddleLeft);
    }

    private void Update()
    {
        if (player == null || !initialized) return;
        if (health == null) health = player.GetComponent<CombatHealth>();
        if (magic == null) magic = player.GetComponent<FairyMagic>();

        if (health != null)
        {
            float target = health.NormalizedHealth;
            displayedHealth = Mathf.Lerp(displayedHealth, target, 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime));
            healthFill.anchorMax = new Vector2(displayedHealth, 1f);
            healthText.text = "HP   " + Mathf.CeilToInt(health.CurrentHealth) + " / " + Mathf.CeilToInt(health.MaxHealth);
            if (health.NormalizedHealth <= 0.25f)
                healthFill.GetComponent<Image>().color = new Color(0.94f, 0.55f, 0.72f, 1f);
            else
                healthFill.GetComponent<Image>().color = player.IsAnnaFormActive ? Violet : Blue;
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

        shieldText.text = magic != null ? "ЩИТ  " + magic.ShieldStatus : "ЩИТ";
    }
}
