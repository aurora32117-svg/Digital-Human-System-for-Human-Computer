using System.Collections;
using TMPro;
using UnityEngine;

public class NPCInteraction : MonoBehaviour
{
    [Header("百度语音合成")]
    [SerializeField]
    private BaiduTextToSpeech baiduTTS;

    [SerializeField]
    private AudioSource voiceAudioSource;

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


    // =========================================================
    // 初始化
    // =========================================================

    private void Start()
    {
        if (baiduTTS == null)
            baiduTTS = GetComponent<BaiduTextToSpeech>();

        if (voiceAudioSource == null)
            voiceAudioSource = GetComponent<AudioSource>();


        // 自动获取表情控制器
        if (berniceExpressions == null)
        {
            berniceExpressions =
                GetComponent<BerniceSixExpressions>();
        }


        // 自动获取动作控制器
        if (berniceController == null)
        {
            berniceController =
                GetComponent<BerniceController>();
        }


        // 获取角色名称
        if (
            dialogueManager != null &&
            dialogueManager.npcCharacter != null
        )
        {
            characterName =
                dialogueManager.npcCharacter.name;
        }
        else
        {
            characterName = "Bernice";
        }


        // 设置输入框
        if (inputField != null)
        {
            inputField.lineType =
                TMP_InputField.LineType.SingleLine;

            inputField.onEndEdit.AddListener(
                OnEndEditSubmit
            );
        }


        // 初始状态
        if (berniceController != null)
        {
            berniceController.SetIdle();
        }


        if (berniceExpressions != null)
        {
            berniceExpressions.SetFriendlySmile();
        }
    }


    // =========================================================
    // 玩家提交输入
    // =========================================================


    private void OnEndEditSubmit(string text)
    {
        if (Input.GetKeyDown(KeyCode.Return) ||
            Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            SubmitDialogue(text);

            if (inputField != null)
            {
                inputField.ActivateInputField();
                inputField.Select();
            }
        }
    }

    // 键盘输入和语音识别都从这里进入
    public void SubmitDialogue(string text)
    {
        string message = text?.Trim();

        if (string.IsNullOrEmpty(message))
            return;

        if (dialogueManager == null)
        {
            Debug.LogError("DialogueManager 未配置");
            return;
        }

        // 开始新的一轮对话
        int currentTurn = ++dialogueTurn;

        // 玩家讲话时数字人进入聆听表情
        if (berniceExpressions != null)
            berniceExpressions.SetListening();

        // 停止上一轮语音（换成百度 TTS）
        StopCurrentSpeech();

        // 显示思考状态
        if (loadingIndicator != null)
            loadingIndicator.SetActive(true);

        if (inputField != null)
        {
            inputField.interactable = true;
            inputField.text = string.Empty;
        }

        // 复用原有的 DeepSeek 对话管理器
        dialogueManager.SendDialogueRequest(
            message,
            (response, action, expression, success) =>
            {
                // 防止旧请求覆盖新请求
                if (currentTurn != dialogueTurn)
                    return;

                HandleAIResponse(
                    response,
                    action,
                    expression,
                    success
                );
            }
        );
    }


    // =========================================================
    // DeepSeek 返回
    // =========================================================

    private void HandleAIResponse(
        string response,
        string action,
        string expression,
        bool success)
    {
        int currentTurn =
            dialogueTurn;


        if (success)
        {
            // =================================================
            // ① 执行 DeepSeek 判断的动作
            // =================================================

            ApplyAction(action);


            // =================================================
            // ② 执行 DeepSeek 判断的表情
            // =================================================

            ApplyExpression(expression);


            // =================================================
            // ③ TTS
            // =================================================

            SpeakWithBaidu(response, currentTurn);
        }
        else
        {
            // =================================================
            // 请求失败
            // =================================================

            if (berniceController != null)
            {
                berniceController.SetIdle();
            }


            if (berniceExpressions != null)
            {
                berniceExpressions.SetFriendlySmile();
            }
        }


        // =====================================================
        // UI 打字机
        // =====================================================

        StartCoroutine(
            TypewriterEffect(
                success
                    ? characterName + ":" + response
                    : characterName + ":（通讯中断）",
                currentTurn
            )
        );
    }


    // =========================================================
    // 执行动作
    // =========================================================

    private void ApplyAction(string action)
    {
        if (berniceController == null)
            return;


        if (string.IsNullOrEmpty(action))
        {
            berniceController.SetIdle();
            return;
        }


        switch (action.ToLower())
        {
            case "waving":

                Debug.Log(
                    "DeepSeek动作：waving"
                );

                berniceController.SetWaving();
                break;


            case "bowing":

                Debug.Log(
                    "DeepSeek动作：bowing"
                );

                berniceController.SetBowing();
                break;


            case "idle":

                Debug.Log(
                    "DeepSeek动作：idle"
                );

                berniceController.SetIdle();
                break;


            default:

                Debug.LogWarning(
                    "未知动作：" +
                    action
                );

                berniceController.SetIdle();
                break;
        }
    }


    // =========================================================
    // 执行表情
    // =========================================================

    private void ApplyExpression(
        string expression)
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

                Debug.Log(
                    "DeepSeek表情：亲切微笑"
                );

                berniceExpressions.SetFriendlySmile();
                break;


            case "explaining":

                Debug.Log(
                    "DeepSeek表情：认真讲解"
                );

                berniceExpressions.SetExplaining();
                break;


            case "listening":

                Debug.Log(
                    "DeepSeek表情：专注倾听"
                );

                berniceExpressions.SetListening();
                break;


            case "questioning":

                Debug.Log(
                    "DeepSeek表情：轻微疑问"
                );

                berniceExpressions.SetQuestioning();
                break;


            case "reassuring":

                Debug.Log(
                    "DeepSeek表情：温和肯定"
                );

                berniceExpressions.SetReassuring();
                break;


            case "farewell":

                Debug.Log(
                    "DeepSeek表情：结束致意"
                );

                berniceExpressions.SetFarewell();
                break;


            default:

                Debug.LogWarning(
                    "未知表情：" +
                    expression
                );

                berniceExpressions.SetFriendlySmile();
                break;
        }
    }


    // =========================================================
    // 打字机效果
    // =========================================================

    private IEnumerator TypewriterEffect(
        string text,
        int currentTurn)
    {
        if (inputField != null)
        {
            inputField.interactable =
                false;
        }


        if (loadingIndicator != null)
        {
            loadingIndicator.SetActive(false);
        }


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
        {
            inputField.interactable =
                true;
        }
    }

    private void SpeakWithBaidu(string text, int turn)
    {
        if (baiduTTS == null || voiceAudioSource == null)
        {
            Debug.LogWarning("百度TTS或AudioSource未配置");
            return;
        }

        baiduTTS.Speak(text, (clip, spokenText) =>
        {
            if (clip == null)
            {
                Debug.LogError("百度没有返回有效语音");
                return;
            }

            // 已开始新的对话，则丢弃过时的回复
            if (turn != dialogueTurn)
            {
                Destroy(clip);
                return;
            }

            // 清理上一轮合成音频
            if (lastGeneratedClip != null)
            {
                voiceAudioSource.Stop();
                voiceAudioSource.clip = null;

                Destroy(lastGeneratedClip);
            }

            lastGeneratedClip = clip;

            // 让数字人播放回复
            voiceAudioSource.clip = clip;
            voiceAudioSource.Play();

            Debug.Log("数字人语音回复：" + spokenText);
        });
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
        StopCurrentSpeech();
    }
}