using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class DialogueSystem : MonoBehaviour
{
    [Serializable]
    public class DialogueChoice
    {
        public string choiceText;
        [Tooltip("Индекс следующей реплики. -1 завершает диалог.")]
        public int nextDialogueIndex = -1;
    }

    [Serializable]
    public class DialogueLine
    {
        [TextArea(2, 6)] public string text;
        public Sprite portrait;
        public List<DialogueChoice> choices = new List<DialogueChoice>();
        public int nextDialogueIndex = -1;
    }

    [Header("UI - Dialogue")]
    [SerializeField] private GameObject dialoguePanel;
    [SerializeField] private TMP_Text dialogueText;
    [SerializeField] private Image characterPortrait;
    [SerializeField] private Image continueIndicator;

    [Header("UI - Choices")]
    [SerializeField] private GameObject choicesPanel;
    [SerializeField] private Button[] choiceButtons;
    [SerializeField] private TMP_Text[] choiceTexts;

    [Header("Typing Settings")]
    [SerializeField, Min(0f)] private float typingSpeed = 0.04f;
    [SerializeField, Min(1)] private int charactersPerStep = 1;
    [SerializeField] private bool allowSkipTyping = true;
    [SerializeField, Min(0f)] private float continueBlinkSpeed = 5f;

    [Header("Dialogue Content")]
    [SerializeField] private List<DialogueLine> dialogueLines = new List<DialogueLine>();

    private DialogueLine currentLine;
    private Coroutine typing;
    private Coroutine blinking;
    private bool waiting;
    private float indicatorAlpha;

    private void Awake()
    {
        if (continueIndicator != null)
            indicatorAlpha = continueIndicator.color.a;
        EndDialogue();

        for (int i = 0; i < (choiceButtons?.Length ?? 0); i++)
        {
            int index = i;
            if (choiceButtons[index] != null)
            {
                AudioManager.AddButtonFeedback(choiceButtons[index]);
                choiceButtons[index].onClick.AddListener(() => SelectChoice(index));
            }
        }
    }

    private void Update()
    {
        if (currentLine != null && dialoguePanel.activeInHierarchy &&
            WorldPointer.TryRead(out var pointer) && pointer.Pressed)
            AdvanceDialogue();
    }

    private void OnDisable() => EndDialogue();

    public void StartDialogue()
    {
        if (!isActiveAndEnabled || dialoguePanel == null || dialogueText == null ||
            dialogueLines == null || dialogueLines.Count == 0 || currentLine != null)
            return;

        dialoguePanel.SetActive(true);
        AudioManager.DialogueStart();
        ShowLine(0);
    }

    private void ShowLine(int index)
    {
        if (index < 0 || index >= dialogueLines.Count || dialogueLines[index] == null)
        {
            EndDialogue();
            return;
        }

        currentLine = dialogueLines[index];
        waiting = false;
        if (choicesPanel != null) choicesPanel.SetActive(false);
        HideIndicator();

        if (characterPortrait != null)
        {
            characterPortrait.sprite = currentLine.portrait;
            characterPortrait.enabled = currentLine.portrait != null;
        }

        dialogueText.maxVisibleCharacters = 0;
        dialogueText.text = currentLine.text ?? string.Empty;
        dialogueText.ForceMeshUpdate();
        int total = dialogueText.textInfo.characterCount;
        if (total == 0 || !float.IsFinite(typingSpeed) || typingSpeed <= 0f)
            FinishTyping();
        else
            typing = StartCoroutine(TypeText(total));
    }

    private IEnumerator TypeText(int total)
    {
        var delay = new WaitForSecondsRealtime(typingSpeed);
        int step = Mathf.Max(1, charactersPerStep);
        int shown = 0;
        while (shown < total)
        {
            shown += Mathf.Min(step, total - shown);
            dialogueText.maxVisibleCharacters = shown;
            AudioManager.DialogueTyping();
            yield return delay;
        }
        FinishTyping();
    }

    private void FinishTyping()
    {
        typing = null;
        dialogueText.maxVisibleCharacters = int.MaxValue;
        waiting = true;
        if (continueIndicator == null) return;
        continueIndicator.gameObject.SetActive(true);
        if (continueBlinkSpeed > 0f && float.IsFinite(continueBlinkSpeed))
            blinking = StartCoroutine(BlinkIndicator());
    }

    private void AdvanceDialogue()
    {
        if (typing != null)
        {
            if (allowSkipTyping)
            {
                StopCoroutine(typing);
                FinishTyping();
            }
            return;
        }

        if (!waiting) return;

        waiting = false;
        if (ShowChoices()) return;
        AudioManager.DialogueAdvance();
        ShowLine(currentLine.nextDialogueIndex);
    }

    private bool ShowChoices()
    {
        if (choicesPanel == null || currentLine.choices == null || currentLine.choices.Count == 0)
            return false;

        bool hasChoice = false;
        for (int i = 0; i < (choiceButtons?.Length ?? 0); i++)
        {
            var button = choiceButtons[i];
            if (button == null) continue;
            var label = i < (choiceTexts?.Length ?? 0) ? choiceTexts[i] : null;
            var choice = i < currentLine.choices.Count ? currentLine.choices[i] : null;
            bool present = choice != null && label != null && !string.IsNullOrWhiteSpace(choice.choiceText);
            button.gameObject.SetActive(present);
            if (!present) continue;
            label.text = choice.choiceText;
            if (StoryOpeningPanel.ApplyParchment(button.image, 3.5f))
                label.color = StoryOpeningPanel.ParchmentInk;
            hasChoice = true;
        }

        if (!hasChoice) return false;
        HideIndicator();
        choicesPanel.SetActive(true);
        return true;
    }

    private void SelectChoice(int index)
    {
        if (currentLine == null || choicesPanel == null || !choicesPanel.activeInHierarchy ||
            !choiceButtons[index].isActiveAndEnabled || index >= currentLine.choices.Count)
            return;

        choicesPanel.SetActive(false);
        ShowLine(currentLine.choices[index].nextDialogueIndex);
    }

    private void EndDialogue()
    {
        bool wasActive = currentLine != null;
        StopAllCoroutines();
        typing = blinking = null;
        currentLine = null;
        if (wasActive) AudioManager.DialogueEnd();

        if (dialoguePanel != null) dialoguePanel.SetActive(false);
        if (choicesPanel != null) choicesPanel.SetActive(false);
        HideIndicator();
    }

    private void HideIndicator()
    {
        if (blinking != null)
        {
            StopCoroutine(blinking);
            blinking = null;
        }

        if (continueIndicator == null) return;
        var tint = continueIndicator.color;
        tint.a = indicatorAlpha;
        continueIndicator.color = tint;
        continueIndicator.gameObject.SetActive(false);
    }

    private IEnumerator BlinkIndicator()
    {
        var tint = continueIndicator.color;
        while (true)
        {
            tint.a = indicatorAlpha * (0.25f + Mathf.PingPong(Time.unscaledTime * continueBlinkSpeed, 1f) * 0.75f);
            continueIndicator.color = tint;
            yield return null;
        }
    }
}