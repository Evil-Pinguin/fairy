using UnityEngine;
using UnityEngine.UI;

public sealed class UltimateMeterUI : MonoBehaviour
{
    private static readonly Color Blue = new Color(0.69f, 0.81f, 0.98f, 1f);
    private static readonly Color Violet = new Color(0.78f, 0.67f, 0.97f, 1f);
    private Player player;
    private UltimateEnergy energy;
    private UltimateController controller;
    private CelestialRingGraphic ring;
    private Text keyText;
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

        RectTransform root = FayaUIFactory.CreatePanel("Eden Minimal Ultimate", parent,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 34f), new Vector2(82f, 82f), new Color(0.025f, 0.045f, 0.09f, 0.08f));
        root.GetComponent<Image>().color = new Color(0.025f, 0.045f, 0.09f, 0.08f);
        group = root.gameObject.AddComponent<CanvasGroup>();

        GameObject ringObject = new GameObject("Eden Energy Ring", typeof(RectTransform), typeof(CelestialRingGraphic));
        ringObject.layer = root.gameObject.layer;
        ringObject.transform.SetParent(root, false);
        RectTransform ringRect = ringObject.GetComponent<RectTransform>();
        ringRect.anchorMin = Vector2.zero;
        ringRect.anchorMax = Vector2.one;
        ringRect.offsetMin = Vector2.zero;
        ringRect.offsetMax = Vector2.zero;
        ring = ringObject.GetComponent<CelestialRingGraphic>();
        ring.raycastTarget = false;
        ring.Thickness = 3.2f;
        ring.TrackColor = new Color(0.64f, 0.73f, 0.9f, 0.28f);

        keyText = FayaUIFactory.CreateText("Ultimate Key", root,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, 3f),
            new Vector2(-12f, -12f), 25, Color.white, TextAnchor.MiddleCenter);
        keyText.text = "G";
        keyText.fontStyle = FontStyle.Bold;

        stateText = FayaUIFactory.CreateText("Ultimate State", root,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, -13f), new Vector2(110f, 16f), 9, Blue, TextAnchor.MiddleCenter);
    }

    public void SetVisible(bool visible)
    {
        if (group == null) return;
        group.alpha = visible ? 1f : 0f;
        group.blocksRaycasts = visible;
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
        Color accent = player.IsAnnaFormActive ? Violet : (active || ready ? Violet : Blue);
        ring.Progress = displayedEnergy;
        ring.ProgressColor = accent;
        ring.Thickness = ready || active ? 3.8f + Mathf.Sin(pulse) * 0.55f : 3.1f;
        keyText.color = ready || active ? Color.white : new Color(0.84f, 0.89f, 0.98f, 0.9f);

        if (playing) stateText.text = "ПРОБУЖДЕНИЕ";
        else if (active)
            stateText.text = FairyDomain.IsResonanceSurgeActive ? "РЕЗОНАНС" :
                "ЭДЕМ · " + Mathf.RoundToInt(FairyDomain.ResonanceNormalized * 100f) + "%";
        else if (controller != null && controller.FreeActivationForBeta && !ready)
            stateText.text = "БЕТА";
        else
            stateText.text = ready ? "ГОТОВА" :
                (energy != null ? Mathf.RoundToInt(energy.Energy) + "/" + Mathf.RoundToInt(energy.MaximumEnergy) : string.Empty);
    }
}
