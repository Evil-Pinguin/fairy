using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

/// <summary>
/// Celestial character progression screen. Presentation only: no stats or progression data is changed.
/// </summary>
public sealed class CharacterProgressionUI : MonoBehaviour
{
    private static readonly Color Gold = new Color(0.94f, 0.82f, 0.58f, 1f);
    private static readonly Color Blue = new Color(0.68f, 0.81f, 1f, 1f);
    private static readonly Color Muted = new Color(0.65f, 0.72f, 0.86f, 1f);
    private static readonly Color Panel = new Color(0.035f, 0.055f, 0.105f, 0.97f);
    private static readonly string[] Tabs = { "ОБЗОР", "ХАРАКТЕРИСТИКИ", "СПОСОБНОСТИ", "ТАЛАНТЫ" };

    private Player player;
    private RectTransform screenRoot;
    private CanvasGroup buttonGroup;
    private GameObject menuRoot;
    private Text[] tabLabels;
    private RectTransform contentRoot;
    private int activeTab;
    private bool initialized;
    private bool menuOpen;
    private bool playerWasEnabled;
    private ThirdPersonCamera cameraController;
    private bool cameraWasEnabled;
    private bool cursorWasVisible;
    private CursorLockMode previousCursorLock;
    private float previousTimeScale = 1f;

    public void Initialize(Transform parent, Player target)
    {
        if (initialized) return;
        initialized = true;
        player = target;
        cameraController = Camera.main != null ? Camera.main.GetComponent<ThirdPersonCamera>() : null;
        EnsureEventSystem();

        screenRoot = FayaUIFactory.CreatePanel("FAYA Progression HUD Root", parent,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero,
            new Color(0f, 0f, 0f, 0f));
        screenRoot.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0f);

        RectTransform button = CreateButton("Progression Button", screenRoot,
            new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-34f, -34f), new Vector2(188f, 48f), "✧  РАЗВИТИЕ", Open);
        Image buttonImage = button.GetComponent<Image>();
        buttonImage.color = new Color(0.08f, 0.12f, 0.22f, 0.82f);
        Outline outline = button.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.57f, 0.72f, 1f, 0.65f);
        outline.effectDistance = new Vector2(1f, -1f);
        buttonGroup = button.gameObject.AddComponent<CanvasGroup>();

        BuildMenu(parent);
        menuRoot.SetActive(false);
    }

    public void SetHudVisible(bool visible)
    {
        if (buttonGroup == null) return;
        if (!visible && menuOpen) SetMenuOpen(false);
        buttonGroup.alpha = visible ? 1f : 0f;
        buttonGroup.interactable = visible && !menuOpen;
        buttonGroup.blocksRaycasts = visible && !menuOpen;
    }

    private void BuildMenu(Transform parent)
    {
        menuRoot = new GameObject("FAYA Character Progression Screen", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        menuRoot.layer = parent.gameObject.layer;
        menuRoot.transform.SetParent(parent, false);
        RectTransform full = menuRoot.GetComponent<RectTransform>();
        full.anchorMin = Vector2.zero;
        full.anchorMax = Vector2.one;
        full.offsetMin = Vector2.zero;
        full.offsetMax = Vector2.zero;
        menuRoot.GetComponent<Image>().color = new Color(0.008f, 0.018f, 0.045f, 0.91f);

        RectTransform frame = FayaUIFactory.CreatePanel("Progression Main Frame", full,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(1160f, 760f), Panel);
        Outline frameOutline = frame.gameObject.AddComponent<Outline>();
        frameOutline.effectColor = new Color(0.48f, 0.63f, 0.91f, 0.55f);
        frameOutline.effectDistance = new Vector2(2f, -2f);

        FayaUIFactory.CreateText("Progression Eyebrow", frame,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            new Vector2(38f, -22f), new Vector2(-110f, 22f), 11, Gold, TextAnchor.MiddleLeft).text = "F A Y A   /   ПУТЬ ПРОБУЖДЕНИЯ";
        FayaUIFactory.CreateText("Progression Title", frame,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            new Vector2(38f, -56f), new Vector2(-110f, 48f), 30, Color.white, TextAnchor.MiddleLeft).text = "Развитие персонажа";
        CreateButton("Close Progression", frame, new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(1f, 1f), new Vector2(-28f, -32f), new Vector2(42f, 42f), "×", Close);

        RectTransform divider = FayaUIFactory.CreatePanel("Progression Header Divider", frame,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -112f), new Vector2(-2f, 1f), new Color(0.55f, 0.68f, 0.9f, 0.32f));

        RectTransform sidebar = FayaUIFactory.CreatePanel("Progression Sidebar", frame,
            new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
            new Vector2(24f, -12f), new Vector2(238f, -140f), new Color(0.07f, 0.095f, 0.16f, 0.56f));
        tabLabels = new Text[Tabs.Length];
        for (int i = 0; i < Tabs.Length; i++)
        {
            int tab = i;
            RectTransform tabButton = CreateButton("Progression Tab " + Tabs[i], sidebar,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -24f - i * 66f), new Vector2(-20f, 52f), Tabs[i],
                delegate { SelectTab(tab); });
            tabButton.GetComponent<Image>().color = new Color(0.12f, 0.17f, 0.27f, 0.35f);
            tabLabels[i] = tabButton.GetComponentInChildren<Text>();
            tabLabels[i].alignment = TextAnchor.MiddleLeft;
            tabLabels[i].fontSize = 12;
            tabLabels[i].fontStyle = FontStyle.Bold;
            tabLabels[i].rectTransform.offsetMin = new Vector2(18f, 0f);
            tabLabels[i].rectTransform.offsetMax = new Vector2(-8f, 0f);
        }

        contentRoot = FayaUIFactory.CreatePanel("Progression Content", frame,
            new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f),
            new Vector2(278f, -12f), new Vector2(-302f, -140f), new Color(0f, 0f, 0f, 0f));
        contentRoot.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0f);

        FayaUIFactory.CreateText("Progression Footer", frame,
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 12f), new Vector2(-48f, 22f), 10, Muted, TextAnchor.MiddleCenter).text =
            "СИСТЕМА РАЗВИТИЯ  ·  ПРОБУЖДЕНИЕ ЗВЁЗДНОЙ МАГИИ";
    }

    private void SelectTab(int index)
    {
        activeTab = Mathf.Clamp(index, 0, Tabs.Length - 1);
        for (int i = contentRoot.childCount - 1; i >= 0; i--)
            Destroy(contentRoot.GetChild(i).gameObject);
        for (int i = 0; i < tabLabels.Length; i++)
        {
            tabLabels[i].color = i == activeTab ? Gold : Muted;
            tabLabels[i].transform.parent.GetComponent<Image>().color =
                i == activeTab ? new Color(0.19f, 0.23f, 0.34f, 0.88f) : new Color(0.12f, 0.17f, 0.27f, 0.35f);
        }

        switch (activeTab)
        {
            case 0: DrawOverview(); break;
            case 1: DrawAttributes(); break;
            case 2: DrawAbilities(); break;
            case 3: DrawTalents(); break;
        }
    }

    private void DrawOverview()
    {
        CreatePortraitCard();
        CreateInfoCard("ЗВЁЗДНОЕ ПРОБУЖДЕНИЕ", "Магический образ Фаи связан со звёздной магией.\n\nЕё истинный потенциал ещё предстоит раскрыть.", 0.52f, 0.72f);
        CreateInfoCard("СЛЕДУЮЩИЙ ЭТАП", "Система уровней, опыт и ресурсы развития появятся позже.\n\nСейчас это предварительный экран будущей системы.", 0.52f, 0.27f);
    }

    private void DrawAttributes()
    {
        AddSectionTitle("Характеристики персонажа", "Базовые параметры будут подключены к игровой системе позже.");
        string[] names = { "Здоровье", "Сила атаки", "Защита", "Скорость", "Владение магией", "Сопротивление" };
        for (int i = 0; i < names.Length; i++)
        {
            float y = 0.78f - (i / 2) * 0.25f;
            float x = (i % 2 == 0) ? 0.25f : 0.75f;
            RectTransform card = FayaUIFactory.CreatePanel("Attribute " + names[i], contentRoot,
                new Vector2(x, y), new Vector2(x, y), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(300f, 112f), new Color(0.09f, 0.13f, 0.22f, 0.88f));
            FayaUIFactory.CreateText("Attribute Name", card, Vector2.zero, Vector2.one,
                new Vector2(0f, 0.5f), new Vector2(20f, 18f), new Vector2(-40f, -28f),
                14, Blue, TextAnchor.MiddleLeft).text = names[i];
            FayaUIFactory.CreateText("Attribute Value", card, Vector2.zero, Vector2.one,
                new Vector2(1f, 0.5f), new Vector2(-20f, 18f), new Vector2(-40f, -28f),
                22, Color.white, TextAnchor.MiddleRight).text = "—";
            FayaUIFactory.CreateText("Attribute Note", card, Vector2.zero, Vector2.one,
                new Vector2(0f, 0.5f), new Vector2(20f, -22f), new Vector2(-40f, -20f),
                9, Muted, TextAnchor.MiddleLeft).text = "ПОКАЗАТЕЛЬ НЕ ПОДКЛЮЧЁН";
        }
    }

    private void DrawAbilities()
    {
        AddSectionTitle("Способности Фаи", "Список отражает текущие игровые механики. Улучшения пока недоступны.");
        CreateAbilityCard("Обычная атака", "Звёздная серия", "Комбо из пяти последовательных ударов.", 0.78f);
        CreateAbilityCard("E  ·  Star Rift", "Звёздный разлом", "Мощный магический удар по области.", 0.52f);
        CreateAbilityCard("G  ·  Eden", "Эдем", "Пробуждение звёздного пространства вокруг Фаи.", 0.26f);
    }

    private void DrawTalents()
    {
        AddSectionTitle("Таланты и созвездия", "Будущая система особых усилений персонажа.");
        string[] names = { "Звёздный отклик", "Крылья рассвета", "Сердце Эдема", "Путь пробуждения" };
        for (int i = 0; i < names.Length; i++)
        {
            float y = 0.78f - i * 0.19f;
            RectTransform card = FayaUIFactory.CreatePanel("Talent " + names[i], contentRoot,
                new Vector2(0.5f, y), new Vector2(0.5f, y), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(650f, 78f), new Color(0.09f, 0.13f, 0.22f, 0.88f));
            FayaUIFactory.CreateText("Talent Icon", card, new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(48f, 0f),
                25, Gold, TextAnchor.MiddleCenter).text = "✧";
            FayaUIFactory.CreateText("Talent Name", card, new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(0f, 0.5f), new Vector2(82f, 0f), new Vector2(-170f, 0f),
                14, Color.white, TextAnchor.MiddleLeft).text = names[i];
            FayaUIFactory.CreateText("Talent Locked", card, new Vector2(1f, 0f), new Vector2(1f, 1f),
                new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(130f, 0f),
                9, Muted, TextAnchor.MiddleRight).text = "СКОРО";
        }
    }

    private void CreatePortraitCard()
    {
        RectTransform card = FayaUIFactory.CreatePanel("Progression Character Portrait", contentRoot,
            new Vector2(0.24f, 0.5f), new Vector2(0.24f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(250f, 470f), new Color(0.09f, 0.13f, 0.22f, 0.92f));
        FayaUIFactory.CreateText("Character Sigil", card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, 55f), new Vector2(150f, 150f),
            92, Gold, TextAnchor.MiddleCenter).text = "✧";
        FayaUIFactory.CreateText("Character Display Name", card, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, -55f), new Vector2(-24f, 42f),
            24, Color.white, TextAnchor.MiddleCenter).text = "ФАЯ";
        FayaUIFactory.CreateText("Character Level", card, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, -100f), new Vector2(-24f, 24f),
            11, Gold, TextAnchor.MiddleCenter).text = "УРОВЕНЬ  —";
        FayaUIFactory.CreateText("Character Progression Placeholder", card, new Vector2(0f, 0f),
            new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 18f),
            new Vector2(-24f, 36f), 9, Muted, TextAnchor.MiddleCenter).text = "ПУТЬ ПРОБУЖДЕНИЯ";
    }

    private void CreateInfoCard(string title, string body, float x, float y)
    {
        RectTransform card = FayaUIFactory.CreatePanel(title, contentRoot,
            new Vector2(x, y), new Vector2(x, y), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(430f, 190f), new Color(0.09f, 0.13f, 0.22f, 0.88f));
        FayaUIFactory.CreateText("Card Title", card, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0f, 1f), new Vector2(22f, -18f), new Vector2(-44f, 28f),
            13, Gold, TextAnchor.MiddleLeft).text = title;
        FayaUIFactory.CreateText("Card Body", card, Vector2.zero, Vector2.one,
            new Vector2(0f, 0.5f), new Vector2(22f, 0f), new Vector2(-44f, -62f),
            13, new Color(0.84f, 0.88f, 0.96f, 1f), TextAnchor.UpperLeft).text = body;
    }

    private void CreateAbilityCard(string key, string title, string description, float y)
    {
        RectTransform card = FayaUIFactory.CreatePanel("Ability " + title, contentRoot,
            new Vector2(0.5f, y), new Vector2(0.5f, y), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(650f, 126f), new Color(0.09f, 0.13f, 0.22f, 0.88f));
        FayaUIFactory.CreateText("Ability Key", card, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
            new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(78f, 54f),
            16, Gold, TextAnchor.MiddleCenter).text = key;
        FayaUIFactory.CreateText("Ability Name", card, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(0f, 0.5f), new Vector2(112f, 18f), new Vector2(-140f, 30f),
            15, Color.white, TextAnchor.MiddleLeft).text = title;
        FayaUIFactory.CreateText("Ability Description", card, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f),
            new Vector2(0f, 0.5f), new Vector2(112f, -20f), new Vector2(-140f, 30f),
            11, Muted, TextAnchor.MiddleLeft).text = description;
        FayaUIFactory.CreateText("Ability Future Upgrade", card, new Vector2(1f, 0.5f),
            new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-18f, 0f),
            new Vector2(110f, 30f), 9, Gold, TextAnchor.MiddleRight).text = "УЛУЧШЕНИЯ\nСКОРО";
    }

    private void AddSectionTitle(string title, string subtitle)
    {
        FayaUIFactory.CreateText("Section Title", contentRoot,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            new Vector2(8f, -8f), new Vector2(-16f, 34f), 20, Color.white, TextAnchor.MiddleLeft).text = title;
        FayaUIFactory.CreateText("Section Subtitle", contentRoot,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            new Vector2(8f, -42f), new Vector2(-16f, 28f), 10, Muted, TextAnchor.MiddleLeft).text = subtitle;
    }

    private RectTransform CreateButton(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 pivot, Vector2 position, Vector2 size, string caption, UnityEngine.Events.UnityAction action)
    {
        GameObject buttonObject = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObject.layer = parent.gameObject.layer;
        buttonObject.transform.SetParent(parent, false);
        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        Image image = buttonObject.GetComponent<Image>();
        image.color = new Color(0.12f, 0.17f, 0.27f, 0.72f);
        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;
        button.onClick.AddListener(action);
        Text label = FayaUIFactory.CreateText(name + " Label", buttonObject.transform,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero,
            new Vector2(-12f, -6f), 12, Color.white, TextAnchor.MiddleCenter);
        label.fontStyle = FontStyle.Bold;
        return rect;
    }

    private void Open() { SetMenuOpen(true); }
    private void Close() { SetMenuOpen(false); }

    private void SetMenuOpen(bool open)
    {
        menuOpen = open;
        if (menuRoot != null) menuRoot.SetActive(open);
        if (buttonGroup != null)
        {
            buttonGroup.interactable = !open;
            buttonGroup.blocksRaycasts = !open;
        }

        if (open)
        {
            if (player != null)
            {
                playerWasEnabled = player.enabled;
                player.enabled = false;
            }
            if (cameraController == null && Camera.main != null)
                cameraController = Camera.main.GetComponent<ThirdPersonCamera>();
            if (cameraController != null)
            {
                cameraWasEnabled = cameraController.enabled;
                cameraController.enabled = false;
            }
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
        if (!initialized || !menuOpen) return;
        if (Input.GetKeyDown(KeyCode.Escape)) Close();
    }

    private void EnsureEventSystem()
    {
        if (FindObjectOfType<EventSystem>() != null) return;
        GameObject eventObject = new GameObject("FAYA UI Event System", typeof(EventSystem), typeof(StandaloneInputModule));
        eventObject.layer = 5;
    }

    private void OnDisable()
    {
        if (menuOpen) SetMenuOpen(false);
    }
}
