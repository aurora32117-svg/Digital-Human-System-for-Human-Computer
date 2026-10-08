using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

[RequireComponent(typeof(AudioSource))]
public class AliyunSpeechSynthesizer : MonoBehaviour
{
    [Header("Aliyun Bailian TTS")]
    [Tooltip("将 YOUR_WORKSPACE_ID 替换为阿里云百炼业务空间 ID。")]
    [SerializeField] private string apiUrl = "https://YOUR_WORKSPACE_ID.cn-beijing.maas.aliyuncs.com/api/v1/services/audio/tts/SpeechSynthesizer";
    [SerializeField] private string apiKey = "";
    [SerializeField] private string model = "qwen-audio-3.0-tts-flash";
    [SerializeField] private string voice = "longanhuan_v3.6";

    [Header("Voice Parameters")]
    [SerializeField] private TtsSampleRate sampleRate = TtsSampleRate.Hz24000;
    [SerializeField, Range(0, 100)] private int volume = 50;
    [SerializeField, Range(0.5f, 2f)] private float rate = 1f;
    [SerializeField, Range(0.5f, 2f)] private float pitch = 1f;
    [SerializeField] private string languageHint = "zh";
    [SerializeField, Range(5, 120)] private int timeoutSeconds = 30;

    [Header("Playback")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private bool sanitizeSpeechText = true;

    private Coroutine speechCoroutine;
    private UnityWebRequest activeRequest;
    private AudioClip runtimeClip;
    private int requestVersion;

    public bool IsSpeaking => audioSource != null && audioSource.isPlaying;

    private void Reset()
    {
        audioSource = GetComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.loop = false;
        audioSource.spatialBlend = 0f;
    }

    private void Awake()
    {
        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();

        audioSource.playOnAwake = false;
        audioSource.loop = false;
    }

    private void OnDisable()
    {
        StopSpeaking();
    }

    private void OnDestroy()
    {
        ReleaseRuntimeClip();
    }

    public void Speak(string sourceText)
    {
        StopSpeaking();

        string speechText = sanitizeSpeechText
            ? SpeechTextSanitizer.Sanitize(sourceText)
            : sourceText?.Trim();

        if (string.IsNullOrWhiteSpace(speechText))
        {
            Debug.LogWarning("TTS 文本清洗后为空，已跳过语音合成。", this);
            return;
        }

        if (!HasValidConfiguration())
            return;

        int version = requestVersion;
        speechCoroutine = StartCoroutine(SynthesizeAndPlay(speechText, version));
    }

    public void StopSpeaking()
    {
        requestVersion++;

        if (activeRequest != null)
        {
            activeRequest.Abort();
            activeRequest.Dispose();
            activeRequest = null;
        }

        if (speechCoroutine != null)
        {
            StopCoroutine(speechCoroutine);
            speechCoroutine = null;
        }

        if (audioSource != null)
            audioSource.Stop();

        ReleaseRuntimeClip();
    }

    private IEnumerator SynthesizeAndPlay(string speechText, int version)
    {
        TtsRequest requestBody = new TtsRequest
        {
            model = model,
            input = new TtsInput
            {
                text = speechText,
                voice = voice,
                format = "wav",
                sample_rate = (int)sampleRate,
                volume = volume,
                rate = rate,
                pitch = pitch,
                language_hints = string.IsNullOrWhiteSpace(languageHint)
                    ? Array.Empty<string>()
                    : new[] { languageHint.Trim() }
            }
        };

        string jsonBody = JsonUtility.ToJson(requestBody);
        UnityWebRequest synthesisRequest = new UnityWebRequest(apiUrl, UnityWebRequest.kHttpVerbPOST);
        synthesisRequest.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(jsonBody));
        synthesisRequest.downloadHandler = new DownloadHandlerBuffer();
        synthesisRequest.timeout = timeoutSeconds;
        synthesisRequest.SetRequestHeader("Authorization", "Bearer " + apiKey.Trim());
        synthesisRequest.SetRequestHeader("Content-Type", "application/json");
        activeRequest = synthesisRequest;

        yield return synthesisRequest.SendWebRequest();

        if (version != requestVersion)
            yield break;

        if (synthesisRequest.result != UnityWebRequest.Result.Success)
        {
            LogRequestError("TTS 合成请求失败", synthesisRequest);
            DisposeRequest(synthesisRequest);
            yield break;
        }

        TtsResponse response = ParseResponse(synthesisRequest.downloadHandler.text);
        DisposeRequest(synthesisRequest);

        string audioUrl = response?.output?.audio?.url;
        if (string.IsNullOrWhiteSpace(audioUrl))
        {
            string serviceMessage = string.IsNullOrWhiteSpace(response?.message) ? "未返回音频地址" : response.message;
            Debug.LogWarning($"TTS 合成失败：{serviceMessage}", this);
            yield break;
        }

        if (audioUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
            audioUrl = "https://" + audioUrl.Substring("http://".Length);

        UnityWebRequest audioRequest = UnityWebRequestMultimedia.GetAudioClip(audioUrl, AudioType.WAV);
        audioRequest.timeout = timeoutSeconds;
        activeRequest = audioRequest;

        yield return audioRequest.SendWebRequest();

        if (version != requestVersion)
            yield break;

        if (audioRequest.result != UnityWebRequest.Result.Success)
        {
            LogRequestError("TTS 音频下载失败", audioRequest);
            DisposeRequest(audioRequest);
            yield break;
        }

        runtimeClip = DownloadHandlerAudioClip.GetContent(audioRequest);
        DisposeRequest(audioRequest);

        if (runtimeClip == null)
        {
            Debug.LogWarning("TTS 音频下载完成，但无法转换为 AudioClip。", this);
            yield break;
        }

        audioSource.clip = runtimeClip;
        audioSource.Play();
        speechCoroutine = null;
    }

    private bool HasValidConfiguration()
    {
        if (audioSource == null)
        {
            Debug.LogError("AliyunSpeechSynthesizer 缺少 AudioSource。", this);
            return false;
        }

        if (string.IsNullOrWhiteSpace(apiUrl) || apiUrl.Contains("YOUR_WORKSPACE_ID"))
        {
            Debug.LogError("请在 AliyunSpeechSynthesizer 中填写包含真实 Workspace ID 的 API URL。", this);
            return false;
        }

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            Debug.LogError("请在 AliyunSpeechSynthesizer 中填写阿里云百炼 API Key。", this);
            return false;
        }

        string trimmedApiKey = apiKey.Trim();
        if (!trimmedApiKey.StartsWith("sk-", StringComparison.Ordinal) ||
            trimmedApiKey.IndexOfAny(new[] { ' ', '\t', '\r', '\n' }) >= 0)
        {
            Debug.LogError("阿里云百炼 API Key 格式不正确：应直接粘贴以 sk- 开头且不含空格的完整 Key。", this);
            return false;
        }

        if (string.IsNullOrWhiteSpace(model) || string.IsNullOrWhiteSpace(voice))
        {
            Debug.LogError("TTS Model 和 Voice 不能为空。", this);
            return false;
        }

        return true;
    }

    private TtsResponse ParseResponse(string json)
    {
        try
        {
            return JsonUtility.FromJson<TtsResponse>(json);
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"解析 TTS 响应失败：{exception.Message}", this);
            return null;
        }
    }

    private void LogRequestError(string title, UnityWebRequest request)
    {
        string serviceError = GetServiceError(request.downloadHandler?.text);
        string guidance = request.responseCode == 401
            ? " 请确认使用的是阿里云百炼 API Key，并且 Key、Workspace ID 和地域属于同一业务空间。"
            : string.Empty;

        Debug.LogWarning(
            $"{title}：HTTP {request.responseCode}，{request.error}{serviceError}{guidance}",
            this);
    }

    private string GetServiceError(string responseJson)
    {
        if (string.IsNullOrWhiteSpace(responseJson))
            return string.Empty;

        try
        {
            TtsResponse errorResponse = JsonUtility.FromJson<TtsResponse>(responseJson);
            string code = errorResponse?.code;
            string message = errorResponse?.message;

            if (string.IsNullOrWhiteSpace(code) && string.IsNullOrWhiteSpace(message))
                return string.Empty;

            return $"，服务错误码：{code ?? "unknown"}，说明：{message ?? "无"}";
        }
        catch (Exception)
        {
            return string.Empty;
        }
    }

    private void DisposeRequest(UnityWebRequest request)
    {
        if (activeRequest == request)
            activeRequest = null;

        request.Dispose();
    }

    private void ReleaseRuntimeClip()
    {
        if (runtimeClip == null)
            return;

        if (audioSource != null && audioSource.clip == runtimeClip)
            audioSource.clip = null;

        Destroy(runtimeClip);
        runtimeClip = null;
    }

    [Serializable]
    private class TtsRequest
    {
        public string model;
        public TtsInput input;
    }

    [Serializable]
    private class TtsInput
    {
        public string text;
        public string voice;
        public string format;
        public int sample_rate;
        public int volume;
        public float rate;
        public float pitch;
        public string[] language_hints;
    }

    [Serializable]
    private class TtsResponse
    {
        public string request_id;
        public TtsOutput output;
        public string code;
        public string message;
    }

    [Serializable]
    private class TtsOutput
    {
        public string finish_reason;
        public TtsAudio audio;
    }

    [Serializable]
    private class TtsAudio
    {
        public string url;
        public string id;
        public long expires_at;
    }

    private enum TtsSampleRate
    {
        Hz8000 = 8000,
        Hz16000 = 16000,
        Hz22050 = 22050,
        Hz24000 = 24000,
        Hz44100 = 44100,
        Hz48000 = 48000
    }
}
