using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

public class HoldToTalkButton : MonoBehaviour,
    IPointerDownHandler,
    IPointerUpHandler,
    IPointerExitHandler
{
    [Header("业务引用")]
    [SerializeField] private BaiduSpeechToText baiduSTT;
    [SerializeField] private NPCInteraction npcInteraction;
    [SerializeField] private TMP_Text statusText;

    [Header("录音配置")]
    [SerializeField, Range(2, 59)]
    private int maxRecordSeconds = 15;

    [SerializeField]
    private float minRecordSeconds = 0.3f;

    private const int SampleRate = 16000;

    private AudioClip recordingClip;
    private AudioClip recognizingClip;

    private bool isRecording;
    private bool isRecognizing;

    private Coroutine limitCoroutine;
    private Coroutine timeoutCoroutine;
    private int requestId;

    // 按下按钮：开始录音
    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button !=
            PointerEventData.InputButton.Left)
            return;

        StartRecording();
    }

    // 松开按钮：结束录音并提交识别
    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.button !=
            PointerEventData.InputButton.Left)
            return;

        FinishRecording(true);
    }

    // 手指或鼠标移出按钮：取消录音
    public void OnPointerExit(PointerEventData eventData)
    {
        if (isRecording)
            FinishRecording(false);
    }

    private void StartRecording()
    {
        if (isRecording || isRecognizing)
            return;

        if (baiduSTT == null || npcInteraction == null)
        {
            SetStatus("语音模块引用未配置");
            return;
        }

        if (Microphone.devices.Length == 0)
        {
            SetStatus("没有检测到麦克风");
            return;
        }

        try
        {
            recordingClip = Microphone.Start(
                null,
                false,
                maxRecordSeconds,
                SampleRate
            );
        }
        catch (Exception ex)
        {
            Debug.LogError(ex);
            SetStatus("麦克风启动失败");
            return;
        }

        if (recordingClip == null)
        {
            SetStatus("无法开始录音");
            return;
        }

        isRecording = true;

        SetStatus("正在聆听...松开后发送");

        // 在麦克风自动停止前结束录音
        limitCoroutine = StartCoroutine(RecordLimit());
    }

    private IEnumerator RecordLimit()
    {
        yield return new WaitForSecondsRealtime(
            maxRecordSeconds - 0.2f
        );

        if (isRecording)
            FinishRecording(true);
    }

    private void FinishRecording(bool shouldSend)
    {
        if (!isRecording)
            return;

        isRecording = false;

        if (limitCoroutine != null)
        {
            StopCoroutine(limitCoroutine);
            limitCoroutine = null;
        }

        int recordedFrames = Microphone.GetPosition(null);

        Microphone.End(null);

        AudioClip source = recordingClip;
        recordingClip = null;

        if (source == null)
            return;

        if (!shouldSend)
        {
            Destroy(source);
            SetStatus("已取消录音");
            return;
        }

        recordedFrames = Mathf.Clamp(
            recordedFrames, 0, source.samples
        );

        float duration =
            recordedFrames / (float)source.frequency;

        if (duration < minRecordSeconds)
        {
            Destroy(source);
            SetStatus("录音时间太短");
            return;
        }

        // 提取实际录音长度
        int channels = source.channels;

        float[] samples =
            new float[recordedFrames * channels];

        if (!source.GetData(samples, 0))
        {
            Destroy(source);
            SetStatus("无法读取录音数据");
            return;
        }

        AudioClip trimmedClip = AudioClip.Create(
            "PlayerSpeech",
            recordedFrames,
            channels,
            source.frequency,
            false
        );

        trimmedClip.SetData(samples, 0);

        Destroy(source);

        BeginRecognition(trimmedClip);
    }

    private void BeginRecognition(AudioClip clip)
    {
        isRecognizing = true;
        recognizingClip = clip;

        int id = ++requestId;

        SetStatus("正在识别语音...");

        timeoutCoroutine =
            StartCoroutine(RecognitionTimeout(id));

        baiduSTT.SpeechToText(clip, text =>
        {
            // 忽略过期或已取消的结果
            if (id != requestId)
                return;

            isRecognizing = false;

            if (timeoutCoroutine != null)
            {
                StopCoroutine(timeoutCoroutine);
                timeoutCoroutine = null;
            }

            if (recognizingClip != null)
            {
                Destroy(recognizingClip);
                recognizingClip = null;
            }

            if (string.IsNullOrWhiteSpace(text))
            {
                SetStatus("没有识别到有效语音");
                return;
            }

            SetStatus("识别结果：" + text);

            Debug.Log("玩家语音：" + text);

            // 进入已有的 DeepSeek 对话流程
            npcInteraction.SubmitDialogue(text);
        });
    }

    private IEnumerator RecognitionTimeout(int id)
    {
        // 防止百度请求失败后一直锁住按钮
        yield return new WaitForSecondsRealtime(60f);

        if (id != requestId || !isRecognizing)
            yield break;

        requestId++;
        isRecognizing = false;
        timeoutCoroutine = null;

        if (recognizingClip != null)
        {
            Destroy(recognizingClip);
            recognizingClip = null;
        }

        SetStatus("语音识别超时，请重试");
    }

    private void SetStatus(string message)
    {
        if (statusText != null)
            statusText.text = message;
    }

    private void OnDisable()
    {
        // 被关闭时停止尚未完成的录音
        if (isRecording)
            FinishRecording(false);
    }
}