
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
    [SerializeField] private HostScriptTrigger hostScriptTrigger; // 绑定关键词触发器

    [Header("自动滚动设置")]
    [SerializeField] private ScrollRect scrollRect;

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

        if (hostScriptTrigger == null)
            hostScriptTrigger = GetComponent<HostScriptTrigger>();

        if (loadingIndicator != null)
            loadingIndicator.SetActive(false);

        if (dialogueManager != null && dialogueManager.npcCharacter != null && !string.IsNullOrWhiteSpace(dialogueManager.npcCharacter.name))
            characterName = dialogueManager.npcCharacter.name;
        else
            characterName = "妮妮";

        if (inputField != null)
        {
            inputField.lineType = TMP_InputField.LineType.SingleLine;
            inputField.interactable = true;
            inputField.onEndEdit.RemoveListener(OnEndEditSubmit);
            inputField.onEndEdit.AddListener(OnEndEditSubmit);
        }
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
    /// 文字输入入口：优先检测是否包含主持稿关键词，命中则直接播放主持稿，不走大模型；否则走 Ollama
    /// </summary>
    public void SubmitDialogue(string text)
    {
        string message = text?.Trim();

        if (string.IsNullOrEmpty(message))
            return;

        // 1. 先用 HostScriptTrigger 检查文字是否包含主持稿关键词
        if (hostScriptTrigger != null && hostScriptTrigger.TryTriggerHostScript(message))
        {
            // 命中关键词并已在 TryTriggerHostScript 中触发了主持稿播放，清空输入框并返回
            if (inputField != null)
            {
                inputField.text = string.Empty;
            }
            return;
        }

        // 2. 未命中关键词，走普通 Ollama 对话流程
        SubmitDialogueWithoutCheck(message);
    }

    /// <summary>
    /// 直接大模型对话提交（不经过关键词检查）
    /// </summary>
    public void SubmitDialogueWithoutCheck(string text)
    {
        string message = text?.Trim();

        if (string.IsNullOrEmpty(message))
            return;

        ForceInterrupt();

        if (dialogueManager == null)
        {
            Debug.LogError("DialogueManager 未配置");
            return;
        }

        int currentTurn = ++dialogueTurn;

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
    /// 播放主持稿方法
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
            inputField.interactable = true;

        if (dialogueText != null)
            dialogueText.text = "";

        if (scrollRect != null)
            scrollRect.verticalNormalizedPosition = 1f;

        Debug.Log("请求播放主持稿，开始百度语音合成...");
        SpeakWithBaidu(script, currentTurn, true);
    }

    private void HandleAIResponse(string response, string action, string expression, bool success)
    {
        int currentTurn = dialogueTurn;

        if (success)
        {
            SpeakWithBaidu(response, currentTurn);
        }
        else
        {
            if (loadingIndicator != null)
                loadingIndicator.SetActive(false);
        }

        StartCoroutine(
            TypewriterEffect(
                success ? characterName + ":" + response : characterName + ":通信中断",
                currentTurn
            )
        );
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

        Debug.Log("主持稿播放结束！");
    }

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

        Debug.Log("已强制打断，已解除主持稿占用，清空当前语音与状态。");
    }

    private void OnDestroy()
    {
        if (inputField != null)
            inputField.onEndEdit.RemoveListener(OnEndEditSubmit);

        ForceInterrupt();
    }
}
