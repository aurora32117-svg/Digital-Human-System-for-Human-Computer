using System.Collections;
using TMPro;
using UnityEngine;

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

        if (dialogueManager != null && dialogueManager.npcCharacter != null)
            characterName = dialogueManager.npcCharacter.name;
        else
            characterName = "Bernice";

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
    /// 原有普通对话入口。未命中主持稿关键词时仍走这里，
    /// 后续调用原有 DialogueManager / Ollama 流程。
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

        // 保留原有 Ollama 对话请求，不修改 DialogueManager。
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
    /// 新增：直接播报预设主持稿，不调用 Ollama。
    /// 由 HostScriptTrigger 在命中关键词时调用。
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

        // 让之前尚未返回的 Ollama 请求失效，防止旧回复覆盖主持稿。
        int currentTurn = ++dialogueTurn;

        IsHostScriptBusy = true;
        StopCurrentSpeech();

        if (loadingIndicator != null)
            loadingIndicator.SetActive(false);

        if (inputField != null)
            inputField.interactable = false;

        if (berniceController != null)
            berniceController.SetIdle();

        if (berniceExpressions != null)
            berniceExpressions.SetExplaining();

        if (dialogueText != null)
            dialogueText.text = characterName + "：" + script;

        Debug.Log("命中主持稿，开始直接播报；本次不会调用 Ollama。");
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
                Debug.Log("AI表情：亲切微笑");
                berniceExpressions.SetFriendlySmile();
                break;

            case "explaining":
                Debug.Log("AI表情：认真讲解");
                berniceExpressions.SetExplaining();
                break;

            case "listening":
                Debug.Log("AI表情：专注倾听");
                berniceExpressions.SetListening();
                break;

            case "questioning":
                Debug.Log("AI表情：轻微疑问");
                berniceExpressions.SetQuestioning();
                break;

            case "reassuring":
                Debug.Log("AI表情：温和肯定");
                berniceExpressions.SetReassuring();
                break;

            case "farewell":
                Debug.Log("AI表情：结束致意");
                berniceExpressions.SetFarewell();
                break;

            default:
                Debug.LogWarning("未知表情：" + expression);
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

            if (isHostScript)
                FinishHostScript(turn);

            return;
        }

        baiduTTS.Speak(text, (clip, spokenText) =>
        {
            if (clip == null)
            {
                Debug.LogError("百度没有返回有效语音");

                if (isHostScript)
                    FinishHostScript(turn);

                return;
            }

            // 已开始新的一轮交互，则丢弃过时的回复。
            if (turn != dialogueTurn)
            {
                Destroy(clip);
                return;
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
                StartCoroutine(WaitForHostScriptEnd(turn));
        });
    }

    private IEnumerator WaitForHostScriptEnd(int turn)
    {
        // 等待音频实际播放完成。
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
        // 只允许当前这段主持稿解除锁，避免旧回调影响新一轮交互。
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
