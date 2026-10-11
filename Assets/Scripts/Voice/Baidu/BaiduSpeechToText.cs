
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

[RequireComponent(typeof(BaiduSettings))]
public class BaiduSpeechToText : STT
{
    [Header("百度语音识别设置")]
    [SerializeField] private BaiduSettings m_Settings;

    private void Awake()
    {
        m_Settings = GetComponent<BaiduSettings>();

        // 百度语音识别接口
        m_SpeechRecognizeURL = "https://vop.baidu.com/server_api";
    }

    /// <summary>
    /// 开始语音识别
    /// </summary>
    public override void SpeechToText(
        AudioClip _clip,
        Action<string> _callback)
    {
        StartCoroutine(GetBaiduRecognize(_clip, _callback));
    }

    /// <summary>
    /// 请求百度语音识别并返回识别文字
    /// </summary>
    private IEnumerator GetBaiduRecognize(
        AudioClip clip,
        Action<string> callback)
    {
        // 1. 检查音频
        if (clip == null)
        {
            Debug.LogError("百度语音识别失败：AudioClip 为空。");
            yield break;
        }

        if (clip.frequency != 16000)
        {
            Debug.LogError(
                "百度语音识别失败：需要 16000Hz 音频，当前采样率为 "
                + clip.frequency + "Hz。");
            yield break;
        }

        if (clip.samples <= 0 || clip.channels <= 0)
        {
            Debug.LogError("百度语音识别失败：音频数据无效。");
            yield break;
        }

        if (m_Settings == null)
        {
            m_Settings = GetComponent<BaiduSettings>();
        }

        if (m_Settings == null)
        {
            Debug.LogError(
                "百度语音识别失败：没有找到 BaiduSettings 组件。");
            yield break;
        }

        // 2. 等待百度 Token
        float deadline = Time.realtimeSinceStartup + 15f;

        while (string.IsNullOrEmpty(m_Settings.m_Token)
               && Time.realtimeSinceStartup < deadline)
        {
            yield return null;
        }

        if (string.IsNullOrEmpty(m_Settings.m_Token))
        {
            Debug.LogError(
                "百度语音识别失败：Token 为空或等待超时。"
                + "请检查 BaiduSettings 的 Token 获取配置。");
            yield break;
        }

        // 3. 读取音频数据
        int frames = clip.samples;
        int channels = clip.channels;

        float[] samples = new float[frames * channels];

        if (!clip.GetData(samples, 0))
        {
            Debug.LogError("百度语音识别失败：读取音频采样数据失败。");
            yield break;
        }

        // 4. 转换为单声道 PCM16
        byte[] pcm = new byte[frames * 2];

        for (int i = 0; i < frames; i++)
        {
            float mono = 0f;

            for (int c = 0; c < channels; c++)
            {
                mono += samples[i * channels + c];
            }

            mono /= channels;
            mono = Mathf.Clamp(mono, -1f, 1f);

            short sample = (short)Mathf.RoundToInt(mono * 32767f);

            pcm[i * 2] = (byte)(sample & 0xff);
            pcm[i * 2 + 1] = (byte)((sample >> 8) & 0xff);
        }

        // 5. 拼接请求地址
        string url =
            m_SpeechRecognizeURL
            + "?dev_pid=1537"
            + "&cuid=unity_test"
            + "&token="
            + UnityWebRequest.EscapeURL(m_Settings.m_Token);

        // 6. 发送请求
        using (UnityWebRequest request =
               new UnityWebRequest(url, "POST"))
        {
            request.uploadHandler = new UploadHandlerRaw(pcm);
            request.downloadHandler = new DownloadHandlerBuffer();

            request.SetRequestHeader(
                "Content-Type",
                "audio/pcm;rate=16000");

            request.timeout = 30;

            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError(
                    "百度语音识别网络请求失败："
                    + request.error);

                yield break;
            }

            // 7. 解析百度返回结果
            string json = request.downloadHandler.text;

            Debug.Log("百度语音识别原始返回：" + json);

            RecogizeBackData data = null;

            try
            {
                data = JsonUtility.FromJson<RecogizeBackData>(json);
            }
            catch (Exception e)
            {
                Debug.LogError(
                    "百度语音识别结果解析失败：" + e.Message);
                yield break;
            }

            if (data == null)
            {
                Debug.LogError("百度语音识别失败：返回数据为空。");
                yield break;
            }

            if (data.err_no != 0)
            {
                Debug.LogError(
                    "百度语音识别失败，错误码："
                    + data.err_no
                    + "，错误信息："
                    + data.err_msg);

                yield break;
            }

            if (data.result == null || data.result.Count == 0)
            {
                Debug.LogWarning(
                    "百度语音识别成功返回，但没有识别到文字。");
                yield break;
            }

            string recognizedText = data.result[0].Trim();

            if (string.IsNullOrWhiteSpace(recognizedText))
            {
                Debug.LogWarning("百度语音识别结果为空字符串。");
                yield break;
            }

            Debug.Log("【百度语音识别成功】" + recognizedText);

            // 8. 只通过回调返回识别结果。
            // 不在这里调用 HostScriptTrigger，
            // 避免和 HoldToTalkButton 中的逻辑重复触发。
            callback?.Invoke(recognizedText);
        }
    }

    /// <summary>
    /// 百度语音识别返回数据
    /// </summary>
    [Serializable]
    public class RecogizeBackData
    {
        public string corpus_no = string.Empty;
        public string err_msg = string.Empty;
        public int err_no;
        public List<string> result;
        public string sn = string.Empty;
    }

    /// <summary>
    /// Token 数据结构
    /// </summary>
    [Serializable]
    public class TokenInfo
    {
        public string access_token = string.Empty;
    }
}
