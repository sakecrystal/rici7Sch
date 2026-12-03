using System.Text.Json;

namespace rici7Sch.Services
{
    /// <summary>
    /// 変換済みヘルプデータ (Data/*.json) を読み込み、目次・索引・前後トピック・被リンクを提供する。
    /// データのモデルは HelpModels.cs、全文検索の処理は HelpSearch.cs にある。
    /// </summary>
    public sealed class HelpCatalog
    {
        private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

        private readonly Dictionary<string, TopicInfo> _topics;
        private readonly List<string> _sequence = [];                    // 目次順のトピック (重複除去)
        private readonly Dictionary<string, List<TocNode>> _paths = new(StringComparer.OrdinalIgnoreCase);       // トピック → 目次上の親の列
        private readonly Dictionary<string, List<TopicInfo>> _referencedBy = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, List<KeywordEntry>> _keywordsByTopic = new(StringComparer.OrdinalIgnoreCase);
        private readonly HelpSearch _search;

        public IReadOnlyList<TocNode> Toc { get; }
        public IReadOnlyList<KeywordEntry> Keywords { get; }
        public HelpOptions Options { get; }
        public IEnumerable<TopicInfo> Topics => _topics.Values;

        /// <summary>目次順のトピック ID (ブラウズシーケンス)。</summary>
        public IReadOnlyList<string> Sequence => _sequence;

        /// <summary>目次に載っていないトピック (ポップアップ用など)。</summary>
        public IEnumerable<TopicInfo> TopicsNotInToc =>
            _topics.Values.Where(t => !_paths.ContainsKey(t.Id)).OrderBy(t => t.Title);

        public HelpCatalog(IWebHostEnvironment env)
        {
            var dir = Path.Combine(env.ContentRootPath, "Data");
            Toc = Load<List<TocNode>>(dir, "toc.json");
            Keywords = Load<List<KeywordEntry>>(dir, "keywords.json");
            Options = Load<HelpOptions>(dir, "helpoptions.json");
            _topics = Load<List<TopicInfo>>(dir, "topics.json")
                .ToDictionary(t => t.Id, StringComparer.OrdinalIgnoreCase);

            IndexToc(Toc, []);
            IndexReferences();
            IndexKeywords();
            _search = new HelpSearch(_topics.Values);
        }

        /// <summary>JSON を読み込む。ファイルがなければ空の値。</summary>
        private static T Load<T>(string dir, string name) where T : new()
        {
            var path = Path.Combine(dir, name);
            return File.Exists(path)
                ? JsonSerializer.Deserialize<T>(File.ReadAllText(path), JsonOptions) ?? new T()
                : new T();
        }

        // ------------------------------------------------------------------ 索引づくり (起動時に 1 回)

        /// <summary>目次をたどり、目次順 (_sequence) とトピックごとの親の列 (_paths) を作る。</summary>
        private void IndexToc(IEnumerable<TocNode> nodes, List<TocNode> parents)
        {
            foreach (var n in nodes)
            {
                if (n.Topic is not null && !_paths.ContainsKey(n.Topic))
                {
                    _sequence.Add(n.Topic);
                    _paths[n.Topic] = [.. parents];
                }
                if (n.Children.Count > 0)
                    IndexToc(n.Children, [.. parents, n]);
            }
        }

        /// <summary>被リンク (このトピックを参照しているトピック)。タイトル順。</summary>
        private void IndexReferences()
        {
            foreach (var t in _topics.Values.OrderBy(t => t.Title))
                foreach (var target in t.Links.Distinct(StringComparer.OrdinalIgnoreCase))
                    AddTo(_referencedBy, target, t);
        }

        /// <summary>トピックごとの索引キーワード。</summary>
        private void IndexKeywords()
        {
            foreach (var k in Keywords)
                foreach (var target in k.Topics.Select(x => x.Topic).Distinct(StringComparer.OrdinalIgnoreCase))
                    AddTo(_keywordsByTopic, target, k);
        }

        private static void AddTo<T>(Dictionary<string, List<T>> map, string key, T value)
        {
            if (!map.TryGetValue(key, out var list)) map[key] = list = [];
            list.Add(value);
        }

        // ------------------------------------------------------------------ 参照

        public static string TopicUrl(string id, string? anchor) =>
            "/Topics/" + id + (string.IsNullOrEmpty(anchor) ? "" : "#" + anchor);

        public TopicInfo? Find(string id) => _topics.GetValueOrDefault(id);

        /// <summary>指定したトピックを本文から参照しているトピック。</summary>
        public IReadOnlyList<TopicInfo> ReferencesTo(string id) =>
            _referencedBy.TryGetValue(id, out var list) ? list : [];

        /// <summary>指定したトピックが載っている索引キーワード。</summary>
        public IReadOnlyList<KeywordEntry> KeywordsFor(string id) =>
            _keywordsByTopic.TryGetValue(id, out var list) ? list : [];

        public TopicNavigation? GetNavigation(string id)
        {
            if (!_topics.TryGetValue(id, out var topic)) return null;
            var index = _sequence.FindIndex(s => s.Equals(id, StringComparison.OrdinalIgnoreCase));
            TopicInfo? prev = index > 0 ? Find(_sequence[index - 1]) : null;
            TopicInfo? next = index >= 0 && index < _sequence.Count - 1 ? Find(_sequence[index + 1]) : null;
            return new TopicNavigation(topic, _paths.GetValueOrDefault(id) ?? [], prev, next);
        }

        // ------------------------------------------------------------------ 目次ツリーの補助

        /// <summary>目次ノードを深さ付きで平坦化する。</summary>
        public static IEnumerable<(TocNode Node, int Depth)> Flatten(IEnumerable<TocNode> nodes, int depth = 0)
        {
            foreach (var n in nodes)
            {
                yield return (n, depth);
                foreach (var c in Flatten(n.Children, depth + 1)) yield return c;
            }
        }

        /// <summary>目次ノードが現在のトピックを (子孫として) 含むか。</summary>
        public static bool Contains(TocNode node, string? topicId) =>
            topicId is not null &&
            (string.Equals(node.Topic, topicId, StringComparison.OrdinalIgnoreCase) ||
             node.Children.Any(c => Contains(c, topicId)));

        // ------------------------------------------------------------------ 検索 (起動時に作った HelpSearch に委譲)

        /// <summary>全文検索 (すべての語を含むトピック。タイトル一致を優先)。</summary>
        public IReadOnlyList<SearchHit> Search(string? query, int max = 100) =>
            _search.Search(query, max);

        public static IReadOnlyList<string> Tokenize(string? query) => HelpSearch.Tokenize(query);
    }
}
