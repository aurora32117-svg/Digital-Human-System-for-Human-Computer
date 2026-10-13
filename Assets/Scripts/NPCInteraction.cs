using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class NPCInteraction : MonoBehaviour
{
    [Header("百度语音合成")]
    [SerializeField] private BaiduTextToSpeech baiduTTS;
    [SerializeField] private AudioSource voiceAudioSource;

    private AudioClip lastGeneratedClip;

    [Header("References")]
    [SerializeField] private DialogueManager dialogueManager;
    [SerializeField] private TMP_InputField inputField;
    [SerializeField] private TMP_Text dialogueText;

    [Header("自动滚动设置")]
    [SerializeField] private ScrollRect scrollRect;

    [Header("Bernice Action Controller")]
    [SerializeField] private BerniceController berniceController;

    [Header("Bernice 表情控制")]
    [SerializeField] private BerniceSixExpressions berniceExpressions;

    private string characterName;

    [Header("Settings")]
    [SerializeField] private float typingSpeed = 0.05f;
    [SerializeField] private GameObject loadingIndicator;

    private int dialogueTurn;

    public bool IsHostScriptBusy { get; private set; }

    public bool IsSpeaking => (voiceAudioSource != null && voiceAudioSource.isPlaying) || IsHostScriptBusy;

    private void Start()
    {
        if (baiduTTS == null)
            baiduTTS = GetComponent<BaiduTextToSpeech>();

        if (voiceAudioSource == null)
            voiceAudioSource = GetComponent<AudioSource>();

        if (berniceExpressions == null)
            berniceExpressions = GetComponent<BerniceSixExpressions>();

        if (berniceController == null)
            berniceController = GetComponent<BerniceController>();

        if (loadingIndicator != null)
            loadingIndicator.SetActive(false);

        if (dialogueManager != null && dialogueManager.npcCharacter != null && !string.IsNullOrWhiteSpace(dialogueManager.npcCharacter.name))
            characterName = dialogueManager.npcCharacter.name;
        else
            characterName = "依依";

        if (inputField != null)
        {
            inputField.lineType = TMP_InputField.LineType.SingleLine;
            inputField.interactable = true;
            inputField.onEndEdit.RemoveListener(OnEndEditSubmit);
            inputField.onEndEdit.AddListener(OnEndEditSubmit);
        }

        if (berniceController != null)
            berniceController.SetIdle();

        if (berniceExpressions != null)
            berniceExpressions.SetFriendlySmile();
    }

    private void OnEndEditSubmit(string text)
    {
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            SubmitDialogue(text);

            if (inputField != null)
            {
                inputField.ActivateInputField();
                inputField.Select();
            }
        }
    }

    /// <summary>
    /// 文字输入提交入口：无论当前是否在播报主持稿，立刻强制打断并处理文字
    /// </summary>
    public void SubmitDialogue(string text)
    {
        string message = text?.Trim();

        if (string.IsNullOrEmpty(message))
            return;

        // 强行打断当前所有播报与主持稿状态
        ForceInterrupt();

        if (dialogueManager == null)
        {
            Debug.LogError("DialogueManager 未配置");
            return;
        }

        int currentTurn = ++dialogueTurn;

        if (berniceExpressions != null)
            berniceExpressions.SetListening();

        if (loadingIndicator != null)
            loadingIndicator.SetActive(true);

        if (inputField != null)
        {
            inputField.interactable = true;
            inputField.text = string.Empty;
        }

        dialogueManager.SendDialogueRequest(
            message,
            (response, action, expression, success) =>
            {
                if (currentTurn != dialogueTurn)
                    return;

                HandleAIResponse(response, action, expression, success);
            }
        );
    }

    /// <summary>
    /// 播报主持稿方法
    /// </summary>
    public void SpeakHostScript(string script)
    {
        if (string.IsNullOrWhiteSpace(script))
            return;

        ForceInterrupt();

        int currentTurn = ++dialogueTurn;
        IsHostScriptBusy = true;

        if (loadingIndicator != null)
            loadingIndicator.SetActive(true);

        if (inputField != null)
            inputField.interactable = true; // 保持输入框可交互，允许随时输入打断

        if (berniceController != null)
            berniceController.SetIdle();

        if (berniceExpressions != null)
            berniceExpressions.SetExplaining();

        if (dialogueText != null)
            dialogueText.text = "";

        if (scrollRect != null)
            scrollRect.verticalNormalizedPosition = 1f;

        Debug.Log("请求播报主持稿，开始百度语音合成...");
        SpeakWithBaidu(script, currentTurn, true);
    }

    private void HandleAIResponse(string response, string action, string expression, bool success)
    {
        int currentTurn = dialogueTurn;

        if (success)
        {
            ApplyExpression(expression);
            SpeakWithBaidu(response, currentTurn);
        }
        else
        {
            if (loadingIndicator != null)
                loadingIndicator.SetActive(false);

            if (berniceController != null)
                berniceController.SetIdle();

            if (berniceExpressions != null)
                berniceExpressions.SetFriendlySmile();
        }

        StartCoroutine(
            TypewriterEffect(
                success ? characterName + ":" + response : characterName + ":（通讯中断）",
                currentTurn
            )
        );
    }

    private void ApplyExpression(string expression)
    {
        if (berniceExpressions == null)
            return;

        if (string.IsNullOrEmpty(expression))
        {
            berniceExpressions.SetFriendlySmile();
            return;
        }

        switch (expression.ToLower())
        {
            case "friendly_smile":
                berniceExpressions.SetFriendlySmile();
                break;
            case "explaining":
                berniceExpressions.SetExplaining();
                break;
            case "listening":
                berniceExpressions.SetListening();
                break;
            case "questioning":
                berniceExpressions.SetQuestioning();
                break;
            case "reassuring":
                berniceExpressions.SetReassuring();
                break;
            case "farewell":
                berniceExpressions.SetFarewell();
                break;
            default:
                berniceExpressions.SetFriendlySmile();
                break;
        }
    }

    private IEnumerator TypewriterEffect(string text, int currentTurn)
    {
        if (loadingIndicator != null)
            loadingIndicator.SetActive(false);

        string currentText = "";

        foreach (char c in text)
        {
            if (currentTurn != dialogueTurn)
                yield break;

            currentText += c;

            if (dialogueText != null)
                dialogueText.text = currentText;

            yield return new WaitForSeconds(typingSpeed);
        }

        if (inputField != null)
            inputField.interactable = true;
    }

    private void SpeakWithBaidu(string text, int turn, bool isHostScript = false)
    {
        if (baiduTTS == null || voiceAudioSource == null)
        {
            Debug.LogWarning("百度TTS或AudioSource未配置");

            if (loadingIndicator != null)
                loadingIndicator.SetActive(false);

            if (isHostScript)
                FinishHostScript(turn);

            return;
        }

        baiduTTS.Speak(text, (clip, spokenText) =>
        {
            if (loadingIndicator != null)
                loadingIndicator.SetActive(false);

            if (clip == null)
            {
                Debug.LogError("百度没有返回有效语音");

                if (isHostScript)
                    FinishHostScript(turn);

                return;
            }

            if (turn != dialogueTurn)
            {
                Destroy(clip);
                return;
            }

            if (isHostScript && dialogueText != null)
            {
                dialogueText.text = characterName + "：" + text;
            }

            if (lastGeneratedClip != null)
            {
                if (voiceAudioSource != null)
                {
                    voiceAudioSource.Stop();
                    voiceAudioSource.clip = null;
                }

                Destroy(lastGeneratedClip);
                lastGeneratedClip = null;
            }

            lastGeneratedClip = clip;
            voiceAudioSource.clip = clip;
            voiceAudioSource.Play();

            Debug.Log(isHostScript
                ? "主持稿语音开始播放：" + spokenText
                : "数字人语音回复：" + spokenText);

            if (isHostScript)
            {
                StartCoroutine(SmoothAutoScroll(clip.length, turn));
                StartCoroutine(WaitForHostScriptEnd(turn));
            }
        });
    }

    private IEnumerator SmoothAutoScroll(float duration, int turn)
    {
        if (scrollRect == null)
            yield break;

        float elapsed = 0f;
        scrollRect.verticalNormalizedPosition = 1f;

        yield return new WaitForSeconds(0.2f);
        duration = Mathf.Max(0.1f, duration - 0.2f);

        while (elapsed < duration && scrollRect != null && IsHostScriptBusy)
        {
            if (turn != dialogueTurn)
                yield break;

            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            scrollRect.verticalNormalizedPosition = Mathf.Lerp(1f, 0f, progress);
            yield return null;
        }

        if (scrollRect != null && turn == dialogueTurn)
        {
            scrollRect.verticalNormalizedPosition = 0f;
        }
    }

    private IEnumerator WaitForHostScriptEnd(int turn)
    {
        while (turn == dialogueTurn &&
               voiceAudioSource != null &&
               voiceAudioSource.isPlaying)
        {
            yield return null;
        }

        FinishHostScript(turn);
    }

    private void FinishHostScript(int turn)
    {
        if (turn != dialogueTurn)
            return;

        IsHostScriptBusy = false;

        if (inputField != null)
            inputField.interactable = true;

        if (berniceExpressions != null)
            berniceExpressions.SetFriendlySmile();

        Debug.Log("主持稿播报结束。");
    }

    /// <summary>
    /// 全局强行打断方法：瞬间清除主持稿占用状态、停止声音与协程
    /// </summary>
    public void ForceInterrupt()
    {
        dialogueTurn++;
        StopAllCoroutines();

        if (voiceAudioSource != null)
        {
            voiceAudioSource.Stop();
            voiceAudioSource.clip = null;
        }

        if (lastGeneratedClip != null)
        {
            Destroy(lastGeneratedClip);
            lastGeneratedClip = null;
        }

        IsHostScriptBusy = false;

        if (loadingIndicator != null)
            loadingIndicator.SetActive(false);

        if (inputField != null)
            inputField.interactable = true;

        if (berniceExpressions != null)
            berniceExpressions.SetFriendlySmile();

        Debug.Log("【全局强行打断】已解除主持稿占用，清空当前语音与状态。");
    }

    private void OnDestroy()
    {
        if (inputField != null)
            inputField.onEndEdit.RemoveListener(OnEndEditSubmit);

        ForceInterrupt();
    }
}