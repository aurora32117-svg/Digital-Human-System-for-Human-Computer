
using System.Text;
using UnityEngine;

#if UNITY_STANDALONE_WIN
using UnityEngine.Windows.Speech;
#endif

/// <summary>
/// Unity 内置 Windows 语音唤醒
/// </summary>
public class UnityWakeOnVoice : WOV
{
    [Header("唤醒关键词")]
    [SerializeField]
    private string[] m_Keywords = { "依依" };

#if UNITY_STANDALONE_WIN
    private KeywordRecognizer m_Recognizer;

    private void Awake()
    {
        if (m_Keywords == null || m_Keywords.Length == 0)
        {
            Debug.LogError("没有配置唤醒关键词！");
            return;
        }

        m_Recognizer = new KeywordRecognizer(m_Keywords);
        m_Recognizer.OnPhraseRecognized += OnPhraseRecognized;

        Debug.Log("Windows 语音唤醒识别器初始化成功");
    }

    public override void StartRecognizer()
    {
        if (m_Recognizer == null)
        {
            Debug.LogError("语音识别器尚未初始化");
            return;
        }

        if (!m_Recognizer.IsRunning)
        {
            m_Recognizer.Start();
            Debug.Log("开始监听唤醒词：" + string.Join("、", m_Keywords));
        }
    }

    public override void StopRecognizer()
    {
        if (m_Recognizer != null && m_Recognizer.IsRunning)
        {
            m_Recognizer.Stop();
            Debug.Log("已停止监听唤醒词");
        }
    }

    private void OnPhraseRecognized(PhraseRecognizedEventArgs args)
    {
        Debug.Log("检测到唤醒词：" + args.text);
        OnAwakeOnVoice(args.text);
    }

    private void OnDestroy()
    {
        if (m_Recognizer != null)
        {
            m_Recognizer.OnPhraseRecognized -= OnPhraseRecognized;

            if (m_Recognizer.IsRunning)
                m_Recognizer.Stop();

            m_Recognizer.Dispose();
            m_Recognizer = null;
        }
    }
#else
    public override void StartRecognizer()
    {
        Debug.LogWarning("UnityWakeOnVoice 仅支持 Windows Standalone 平台。");
    }

    public override void StopRecognizer()
    {
    }
#endif
}