
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

[RequireComponent(typeof(BaiduSettings))]
public class BaiduTextToSpeech : TTS
{
    [SerializeField] private BaiduSettings m_Settings;
    [SerializeField] private PostDataSetting m_Post_Setting;

    private void Awake()
    {
        m_Settings = GetComponent<BaiduSettings>();
        m_PostURL = "https://tsn.baidu.com/text2audio";

        if (m_Post_Setting == null)
            m_Post_Setting = new PostDataSetting();
    }

    public override void Speak(string _msg, Action<AudioClip, string> _callback)
    {
        if (string.IsNullOrWhiteSpace(_msg))
        {
            Debug.LogWarning("语音合成文本为空。");
            _callback?.Invoke(null, _msg);
            return;
        }

        StartCoroutine(GetSpeech(_msg, _callback));
    }

    private IEnumerator GetSpeech(
        string message,
        Action<AudioClip, string> callback)
    {
        float deadline = Time.realtimeSinceStartup + 15f;

        while (m_Settings != null &&
               string.IsNullOrEmpty(m_Settings.m_Token) &&
               Time.realtimeSinceStartup < deadline)
        {
            yield return null;
        }

        if (m_Settings == null ||
            string.IsNullOrEmpty(m_Settings.m_Token))
        {
            Debug.LogError("百度 Token 未就绪，请检查 BaiduSettings。");
            callback?.Invoke(null, message);
            yield break;
        }

        WWWForm form = new WWWForm();

        // 直接传原始文本，由 WWWForm 负责表单编码
        form.AddField("tex", message);
        form.AddField("tok", m_Settings.m_Token);
        form.AddField("cuid", "unity_test");
        form.AddField("ctp", "1");
        form.AddField("lan", "zh");
        form.AddField("spd", m_Post_Setting.spd);
        form.AddField("pit", m_Post_Setting.pit);
        form.AddField("vol", m_Post_Setting.vol);
        form.AddField("per", SetSpeeker(m_Post_Setting.per));
        form.AddField("aue", "6");

        using (UnityWebRequest request =
               UnityWebRequest.Post(m_PostURL, form))
        {
            request.downloadHandler =
                new DownloadHandlerBuffer();

            request.timeout = 30;

            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError(
                    "百度语音合成请求失败：" + request.error);

                callback?.Invoke(null, message);
                yield break;
            }

            string contentType =
                request.GetResponseHeader("Content-Type") ?? "";

            byte[] responseBytes = request.downloadHandler.data;

            if (!contentType.StartsWith(
                    "audio/",
                    StringComparison.OrdinalIgnoreCase))
            {
                string errorText =
                    System.Text.Encoding.UTF8.GetString(responseBytes);

                Debug.LogError(
                    "百度语音合成返回非音频内容：" + errorText);

                callback?.Invoke(null, message);
                yield break;
            }

            // 将返回的 WAV 音频数据转换为 AudioClip
            // 将服务器返回的 WAV 字节写入临时文件，再从本地文件解码。
            // 避免把整段音频放入 URL，导致 UriFormatException。
            string tempPath = System.IO.Path.Combine(
                Application.temporaryCachePath,
                "baidu_tts_" + Guid.NewGuid().ToString("N") + ".wav");

            try
            {
                System.IO.File.WriteAllBytes(tempPath, responseBytes);
            }
            catch (Exception e)
            {
                Debug.LogError("写入临时音频文件失败：" + e.Message);
                callback?.Invoke(null, message);
                yield break;
            }

            AudioClip clip = null;

            using (UnityWebRequest audioRequest =
                   UnityWebRequestMultimedia.GetAudioClip(
                       "file://" + tempPath, AudioType.WAV))
            {
                yield return audioRequest.SendWebRequest();

                if (audioRequest.result == UnityWebRequest.Result.Success)
                {
                    clip = DownloadHandlerAudioClip.GetContent(audioRequest);
                }
                else
                {
                    Debug.LogError("WAV 解码失败：" + audioRequest.error);
                }
            }

            try
            {
                if (System.IO.File.Exists(tempPath))
                    System.IO.File.Delete(tempPath);
            }
            catch (Exception e)
            {
                Debug.LogWarning("临时音频文件清理失败：" + e.Message);
            }

            if (clip == null)
            {
                Debug.LogError("未能生成有效 AudioClip。");
                callback?.Invoke(null, message);
                yield break;
            }

            callback?.Invoke(clip, message);
        }
    }

    private string SetSpeeker(SpeekerRole role)
    {
        switch (role)
        {
            case SpeekerRole.度小宇: return "1";
            case SpeekerRole.度小美: return "0";
            case SpeekerRole.度逍遥: return "3";
            case SpeekerRole.度丫丫: return "4";
            case SpeekerRole.JP度小娇: return "5";
            case SpeekerRole.JP度逍遥: return "5003";
            case SpeekerRole.JP度小鹿: return "5118";
            case SpeekerRole.JP度博文: return "106";
            case SpeekerRole.JP度小童: return "110";
            case SpeekerRole.JP度小萌: return "111";
            case SpeekerRole.JP度米朵: return "103";
            default: return "0";
        }
    }

    [Serializable]
    public class PostDataSetting
    {
        [Header("语言设置，固定值 zh")]
        public string lan = "zh";

        [Header("语速，取值 0-15")]
        public string spd = "5";

        [Header("音调，取值 0-15")]
        public string pit = "5";

        [Header("音量，取值 0-15")]
        public string vol = "5";

        [Header("设置朗读的声音")]
        public SpeekerRole per = SpeekerRole.度小美;

        [Header("返回音频格式")]
        public string aue = "6";
    }

    public enum SpeekerRole
    {
        度小宇,
        度小美,
        度逍遥,
        度丫丫,
        JP度逍遥,
        JP度小鹿,
        JP度博文,
        JP度小童,
        JP度小萌,
        JP度米朵,
        JP度小娇
    }

    [Serializable]
    public class SpeechResponse
    {
        public int error_index;
        public string error_msg;
        public string sn;
        public int idx;
        public bool Success
        {
            get { return error_index == 0; }
        }

        public AudioClip clip;
    }
}
