using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

public static class SpeechTextSanitizer
{
    private static readonly Regex FencedCodeRegex =
        new Regex("```[\\s\\S]*?```", RegexOptions.Compiled);

    private static readonly Regex MarkdownLinkRegex =
        new Regex(@"!?\[([^\]]+)\]\([^\)]+\)", RegexOptions.Compiled);

    private static readonly Regex UrlRegex =
        new Regex(@"https?://\S+|www\.\S+",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex HtmlTagRegex =
        new Regex(@"<[^>]+>", RegexOptions.Compiled);

    private static readonly Regex SquareBracketRegex =
        new Regex(@"\[[^\]]{0,80}\]", RegexOptions.Compiled);

    private static readonly Regex ParenthesisRegex =
        new Regex(@"[（(]([^（）()]{1,40})[）)]",
            RegexOptions.Compiled);

    private static readonly Regex MarkdownSymbolRegex =
        new Regex(@"[*_#>`]", RegexOptions.Compiled);

    private static readonly Regex AsciiKaomojiRegex =
        new Regex(@"\b(?:Q[AQWQ]|T[_-]?T|O?RZ|XD)\b",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex RepeatedWhitespaceRegex =
        new Regex(@"\s+", RegexOptions.Compiled);

    private static readonly Regex RepeatedPunctuationRegex =
        new Regex(@"([，。！？；：、])\1+", RegexOptions.Compiled);

    private static readonly KeyValuePair<string, string>[] Pronunciations =
    {
        new KeyValuePair<string, string>(@"C\+\+", "C 加加"),
        new KeyValuePair<string, string>(@"C#", "C Sharp"),
        new KeyValuePair<string, string>(@"Unity3D", "Unity 三 D"),
        new KeyValuePair<string, string>(@"\bAPI\b", "A P I"),
        new KeyValuePair<string, string>(@"\bJSON\b", "J S O N"),
        new KeyValuePair<string, string>(@"\bHTTP\b", "H T T P"),
        new KeyValuePair<string, string>(@"\bHTTPS\b", "H T T P S"),
        new KeyValuePair<string, string>(@"\bnull\b", "空值")
    };

    public static string Sanitize(string source)
    {
        if (string.IsNullOrWhiteSpace(source))
            return string.Empty;

        // 保存原始文本，作为最终保险
        string original = source.Trim();

        string text = original;

        // 1. 删除代码块
        text = FencedCodeRegex.Replace(
            text,
            "。这里省略代码内容。 ");

        // 2. Markdown 链接只保留文字
        text = MarkdownLinkRegex.Replace(
            text,
            "$1");

        // 3. URL 不朗读完整网址
        text = UrlRegex.Replace(
            text,
            "链接");

        // 4. 删除 HTML 标签
        text = HtmlTagRegex.Replace(
            text,
            string.Empty);

        // 5. 删除方括号内容
        text = SquareBracketRegex.Replace(
            text,
            string.Empty);

        // 6. 处理普通括号
        text = ParenthesisRegex.Replace(
            text,
            ReplaceParenthesis);

        // 7. 删除 Emoji
        text = RemoveEmoji(text);

        // 8. 删除 ASCII 颜文字
        text = AsciiKaomojiRegex.Replace(
            text,
            string.Empty);

        // 9. 删除 Markdown 符号
        text = MarkdownSymbolRegex.Replace(
            text,
            string.Empty);

        // 10. 删除不适合 TTS 的特殊符号
        text = text
            .Replace("……", "，")
            .Replace("...", "，")
            .Replace("～", string.Empty)
            .Replace("~", string.Empty)
            .Replace("·", string.Empty)
            .Replace("و", string.Empty)
            .Replace("ﾉ", string.Empty)
            .Replace("ノ", string.Empty)
            .Replace("ง", string.Empty)
            .Replace("۶", string.Empty)
            .Replace("٩", string.Empty)
            .Replace("ᕦ", string.Empty)
            .Replace("ᕤ", string.Empty);

        // 11. 英文/技术词转换成更适合 TTS 的读法
        foreach (KeyValuePair<string, string> pronunciation in Pronunciations)
        {
            text = Regex.Replace(
                text,
                pronunciation.Key,
                pronunciation.Value,
                RegexOptions.IgnoreCase);
        }

        // 12. 合并多余空格
        text = RepeatedWhitespaceRegex.Replace(
            text,
            " ");

        // 13. 合并重复标点
        text = RepeatedPunctuationRegex.Replace(
            text,
            "$1");

        text = text.Trim(
            ' ',
            '，',
            '、');

        // =====================================================
        // 最重要的保险机制
        // 如果清洗后为空，但原始文本并不为空，
        // 不要让 TTS 直接失效。
        // =====================================================

        if (string.IsNullOrWhiteSpace(text))
        {
            UnityEngine.Debug.LogWarning(
                $"TTS 文本清洗结果为空，使用原始文本作为备用：{original}");

            return original;
        }

        return text;
    }

    private static string ReplaceParenthesis(Match match)
    {
        string inner = match.Groups[1].Value.Trim();

        // 如果是颜文字，直接删除
        if (IsLikelyKaomoji(inner))
            return string.Empty;

        // 普通括号内容保留
        return string.IsNullOrEmpty(inner)
            ? string.Empty
            : "，" + inner + "，";
    }

    private static bool IsLikelyKaomoji(string value)
    {
        int lettersOrDigits = 0;
        int symbols = 0;

        foreach (char character in value)
        {
            if (char.IsLetterOrDigit(character))
            {
                lettersOrDigits++;
            }
            else if (!char.IsWhiteSpace(character))
            {
                symbols++;
            }
        }

        return symbols >= 2 &&
               symbols >= lettersOrDigits;
    }

    private static string RemoveEmoji(string value)
    {
        StringBuilder result = new StringBuilder(value.Length);

        for (int index = 0; index < value.Length; index++)
        {
            int codePoint = char.ConvertToUtf32(
                value,
                index);

            if (char.IsHighSurrogate(value[index]))
                index++;

            if (IsEmojiCodePoint(codePoint))
                continue;

            result.Append(
                char.ConvertFromUtf32(codePoint));
        }

        return result.ToString();
    }

    private static bool IsEmojiCodePoint(int codePoint)
    {
        return codePoint == 0x200D ||
               codePoint == 0xFE0F ||
               codePoint == 0x20E3 ||

               // Emoji
               codePoint >= 0x1F000 &&
               codePoint <= 0x1FAFF ||

               // 部分常见符号
               codePoint >= 0x2600 &&
               codePoint <= 0x27BF ||

               codePoint >= 0x2300 &&
               codePoint <= 0x23FF ||

               codePoint >= 0x2B00 &&
               codePoint <= 0x2BFF;
    }
}