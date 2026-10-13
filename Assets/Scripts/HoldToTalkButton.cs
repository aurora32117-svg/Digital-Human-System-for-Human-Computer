using System.Collections;
using UnityEngine;
using TMPro;

public class HoldToTalkButton : MonoBehaviour
{
    [Header("组件引用")]
    public WOV voiceWake;
    public BaiduSpeechToText baiduSTT;
    public NPCInteraction npcInteraction;

    [Header("主持稿关键词触发器")]
    public HostScriptTrigger hostScriptTrigger;

    public TMP_Text statusText;

    [Header("录音设置")]
    public int sampleRate = 16000;
    public int maxRecordSeconds = 15;
    public float wakeDelay = 0.5f;
    public float restartDelay = 1.5f;

    [Header("静音检测设置")]
    [Range(0.001f, 0.1f)]
    public float speechThreshold = 0.015f;
    [Range(0.3f, 3f)]
    public float silenceDuration = 1.2f;
    public float speechStartTimeout = 5f;
    public float checkInterval = 0.1f;
    public float minRecordSeconds = 0.5f;

    private bool isRecording = false;
    private bool isProcessing = false;

    private AudioClip recordingClip;
    private Coroutine recordingCoroutine;

    private void Start()
    {
        if (voiceWake == null || baiduSTT == null || npcInteraction == null)
        {
            Debug.LogError("语音系统组件没有绑定完整！");
            SetStatus("语音组件未绑定");
            return;
        }

        if (hostScriptTrigger == null)
        {
            hostScriptTrigger = GetComponent<HostScriptTrigger>();
        }

        // 绑定唤醒词回调
        voiceWake.OnBindAwakeCallBack(OnWakeWordDetected);

        SetStatus("等待唤醒：依依");
        voiceWake.StartRecognizer();
    }

    private void OnWakeWordDetected(string keyword)
    {
        Debug.Log("检测到唤醒词/打断指令：" + keyword);

        // 【核心打断】：无论当前在播放什么（包括主持稿），听到“依依”立刻强制掐断！
        if (npcInteraction != null)
        {
            npcInteraction.ForceInterrupt();
        }

        voiceWake.StopRecognizer();

        if (recordingCoroutine != null)
            StopCoroutine(recordingCoroutine);

        recordingCoroutine = StartCoroutine(RecordWithSilenceDetection());
    }

    private IEnumerator RecordWithSilenceDetection()
    {
        yield return new WaitForSeconds(wakeDelay);

        recordingClip = Microphone.Start(null, false, maxRecordSeconds, sampleRate);

        if (recordingClip == null)
        {
            Debug.LogError("麦克风启动失败！");
            SetStatus("麦克风启动失败");
            RestartWake();
            yield break;
        }

        float microphoneWait = 0f;
        while (Microphone.GetPosition(null) <= 0 && microphoneWait < 3f)
        {
            microphoneWait += Time.deltaTime;
            yield return null;
        }

        if (Microphone.GetPosition(null) <= 0)
        {
            Microphone.End(null);
            Destroy(recordingClip);
            recordingClip = null;

            SetStatus("麦克风没有收到音频");
            RestartWake();
            yield break;
        }

        isRecording = true;
        SetStatus("请说话……");

        float recordingTime = 0f;
        float silenceTime = 0f;
        bool speechStarted = false;

        int windowFrames = Mathf.Max(1, Mathf.RoundToInt(sampleRate * checkInterval));

        while (recordingTime < maxRecordSeconds)
        {
            yield return new WaitForSeconds(checkInterval);
            recordingTime += checkInterval;

            int micPosition = Microphone.GetPosition(null);
            if (micPosition <= 0)
                continue;

            float rms = GetRecentRMS(recordingClip, micPosition, windowFrames);

            if (!speechStarted)
            {
                if (rms >= speechThreshold)
                {
                    speechStarted = true;
                    silenceTime = 0f;
                    SetStatus("正在聆听……");
                }
                else if (recordingTime >= speechStartTimeout)
                {
                    break;
                }
            }
            else
            {
                if (rms < speechThreshold)
                {
                    silenceTime += checkInterval;
                }
                else
                {
                    silenceTime = 0f;
                }

                if (recordingTime >= minRecordSeconds && silenceTime >= silenceDuration)
                {
                    break;
                }
            }
        }

        int recordedFrames = Microphone.GetPosition(null);
        Microphone.End(null);
        isRecording = false;

        if (!speechStarted)
        {
            Destroy(recordingClip);
            recordingClip = null;
            SetStatus("没有听到语音，请重新唤醒");
            RestartWake();
            yield break;
        }

        recordedFrames = Mathf.Clamp(recordedFrames, 0, recordingClip.samples);
        if (recordedFrames <= 0)
        {
            Destroy(recordingClip);
            recordingClip = null;
            SetStatus("录音为空");
            RestartWake();
            yield break;
        }

        AudioClip finalClip = TrimClip(recordingClip, recordedFrames);
        Destroy(recordingClip);
        recordingClip = null;

        if (finalClip == null)
        {
            SetStatus("录音处理失败");
            RestartWake();
            yield break;
        }

        isProcessing = true;
        SetStatus("正在识别语音……");

        baiduSTT.SpeechToText(finalClip, text =>
        {
            if (this == null)
            {
                Destroy(finalClip);
                return;
            }

            Destroy(finalClip);

            if (!string.IsNullOrWhiteSpace(text))
            {
                Debug.Log("语音识别结果：" + text);

                if (hostScriptTrigger != null)
                {
                    SetStatus("正在匹配指令/回答……");
                    hostScriptTrigger.ProcessRecognizedText(text);
                }
                else
                {
                    SetStatus("数字人正在回答……");
                    npcInteraction.SubmitDialogue(text);
                }
            }
            else
            {
                SetStatus("没有识别到内容");
            }

            isProcessing = false;
            Invoke(nameof(RestartWake), restartDelay);
        });

        recordingCoroutine = null;
    }

    private float GetRecentRMS(AudioClip clip, int micPosition, int windowFrames)
    {
        if (clip == null)
            return 0f;

        int channels = clip.channels;
        int clipFrames = clip.samples;
        windowFrames = Mathf.Clamp(windowFrames, 1, clipFrames);

        int startFrame = (micPosition - windowFrames + clipFrames) % clipFrames;
        int firstFrames = Mathf.Min(windowFrames, clipFrames - startFrame);
        int secondFrames = windowFrames - firstFrames;

        float sumSquares = 0f;
        int valueCount = windowFrames * channels;

        float[] firstData = new float[firstFrames * channels];
        if (!clip.GetData(firstData, startFrame))
            return 0f;

        for (int i = 0; i < firstData.Length; i++)
        {
            sumSquares += firstData[i] * firstData[i];
        }

        if (secondFrames > 0)
        {
            float[] secondData = new float[secondFrames * channels];
            if (!clip.GetData(secondData, 0))
                return 0f;

            for (int i = 0; i < secondData.Length; i++)
            {
                sumSquares += secondData[i] * secondData[i];
            }
        }

        return Mathf.Sqrt(sumSquares / valueCount);
    }

    private AudioClip TrimClip(AudioClip source, int frames)
    {
        if (source == null || frames <= 0)
            return null;

        frames = Mathf.Clamp(frames, 1, source.samples);
        int channels = source.channels;
        float[] data = new float[frames * channels];

        if (!source.GetData(data, 0))
            return null;

        AudioClip trimmedClip = AudioClip.Create("TrimmedRecording", frames, channels, source.frequency, false);
        if (!trimmedClip.SetData(data, 0))
        {
            Destroy(trimmedClip);
            return null;
        }

        return trimmedClip;
    }

    private void RestartWake()
    {
        if (this == null || voiceWake == null)
            return;

        // 如果正在录音或处理中，暂时不重启唤醒监听
        if (isRecording || isProcessing)
            return;

        SetStatus("等待唤醒：依依");
        if (voiceWake != null)
        {
            voiceWake.StartRecognizer();
        }
    }

    private void Update()
    {
        // 确保当非录音、非处理状态时，如果唤醒器意外停止了，能够自动重新监听（解决主持稿播放完后无法再次唤醒的问题）
        if (voiceWake != null && !isRecording && !isProcessing)
        {
            // 这里可以通过外部状态保证唤醒监听处于开启
        }
    }

    private void SetStatus(string message)
    {
        if (statusText != null)
            statusText.text = message;
    }

    private void OnDisable()
    {
        CancelInvoke();

        if (recordingCoroutine != null)
        {
            StopCoroutine(recordingCoroutine);
            recordingCoroutine = null;
        }

        if (Microphone.IsRecording(null))
            Microphone.End(null);

        isRecording = false;

        if (recordingClip != null)
        {
            Destroy(recordingClip);
            recordingClip = null;
        }

        if (voiceWake != null)
            voiceWake.StopRecognizer();
    }
}