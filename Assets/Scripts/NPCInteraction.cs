
using System.Collections;
using TMPro;
using UnityEngine;

public class NPCInteraction : MonoBehaviour
{
    // =========================
    // 百度语音合成
    // =========================

    [Header("百度语音合成")]
    [SerializeField] private BaiduTextToSpeech baiduTTS;
    [SerializeField] private AudioSource voiceAudioSource;

    private AudioClip lastGeneratedClip;

    // =========================
    // 基础引用
    // =========================

    [Header("References")]
    [SerializeField] private DialogueManager dialogueManager;
    [SerializeField] private TMP_InputField inputField;
    [SerializeField] private TMP_Text dialogueText;

    // =========================
    // 旧动作控制器：暂时保留引用兼容
    // 当前不控制新模型动作
    // =========================

    [Header("Legacy Action Controller (Optional)")]
    [SerializeField] private BerniceController berniceController;

    // =========================
    // 新模型表情控制器
    // 注意：真正的情绪由 DialogueManager 调用 SetEmotion
    // =========================

    [Header("SapphiArtChan 表情控制")]
    [SerializeField] private SapphiArtChan_AnimManager emotionController;

    private string characterName;

    // =========================
    // 对话设置
    // =========================

    [Header("Settings")]
    [SerializeField] private float typingSpeed = 0.05f;
    [SerializeField] private GameObject loadingIndicator;

    private int dialogueTurn;

    /// <summary>
    /// 主持稿正在合成或播放时为 true。
    /// 关键词模块可以读取该状态，避免重复触发。
    /// </summary>
    public bool IsHostScriptBusy { get; private set; }

    // =========================
    // 初始化
    // =========================

    private void Start()
    {
        if (baiduTTS == null)
            baiduTTS = GetComponent<BaiduTextToSpeech>();

        if (voiceAudioSource == null)
            voiceAudioSource = GetComponent<AudioSource>();

        if (dialogueManager == null)
            dialogueManager = FindObjectOfType<DialogueManager>();

        if (emotionController == null)
            emotionController = GetComponent<SapphiArtChan_AnimManager>();

        if (dialogueManager != null &&
            dialogueManager.npcCharacter != null)
        {
            characterName = dialogueManager.npcCharacter.name;
        }
        else
        {
            characterName = "SapphiArtChan";
        }

        // 让 DialogueManager 直接控制新模型表情
        if (dialogueManager != null && emotionController != null)
        {
            dialogueManager.emotionController = emotionController;
        }
        else
        {
            Debug.LogWarning(
                "请检查 DialogueManager 和 SapphiArtChan_AnimManager 是否已配置。"
            );
        }

        // 输入框监听
        if (inputField != null)
        {
            inputField.lineType = TMP_InputField.LineType.SingleLine;

            inputField.onEndEdit.RemoveListener(OnEndEditSubmit);
            inputField.onEndEdit.AddListener(OnEndEditSubmit);
        }

        // 初始化时只设置新模型的中性表情
        if (emotionController != null)
            emotionController.SetEmotion("neutral");

        // 注意：这里不再调用 BerniceSixExpressions。
        // 旧的 BerniceController 也不再控制新模型动作。
    }

    // =========================
    // 输入框提交
    // =========================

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

    // =========================
    // 普通对话
    // =========================

    public void SubmitDialogue(string text)
    {
        if (IsHostScriptBusy)
        {
            Debug.Log("主持稿正在播放，暂不提交普通对话。");
            return;
        }

        string message = text != null ? text.Trim() : "";

        if (string.IsNullOrEmpty(message))
            return;

        if (dialogueManager == null)
        {
            Debug.LogError("DialogueManager 未配置。");
            return;
        }

        int currentTurn = ++dialogueTurn;

        StopCurrentSpeech();

        if (loadingIndicator != null)
            loadingIndicator.SetActive(true);

        if (inputField != null)
        {
            inputField.interactable = true;
            inputField.text = string.Empty;
        }

        // 新模型的情绪由 DialogueManager 直接设置。
        dialogueManager.SendDialogueRequest(
            message,
            (response, action, expression, success) =>
            {
                if (currentTurn != dialogueTurn)
                    return;

                HandleAIResponse(
                    response,
                    expression,
                    success,
                    currentTurn
                );
            }
        );
    }

    // =========================
    // 主持稿直接播报
    // 不调用 Ollama
    // =========================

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
            Debug.LogError(
                "主持稿播报失败：请配置 BaiduTextToSpeech 和 AudioSource。"
            );
            return;
        }

        // 让之前尚未完成的 Ollama 请求失效
        int currentTurn = ++dialogueTurn;

        IsHostScriptBusy = true;

        StopCurrentSpeech();

        if (loadingIndicator != null)
            loadingIndicator.SetActive(false);

        if (inputField != null)
            inputField.interactable = false;

        // 主持稿采用认真讲解表情
        if (emotionController != null)
            emotionController.SetEmotion("thinking");

        if (dialogueText != null)
            dialogueText.text = characterName + "：" + script;

        Debug.Log(
            "命中主持稿，直接调用百度语音合成，不调用 Ollama。"
        );

        SpeakWithBaidu(script, currentTurn, true);
    }

    // =========================
    // 处理 AI 返回
    // =========================

    private void HandleAIResponse(
        string response,
        string emotion,
        bool success,
        int currentTurn)
    {
        if (currentTurn != dialogueTurn)
            return;

        if (loadingIndicator != null)
            loadingIndicator.SetActive(false);

        if (success)
        {
            // 情绪已经由 DialogueManager 设置到新模型。
            // 此处不再调用旧模型的表情控制器。
            Debug.Log("本轮 AI 返回情绪：" + emotion);

            SpeakWithBaidu(response, currentTurn);
        }
        else
        {
            if (emotionController != null)
                emotionController.SetEmotion("neutral");
        }

        string displayText = success
            ? characterName + "：" + response
            : characterName + "：（通讯中断）";

        StartCoroutine(
            TypewriterEffect(displayText, currentTurn)
        );
    }

    // =========================
    // 打字机效果
    // =========================

    private IEnumerator TypewriterEffect(
        string text,
        int currentTurn)
    {
        if (loadingIndicator != null)
            loadingIndicator.SetActive(false);

        if (inputField != null)
            inputField.interactable = false;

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

    // =========================
    // 百度语音合成与播放
    // =========================

    private void SpeakWithBaidu(
        string text,
        int turn,
        bool isHostScript = false)
    {
        if (baiduTTS == null || voiceAudioSource == null)
        {
            Debug.LogWarning(
                "百度 TTS 或 AudioSource 未配置。"
            );

            if (isHostScript)
                FinishHostScript(turn);

            return;
        }

        baiduTTS.Speak(text, (clip, spokenText) =>
        {
            if (clip == null)
            {
                Debug.LogError("百度没有返回有效语音。");

                if (isHostScript)
                    FinishHostScript(turn);

                return;
            }

            // 旧请求已经失效时，销毁旧音频
            if (turn != dialogueTurn)
            {
                Destroy(clip);
                return;
            }

            if (lastGeneratedClip != null)
            {
                voiceAudioSource.Stop();
                voiceAudioSource.clip = null;

                Destroy(lastGeneratedClip);
                lastGeneratedClip = null;
            }

            lastGeneratedClip = clip;

            voiceAudioSource.clip = clip;
            voiceAudioSource.Play();

            Debug.Log(
                isHostScript
                    ? "主持稿语音开始播放：" + spokenText
                    : "数字人语音回复：" + spokenText
            );

            if (isHostScript)
                StartCoroutine(WaitForHostScriptEnd(turn));
        });
    }

    // =========================
    // 等待主持稿播放完成
    // =========================

    private IEnumerator WaitForHostScriptEnd(int turn)
    {
        // 等待音频开始播放，避免异步回调和播放状态检查之间的竞态
        while (turn == dialogueTurn &&
               voiceAudioSource != null &&
               voiceAudioSource.clip != null &&
               !voiceAudioSource.isPlaying)
        {
            yield return null;
        }

        while (turn == dialogueTurn &&
               voiceAudioSource != null &&
               voiceAudioSource.isPlaying)
        {
            yield return null;
        }

        FinishHostScript(turn);
    }

    // =========================
    // 主持稿结束
    // =========================

    private void FinishHostScript(int turn)
    {
        if (turn != dialogueTurn)
            return;

        IsHostScriptBusy = false;

        if (inputField != null)
            inputField.interactable = true;

        if (emotionController != null)
            emotionController.SetEmotion("neutral");

        Debug.Log("主持稿播报结束。");
    }

    // =========================
    // 停止并清理当前音频
    // =========================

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

    // =========================
    // 销毁时清理
    // =========================

    private void OnDestroy()
    {
        if (inputField != null)
            inputField.onEndEdit.RemoveListener(OnEndEditSubmit);

        StopCurrentSpeech();
    }
}
