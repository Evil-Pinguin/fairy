using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(150)]
public sealed class DialogueUI : MonoBehaviour
{
    [SerializeField, Min(4f)] private float charactersPerSecond = 38f;

    private Canvas canvas;
    private RectTransform interactionPromptPanel;
    private RectTransform systemMessagePanel;
    private RectTransform dialoguePanel;
    private RectTransform portraitFrame;
    private RawImage portraitImage;
    private AspectRatioFitter portraitAspectFitter;
    private Text speakerText;
    private RectTransform speakerRect;
    private Text bodyText;
    private RectTransform bodyRect;
    private Text choicesText;
    private RectTransform choicesRect;
    private Text hintText;
    private Text interactionPromptText;
    private Text systemMessageText;
    private string currentLine = string.Empty;
    private int visibleCharacters;
    private float characterProgress;
    private float systemMessageUntil;
    private bool conversationActive;
    private bool nodeHasChoices;
    private bool systemMessageVisibleBeforeConversation;

    public bool IsTextComplete => visibleCharacters >= currentLine.Length;
    public bool CanDisplayConversation => isActiveAndEnabled && canvas != null && canvas.isActiveAndEnabled;

    private void Awake()
    {
        EnsureUI();
    }

    private void OnEnable()
    {
        EnsureUI();
    }

    private void Update()
    {
        if (conversationActive && !IsTextComplete)
        {
            characterProgress += Mathf.Max(4f, charactersPerSecond) * Time.unscaledDeltaTime;
            int nextVisibleCharacters = Mathf.Clamp(Mathf.FloorToInt(characterProgress), 0, currentLine.Length);
            if (nextVisibleCharacters != visibleCharacters)
            {
                visibleCharacters = nextVisibleCharacters;
                bodyText.text = currentLine.Substring(0, visibleCharacters);
            }
        }

        if (nodeHasChoices && IsTextComplete && choicesText != null && !choicesText.gameObject.activeSelf)
        {
            choicesText.gameObject.SetActive(true);
        }

        if (systemMessagePanel != null && systemMessagePanel.gameObject.activeSelf && Time.unscaledTime >= systemMessageUntil)
        {
            systemMessagePanel.gameObject.SetActive(false);
        }
    }

    public void SetInteractionPrompt(NPCInteraction npc)
    {
        EnsureUI();
        if (!CanDisplayConversation)
        {
            return;
        }
        bool shouldShow = npc != null && !conversationActive;
        interactionPromptPanel.gameObject.SetActive(shouldShow);
        if (shouldShow)
        {
            interactionPromptText.text = "[E]  ПОГОВОРИТЬ  ·  " + npc.DisplayName;
        }
    }

    public void BeginConversation()
    {
        EnsureUI();
        if (!conversationActive)
        {
            systemMessageVisibleBeforeConversation = IsActuallyVisible(systemMessagePanel) &&
                Time.unscaledTime < systemMessageUntil;
        }
        conversationActive = true;
        interactionPromptPanel.gameObject.SetActive(false);
        dialoguePanel.gameObject.SetActive(true);
        systemMessagePanel.gameObject.SetActive(false);
    }

    public void ShowNode(DialogueNode node)
    {
        EnsureUI();
        if (node == null)
        {
            EndConversation();
            return;
        }

        conversationActive = true;
        dialoguePanel.gameObject.SetActive(true);
        speakerText.text = string.IsNullOrEmpty(node.speakerName) ? string.Empty : node.speakerName.ToUpperInvariant();
        currentLine = node.text ?? string.Empty;
        visibleCharacters = 0;
        characterProgress = 0f;
        bodyText.text = string.Empty;
        nodeHasChoices = node.choices != null && node.choices.Length > 0;
        bool hasPortrait = node.portrait != null;
        portraitImage.texture = hasPortrait ? node.portrait : null;
        portraitFrame.gameObject.SetActive(hasPortrait);
        if (hasPortrait)
        {
            portraitAspectFitter.aspectRatio = node.portrait.height > 0
                ? node.portrait.width / (float)node.portrait.height
                : 1f;
        }
        ApplyTextLayout(hasPortrait);
        choicesText.text = BuildChoices(node);
        choicesText.gameObject.SetActive(false);
        hintText.text = nodeHasChoices
            ? "ВЫБЕРИТЕ ВАРИАНТ КЛАВИШАМИ 1–9  ·  ESC — ЗАКРЫТЬ"
            : "ПРОБЕЛ / ENTER — ДАЛЕЕ  ·  ESC — ЗАКРЫТЬ";
    }

    private bool IsActuallyVisible(RectTransform element)
    {
        return element != null && element.gameObject.activeInHierarchy && canvas != null && canvas.isActiveAndEnabled;
    }

    private void ApplyTextLayout(bool hasPortrait)
    {
        float leftInset = hasPortrait ? 238f : 38f;
        float horizontalInset = leftInset + 38f;
        speakerRect.anchoredPosition = new Vector2(leftInset, -22f);
        speakerRect.sizeDelta = new Vector2(-horizontalInset, 34f);
        bodyRect.anchoredPosition = new Vector2(leftInset, -64f);
        bodyRect.sizeDelta = new Vector2(-horizontalInset, nodeHasChoices ? 108f : 198f);
        choicesRect.anchoredPosition = new Vector2(leftInset, 48f);
        choicesRect.sizeDelta = new Vector2(-horizontalInset, 82f);
    }

    private static string BuildChoices(DialogueNode node)
    {
        if (node.choices == null || node.choices.Length == 0)
        {
            return string.Empty;
        }

        System.Text.StringBuilder builder = new System.Text.StringBuilder();
        int count = Mathf.Min(9, node.choices.Length);
        for (int i = 0; i < count; i++)
        {
            DialogueChoice choice = node.choices[i];
            if (choice == null)
            {
                continue;
            }
            if (builder.Length > 0)
            {
                builder.Append('\n');
            }
            builder.Append('[').Append(i + 1).Append("]  ").Append(choice.text ?? string.Empty);
        }
        return builder.ToString();
    }

    public void CompleteText()
    {
        if (bodyText == null || !conversationActive)
        {
            return;
        }
        visibleCharacters = currentLine.Length;
        characterProgress = visibleCharacters;
        bodyText.text = currentLine;
    }

    public void SetSystemMessage(string message)
    {
        EnsureUI();
        if (string.IsNullOrEmpty(message))
        {
            systemMessageUntil = 0f;
            systemMessageVisibleBeforeConversation = false;
            systemMessagePanel.gameObject.SetActive(false);
            return;
        }
        systemMessageText.text = message;
        systemMessageUntil = Time.unscaledTime + 3.5f;
        systemMessagePanel.gameObject.SetActive(!conversationActive);
    }

    public void EndConversation()
    {
        bool restoreSystemMessage = systemMessageVisibleBeforeConversation &&
            Time.unscaledTime < systemMessageUntil;
        systemMessageVisibleBeforeConversation = false;
        conversationActive = false;
        currentLine = string.Empty;
        visibleCharacters = 0;
        nodeHasChoices = false;
        if (dialoguePanel != null)
        {
            dialoguePanel.gameObject.SetActive(false);
        }
        if (portraitFrame != null)
        {
            portraitFrame.gameObject.SetActive(false);
        }
        if (portraitImage != null)
        {
            portraitImage.texture = null;
        }
        if (systemMessagePanel != null)
        {
            systemMessagePanel.gameObject.SetActive(restoreSystemMessage);
        }
    }

    private void EnsureUI()
    {
        if (canvas != null)
        {
            return;
        }

        canvas = FayaUIFactory.CreateCanvas("FAYA Dialogue Canvas", transform, 200);
        Color panelColor = new Color(0.025f, 0.045f, 0.09f, 0.94f);
        Color frameColor = new Color(0.08f, 0.7f, 0.86f, 0.22f);

        interactionPromptPanel = FayaUIFactory.CreatePanel(
            "Interaction Prompt", canvas.transform,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 27f), new Vector2(620f, 46f), panelColor);
        interactionPromptText = FayaUIFactory.CreateText(
            "Prompt Text", interactionPromptPanel,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(-24f, -6f), 22, new Color(0.48f, 0.92f, 1f, 1f), TextAnchor.MiddleCenter);

        dialoguePanel = FayaUIFactory.CreatePanel(
            "Dialogue Panel", canvas.transform,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 38f), new Vector2(1460f, 320f), panelColor);
        dialoguePanel.gameObject.SetActive(false);
        Image dialogueBackground = dialoguePanel.GetComponent<Image>();
        dialogueBackground.color = panelColor;

        RectTransform accent = FayaUIFactory.CreatePanel(
            "Accent Bar", dialoguePanel,
            new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
            Vector2.zero, new Vector2(5f, 0f), new Color(0.15f, 0.8f, 1f, 1f));
        accent.SetAsFirstSibling();
        RectTransform innerFrame = FayaUIFactory.CreatePanel(
            "Frame", dialoguePanel,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(-2f, -2f), frameColor);
        innerFrame.SetAsFirstSibling();
        innerFrame.GetComponent<Image>().color = new Color(0.08f, 0.7f, 0.86f, 0.06f);

        portraitFrame = FayaUIFactory.CreatePanel(
            "Speaker Portrait Frame", dialoguePanel,
            new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f),
            new Vector2(28f, 0f), new Vector2(190f, -38f), new Color(0.035f, 0.075f, 0.11f, 0.96f));
        portraitFrame.GetComponent<Image>().color = new Color(0.035f, 0.075f, 0.11f, 0.96f);
        portraitImage = FayaUIFactory.CreateRawImage(
            "Speaker Portrait", portraitFrame,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(-12f, -12f), null, Color.white);
        portraitAspectFitter = portraitImage.gameObject.AddComponent<AspectRatioFitter>();
        portraitAspectFitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        portraitFrame.gameObject.SetActive(false);

        speakerText = FayaUIFactory.CreateText(
            "Speaker", dialoguePanel,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            new Vector2(38f, -22f), new Vector2(-76f, 34f), 22, new Color(0.43f, 0.9f, 1f, 1f), TextAnchor.MiddleLeft);
        speakerRect = speakerText.GetComponent<RectTransform>();
        speakerText.fontStyle = FontStyle.Bold;
        bodyText = FayaUIFactory.CreateText(
            "Dialogue Text", dialoguePanel,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            new Vector2(38f, -64f), new Vector2(-76f, 108f), 25, new Color(0.92f, 0.96f, 1f, 1f), TextAnchor.UpperLeft);
        bodyRect = bodyText.GetComponent<RectTransform>();
        choicesText = FayaUIFactory.CreateText(
            "Choices", dialoguePanel,
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f),
            new Vector2(38f, 48f), new Vector2(-76f, 82f), 19, new Color(1f, 0.82f, 0.44f, 1f), TextAnchor.LowerLeft);
        choicesRect = choicesText.GetComponent<RectTransform>();
        hintText = FayaUIFactory.CreateText(
            "Dialogue Hint", dialoguePanel,
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-30f, 12f), new Vector2(-60f, 24f), 14, new Color(0.62f, 0.71f, 0.82f, 1f), TextAnchor.LowerRight);

        systemMessagePanel = FayaUIFactory.CreatePanel(
            "System Message Panel", canvas.transform,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(0f, 374f), new Vector2(700f, 56f), new Color(0.05f, 0.13f, 0.18f, 0.96f));
        systemMessageText = FayaUIFactory.CreateText(
            "System Message", systemMessagePanel,
            Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(-26f, -8f), 18, new Color(1f, 0.72f, 0.35f, 1f), TextAnchor.MiddleCenter);
        systemMessagePanel.gameObject.SetActive(false);
        interactionPromptPanel.gameObject.SetActive(false);
    }
}
