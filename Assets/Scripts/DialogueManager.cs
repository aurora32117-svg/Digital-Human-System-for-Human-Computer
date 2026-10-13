using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

public class DialogueManager : MonoBehaviour
{
    // =========================
    // Ollama API 配置
    // =========================

    [Header("Ollama Settings")]
    public string modelName = "deepseek-r1:7b";

    [SerializeField]
    private string apiUrl = "http://localhost:11434/api/chat";

    // =========================
    // 对话参数
    // =========================

    [Header("Dialogue Settings")]
    [Range(0, 2)]
    public float temperature = 0.7f;

    [Range(1, 2000)]
    public int maxTokens = 500;

    private bool isStream = false;

    // =========================
    // 角色表情控制
    // =========================

    [Header("SapphiArtChan Emotion")]
    [Tooltip("拖入挂载 SapphiArtChan_AnimManager 的角色")]
    public SapphiArtChan_AnimManager emotionController;

    // =========================
    // 角色设定
    // =========================

    [Serializable]
    public class NPCCharacter
    {
        public string name = "SapphiArtChan";

        [TextArea(3, 10)]
        public string personalityPrompt =
            "你是一名温柔、亲切、专业的数字人助手，擅长 Unity 和数字媒体技术。";
    }

    public NPCCharacter npcCharacter = new NPCCharacter();

    // =========================
    // 回调委托
    // =========================

    public delegate void DialogueCallback(
        string response,
        string action,
        string expression,
        bool isSuccess
    );

    // =========================
    // 对外公开的请求方法
    // =========================

    public void SendDialogueRequest(
        string userMessage,
        DialogueCallback callback)
    {
        StartCoroutine(
            ProcessDialogueRequest(userMessage, callback)
        );
    }

    // =========================
    // Ollama 请求与处理
    // =========================

    private IEnumerator ProcessDialogueRequest(
        string userInput,
        DialogueCallback callback)
    {
        if (string.IsNullOrWhiteSpace(userInput))
        {
            callback?.Invoke(
                "请输入问题。",
                "idle",
                "neutral",
                false
            );

            yield break;
        }

        if (npcCharacter == null)
        {
            npcCharacter = new NPCCharacter();
        }

        string promptContent =
            npcCharacter.personalityPrompt
            + "\n你必须使用简体中文回答。"
            + "\n你必须只输出一个合法 JSON 对象。"
            + "\n不要输出 Markdown 代码块或 JSON 以外的内容。"
            + "\nJSON 格式如下："
            + "\n{\"reply\":\"回答内容\",\"emotion\":\"thinking\"}"
            + "\nreply 和 emotion 都必须存在，且都是字符串。"
            + "\nemotion 只能是 happy、thinking、sad、angry、neutral。"
            + "\nhappy：开心、积极、鼓励、庆祝。"
            + "\nthinking：分析、推理、认真思考、讲解知识。"
            + "\nsad：难过、遗憾、失落、同情。"
            + "\nangry：明确的愤怒或强烈不满。"
            + "\nneutral：普通交流或没有明显情绪。"
            + "\n请根据整段语义判断，不要只看单个关键词。"
            + "\n技术问题通常选择 thinking 或 neutral。"
            + "\n情绪不明显时优先选择 neutral。"
            + "\n不要为了丰富表情而强行判断为 sad 或 angry。"
            + "\nreply 控制在 1 至 2 句话、80 个汉字以内。"
            + "\n只回答核心问题，不要重复用户的问题。";

        List<Message> messages = new List<Message>
        {
            new Message
            {
                role = "system",
                content = promptContent
            },
            new Message
            {
                role = "user",
                content = userInput
            }
        };

        OllamaRequest requestBody = new OllamaRequest
        {
            model = modelName,
            messages = messages,
            stream = isStream,
            format = "json",
            options = new OllamaOptions
            {
                temperature = temperature,
                num_predict = maxTokens
            }
        };

        string jsonBody = JsonUtility.ToJson(requestBody);
        byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonBody);

        Debug.Log("========== 发送 Ollama 请求 ==========");
        Debug.Log("模型：" + modelName);
        Debug.Log("地址：" + apiUrl);

        using (UnityWebRequest request =
            new UnityWebRequest(apiUrl, "POST"))
        {
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();

            request.SetRequestHeader(
                "Content-Type",
                "application/json"
            );

            request.timeout = 180;

            yield return request.SendWebRequest();

            string rawResponse =
                request.downloadHandler != null
                ? request.downloadHandler.text
                : "";

            Debug.Log("========== Ollama 原始返回 ==========");
            Debug.Log(rawResponse);

            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError(
                    "Ollama 请求失败：" + request.error
                    + "，HTTP 状态码：" + request.responseCode
                );

                callback?.Invoke(
                    "本地模型请求失败，请检查 Ollama 是否正在运行。",
                    "idle",
                    "neutral",
                    false
                );

                yield break;
            }

            OllamaResponse response = null;

            try
            {
                response =
                    JsonUtility.FromJson<OllamaResponse>(
                        rawResponse
                    );
            }
            catch (Exception e)
            {
                Debug.LogError(
                    "解析 Ollama 返回失败：" + e.Message
                );
            }

            if (response == null ||
                response.message == null ||
                string.IsNullOrWhiteSpace(response.message.content))
            {
                Debug.LogError(
                    "Ollama 没有返回有效的 message.content。"
                );

                callback?.Invoke(
                    "本地模型没有返回有效内容。",
                    "idle",
                    "neutral",
                    false
                );

                yield break;
            }

            string jsonContent =
                response.message.content.Trim();

            jsonContent = jsonContent
                .Replace("```json", "")
                .Replace("```JSON", "")
                .Replace("```", "")
                .Trim();

            Debug.Log("========== 模型生成的 JSON ==========");
            Debug.Log(jsonContent);

            AICommand aiCommand = null;

            try
            {
                aiCommand =
                    JsonUtility.FromJson<AICommand>(
                        jsonContent
                    );
            }
            catch (Exception e)
            {
                Debug.LogError(
                    "解析 AICommand 失败：" + e.Message
                );
            }

            if (aiCommand == null ||
                string.IsNullOrWhiteSpace(aiCommand.reply))
            {
                Debug.LogError(
                    "模型返回的 JSON 缺少有效的 reply。"
                );

                callback?.Invoke(
                    "抱歉，我刚才没有组织好语言，请再问我一次。",
                    "idle",
                    "neutral",
                    false
                );

                yield break;
            }

            string emotion = (aiCommand.emotion ?? "")
                .Trim()
                .ToLowerInvariant();

            switch (emotion)
            {
                case "happy":
                case "thinking":
                case "sad":
                case "angry":
                case "neutral":
                    break;

                default:
                    emotion = "neutral";
                    break;
            }

            Debug.Log("AI回答：" + aiCommand.reply);
            Debug.Log("AI识别情绪：" + emotion);

            // =========================
            // 触发表情与关键词动作
            // =========================

            if (emotionController != null)
            {
                // 1. 设置面部表情（眼眉）
                emotionController.SetEmotion(emotion);

                // 2. 根据大模型回复文本切动作
                emotionController.PlayAnimationByKeyword(aiCommand.reply);

                Debug.Log(
                    "已向 SapphiArtChan 发送情绪：" + emotion + "，并触发关键词动作匹配。"
                );
            }
            else
            {
                Debug.LogWarning(
                    "DialogueManager 没有绑定 Emotion Controller。"
                    + "请在 Inspector 中拖入角色的 "
                    + "SapphiArtChan_AnimManager 组件。"
                );
            }

            callback?.Invoke(
                aiCommand.reply,
                "idle",
                emotion,
                true
            );
        }
    }

    // =========================
    // 数据结构
    // =========================

    [Serializable]
    private class OllamaRequest
    {
        public string model;
        public List<Message> messages;
        public bool stream;
        public string format;
        public OllamaOptions options;
    }

    [Serializable]
    private class OllamaOptions
    {
        public float temperature;
        public int num_predict;
    }

    [Serializable]
    public class Message
    {
        public string role;
        public string content;
    }

    [Serializable]
    private class OllamaResponse
    {
        public Message message;
        public bool done;
        public string done_reason;
        public string error;
    }

    [Serializable]
    public class AICommand
    {
        public string reply;
        public string emotion;
    }
}