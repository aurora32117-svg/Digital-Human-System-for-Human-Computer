using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI; // 引入 UI 命名空间以支持 ScrollRect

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

    [Header("自动滚动设置（新增）")]
    [SerializeField] private ScrollRect scrollRect; // 把右侧的 Scroll View 拖入此处

    [Header("Bernice Action Controller")]
    [SerializeField] private BerniceController berniceController;

    [Header("Bernice 表情控制")]
    [SerializeField] private BerniceSixExpressions berniceExpressions;

    private string characterName;

    [Header("Settings")]
    [SerializeField] private float typingSpeed = 0.05f;
    [SerializeField] private GameObject loadingIndicator;

    private int dialogueTurn;

    /// <summary>
    /// 主持稿正在合成/播放时为 true。
    /// 关键词模块可以读取此状态，避免重复触发。
    /// </summary>
    public bool IsHostScriptBusy { get; private set; }

    /// <summary>
    /// 综合判断当前是否正在进行语音播报（普通对话、AI回复或主持稿播放中）
    /// </summary>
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

        // 游戏启动时默认隐藏 Loading
        if (loadingIndicator != null)
            loadingIndicator.SetActive(false);

        // 统一将角色默认名字设定为“依依”
        if (dialogueManager != null && dialogueManager.npcCharacter != null && !string.IsNullOrWhiteSpace(dialogueManager.npcCharacter.name))
            characterName = dialogueManager.npcCharacter.name;
        else
            characterName = "依依";

        if (inputField != null)
        {
            inputField.lineType = TMP_InputField.LineType.SingleLine;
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
        if (Input.GetKeyDown(KeyCode.Return) ||
            Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            SubmitDialogue(text);

            if (inputField != null && !IsHostScriptBusy)
            {
                inputField.ActivateInputField();
                inputField.Select();
            }
        }
    }

    /// <summary>
    /// 原有普通对话入口。未命中主持稿关键词时仍走这里。
    /// </summary>
    public void SubmitDialogue(string text)
    {
        if (IsHostScriptBusy)
        {
            Debug.Log("主持稿正在播放，暂不提交普通对话。");
            return;
        }

        string message = text?.Trim();

        if (string.IsNullOrEmpty(message))
            return;

        if (dialogueManager == null)
        {
            Debug.LogError("DialogueManager 未配置");
            return;
        }

        int currentTurn = ++dialogueTurn;

        if (berniceExpressions != null)
            berniceExpressions.SetListening();

        StopCurrentSpeech();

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
    /// 直接播报预设主持稿，不调用 Ollama。
    /// </summary>
    public void SpeakHostScript(string script)
    {
        if (string.IsNullOrWhiteSpace(script))
            return;

        if (IsHostScriptBusy)
        {
            Debug.Log("主持稿正在播放，忽略重复触发。");
            return;
        }

        if (baiduTTS == null || voiceAudioSource == null)
        {
            Debug.LogError("主持稿播报失败：请配置 BaiduTextToSpeech 和 AudioSource。");
            return;
        }

        int currentTurn = ++dialogueTurn;

        IsHostScriptBusy = true;
        StopCurrentSpeech();

        // 1. 命中主持稿时，立即开启 Loading
        if (loadingIndicator != null)
            loadingIndicator.SetActive(true);

        if (inputField != null)
            inputField.interactable = false;

        if (berniceController != null)
            berniceController.SetIdle();

        if (berniceExpressions != null)
            berniceExpressions.SetExplaining();

        // 2. 主持稿文字先保持为空，等语音合成好、准备播报时再呈现
        if (dialogueText != null)
            dialogueText.text = "";

        // 触发时先把滚动条重置到顶部，准备开始自动匀速滚动
        if (scrollRect != null)
            scrollRect.verticalNormalizedPosition = 1f;

        Debug.Log("命中主持稿，开始请求百度语音合成（显示 Loading，等待音频返回...）。");
        SpeakWithBaidu(script, currentTurn, true);
    }

    private void HandleAIResponse(
        string response,
        string action,
        string expression,
        bool success)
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
        if (inputField != null)
            inputField.interactable = false;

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

        if (inputField != null && !IsHostScriptBusy)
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
            // 3. 百度语音合成返回、音频准备就绪的瞬间：立刻关闭 Loading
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

            // 4. 如果是主持稿，在此处（音频就绪、准备开播的瞬间）才把主持稿文本正式显示出来！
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
                // 启动像提词器一样的平滑匀速自动滚动
                StartCoroutine(SmoothAutoScroll(clip.length));
                StartCoroutine(WaitForHostScriptEnd(turn));
            }
        });
    }

    /// <summary>
    /// 提词器式平滑滚动：根据语音实际总时长，从头（1）匀速滑到底（0）
    /// </summary>
    private IEnumerator SmoothAutoScroll(float duration)
    {
        if (scrollRect == null)
            yield break;

        float elapsed = 0f;
        scrollRect.verticalNormalizedPosition = 1f;

        yield return new WaitForSeconds(0.2f);
        duration = Mathf.Max(0.1f, duration - 0.2f);

        while (elapsed < duration && scrollRect != null && IsHostScriptBusy)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / duration);
            scrollRect.verticalNormalizedPosition = Mathf.Lerp(1f, 0f, progress);
            yield return null;
        }

        if (scrollRect != null)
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

    private void StopCurrentSpeech()
    {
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
    }

    private void OnDestroy()
    {
        if (inputField != null)
            inputField.onEndEdit.RemoveListener(OnEndEditSubmit);

        StopCurrentSpeech();
    }
}