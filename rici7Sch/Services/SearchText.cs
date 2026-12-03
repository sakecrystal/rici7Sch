using System.Text;

namespace rici7Sch.Services
{
    /// <summary>正規化した文字列と、各文字が元の文字列のどこから来たか (Map[i] = 元の位置)。</summary>
    public sealed record NormalizedText(string Text, int[] Map, int OriginalLength)
    {
        /// <summary>正規化後の範囲 [start, start + length) に対応する元の範囲。</summary>
        public (int Start, int End) ToOriginal(int start, int length)
        {
            var from = Map[start];
            var last = Map[start + length - 1];
            // 終わりは「最後の文字の元の位置」より後ろにある、次の元の文字の位置
            var end = OriginalLength;
            for (var j = start + length; j < Map.Length; j++)
                if (Map[j] > last) { end = Map[j]; break; }
            return (from, end);
        }
    }

    /// <summary>
    /// 検索用の文字の正規化。表記ゆれを吸収して比べられるようにする。
    /// <list type="bullet">
    /// <item>全角英数字・半角カタカナなど (NFKC): "ＰＤＦ" → "pdf"、"ｶﾞ" → "が"</item>
    /// <item>大文字・小文字: "Duplex" → "duplex"</item>
    /// <item>カタカナ → ひらがな: "トナー" → "となー"</item>
    /// </list>
    /// </summary>
    public static class SearchText
    {
        private const char CombiningVoiced = '゙';      // 結合用濁点
        private const char CombiningSemiVoiced = '゚';  // 結合用半濁点

        public static string Fold(string text) => Normalize(text).Text;

        public static NormalizedText Normalize(string text)
        {
            var sb = new StringBuilder(text.Length);
            var map = new List<int>(text.Length);
            for (var i = 0; i < text.Length;)
            {
                var len = char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]) ? 2 : 1;
                foreach (var raw in text.Substring(i, len).Normalize(NormalizationForm.FormKC))
                {
                    // 半角カタカナの濁点・半濁点は前の文字と合成する ("ｶﾞ" → "が")
                    if ((raw == CombiningVoiced || raw == CombiningSemiVoiced) && sb.Length > 0)
                    {
                        var composed = string.Concat(sb[^1], raw).Normalize(NormalizationForm.FormC);
                        if (composed.Length == 1) { sb[^1] = composed[0]; continue; }
                    }
                    sb.Append(FoldChar(raw));
                    map.Add(i);
                }
                i += len;
            }
            return new NormalizedText(sb.ToString(), [.. map], text.Length);
        }

        private static char FoldChar(char c)
        {
            c = char.ToLowerInvariant(c);
            // カタカナ (ァ..ヶ、ヽヾ) → ひらがな
            if (c is >= 'ァ' and <= 'ヶ' or 'ヽ' or 'ヾ') return (char)(c - 0x60);
            return c;
        }
    }
}
