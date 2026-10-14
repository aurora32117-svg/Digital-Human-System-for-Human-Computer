using System;
using System.Collections.Generic;
using UnityEngine;

public class HostScriptTrigger : MonoBehaviour
{
    [Serializable]
    public class HostScriptEntry
    {
        [Header("触发关键词，多个关键词用逗号分隔")]
        public string keywords = "核心功能,主要功能";

        [Header("命中后播放的主持稿")]
        [TextArea(3, 8)]
        public string script = "这里填写对应的主持稿内容。";
    }

    [Header("数字人对话组件")]
    [SerializeField] private NPCInteraction npcInteraction;

    [Header("主持稿关键词配置")]
    [SerializeField]
    private List<HostScriptEntry> hostScripts =
        new List<HostScriptEntry>();

    /// <summary>
    /// 处理识别到的文字（无论是语音识别还是文字输入），
    /// 命中关键词：直接播放主持稿（不调用Ollama）。
    /// 未命中关键词：返回 false，由调用方决定是否走普通对话。
    /// </summary>
    public bool TryTriggerHostScript(string inputtext)
    {
        if (string.IsNullOrWhiteSpace(inputtext))
            return false;

        if (npcInteraction == null)
        {
            Debug.LogError("HostScriptTrigger：未绑定 NPCInteraction。");
            return false;
        }

        foreach (HostScriptEntry entry in hostScripts)
        {
            if (entry == null ||
                string.IsNullOrWhiteSpace(entry.keywords) ||
                string.IsNullOrWhiteSpace(entry.script))
            {
                continue;
            }

            string[] keywords = entry.keywords.Split(
                new char[] { ',', '，', ';', '；' },
                StringSplitOptions.RemoveEmptyEntries
            );

            foreach (string item in keywords)
            {
                string keyword = item.Trim();

                if (keyword.Length == 0)
                    continue;

                if (inputtext.IndexOf(
                    keyword,
                    StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Debug.Log("命中主持稿关键词：" + keyword);

                    // 强制打断当前播放，直接播放主持稿
                    npcInteraction.SpeakHostScript(entry.script);
                    return true;
                }
            }
        }

        return false;
    }

    // 兼容原有的 ProcessRecognizedText
    public void ProcessRecognizedText(string recognizedText)
    {
        if (TryTriggerHostScript(recognizedText))
            return;

        // 没有命中关键词，作为普通对话提交
        npcInteraction.SubmitDialogueWithoutCheck(recognizedText);
    }
}