using System.Text.RegularExpressions;

namespace rici7Sch.Services
{
    /// <summary>
    /// トピックの全文検索。すべての語を含むトピックを返し、タイトル一致を優先する。
    /// 日本語訳と英語の原文 (TopicInfo.Text / Title / TitleEn) のどちらでもヒットする。
    /// 比べる前に SearchText で正規化するので、全角/半角・ひらがな/カタカナ・大文字/小文字の違いは区別しない。
    /// </summary>
    public sealed partial class HelpSearch
    {
        /// <summary>タイトルに 1 回含まれるごとの得点。</summary>
        private const int TitleWeight = 10;
        /// <summary>本文で数える出現回数の上限 (長いページばかりが上位にならないように)。</summary>
        private const int MaxTextHits = 20;
        /// <summary>検索語全体がタイトルに含まれるときの加点。</summary>
        private const int WholeQueryInTitleBonus = 25;

        private sealed record Entry(TopicInfo Topic, string Title, string TitleEn, NormalizedText Text);

        private readonly List<Entry> _entries;

        /// <summary>トピックの正規化を先に済ませておく (起動時に 1 回)。</summary>
        public HelpSearch(IEnumerable<TopicInfo> topics)
        {
            _entries = topics.Select(t => new Entry(t, SearchText.Fold(t.Title), SearchText.Fold(t.TitleEn), SearchText.Normalize(t.Text)))
                             .ToList();
        }

        /// <summary>索引を作らずに 1 回だけ検索する。</summary>
        public static IReadOnlyList<SearchHit> Search(IEnumerable<TopicInfo> topics, string? query, int max = 100) =>
            new HelpSearch(topics).Search(query, max);

        public IReadOnlyList<SearchHit> Search(string? query, int max = 100)
        {
            var terms = FoldTerms(Tokenize(query));
            if (terms.Count == 0) return [];
            var whole = SearchText.Fold(query!.Trim());

            var hits = new List<SearchHit>();
            foreach (var e in _entries)
            {
                var score = Score(e, terms, whole);
                if (score is null) continue;
                hits.Add(new SearchHit(e.Topic, score.Value, Snippet(e.Topic.Text, e.Text, terms)));
            }
            return hits.OrderByDescending(h => h.Score).ThenBy(h => h.Topic.Title).Take(max).ToList();
        }

        /// <summary>すべての語を含めば得点、1 つでも含まなければ null。</summary>
        private static double? Score(Entry e, IReadOnlyList<string> terms, string wholeQuery)
        {
            double score = 0;
            foreach (var term in terms)
            {
                var inTitle = CountFolded(e.Title, term) + CountFolded(e.TitleEn, term);
                var inText = CountFolded(e.Text.Text, term);
                if (inTitle + inText == 0) return null;
                score += inTitle * TitleWeight + Math.Min(inText, MaxTextHits);
            }
            if (e.Title.Contains(wholeQuery, StringComparison.Ordinal) ||
                e.TitleEn.Contains(wholeQuery, StringComparison.Ordinal))
                score += WholeQueryInTitleBonus;
            return score;
        }

        /// <summary>空白で語に分ける。"..." で囲んだ部分は 1 つのフレーズとして扱う。大文字小文字違いの重複は除く。</summary>
        public static IReadOnlyList<string> Tokenize(string? query) =>
            string.IsNullOrWhiteSpace(query)
                ? []
                : TokenRegex().Matches(query)
                    .Select(m => (m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value).Trim())
                    .Where(s => s.Length > 0)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

        /// <summary>検索語を正規化し、正規化後に同じになったものをまとめる。</summary>
        private static List<string> FoldTerms(IEnumerable<string> terms) =>
            terms.Select(SearchText.Fold).Where(t => t.Length > 0).Distinct(StringComparer.Ordinal).ToList();

        /// <summary>表記ゆれを区別せずに、重ならない出現回数を数える。</summary>
        public static int Count(string text, string term)
        {
            var folded = SearchText.Fold(term);
            return folded.Length == 0 ? 0 : CountFolded(SearchText.Fold(text), folded);
        }

        private static int CountFolded(string text, string term)
        {
            int n = 0, i = 0;
            while ((i = text.IndexOf(term, i, StringComparison.Ordinal)) >= 0) { n++; i += term.Length; }
            return n;
        }

        /// <summary>最初に見つかった語の前後を切り出し、一致部分 (Match = true) とそれ以外に分ける。文字は元のまま返す。</summary>
        public static IReadOnlyList<(string Text, bool Match)> Snippet(string text, IReadOnlyList<string> terms, int radius = 90) =>
            Snippet(text, SearchText.Normalize(text), FoldTerms(terms), radius);

        private static List<(string, bool)> Snippet(string text, NormalizedText norm, List<string> terms, int radius = 90)
        {
            // 一致範囲を正規化後の文字列で探し、元の文字列の範囲に戻す
            var ranges = new List<(int Start, int End)>();
            if (terms.Count > 0 && norm.Text.Length > 0)
            {
                var pattern = string.Join("|", terms.OrderByDescending(t => t.Length).Select(Regex.Escape));
                foreach (Match m in Regex.Matches(norm.Text, pattern, RegexOptions.CultureInvariant))
                    ranges.Add(norm.ToOriginal(m.Index, m.Length));
            }

            var first = ranges.Count > 0 ? ranges[0].Start : 0;
            var start = Math.Max(0, first - radius);
            var end = Math.Min(text.Length, first + radius * 2);

            var parts = new List<(string Text, bool Match)>();
            void Add(string s, bool match)
            {
                if (s.Length == 0) return;
                if (!match && parts.Count > 0 && !parts[^1].Match) parts[^1] = (parts[^1].Text + s, false);
                else parts.Add((s, match));
            }

            if (start > 0) Add("…", false);
            var pos = start;
            foreach (var (s, e) in ranges)
            {
                var from = Math.Max(s, pos);
                var to = Math.Min(e, end);
                if (from >= to) continue;
                Add(text[pos..from], false);
                Add(text[from..to], true);
                pos = to;
            }
            if (pos < end) Add(text[pos..end], false);
            if (end < text.Length) Add("…", false);
            return parts;
        }

        /// <summary>"..." で囲んだフレーズ、または空白以外の連続。</summary>
        [GeneratedRegex("\"([^\"]+)\"|(\\S+)")]
        private static partial Regex TokenRegex();
    }
}
