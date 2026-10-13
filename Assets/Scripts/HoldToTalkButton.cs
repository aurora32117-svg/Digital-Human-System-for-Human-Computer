using System.Collections;
using UnityEngine;
using TMPro;

public class HoldToTalkButton : MonoBehaviour
{
    [Header("组件引用")]
    public WOV voiceWake;
    public BaiduSpeechToText baiduSTT;
    public NPCInteraction npcInteraction;

    [Header("主持稿关键词触发器（新增）")]
    public HostScriptTrigger hostScriptTrigger; // 绑定挂载了 HostScriptTrigger 的组件

    public TMP_Text statusText;

    [Header("录音设置")]
    public int sampleRate = 16000;
    public int maxRecordSeconds = 15;
    public float wakeDelay = 0.5f;
    public float restartDelay = 1.5f;

    [Header("静音检测设置")]
    [Tooltip("声音音量超过这个值，认为开始说话")]
    [Range(0.001f, 0.1f)]
    public float speechThreshold = 0.015f;

    [Tooltip("连续静音多久后结束录音")]
    [Range(0.3f, 3f)]
    public float silenceDuration = 1.2f;

    [Tooltip("唤醒后等待用户开口的最长时间")]
    public float speechStartTimeout = 5f;

    [Tooltip("每次检测的音频窗口长度")]
    public float checkInterval = 0.1f;

    [Tooltip("至少录制多长时间才允许结束")]
    public float minRecordSeconds = 0.5f;

    private bool isRecording = false;
    private bool isProcessing = false;

    private AudioClip recordingClip;
    private Coroutine recordingCoroutine;

    private void Start()
    {
        if (voiceWake == null ||
            baiduSTT == null ||
            npcInteraction == null)
        {
            Debug.LogError("语音系统组件没有绑定完整！");
            SetStatus("语音组件未绑定");
            return;
        }

        // 如果没有在面板手动拖入，尝试自动在同物体查找
        if (hostScriptTrigger == null)
        {
            hostScriptTrigger = GetComponent<HostScriptTrigger>();
        }

        // 注册唤醒词回调
        voiceWake.OnBindAwakeCallBack(OnWakeWordDetected);

        SetStatus("等待唤醒：依依");
        voiceWake.StartRecognizer();
    }

    private void OnWakeWordDetected(string keyword)
    {
        // 如果数字人正在说话或播报中，直接忽略唤醒词触发
        if (npcInteraction != null && npcInteraction.IsSpeaking)
        {
            Debug.Log("数字人正在播报，忽略唤醒词。");
            return;
        }

        // 避免录音或识别过程中重复触发
        if (isRecording || isProcessing)
            return;

        Debug.Log("检测到唤醒词：" + keyword);

        voiceWake.StopRecognizer();

        if (recordingCoroutine != null)
            StopCoroutine(recordingCoroutine);

        recordingCoroutine = StartCoroutine(RecordWithSilenceDetection());
    }

    private IEnumerator RecordWithSilenceDetection()
    {
        yield return new WaitForSeconds(wakeDelay);

        recordingClip = Microphone.Start(
            null,
            false,
            maxRecordSeconds,
            sampleRate
        );

        if (recordingClip == null)
        {
            Debug.LogError("麦克风启动失败！");
            SetStatus("麦克风启动失败");
            RestartWake();
            yield break;
        }

        // 等待麦克风开始产生数据
        float microphoneWait = 0f;

        while (Microphone.GetPosition(null) <= 0 &&
               microphoneWait < 3f)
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
        Debug.Log("开始录音，正在检测静音");

        float recordingTime = 0f;
        float silenceTime = 0f;
        bool speechStarted = false;

        int windowFrames = Mathf.Max(
            1,
            Mathf.RoundToInt(sampleRate * checkInterval)
        );

        while (recordingTime < maxRecordSeconds)
        {
            yield return new WaitForSeconds(checkInterval);

            recordingTime += checkInterval;

            int micPosition = Microphone.GetPosition(null);

            if (micPosition <= 0)
                continue;

            float rms = GetRecentRMS(
                recordingClip,
                micPosition,
                windowFrames
            );

            // 先判断用户是否真正开口
            if (!speechStarted)
            {
                if (rms >= speechThreshold)
                {
                    speechStarted = true;
                    silenceTime = 0f;

                    SetStatus("正在聆听……");
                    Debug.Log("检测到用户开始说话");
                }
                else if (recordingTime >= speechStartTimeout)
                {
                    Debug.Log("等待开口超时");
                    break;
                }
            }
            else
            {
                // 已经说过话后，才开始累计静音时长
                if (rms < speechThreshold)
                {
                    silenceTime += checkInterval;
                }
                else
                {
                    silenceTime = 0f;
                }

                if (recordingTime >= minRecordSeconds &&
                    silenceTime >= silenceDuration)
                {
                    Debug.Log("检测到持续静音，结束录音");
                    break;
                }
            }
        }

        // 先获取实际录音位置，再停止麦克风
        int recordedFrames = Microphone.GetPosition(null);
        Microphone.End(null);

        isRecording = false;

        // 没有检测到用户说话
        if (!speechStarted)
        {
            Debug.Log("没有检测到有效语音");
            Destroy(recordingClip);
            recordingClip = null;

            SetStatus("没有听到语音，请重新唤醒");
            RestartWake();
            yield break;
        }

        // 录音长度保护
        recordedFrames = Mathf.Clamp(
            recordedFrames,
            0,
            recordingClip.samples
        );

        if (recordedFrames <= 0)
        {
            Destroy(recordingClip);
            recordingClip = null;

            SetStatus("录音为空");
            RestartWake();
            yield break;
        }

        // 裁剪掉录音片段末尾未使用的部分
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

        Debug.Log("录音结束，开始调用百度语音识别");

        // 调用百度语音识别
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

                // 如果绑定了 HostScriptTrigger，则优先通过它分流（匹配关键词或走普通大模型）
                if (hostScriptTrigger != null)
                {
                    SetStatus("正在匹配指令/回答……");
                    hostScriptTrigger.ProcessRecognizedText(text);
                }
                else
                {
                    // 降级兼容：如果没有配关键词触发器，直接走普通对话
                    SetStatus("数字人正在回答……");
                    npcInteraction.SubmitDialogue(text);
                }
            }
            else
            {
                Debug.LogWarning("语音识别没有返回有效文字");
                SetStatus("没有识别到内容");
            }

            isProcessing = false;
            Invoke(nameof(RestartWake), restartDelay);
        });

        recordingCoroutine = null;
    }

    // 获取麦克风最近一小段音频的 RMS 音量
    private float GetRecentRMS(
        AudioClip clip,
        int micPosition,
        int windowFrames)
    {
        if (clip == null)
            return 0f;

        int channels = clip.channels;
        int clipFrames = clip.samples;

        windowFrames = Mathf.Clamp(
            windowFrames,
            1,
            clipFrames
        );

        int startFrame =
            (micPosition - windowFrames + clipFrames) % clipFrames;

        int firstFrames = Mathf.Min(
            windowFrames,
            clipFrames - startFrame
        );

        int secondFrames = windowFrames - firstFrames;

        float sumSquares = 0f;
        int valueCount = windowFrames * channels;

        // 读取环形录音缓冲区第一段
        float[] firstData = new float[firstFrames * channels];

        if (!clip.GetData(firstData, startFrame))
            return 0f;

        for (int i = 0; i < firstData.Length; i++)
        {
            sumSquares += firstData[i] * firstData[i];
        }

        // 如果跨过缓冲区末尾，再读取第二段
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

    // 将录音裁剪成实际录制的长度
    private AudioClip TrimClip(AudioClip source, int frames)
    {
        if (source == null || frames <= 0)
            return null;

        frames = Mathf.Clamp(frames, 1, source.samples);

        int channels = source.channels;
        float[] data = new float[frames * channels];

        if (!source.GetData(data, 0))
        {
            Debug.LogError("读取录音数据失败");
            return null;
        }

        AudioClip trimmedClip = AudioClip.Create(
            "TrimmedRecording",
            frames,
            channels,
            source.frequency,
            false
        );

        if (!trimmedClip.SetData(data, 0))
        {
            Destroy(trimmedClip);
            Debug.LogError("写入裁剪后的录音失败");
            return null;
        }

        return trimmedClip;
    }

    private void RestartWake()
    {
        if (this == null || voiceWake == null)
            return;

        // 如果依依正在说话、或者正在录音/处理中，绝对不提前重置状态
        if ((npcInteraction != null && npcInteraction.IsSpeaking) || isRecording || isProcessing)
            return;

        SetStatus("等待唤醒：依依");
        if (voiceWake != null)
        {
            voiceWake.StartRecognizer();
        }

        Debug.Log("重新开启唤醒词监听，已恢复清晰提示");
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