using UnityEngine;
using UnityEngine.UI;

public sealed class UltimateMeterUI : MonoBehaviour
{
    private static readonly Color Blue = new Color(130f / 255f, 155f / 255f, 206f / 255f, 1f);
    private static readonly Color Violet = new Color(185f / 255f, 166f / 255f, 232f / 255f, 1f);
    private Player player;
    private UltimateEnergy energy;
    private UltimateController controller;
    private CelestialRingGraphic ring;
    private Text keyText;
    private Text titleText;
    private Text stateText;
    private CanvasGroup group;
    private bool initialized;
    private float pulse;
    private float displayedEnergy;
    private bool hasEnergyValue;

    public void Initialize(Transform parent, Player target)
    {
        if (initialized) return;
        initialized = true;
        player = target;
        if (player != null)
        {
            energy = player.GetComponent<UltimateEnergy>();
            controller = player.GetComponent<UltimateController>();
        }

        RectTransform panel = FayaUIFactory.CreatePanel("Eden Ultimate Meter", parent,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 26f), new Vector2(124f, 112f), new Color(16f / 255f, 27f / 255f, 53f / 255f, 0.45f));
        group = panel.gameObject.AddComponent<CanvasGroup>();
        FayaUIFactory.CreateGradientOverlay(panel,
            new Color(0.25f, 0.31f, 0.52f, 0.28f), new Color(0.04f, 0.07f, 0.16f, 0.48f));

        GameObject ringObject = new GameObject("Eden Energy Ring", typeof(RectTransform), typeof(CelestialRingGraphic));
        ringObject.layer = panel.gameObject.layer;
        ringObject.transform.SetParent(panel, false);
        RectTransform ringRect = ringObject.GetComponent<RectTransform>();
        ringRect.anchorMin = new Vector2(0.5f, 0.5f);
        ringRect.anchorMax = new Vector2(0.5f, 0.5f);
        ringRect.pivot = new Vector2(0.5f, 0.5f);
        ringRect.anchoredPosition = new Vector2(0f, 5f);
        ringRect.sizeDelta = new Vector2(74f, 74f);
        ring = ringObject.GetComponent<CelestialRingGraphic>();
        ring.raycastTarget = false;
        ring.Thickness = 4f;

        keyText = FayaUIFactory.CreateText("Ultimate Key", panel,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0f, 8f), new Vector2(54f, 32f), 25, Color.white, TextAnchor.MiddleCenter);
        keyText.text = "G";
        keyText.fontStyle = FontStyle.Bold;

        titleText = FayaUIFactory.CreateText("Ultimate Title", panel,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 5f), new Vector2(116f, 18f), 10, new Color(0.85f, 0.87f, 0.96f, 1f), TextAnchor.MiddleCenter);
        titleText.text = "ЭДЕМ";

        stateText = FayaUIFactory.CreateText("Ultimate State", panel,
            new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -2f), new Vector2(116f, 16f), 9, Blue, TextAnchor.MiddleCenter);
    }

    public void SetVisible(bool visible)
    {
        if (group != null)
        {
            group.alpha = visible ? 1f : 0f;
            group.blocksRaycasts = visible;
        }
    }

    private void Update()
    {
        if (!initialized || player == null) return;
        if (energy == null) energy = player.GetComponent<UltimateEnergy>();
        if (controller == null) controller = player.GetComponent<UltimateController>();

        bool active = controller != null && controller.IsDomainActive;
        bool playing = controller != null && controller.IsPlaying;
        float amount = energy != null ? energy.NormalizedEnergy : 0f;
        if (active) amount = 1f;
        if (!hasEnergyValue)
        {
            displayedEnergy = amount;
            hasEnergyValue = true;
        }
        else
        {
            displayedEnergy = Mathf.Lerp(displayedEnergy, amount, 1f - Mathf.Exp(-7f * Time.unscaledDeltaTime));
        }
        pulse += Time.unscaledDeltaTime * (active ? 5f : 2.4f);
        bool ready = energy != null && energy.IsFull;
        ring.Progress = displayedEnergy;
        ring.ProgressColor = player.IsAnnaFormActive ? Violet :
            (active ? new Color(0.92f, 0.84f, 1f, 1f) :
            (ready ? new Color(0.9f, 0.83f, 1f, 1f) : Blue));
        ring.Thickness = ready || active ? 4.8f + Mathf.Sin(pulse) * 0.8f : 4f;

        keyText.color = ready || active ? new Color(1f, 0.94f, 1f, 1f) : new Color(0.86f, 0.88f, 0.97f, 1f);
        titleText.text = active ? "ЭДЕМ" : "ЭДЕМ";
        if (playing) stateText.text = "ПРОБУЖДЕНИЕ";
        else if (active)
        {
            stateText.text = FairyDomain.IsResonanceSurgeActive
                ? "АБСОЛЮТНЫЙ РЕЗОНАНС"
                : "АКТИВЕН · " + Mathf.RoundToInt(FairyDomain.ResonanceNormalized * 100f) + "%";
        }
        else if (controller != null && controller.FreeActivationForBeta && !ready)
            stateText.text = "G · БЕТА";
        else
            stateText.text = ready ? "ГОТОВА" : (energy != null ? Mathf.RoundToInt(energy.Energy) + " / " + Mathf.RoundToInt(energy.MaximumEnergy) : "ЗАРЯД");
    }
}
