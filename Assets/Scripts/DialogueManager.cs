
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
    public string modelName = "deepseek-r1:1.5b";

    [SerializeField]
    private string apiUrl =
        "http://localhost:11434/api/chat";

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
    // 角色设定
    // =========================

    [Serializable]
    public class NPCCharacter
    {
        public string name = "Bernice";

        [TextArea(3, 10)]
        public string personalityPrompt =
            "你是Bernice，一名温柔、亲切、专业的数字人助手，擅长Unity和数字媒体技术。";
    }

    public NPCCharacter npcCharacter = new NPCCharacter();

    // =========================
    // 回调
    // =========================

    public delegate void DialogueCallback(
        string response,
        string action,
        string expression,
        bool isSuccess
    );

    // =========================
    // 发送对话请求
    // 保留原来的公开方法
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
                "friendly_smile",
                false
            );
            yield break;
        }

        if (npcCharacter == null)
        {
            Debug.LogWarning("NPCCharacter 未设置，使用默认角色设定。");
            npcCharacter = new NPCCharacter();
        }

        string promptContent =
            npcCharacter.personalityPrompt
            +
            "\n\n你必须使用简体中文回答。"
            +
            "\n你必须只输出一个合法JSON对象，不要输出Markdown代码块或其他文字。"
            +
            "\nJSON格式："
            +
            "\n{\"reply\":\"回答\",\"action\":\"idle\",\"expression\":\"explaining\"}"
            +
            "\n\naction只能是：idle、waving、bowing。"
            +
            "\nexpression只能是：friendly_smile、explaining、listening、questioning、reassuring、farewell。"
            +
            "\n\n场景规则："
            +
            "\n打招呼：waving + friendly_smile。"
            +
            "\n告别：waving + farewell。"
            +
            "\n感谢：bowing + reassuring。"
            +
            "\n用户提问：idle + questioning。"
            +
            "\n回答知识问题：idle + explaining。"
            +
            "\n普通交流：idle + listening。"
            +
            "\nreply控制在1至2句话，80个汉字以内。"
            +
            "\n只回答核心问题，不要展开或重复问题。"
            +
            "\n不要使用happy、sad、angry等情绪标签。"
            +
            "\n所有字段都必须存在，所有字段的值都必须是字符串。";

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

        Debug.Log("========== 发送 Ollama 请求 ==========");
        Debug.Log("Model: " + modelName);
        Debug.Log("URL: " + apiUrl);
        Debug.Log("请求内容：" + jsonBody);

        byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonBody);

        using (UnityWebRequest request =
            new UnityWebRequest(apiUrl, "POST"))
        {
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader(
                "Content-Type",
                "application/json"
            );

            // 本地模型首次加载可能较慢
            request.timeout = 180;

            yield return request.SendWebRequest();

            string rawResponse =
                request.downloadHandler != null
                ? request.downloadHandler.text
                : "";

            Debug.Log("========== Ollama 返回 ==========");
            Debug.Log("HTTP状态码：" + request.responseCode);
            Debug.Log("请求结果：" + request.result);
            Debug.Log("原始返回：" + rawResponse);

            if (request.result != UnityWebRequest.Result.Success)
            {
                string errorMessage =
                    "Ollama 请求失败：" + request.error;

                if (request.responseCode == 404)
                {
                    errorMessage =
                        "接口或模型不存在，请检查 Ollama 地址和模型名称。";
                }
                else if (request.responseCode == 400)
                {
                    errorMessage =
                        "请求参数错误，请检查模型名称和请求格式。";
                }

                Debug.LogError(errorMessage);

                callback?.Invoke(
                    "（本地模型请求失败，请检查 Ollama 是否正在运行。）",
                    "idle",
                    "friendly_smile",
                    false
                );

                yield break;
            }

            // Ollama 的返回结构与 DeepSeek 云端 API 不同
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
                Debug.LogError("解析 Ollama 返回失败：" + e.Message);
            }

            if (response == null ||
                response.message == null ||
                string.IsNullOrWhiteSpace(response.message.content))
            {
                Debug.LogError("Ollama 没有返回有效的 message.content。");

                callback?.Invoke(
                    "（本地模型没有返回有效内容。）",
                    "idle",
                    "friendly_smile",
                    false
                );

                yield break;
            }

            string jsonContent =
                response.message.content.Trim();
            Debug.Log("========== 模型原始 JSON 开始 ==========");
            Debug.Log(jsonContent);
            Debug.Log("========== 模型原始 JSON 结束 ==========");
            Debug.Log("生成是否结束：" + response.done);
            Debug.Log("结束原因：" + response.done_reason);

            Debug.Log("========== AICommand JSON ==========");
            Debug.Log(jsonContent);

            AICommand aiCommand = null;

            jsonContent = jsonContent
    .Replace("```json", "")
    .Replace("```JSON", "")
    .Replace("```", "")
    .Trim();

            try
            {
                aiCommand = JsonUtility.FromJson<AICommand>(jsonContent);
            }
            catch (Exception e)
            {
                Debug.LogError("AICommand JSON 解析失败：" + e.Message);
                Debug.LogError("模型原始输出：\n" + jsonContent);
            }

            // 检查 reply 是否有效
            if (aiCommand == null ||
                string.IsNullOrWhiteSpace(aiCommand.reply))
            {
                Debug.LogError(
                    "模型返回的 JSON 缺少有效的 reply。原始内容：\n"
                    + jsonContent
                );

                callback?.Invoke(
                    "抱歉，我刚才没有组织好语言，请再问我一次。",
                    "idle",
                    "friendly_smile",
                    false
                );

                yield break;
            }

            // 限制动作名称，避免模型输出不存在的动作
            if (aiCommand.action != "idle" &&
                aiCommand.action != "waving" &&
                aiCommand.action != "bowing")
            {
                aiCommand.action = "idle";
            }

            // 限制表情名称，避免无法匹配已有表情
            if (aiCommand.expression != "friendly_smile" &&
                aiCommand.expression != "explaining" &&
                aiCommand.expression != "listening" &&
                aiCommand.expression != "questioning" &&
                aiCommand.expression != "reassuring" &&
                aiCommand.expression != "farewell")
            {
                aiCommand.expression = "friendly_smile";
            }

            Debug.Log("AI回答：" + aiCommand.reply);
            Debug.Log("AI动作：" + aiCommand.action);
            Debug.Log("AI表情：" + aiCommand.expression);

            callback?.Invoke(
                aiCommand.reply,
                aiCommand.action,
                aiCommand.expression,
                true
            );
        }
    }

    // =========================
    // Ollama 请求数据结构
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

    // =========================
    // Ollama 返回数据结构
    // =========================

    [Serializable]
    private class OllamaResponse
    {
        public Message message;
        public bool done;
        public string done_reason;
        public string error;
    }

    // =========================
    // 数字人指令
    // 保持原有字段不变
    // =========================

    [Serializable]
    public class AICommand
    {
        public string reply;
        public string action;
        public string expression;
    }
}