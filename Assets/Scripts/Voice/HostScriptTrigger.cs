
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
    /// 处理百度语音识别得到的文字。
    /// 命中关键词：播放主持稿。
    /// 未命中关键词：进入原有对话流程。
    /// </summary>
    public void ProcessRecognizedText(string recognizedText)
    {
        if (string.IsNullOrWhiteSpace(recognizedText))
            return;

        if (npcInteraction == null)
        {
            Debug.LogError("HostScriptTrigger：未绑定 NPCInteraction。");
            return;
        }

        // 主持稿正在播放时，不处理新的语音，避免打断和重叠。
        if (npcInteraction.IsHostScriptBusy)
        {
            Debug.Log("主持稿正在播放，忽略本次识别结果。");
            return;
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

                if (recognizedText.IndexOf(
                    keyword,
                    StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Debug.Log("命中主持稿关键词：" + keyword);

                    npcInteraction.SpeakHostScript(entry.script);
                    return;
                }
            }
        }

        // 没有命中关键词，保持原有 Ollama 对话流程。
        npcInteraction.SubmitDialogue(recognizedText);
    }
}