using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

public class DialogueManager : MonoBehaviour
{
    // =========================
    // API 配置
    // =========================

    [Header("API Settings")]
    public string apiKey = "";

    public string modelName = "deepseek-chat";

    [SerializeField]
    private string apiUrl =
        "https://api.deepseek.com/v1/chat/completions";


    // =========================
    // 对话参数
    // =========================

    [Header("Dialogue Settings")]
    [Range(0, 2)]
    public float temperature = 0.7f;

    [Range(1, 1000)]
    public int maxTokens = 300;

    private bool isStream = false;


    // =========================
    // 角色设定
    // =========================

    [System.Serializable]
    public class NPCCharacter
    {
        public string name;

        [TextArea(3, 10)]
        public string personalityPrompt =
            "你是Bernice，一名温柔、亲切、专业的数字人助手，擅长Unity和数字媒体技术。";
    }

    [SerializeField]
    public NPCCharacter npcCharacter;


    // =========================
    // 回调
    // =========================

    public delegate void DialogueCallback(
        string response,
        string action,
        string expression,
        bool isSuccess
    );


    // =========================================================
    // 发送对话请求
    // =========================================================

    public void SendDialogueRequest(
        string userMessage,
        DialogueCallback callback)
    {
        StartCoroutine(
            ProcessDialogueRequest(
                userMessage,
                callback
            )
        );
    }


    // =========================================================
    // 请求 DeepSeek
    // =========================================================

    private IEnumerator ProcessDialogueRequest(
        string userInput,
        DialogueCallback callback)
    {
        // =====================================================
        // System Prompt
        // =====================================================

        string promptContent =
            npcCharacter.personalityPrompt
            +
            @"

你必须只输出合法JSON，不要输出Markdown、解释、思考过程或其他文字。

JSON格式：
{""reply"":""回答"",""action"":""idle"",""expression"":""explaining""}

action只能是：
idle、waving、bowing

expression只能是：
friendly_smile、explaining、listening、questioning、reassuring、farewell

场景规则：
打招呼 → waving + friendly_smile
告别 → waving + farewell
感谢 → bowing + reassuring
用户提问 → idle + questioning
回答知识问题 → idle + explaining
普通交流 → idle + listening

reply必须严格控制为1-2句话，80字以内。
只回答用户最核心的问题，不要展开、不要重复问题、不要添加无关内容。

不要使用happy、sad、angry等情绪标签。
";


        // =====================================================
        // 构建消息
        // =====================================================

        List<Message> messages =
            new List<Message>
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


        // =====================================================
        // 构建请求
        // =====================================================

        ChatRequest requestBody =
            new ChatRequest
            {
                model = modelName,
                messages = messages,
                temperature = temperature,
                max_tokens = maxTokens,
                stream = isStream,

                response_format =
                    new ResponseFormat
                    {
                        type = "json_object"
                    }
            };


        // =====================================================
        // 转换 JSON
        // =====================================================

        string jsonBody =
            JsonUtility.ToJson(requestBody);


        Debug.Log(
            "========== 发送 DeepSeek 请求 =========="
        );

        Debug.Log(
            "Model：" + modelName
        );

        Debug.Log(
            "Max Tokens：" + maxTokens
        );

        Debug.Log(
            "请求内容：" + jsonBody
        );

        Debug.Log(
            "========================================"
        );


        // =====================================================
        // 发送请求
        // =====================================================

        UnityWebRequest request =
            CreateWebRequest(jsonBody);

        yield return request.SendWebRequest();


        // =====================================================
        // 输出原始返回
        // =====================================================

        Debug.Log(
            "========== DeepSeek 返回 =========="
        );

        Debug.Log(
            "HTTP状态码：" +
            request.responseCode
        );

        Debug.Log(
            "请求结果：" +
            request.result
        );

        Debug.Log(
            "原始返回："
        );

        Debug.Log(
            request.downloadHandler.text
        );

        Debug.Log(
            "=================================="
        );


        // =====================================================
        // HTTP 错误处理
        // =====================================================

        if (IsRequestError(request))
        {
            HandleRequestError(
                request,
                callback
            );

            yield break;
        }


        // =====================================================
        // 解析 DeepSeek API 返回
        // =====================================================

        AIResponse response =
            ParseResponse(
                request.downloadHandler.text
            );


        if (
            response == null ||
            response.choices == null ||
            response.choices.Length == 0
        )
        {
            Debug.LogError(
                "DeepSeek API 返回结构无效。"
            );

            callback?.Invoke(
                "（AI返回内容无效）",
                "idle",
                "friendly_smile",
                false
            );

            yield break;
        }


        // =====================================================
        // 获取 Choice
        // =====================================================

        Choice choice =
            response.choices[0];


        if (
            choice == null ||
            choice.message == null
        )
        {
            Debug.LogError(
                "DeepSeek 返回的 message 为空。"
            );

            callback?.Invoke(
                "（AI返回内容为空）",
                "idle",
                "friendly_smile",
                false
            );

            yield break;
        }


        // =====================================================
        // 检查 finish_reason
        // =====================================================

        Debug.Log(
            "DeepSeek finish_reason：" +
            choice.finish_reason
        );


        if (
            choice.finish_reason == "length"
        )
        {
            Debug.LogWarning(
                "DeepSeek 输出达到 max_tokens 限制，JSON可能被截断。"
            );
        }


        // =====================================================
        // 获取 AI 返回的 JSON
        // =====================================================

        string jsonContent =
            choice.message.content;


        if (
            string.IsNullOrEmpty(jsonContent)
        )
        {
            Debug.LogError(
                "DeepSeek 返回的 content 为空。"
            );

            callback?.Invoke(
                "（AI没有返回有效内容）",
                "idle",
                "friendly_smile",
                false
            );

            yield break;
        }


        jsonContent =
            jsonContent.Trim();


        Debug.Log(
            "========== DeepSeek JSON =========="
        );

        Debug.Log(
            jsonContent
        );

        Debug.Log(
            "==================================="
        );


        // =====================================================
        // 解析 AICommand
        // =====================================================

        AICommand aiCommand = null;


        try
        {
            aiCommand =
                JsonUtility.FromJson<AICommand>(
                    jsonContent
                );
        }
        catch (System.Exception e)
        {
            Debug.LogError(
                "解析 AICommand 失败：" +
                e.Message
            );

            Debug.LogError(
                "导致解析失败的 JSON：\n" +
                jsonContent
            );
        }


        // =====================================================
        // 检查 AICommand
        // =====================================================

        if (
            aiCommand == null
        )
        {
            Debug.LogWarning(
                "DeepSeek JSON 内容无效。"
            );

            callback?.Invoke(
                "（AI返回的JSON无效）",
                "idle",
                "friendly_smile",
                false
            );

            yield break;
        }


        // =====================================================
        // 检查 reply
        // =====================================================

        if (
            string.IsNullOrEmpty(
                aiCommand.reply
            )
        )
        {
            Debug.LogWarning(
                "AICommand.reply为空。"
            );

            callback?.Invoke(
                "（AI没有生成回答）",
                "idle",
                "friendly_smile",
                false
            );

            yield break;
        }


        // =====================================================
        // 检查 action
        // =====================================================

        if (
            string.IsNullOrEmpty(
                aiCommand.action
            )
        )
        {
            aiCommand.action =
                "idle";
        }


        // =====================================================
        // 检查 expression
        // =====================================================

        if (
            string.IsNullOrEmpty(
                aiCommand.expression
            )
        )
        {
            aiCommand.expression =
                "friendly_smile";
        }


        // =====================================================
        // 输出最终结果
        // =====================================================

        Debug.Log(
            "========== AICommand =========="
        );

        Debug.Log(
            "AI回答：" +
            aiCommand.reply
        );

        Debug.Log(
            "AI动作：" +
            aiCommand.action
        );

        Debug.Log(
            "AI表情：" +
            aiCommand.expression
        );

        Debug.Log(
            "==============================="
        );


        // =====================================================
        // 返回 NPCInteraction
        // =====================================================

        callback?.Invoke(
            aiCommand.reply,
            aiCommand.action,
            aiCommand.expression,
            true
        );
    }


    // =========================================================
    // 创建请求
    // =========================================================

    private UnityWebRequest CreateWebRequest(
        string jsonBody)
    {
        byte[] bodyRaw =
            System.Text.Encoding.UTF8.GetBytes(
                jsonBody
            );


        UnityWebRequest request =
            new UnityWebRequest(
                apiUrl,
                "POST"
            );


        request.uploadHandler =
            new UploadHandlerRaw(
                bodyRaw
            );


        request.downloadHandler =
            new DownloadHandlerBuffer();


        request.SetRequestHeader(
            "Content-Type",
            "application/json"
        );


        request.SetRequestHeader(
            "Authorization",
            $"Bearer {apiKey}"
        );


        request.SetRequestHeader(
            "Accept",
            "application/json"
        );


        return request;
    }


    // =========================================================
    // 请求错误判断
    // =========================================================

    private bool IsRequestError(
        UnityWebRequest request)
    {
        return
            request.result ==
                UnityWebRequest.Result.ConnectionError
            ||
            request.result ==
                UnityWebRequest.Result.ProtocolError
            ||
            request.result ==
                UnityWebRequest.Result.DataProcessingError;
    }


    // =========================================================
    // 请求错误处理
    // =========================================================

    private void HandleRequestError(
        UnityWebRequest request,
        DialogueCallback callback)
    {
        if (
            request.responseCode == 429
        )
        {
            callback?.Invoke(
                "（请求超过配额限制，请稍后再试）",
                "idle",
                "friendly_smile",
                false
            );

            return;
        }


        if (
            request.responseCode == 401
        )
        {
            callback?.Invoke(
                "（未填写正确的Key）",
                "idle",
                "friendly_smile",
                false
            );

            return;
        }


        if (
            request.responseCode == 400
        )
        {
            callback?.Invoke(
                "（请求参数错误）",
                "idle",
                "friendly_smile",
                false
            );

            return;
        }


        callback?.Invoke(
            $"（通讯中断，错误代码为{request.responseCode}）",
            "idle",
            "friendly_smile",
            false
        );
    }


    // =========================================================
    // API JSON解析
    // =========================================================

    private AIResponse ParseResponse(
        string jsonResponse)
    {
        try
        {
            return JsonUtility.FromJson<AIResponse>(
                jsonResponse
            );
        }
        catch (System.Exception e)
        {
            Debug.LogError(
                "解析 DeepSeek API 返回数据失败：" +
                e.Message
            );

            Debug.LogError(
                "API原始JSON：\n" +
                jsonResponse
            );

            return null;
        }
    }


    // =========================================================
    // DeepSeek 请求结构
    // =========================================================

    [System.Serializable]
    private class ChatRequest
    {
        public string model;

        public List<Message> messages;

        public float temperature;

        public int max_tokens;

        public bool stream;

        public ResponseFormat response_format;
    }


    // =========================================================
    // Response Format
    // =========================================================

    [System.Serializable]
    private class ResponseFormat
    {
        public string type;
    }


    // =========================================================
    // Message
    // =========================================================

    [System.Serializable]
    public class Message
    {
        public string role;

        public string content;
    }


    // =========================================================
    // DeepSeek API Response
    // =========================================================

    [System.Serializable]
    private class AIResponse
    {
        public Choice[] choices;
    }


    [System.Serializable]
    private class Choice
    {
        public int index;

        public Message message;

        public string finish_reason;
    }


    // =========================================================
    // 我们真正需要的 AI 指令
    // =========================================================

    [System.Serializable]
    public class AICommand
    {
        public string reply;

        public string action;

        public string expression;
    }
}