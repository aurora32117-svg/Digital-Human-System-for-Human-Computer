using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Networking;
using UnityEngine.UI;

[RequireComponent(typeof(BaiduSettings))]
public class BaiduSpeechToText : STT
{
    #region 百度语音识别
    /// <summary>
    /// token脚本
    /// </summary>
    [SerializeField] private BaiduSettings m_Settings;

    /// <summary>
    /// 主持稿/数字人逻辑触发器
    /// </summary>
    [SerializeField] private HostScriptTrigger hostScriptTrigger;

    private void Awake()
    {
        m_Settings = this.GetComponent<BaiduSettings>();
        m_SpeechRecognizeURL = "http://vop.baidu.com/server_api";
    }

    /// <summary>
    /// 语音识别
    /// </summary>
    /// <param name="_clip"></param>
    /// <param name="_callback"></param>
    public override void SpeechToText(AudioClip _clip, Action<string> _callback)
    {
        StartCoroutine(GetBaiduRecognize(_clip, _callback));
    }

    /// <summary>
    /// 获取百度语音识别
    /// </summary>
    /// <param name="clip"></param>
    /// <param name="callback"></param>
    /// <returns></returns>
    private IEnumerator GetBaiduRecognize(AudioClip clip, Action<string> callback)
    {
        if (clip == null || clip.frequency != 16000)
        {
            Debug.LogError("需要 16000Hz AudioClip");
            yield break;
        }

        // 等待 BaiduSettings 获取 Token
        float deadline = Time.realtimeSinceStartup + 15f;

        while (string.IsNullOrEmpty(m_Settings.m_Token)
               && Time.realtimeSinceStartup < deadline)
        {
            yield return null;
        }

        if (string.IsNullOrEmpty(m_Settings.m_Token))
        {
            Debug.LogError("百度 Token 获取失败或超时");
            yield break;
        }

        // AudioClip 转单声道 PCM16
        int frames = clip.samples;
        int channels = clip.channels;

        float[] samples = new float[frames * channels];

        if (!clip.GetData(samples, 0))
        {
            Debug.LogError("音频采样读取失败");
            yield break;
        }

        byte[] pcm = new byte[frames * 2];

        for (int i = 0; i < frames; i++)
        {
            float mono = 0f;

            for (int c = 0; c < channels; c++)
                mono += samples[i * channels + c];

            mono = Mathf.Clamp(mono / channels, -1f, 1f);

            short sample = (short)Mathf.RoundToInt(mono * 32767f);

            pcm[i * 2] = (byte)(sample & 0xff);
            pcm[i * 2 + 1] = (byte)((sample >> 8) & 0xff);
        }

        string url =
            "https://vop.baidu.com/server_api" +
            "?dev_pid=1537" +
            "&cuid=unity_test" +
            "&token=" +
            UnityWebRequest.EscapeURL(m_Settings.m_Token);

        using (UnityWebRequest request = new UnityWebRequest(url, "POST"))
        {
            request.uploadHandler = new UploadHandlerRaw(pcm);
            request.downloadHandler = new DownloadHandlerBuffer();

            request.SetRequestHeader("Content-Type", "audio/pcm;rate=16000");

            request.timeout = 30;

            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError("网络请求失败：" + request.error);
                yield break;
            }

            string json = request.downloadHandler.text;
            RecogizeBackData data = JsonUtility.FromJson<RecogizeBackData>(json);

            if (data != null &&
                data.err_no == 0 &&
                data.result != null &&
                data.result.Count > 0)
            {
                string recognizedText = data.result[0];

                // 1. 如果绑定了 HostScriptTrigger，将识别出的文字传入接线逻辑（判断关键词 / Ollama）
                if (hostScriptTrigger != null)
                {
                    hostScriptTrigger.ProcessRecognizedText(recognizedText);
                }

                // 2. 保持原有回调正常响应
                callback?.Invoke(recognizedText);
            }
            else
            {
                Debug.LogError("语音识别失败：" + json);
            }
        }
    }

    #endregion

    [System.Serializable]
    public class RecogizeBackData
    {
        public string corpus_no = string.Empty;
        public string err_msg = string.Empty;
        public int err_no;
        public List<string> result;
        public string sn = string.Empty;
    }

    /// <summary>
    /// 返回的token
    /// </summary>
    [System.Serializable]
    public class TokenInfo
    {
        public string access_token = string.Empty;
    }
}