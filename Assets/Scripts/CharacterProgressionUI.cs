using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

/// <summary>Responsive celestial character menu. Visual prototype only.</summary>
public sealed class CharacterProgressionUI : MonoBehaviour
{
    private static readonly Color Gold = new Color(0.94f, 0.79f, 0.52f, 1f);
    private static readonly Color Pale = new Color(0.84f, 0.89f, 1f, 1f);
    private static readonly Color Muted = new Color(0.55f, 0.64f, 0.79f, 1f);
    private static readonly Color Card = new Color(0.055f, 0.085f, 0.15f, 0.96f);
    private const int GachaTabIndex = 4;
    private const int InitialBetaTokens = 1600;
    private const int SinglePullCost = 160;
    private const int TenPullCost = 1600;
    private const string GachaTokensSaveKey = "FAYA.Gacha.Beta.Tokens.v1";
    private static readonly string[] Tabs = { "ОБЗОР", "АТРИБУТЫ", "НАВЫКИ", "ТАЛАНТЫ", "ПРИЗЫВ" };

    private sealed class BetaCharacter
    {
        public readonly string Id;
        public readonly string Name;
        public readonly int Rarity;
        public readonly Color Accent;

        public BetaCharacter(string id, string name, int rarity, Color accent)
        {
            Id = id;
            Name = name;
            Rarity = rarity;
            Accent = accent;
        }
    }

    private static readonly BetaCharacter[] BetaRoster =
    {
        new BetaCharacter("faya-awakening", "Фая — Истинное воплощение", 5, new Color(1f, 0.78f, 0.42f, 1f)),
        new BetaCharacter("anna-comet", "Анна — Сердце кометы", 5, new Color(1f, 0.52f, 0.78f, 1f)),
        new BetaCharacter("dark-faya-eclipse", "Тёмная Фая — Затмение", 4, new Color(0.74f, 0.55f, 1f, 1f)),
        new BetaCharacter("miss-galaxy-comet", "Мисс Галактика — Комета", 4, new Color(0.47f, 0.82f, 1f, 1f)),
        new BetaCharacter("star-wisp", "Звёздный дух", 3, new Color(0.66f, 0.82f, 1f, 1f)),
        new BetaCharacter("moon-moth", "Лунный мотылёк", 3, new Color(0.74f, 0.77f, 0.92f, 1f))
    };

    private Player player;
    private ThirdPersonCamera cameraController;
    private RectTransform hudRoot;
    private CanvasGroup buttonGroup;
    private CanvasGroup gachaButtonGroup;
    private GameObject menuRoot;
    private RectTransform contentRoot;
    private Text screenTitle;
    private string lastGachaResult = "Пробный призыв ждёт тебя. Результат попадёт в бета-коллекцию.";
    private Text[] tabLabels;
    private Image[] tabImages;
    private int activeTab;
    private bool initialized;
    private bool menuOpen;
    private bool playerWasEnabled;
    private bool cameraWasEnabled;
    private bool cursorWasVisible;
    private CursorLockMode previousCursorLock;
    private float previousTimeScale = 1f;

    public void Initialize(Transform parent, Player target)
    {
        if (initialized) return;
        initialized = true;
        player = target;
        if (Camera.main != null) cameraController = Camera.main.GetComponent<ThirdPersonCamera>();
        EnsureEventSystem();

        hudRoot = FayaUIFactory.CreatePanel("FAYA Progression HUD Root", parent,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, Color.clear);
        hudRoot.GetComponent<Image>().color = Color.clear;

        RectTransform openButton = MakeButton("Progression HUD Button", hudRoot,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-34f, -34f), new Vector2(190f, 50f), "✧   РАЗВИТИЕ", Open);
        openButton.GetComponent<Image>().color = new Color(0.055f, 0.09f, 0.17f, 0.9f);
        Outline buttonOutline = openButton.gameObject.AddComponent<Outline>();
        buttonOutline.effectColor = new Color(0.65f, 0.75f, 1f, 0.55f);
        buttonOutline.effectDistance = new Vector2(1f, -1f);
        buttonGroup = openButton.gameObject.AddComponent<CanvasGroup>();

        RectTransform gachaButton = MakeButton("Star Gacha HUD Button", hudRoot,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-238f, -34f), new Vector2(120f, 50f), "✦  ГАЧА", OpenGacha);
        gachaButton.GetComponent<Image>().color = new Color(0.15f, 0.095f, 0.24f, 0.96f);
        Text gachaButtonLabel = gachaButton.GetComponentInChildren<Text>();
        gachaButtonLabel.fontSize = 13;
        gachaButtonLabel.color = Gold;
        Outline gachaOutline = gachaButton.gameObject.AddComponent<Outline>();
        gachaOutline.effectColor = new Color(0.88f, 0.68f, 1f, 0.62f);
        gachaOutline.effectDistance = new Vector2(1f, -1f);
        gachaButtonGroup = gachaButton.gameObject.AddComponent<CanvasGroup>();

        BuildMenu(parent);
        menuRoot.SetActive(false);
    }

    public void SetHudVisible(bool visible)
    {
        if (buttonGroup == null && gachaButtonGroup == null) return;
        if (!visible && menuOpen) SetMenuOpen(false);
        if (buttonGroup != null)
        {
            buttonGroup.alpha = visible ? 1f : 0f;
            buttonGroup.interactable = visible && !menuOpen;
            buttonGroup.blocksRaycasts = visible && !menuOpen;
        }
        if (gachaButtonGroup != null)
        {
            gachaButtonGroup.alpha = visible ? 1f : 0f;
            gachaButtonGroup.interactable = visible && !menuOpen;
            gachaButtonGroup.blocksRaycasts = visible && !menuOpen;
        }
    }

    private void BuildMenu(Transform parent)
    {
        menuRoot = new GameObject("FAYA Progression Screen", typeof(RectTransform), typeof(Image));
        menuRoot.layer = parent.gameObject.layer;
        menuRoot.transform.SetParent(parent, false);
        RectTransform full = menuRoot.GetComponent<RectTransform>();
        full.anchorMin = Vector2.zero;
        full.anchorMax = Vector2.one;
        full.offsetMin = Vector2.zero;
        full.offsetMax = Vector2.zero;
        menuRoot.GetComponent<Image>().color = new Color(0.008f, 0.015f, 0.035f, 0.94f);

        RectTransform frame = Panel("Main Frame", menuRoot.transform,
            new Vector2(0.035f, 0.045f), new Vector2(0.965f, 0.955f),
            new Color(0.025f, 0.043f, 0.085f, 0.99f));
        Outline border = frame.gameObject.AddComponent<Outline>();
        border.effectColor = new Color(0.43f, 0.57f, 0.82f, 0.5f);
        border.effectDistance = new Vector2(1f, -1f);

        Label("Brand", frame, new Vector2(0.035f, 0.91f), new Vector2(0.7f, 0.97f),
            "F A Y A     /     ПУТЬ ПРОБУЖДЕНИЯ", 11, Gold, TextAnchor.MiddleLeft);
        screenTitle = Label("Screen Title", frame, new Vector2(0.035f, 0.84f), new Vector2(0.72f, 0.92f),
            "Развитие персонажа", 30, Pale, TextAnchor.MiddleLeft);
        MakeButton("Close", frame, new Vector2(0.94f, 0.91f), new Vector2(0.94f, 0.91f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(48f, 44f), "✕", Close);

        Panel("Header Line", frame, new Vector2(0.025f, 0.825f), new Vector2(0.975f, 0.827f),
            new Color(0.48f, 0.61f, 0.85f, 0.32f));

        RectTransform profile = Panel("Character Profile", frame,
            new Vector2(0.025f, 0.075f), new Vector2(0.295f, 0.79f), Card);
        Panel("Profile Accent", profile, new Vector2(0f, 0.995f), new Vector2(1f, 1f),
            new Color(0.82f, 0.67f, 0.43f, 0.95f));
        Label("Profile Overline", profile, new Vector2(0.08f, 0.88f), new Vector2(0.92f, 0.96f),
            "ПРОБУЖДЁННАЯ", 10, Gold, TextAnchor.MiddleCenter);
        Panel("Portrait Halo", profile, new Vector2(0.18f, 0.38f), new Vector2(0.82f, 0.80f),
            new Color(0.10f, 0.16f, 0.27f, 0.95f));
        Label("Portrait Sigil", profile, new Vector2(0.18f, 0.40f), new Vector2(0.82f, 0.79f),
            "✧", 104, Gold, TextAnchor.MiddleCenter);
        Label("Character Name", profile, new Vector2(0.08f, 0.27f), new Vector2(0.92f, 0.37f),
            "ФАЯ", 27, Pale, TextAnchor.MiddleCenter);
        Label("Character Epithet", profile, new Vector2(0.08f, 0.21f), new Vector2(0.92f, 0.28f),
            "ЗВЁЗДНАЯ ФЕЯ", 10, Gold, TextAnchor.MiddleCenter);
        Panel("Profile Divider", profile, new Vector2(0.12f, 0.17f), new Vector2(0.88f, 0.173f),
            new Color(0.55f, 0.66f, 0.86f, 0.28f));
        Label("Level Label", profile, new Vector2(0.08f, 0.09f), new Vector2(0.92f, 0.16f),
            "УРОВЕНЬ  •  НЕ ОПРЕДЕЛЁН", 10, Muted, TextAnchor.MiddleCenter);

        RectTransform right = Panel("Main Content Area", frame,
            new Vector2(0.32f, 0.075f), new Vector2(0.975f, 0.79f), Color.clear);
        right.GetComponent<Image>().color = Color.clear;

        tabLabels = new Text[Tabs.Length];
        tabImages = new Image[Tabs.Length];
        for (int i = 0; i < Tabs.Length; i++)
        {
            int index = i;
            float tabWidth = 1f / Tabs.Length;
            float left = i * tabWidth;
            float rightEdge = (i + 1) * tabWidth;
            RectTransform tab = MakeButton("Tab " + Tabs[i], right,
                new Vector2(left + 0.004f, 0.91f), new Vector2(rightEdge - 0.004f, 1f),
                new Vector2(0f, 1f), Vector2.zero, Vector2.zero, Tabs[i],
                delegate { SelectTab(index); });
            tabImages[i] = tab.GetComponent<Image>();
            tabLabels[i] = tab.GetComponentInChildren<Text>();
            tabLabels[i].fontSize = 11;
            tabLabels[i].fontStyle = FontStyle.Bold;
        }

        contentRoot = Panel("Tab Content", right,
            new Vector2(0f, 0f), new Vector2(1f, 0.88f), Color.clear);
        contentRoot.GetComponent<Image>().color = Color.clear;

        Label("Footer", frame, new Vector2(0.32f, 0.025f), new Vector2(0.975f, 0.065f),
            "ЗВЁЗДНАЯ МАГИЯ     •     ПУТЬ ПРОБУЖДЕНИЯ", 9, Muted, TextAnchor.MiddleCenter);
        SelectTab(0);
    }

    private void SelectTab(int index)
    {
        activeTab = Mathf.Clamp(index, 0, Tabs.Length - 1);
        if (screenTitle != null)
        {
            screenTitle.text = activeTab == GachaTabIndex ? "Звёздный призыв" : "Развитие персонажа";
        }
        for (int i = 0; i < tabLabels.Length; i++)
        {
            bool selected = i == activeTab;
            tabLabels[i].color = selected ? Gold : Muted;
            tabImages[i].color = selected
                ? new Color(0.15f, 0.19f, 0.29f, 0.98f)
                : new Color(0.065f, 0.09f, 0.15f, 0.78f);
        }

        for (int i = contentRoot.childCount - 1; i >= 0; i--)
            Destroy(contentRoot.GetChild(i).gameObject);

        switch (activeTab)
        {
            case 0: DrawOverview(); break;
            case 1: DrawAttributes(); break;
            case 2: DrawAbilities(); break;
            case 3: DrawTalents(); break;
            case GachaTabIndex: DrawGacha(); break;
        }
    }

    private void DrawOverview()
    {
        Label("Overview Eyebrow", contentRoot, new Vector2(0.035f, 0.84f), new Vector2(0.95f, 0.94f),
            "ЗВЁЗДНОЕ ПРОБУЖДЕНИЕ", 12, Gold, TextAnchor.MiddleLeft);
        Label("Overview Heading", contentRoot, new Vector2(0.035f, 0.70f), new Vector2(0.95f, 0.85f),
            "Сила, которая только начинает пробуждаться.", 23, Pale, TextAnchor.MiddleLeft);

        RectTransform magic = Panel("Magic Identity Card", contentRoot,
            new Vector2(0.035f, 0.35f), new Vector2(0.48f, 0.66f), Card);
        Label("Magic Icon", magic, new Vector2(0.06f, 0.2f), new Vector2(0.28f, 0.82f),
            "✧", 62, Gold, TextAnchor.MiddleCenter);
        Label("Magic Title", magic, new Vector2(0.32f, 0.55f), new Vector2(0.94f, 0.84f),
            "Звёздная магия", 18, Pale, TextAnchor.MiddleLeft);
        Label("Magic Description", magic, new Vector2(0.32f, 0.16f), new Vector2(0.94f, 0.58f),
            "Магический образ Фаи.\nКрылья, полёт и звёздные атаки.", 12, Muted, TextAnchor.MiddleLeft);

        RectTransform growth = Panel("Growth Status Card", contentRoot,
            new Vector2(0.52f, 0.35f), new Vector2(0.965f, 0.66f), Card);
        Label("Growth Overline", growth, new Vector2(0.07f, 0.65f), new Vector2(0.92f, 0.88f),
            "СЛЕДУЮЩИЙ ЭТАП", 11, Gold, TextAnchor.MiddleLeft);
        Label("Growth Title", growth, new Vector2(0.07f, 0.36f), new Vector2(0.92f, 0.68f),
            "Путь развития", 19, Pale, TextAnchor.MiddleLeft);
        Label("Growth Description", growth, new Vector2(0.07f, 0.08f), new Vector2(0.92f, 0.38f),
            "Система уровней и улучшений будет подключена отдельно.", 11, Muted, TextAnchor.MiddleLeft);

        Label("Overview Hint", contentRoot, new Vector2(0.035f, 0.10f), new Vector2(0.95f, 0.25f),
            "Выбери вкладку выше, чтобы посмотреть боевые способности и будущие направления развития.", 12,
            Muted, TextAnchor.MiddleLeft);
    }

    private void DrawAttributes()
    {
        SectionHeading("Атрибуты персонажа", "Показатели появятся после подключения системы характеристик.");
        string[] names = { "Здоровье", "Сила атаки", "Защита", "Скорость", "Магическая сила", "Сопротивление" };
        for (int i = 0; i < names.Length; i++)
        {
            int col = i % 2;
            int row = i / 2;
            float x0 = col == 0 ? 0.035f : 0.52f;
            float x1 = col == 0 ? 0.48f : 0.965f;
            float y1 = 0.72f - row * 0.235f;
            RectTransform card = Panel("Attribute " + names[i], contentRoot,
                new Vector2(x0, y1 - 0.19f), new Vector2(x1, y1), Card);
            Label("Attribute Name", card, new Vector2(0.07f, 0.48f), new Vector2(0.72f, 0.88f),
                names[i], 15, Pale, TextAnchor.MiddleLeft);
            Label("Attribute Value", card, new Vector2(0.72f, 0.40f), new Vector2(0.94f, 0.9f),
                "—", 24, Gold, TextAnchor.MiddleRight);
            Label("Attribute Status", card, new Vector2(0.07f, 0.12f), new Vector2(0.92f, 0.43f),
                "ДАННЫЕ НЕ ПОДКЛЮЧЕНЫ", 9, Muted, TextAnchor.MiddleLeft);
        }
    }

    private void DrawAbilities()
    {
        SectionHeading("Боевые способности", "Текущий набор способностей Фаи.");
        AbilityCard("ОБЫЧНАЯ АТАКА", "Звёздная серия",
            "Комбо из пяти последовательных ударов.", 0.70f);
        AbilityCard("E  /  STAR RIFT", "Звёздный разлом",
            "Мощный магический удар по области.", 0.43f);
        AbilityCard("G  /  EDEN", "Эдем",
            "Пробуждение звёздного пространства вокруг Фаи.", 0.16f);
    }

    private void DrawTalents()
    {
        SectionHeading("Таланты и созвездия", "Будущие направления специализации персонажа.");
        string[] names = { "Звёздный отклик", "Крылья рассвета", "Сердце Эдема", "Путь пробуждения" };
        string[] descriptions = {
            "Развитие звёздных атак и боевого ритма.",
            "Развитие мобильности и воздушного боя.",
            "Развитие магии пространства Эдема.",
            "Уникальное направление развития Фаи."
        };
        for (int i = 0; i < names.Length; i++)
        {
            float top = 0.78f - i * 0.19f;
            RectTransform card = Panel("Talent " + names[i], contentRoot,
                new Vector2(0.035f, top - 0.15f), new Vector2(0.965f, top), Card);
            Label("Talent Sigil", card, new Vector2(0.025f, 0.1f), new Vector2(0.12f, 0.9f),
                "✧", 30, Gold, TextAnchor.MiddleCenter);
            Label("Talent Name", card, new Vector2(0.15f, 0.48f), new Vector2(0.76f, 0.88f),
                names[i], 14, Pale, TextAnchor.MiddleLeft);
            Label("Talent Description", card, new Vector2(0.15f, 0.12f), new Vector2(0.84f, 0.5f),
                descriptions[i], 10, Muted, TextAnchor.MiddleLeft);
            Label("Talent Future", card, new Vector2(0.82f, 0.25f), new Vector2(0.96f, 0.75f),
                "ЭТАП II", 9, Gold, TextAnchor.MiddleRight);
        }
    }

    private void DrawGacha()
    {
        SectionHeading("Коллекционный призыв", "БЕТА • карточки сохраняются локально; игровой состав пока не меняется.");

        RectTransform banner = Panel("Gacha Banner", contentRoot,
            new Vector2(0.035f, 0.60f), new Vector2(0.965f, 0.74f),
            new Color(0.075f, 0.065f, 0.16f, 0.98f));
        Outline bannerOutline = banner.gameObject.AddComponent<Outline>();
        bannerOutline.effectColor = new Color(0.69f, 0.49f, 1f, 0.52f);
        bannerOutline.effectDistance = new Vector2(1f, -1f);
        Panel("Banner Icon Halo", banner, new Vector2(0.025f, 0.12f), new Vector2(0.16f, 0.88f),
            new Color(0.26f, 0.18f, 0.39f, 0.94f));
        Label("Banner Star", banner, new Vector2(0.025f, 0.12f), new Vector2(0.16f, 0.88f),
            "✦", 42, Gold, TextAnchor.MiddleCenter);
        Label("Banner Title", banner, new Vector2(0.19f, 0.56f), new Vector2(0.74f, 0.90f),
            "БАННЕР БЕТЫ  •  ИСТИННОЕ ПРОБУЖДЕНИЕ", 12, Gold, TextAnchor.MiddleLeft);
        Label("Banner Description", banner, new Vector2(0.19f, 0.12f), new Vector2(0.75f, 0.58f),
            "Фая, Анна и герои звёздной истории.\n5★ 3%   •   4★ 12%   •   3★ 85%   •   x10 гарантирует 4★+",
            10, Muted, TextAnchor.MiddleLeft);
        int tokens = GetBetaTokens();
        Label("Beta Token Balance", banner, new Vector2(0.77f, 0.48f), new Vector2(0.97f, 0.88f),
            tokens + "  ✧", 19, Gold, TextAnchor.MiddleRight);
        Label("Beta Token Caption", banner, new Vector2(0.77f, 0.18f), new Vector2(0.97f, 0.50f),
            "БЕТА-ЖЕТОНЫ", 9, Muted, TextAnchor.MiddleRight);

        RectTransform singlePull = MakeButton("Gacha Single Pull", contentRoot,
            new Vector2(0.035f, 0.405f), new Vector2(0.485f, 0.505f),
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
            "ПРИЗЫВ ×1   •   " + SinglePullCost + " ✧", delegate { PullCharacters(1); });
        singlePull.GetComponent<Image>().color = new Color(0.19f, 0.15f, 0.25f, 0.98f);
        singlePull.GetComponentInChildren<Text>().fontSize = 13;
        singlePull.GetComponentInChildren<Text>().color = Pale;

        RectTransform tenPull = MakeButton("Gacha Ten Pull", contentRoot,
            new Vector2(0.515f, 0.405f), new Vector2(0.965f, 0.505f),
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
            "ПРИЗЫВ ×10   •   " + TenPullCost + " ✧", delegate { PullCharacters(10); });
        tenPull.GetComponent<Image>().color = new Color(0.31f, 0.20f, 0.12f, 0.98f);
        tenPull.GetComponentInChildren<Text>().fontSize = 13;
        tenPull.GetComponentInChildren<Text>().color = Gold;

        RectTransform testTokens = MakeButton("Gacha Beta Token Grant", contentRoot,
            new Vector2(0.33f, 0.335f), new Vector2(0.67f, 0.39f),
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
            "+1600 ТЕСТОВЫХ ЖЕТОНОВ", GrantBetaTokens);
        testTokens.GetComponent<Image>().color = new Color(0.055f, 0.12f, 0.16f, 0.92f);
        testTokens.GetComponentInChildren<Text>().fontSize = 10;
        testTokens.GetComponentInChildren<Text>().color = new Color(0.62f, 0.91f, 0.90f, 1f);

        RectTransform result = Panel("Gacha Result", contentRoot,
            new Vector2(0.035f, 0.205f), new Vector2(0.965f, 0.32f), Card);
        Label("Gacha Result Text", result, new Vector2(0.025f, 0.08f), new Vector2(0.975f, 0.92f),
            lastGachaResult, 10, Pale, TextAnchor.MiddleLeft);

        int ownedCharacterCount = 0;
        for (int i = 0; i < BetaRoster.Length; i++)
        {
            if (GetOwnedCount(BetaRoster[i]) > 0) ownedCharacterCount++;
        }
        Label("Gacha Collection Header", contentRoot, new Vector2(0.035f, 0.158f), new Vector2(0.965f, 0.205f),
            "БЕТА-КОЛЛЕКЦИЯ   •   " + ownedCharacterCount + "/" + BetaRoster.Length + " ГЕРОЕВ",
            9, Gold, TextAnchor.MiddleLeft);

        const float gridLeft = 0.035f;
        const float gridRight = 0.965f;
        const float gap = 0.014f;
        float cellWidth = (gridRight - gridLeft - gap * 2f) / 3f;
        for (int i = 0; i < BetaRoster.Length; i++)
        {
            int column = i % 3;
            int row = i / 3;
            float x0 = gridLeft + column * (cellWidth + gap);
            float x1 = x0 + cellWidth;
            float y0 = row == 0 ? 0.078f : 0.006f;
            float y1 = row == 0 ? 0.151f : 0.076f;
            BetaCharacter character = BetaRoster[i];
            int owned = GetOwnedCount(character);
            RectTransform card = Panel("Collection " + character.Id, contentRoot,
                new Vector2(x0, y0), new Vector2(x1, y1),
                new Color(0.055f, 0.075f, 0.13f, 0.96f));
            Outline cardOutline = card.gameObject.AddComponent<Outline>();
            Color rarityColor = character.Accent;
            cardOutline.effectColor = new Color(rarityColor.r, rarityColor.g, rarityColor.b, owned > 0 ? 0.62f : 0.20f);
            cardOutline.effectDistance = new Vector2(1f, -1f);
            Label("Collection Sigil", card, new Vector2(0.02f, 0.06f), new Vector2(0.19f, 0.94f),
                "✧", 19, rarityColor, TextAnchor.MiddleCenter);
            Label("Collection Character", card, new Vector2(0.21f, 0.43f), new Vector2(0.97f, 0.92f),
                character.Name, 9, owned > 0 ? Pale : Muted, TextAnchor.MiddleLeft);
            Label("Collection Rarity", card, new Vector2(0.21f, 0.04f), new Vector2(0.97f, 0.48f),
                new string('★', character.Rarity) + (owned > 0 ? "   •   ×" + owned : "   •   НЕ ПОЛУЧЕНА"),
                8, owned > 0 ? rarityColor : Muted, TextAnchor.MiddleLeft);
        }
    }

    private int GetBetaTokens()
    {
        if (!PlayerPrefs.HasKey(GachaTokensSaveKey))
        {
            PlayerPrefs.SetInt(GachaTokensSaveKey, InitialBetaTokens);
            PlayerPrefs.Save();
        }
        return Mathf.Max(0, PlayerPrefs.GetInt(GachaTokensSaveKey, InitialBetaTokens));
    }

    private int GetOwnedCount(BetaCharacter character)
    {
        return PlayerPrefs.GetInt("FAYA.Gacha.Beta.Owned." + character.Id, 0);
    }

    private void GrantBetaTokens()
    {
        PlayerPrefs.SetInt(GachaTokensSaveKey, GetBetaTokens() + InitialBetaTokens);
        PlayerPrefs.Save();
        lastGachaResult = "Добавлено 1600 тестовых жетонов. Это бета-валюта, покупок за реальные деньги нет.";
        SelectTab(GachaTabIndex);
    }

    private void PullCharacters(int count)
    {
        int cost = count == 10 ? TenPullCost : SinglePullCost;
        int balance = GetBetaTokens();
        if (balance < cost)
        {
            lastGachaResult = "Не хватает жетонов. Пополни тестовый запас кнопкой ниже — валюта бесплатная.";
            SelectTab(GachaTabIndex);
            return;
        }

        PlayerPrefs.SetInt(GachaTokensSaveKey, balance - cost);
        string[] resultNames = new string[count];
        int lastOwnedCount = 0;
        bool hasFourStarOrHigher = false;
        for (int i = 0; i < count; i++)
        {
            bool guaranteeRare = count == 10 && i == count - 1 && !hasFourStarOrHigher;
            BetaCharacter character = RollBetaCharacter(guaranteeRare);
            if (character.Rarity >= 4) hasFourStarOrHigher = true;

            int owned = GetOwnedCount(character);
            lastOwnedCount = owned + 1;
            PlayerPrefs.SetInt("FAYA.Gacha.Beta.Owned." + character.Id, lastOwnedCount);
            resultNames[i] = (owned == 0 ? "НОВОЕ: " : "Дубликат: ") + character.Name +
                " (" + new string('★', character.Rarity) + ")";
        }
        PlayerPrefs.Save();

        lastGachaResult = count == 1
            ? resultNames[0] + "  •  в коллекции: ×" + lastOwnedCount
            : "Призыв ×10: " + string.Join("  •  ", resultNames);
        SelectTab(GachaTabIndex);
    }

    private static BetaCharacter RollBetaCharacter(bool guaranteeFourStarOrHigher)
    {
        float rarityRoll = UnityEngine.Random.value;
        int rarity = rarityRoll < 0.03f ? 5 : (rarityRoll < 0.15f ? 4 : 3);
        if (guaranteeFourStarOrHigher && rarity < 4) rarity = 4;

        int eligibleCount = 0;
        for (int i = 0; i < BetaRoster.Length; i++)
        {
            if (BetaRoster[i].Rarity == rarity) eligibleCount++;
        }
        int selected = UnityEngine.Random.Range(0, Mathf.Max(1, eligibleCount));
        for (int i = 0; i < BetaRoster.Length; i++)
        {
            if (BetaRoster[i].Rarity != rarity) continue;
            if (selected-- == 0) return BetaRoster[i];
        }
        return BetaRoster[0];
    }

    private void SectionHeading(string title, string subtitle)
    {
        Label("Section Title", contentRoot, new Vector2(0.035f, 0.84f), new Vector2(0.96f, 0.96f),
            title, 22, Pale, TextAnchor.MiddleLeft);
        Label("Section Subtitle", contentRoot, new Vector2(0.035f, 0.76f), new Vector2(0.96f, 0.85f),
            subtitle, 11, Muted, TextAnchor.MiddleLeft);
    }

    private void AbilityCard(string key, string title, string description, float top)
    {
        RectTransform card = Panel("Ability " + title, contentRoot,
            new Vector2(0.035f, top - 0.22f), new Vector2(0.965f, top), Card);
        Label("Ability Key", card, new Vector2(0.025f, 0.12f), new Vector2(0.17f, 0.88f),
            key, 11, Gold, TextAnchor.MiddleCenter);
        Panel("Ability Divider", card, new Vector2(0.18f, 0.18f), new Vector2(0.182f, 0.82f),
            new Color(0.58f, 0.68f, 0.86f, 0.25f));
        Label("Ability Name", card, new Vector2(0.22f, 0.48f), new Vector2(0.94f, 0.88f),
            title, 16, Pale, TextAnchor.MiddleLeft);
        Label("Ability Description", card, new Vector2(0.22f, 0.12f), new Vector2(0.94f, 0.5f),
            description, 11, Muted, TextAnchor.MiddleLeft);
    }

    private RectTransform Panel(string name, Transform parent, Vector2 min, Vector2 max, Color color)
    {
        return FayaUIFactory.CreatePanel(name, parent, min, max, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero, color);
    }

    private Text Label(string name, Transform parent, Vector2 min, Vector2 max,
        string value, int size, Color color, TextAnchor alignment)
    {
        Text text = FayaUIFactory.CreateText(name, parent, min, max, new Vector2(0.5f, 0.5f),
            Vector2.zero, Vector2.zero, size, color, alignment);
        text.text = value;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = Mathf.Max(8, size - 2);
        text.resizeTextMaxSize = size;
        text.raycastTarget = false;
        return text;
    }

    private RectTransform MakeButton(string name, Transform parent, Vector2 min, Vector2 max,
        Vector2 pivot, Vector2 position, Vector2 size, string caption, UnityEngine.Events.UnityAction action)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.layer = parent.gameObject.layer;
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        Image image = go.GetComponent<Image>();
        image.color = new Color(0.075f, 0.11f, 0.18f, 0.9f);
        Button button = go.GetComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(action);
        Text label = Label(name + " Label", go.transform, Vector2.zero, Vector2.one,
            caption, 11, Pale, TextAnchor.MiddleCenter);
        label.fontStyle = FontStyle.Bold;
        return rect;
    }

    private void Open() { SetMenuOpen(true); }

    private void OpenGacha()
    {
        activeTab = GachaTabIndex;
        SetMenuOpen(true);
    }

    private void Close() { SetMenuOpen(false); }

    private void SetMenuOpen(bool open)
    {
        if (menuOpen == open) return;
        menuOpen = open;
        menuRoot.SetActive(open);
        if (buttonGroup != null)
        {
            buttonGroup.interactable = !open;
            buttonGroup.blocksRaycasts = !open;
        }
        if (gachaButtonGroup != null)
        {
            gachaButtonGroup.interactable = !open;
            gachaButtonGroup.blocksRaycasts = !open;
        }

        if (open)
        {
            if (player != null) { playerWasEnabled = player.enabled; player.enabled = false; }
            if (cameraController == null && Camera.main != null)
                cameraController = Camera.main.GetComponent<ThirdPersonCamera>();
            if (cameraController != null) { cameraWasEnabled = cameraController.enabled; cameraController.enabled = false; }
            cursorWasVisible = Cursor.visible;
            previousCursorLock = Cursor.lockState;
            previousTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
            SelectTab(activeTab);
        }
        else
        {
            if (player != null) player.enabled = playerWasEnabled;
            if (cameraController != null) cameraController.enabled = cameraWasEnabled;
            Cursor.visible = cursorWasVisible;
            Cursor.lockState = previousCursorLock;
            Time.timeScale = previousTimeScale;
        }
    }

    private void Update()
    {
        if (menuOpen && Input.GetKeyDown(KeyCode.Escape)) Close();
    }

    private void EnsureEventSystem()
    {
        if (FindObjectOfType<EventSystem>() != null) return;
        new GameObject("FAYA UI Event System", typeof(EventSystem), typeof(StandaloneInputModule));
    }

    private void OnDisable()
    {
        if (menuOpen) SetMenuOpen(false);
    }
}
