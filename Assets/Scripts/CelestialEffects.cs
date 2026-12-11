using UnityEngine;
using UnityEngine.UI;

public sealed class CelestialEffects : MonoBehaviour
{
    private static readonly Color Navy = new Color(16f / 255f, 27f / 255f, 53f / 255f, 1f);
    private static readonly Color Blue = new Color(130f / 255f, 155f / 255f, 206f / 255f, 1f);
    private static readonly Color Violet = new Color(185f / 255f, 166f / 255f, 232f / 255f, 1f);
    private Player player;
    private UltimateController ultimate;
    private FairyTransformation transformation;
    private StarRiftAbility starRift;
    private CombatHealth health;
    private FairyMagic magic;
    private CanvasGroup group;
    private Image wash;
    private Image flash;
    private Image[] edges;
    private Image[] cornerMarks;
    private float flashStrength;
    private bool wasStarRiftPlaying;
    private bool initialized;

    public void Initialize(Transform parent, Player target)
    {
        if (initialized) return;
        initialized = true;
        player = target;
        if (player != null)
        {
            ultimate = player.GetComponent<UltimateController>();
            transformation = player.GetComponent<FairyTransformation>();
            starRift = player.GetComponent<StarRiftAbility>();
            health = player.GetComponent<CombatHealth>();
            magic = player.GetComponent<FairyMagic>();
        }

        RectTransform root = FayaUIFactory.CreatePanel("Celestial Screen Effects", parent,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0f));
        root.SetAsFirstSibling();
        wash = root.GetComponent<Image>();
        wash.color = new Color(Navy.r, Navy.g, Navy.b, 0f);
        group = root.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        flash = FayaUIFactory.CreatePanel("Celestial Impact Flash", root,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
            new Color(0.78f, 0.84f, 1f, 0f)).GetComponent<Image>();

        edges = new Image[4];
        edges[0] = CreateEdge(root, "Top Edge", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -1f), new Vector2(0f, 2f));
        edges[1] = CreateEdge(root, "Bottom Edge", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 1f), new Vector2(0f, 2f));
        edges[2] = CreateEdge(root, "Left Edge", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(1f, 0f), new Vector2(2f, 0f));
        edges[3] = CreateEdge(root, "Right Edge", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(-1f, 0f), new Vector2(2f, 0f));

        cornerMarks = new Image[4];
        cornerMarks[0] = CreateCorner(root, "Upper Left Star", new Vector2(0f, 1f), new Vector2(22f, -22f));
        cornerMarks[1] = CreateCorner(root, "Upper Right Star", new Vector2(1f, 1f), new Vector2(-22f, -22f));
        cornerMarks[2] = CreateCorner(root, "Lower Left Star", new Vector2(0f, 0f), new Vector2(22f, 22f));
        cornerMarks[3] = CreateCorner(root, "Lower Right Star", new Vector2(1f, 0f), new Vector2(-22f, 22f));

        if (health != null)
        {
            health.Damaged += HandlePlayerDamaged;
            health.Shielded += HandlePlayerShielded;
        }
        if (magic != null) magic.AbilityUsed += HandleAbilityUsed;
        if (starRift != null) starRift.ImpactStarted += HandleStarRiftImpact;
    }

    private Image CreateCorner(Transform parent, string name, Vector2 anchor, Vector2 position)
    {
        RectTransform rect = FayaUIFactory.CreatePanel(name, parent, anchor, anchor, new Vector2(0.5f, 0.5f),
            position, new Vector2(9f, 9f), new Color(0.72f, 0.82f, 1f, 0.7f));
        rect.localRotation = Quaternion.Euler(0f, 0f, 45f);
        return rect.GetComponent<Image>();
    }

    private Image CreateEdge(Transform parent, string name, Vector2 min, Vector2 max, Vector2 pivot, Vector2 position, Vector2 size)
    {
        return FayaUIFactory.CreatePanel(name, parent, min, max, pivot, position, size,
            new Color(0.55f, 0.72f, 1f, 0.5f)).GetComponent<Image>();
    }

    private void Update()
    {
        if (!initialized || player == null) return;
        if (health == null)
        {
            health = player.GetComponent<CombatHealth>();
            if (health != null)
            {
                health.Damaged += HandlePlayerDamaged;
                health.Shielded += HandlePlayerShielded;
            }
        }
        if (magic == null)
        {
            magic = player.GetComponent<FairyMagic>();
            if (magic != null) magic.AbilityUsed += HandleAbilityUsed;
        }
        if (ultimate == null) ultimate = player.GetComponent<UltimateController>();
        if (transformation == null) transformation = player.GetComponent<FairyTransformation>();
        if (starRift == null)
        {
            starRift = player.GetComponent<StarRiftAbility>();
            if (starRift != null) starRift.ImpactStarted += HandleStarRiftImpact;
        }

        bool isUltimatePlaying = ultimate != null && ultimate.IsPlaying;
        bool isDomainActive = ultimate != null && ultimate.IsDomainActive;
        bool isTransforming = transformation != null && transformation.IsPlaying;
        float targetAlpha = isDomainActive ? 0.58f : (isUltimatePlaying ? 0.78f : (isTransforming ? 0.34f : 0f));
        group.alpha = Mathf.MoveTowards(group.alpha, targetAlpha, Time.unscaledDeltaTime * 1.25f);

        Color theme = player.IsAnnaFormActive || isTransforming ? Violet : Blue;
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * (isDomainActive ? 4.8f : 2.1f));
        wash.color = new Color(Navy.r, Navy.g, Navy.b, isDomainActive ? 0.12f : (isUltimatePlaying ? 0.14f : 0.035f));
        for (int i = 0; i < edges.Length; i++)
            edges[i].color = new Color(theme.r, theme.g, theme.b, 0.22f + pulse * (isDomainActive ? 0.36f : 0.18f));
        for (int i = 0; i < cornerMarks.Length; i++)
            cornerMarks[i].color = new Color(theme.r, theme.g, theme.b, 0.42f + pulse * 0.42f);

        if (starRift != null && starRift.IsPlaying && !wasStarRiftPlaying) flashStrength = 0.1f;
        wasStarRiftPlaying = starRift != null && starRift.IsPlaying;
        float dodge = player.PerfectDodgeFeedbackStrength;
        flashStrength = Mathf.Max(flashStrength, dodge * 0.16f);
        flashStrength = Mathf.MoveTowards(flashStrength, 0f, Time.unscaledDeltaTime * 1.8f);
        flash.color = new Color(0.78f, 0.84f, 1f, flashStrength);
    }

    private void HandlePlayerDamaged(CombatHealth source, float amount)
    {
        flashStrength = Mathf.Max(flashStrength, 0.18f);
    }

    private void HandlePlayerShielded(CombatHealth source, float amount, float remaining)
    {
        flashStrength = Mathf.Max(flashStrength, 0.12f);
    }

    private void HandleStarRiftImpact(StarRiftAbility source)
    {
        flashStrength = Mathf.Max(flashStrength, 0.42f);
    }

    private void HandleAbilityUsed(FairyMagic source, string abilityName)
    {
        flashStrength = Mathf.Max(flashStrength, 0.2f);
    }

    private void OnDestroy()
    {
        if (health != null)
        {
            health.Damaged -= HandlePlayerDamaged;
            health.Shielded -= HandlePlayerShielded;
        }
        if (magic != null) magic.AbilityUsed -= HandleAbilityUsed;
        if (starRift != null) starRift.ImpactStarted -= HandleStarRiftImpact;
    }
}
