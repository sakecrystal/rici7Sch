namespace rici7Sch.Services
{
    // 変換済みヘルプデータ (Data/*.json) のモデル。tools/convert_help.py が出力する JSON と対応する。

    /// <summary>目次 (.hhc 由来) のノード。Topic が null のものは「本」(フォルダ)。</summary>
    public sealed class TocNode
    {
        public string Title { get; set; } = "";
        /// <summary>元の英語の名前。</summary>
        public string TitleEn { get; set; } = "";
        public string? Topic { get; set; }
        public string? Anchor { get; set; }
        public List<TocNode> Children { get; set; } = [];

        public string? Url => Topic is null ? null : HelpCatalog.TopicUrl(Topic, Anchor);
    }

    /// <summary>索引 (.hhk 由来) のキーワード。</summary>
    public sealed class KeywordEntry
    {
        public string Keyword { get; set; } = "";
        /// <summary>元の英語のキーワード (並び順と頭文字に使う)。</summary>
        public string KeywordEn { get; set; } = "";
        public List<KeywordTopic> Topics { get; set; } = [];
    }

    public sealed class KeywordTopic
    {
        public string Title { get; set; } = "";
        public string TitleEn { get; set; } = "";
        public string Topic { get; set; } = "";
        public string? Anchor { get; set; }
        public string Url => HelpCatalog.TopicUrl(Topic, Anchor);
    }

    public sealed class TopicInfo
    {
        public string Id { get; set; } = "";
        public string Title { get; set; } = "";
        /// <summary>元の英語のタイトル。</summary>
        public string TitleEn { get; set; } = "";
        /// <summary>検索用の本文 (日本語訳 + 英語の原文)。</summary>
        public string Text { get; set; } = "";
        /// <summary>本文から参照しているトピック (リンク・ポップアップ) の ID。</summary>
        public List<string> Links { get; set; } = [];
        /// <summary>元トピックが参照していたスタイルシート (mshtmlExpNonbrand / mshtmlExp2nd)。</summary>
        public string Stylesheet { get; set; } = "mshtmlExpNonbrand";
        public string Url => HelpCatalog.TopicUrl(Id, null);
    }

    public sealed class WebSearchOptions
    {
        public bool Enabled { get; set; }
        public bool Embedded { get; set; }
        public bool MainWindowOnly { get; set; }
        public string ButtonLabel { get; set; } = "WebSearch";
    }

    public sealed class HelpOptions
    {
        public WebSearchOptions WebSearch { get; set; } = new();
    }

    /// <summary>トピックの前後・パンくず (ブラウズシーケンス相当)。</summary>
    public sealed record TopicNavigation(
        TopicInfo Topic,
        IReadOnlyList<TocNode> Breadcrumb,
        TopicInfo? Previous,
        TopicInfo? Next);

    /// <summary>検索結果。Snippet は強調部分を分けたセグメント列 (HTML は含まない)。</summary>
    public sealed record SearchHit(TopicInfo Topic, double Score, IReadOnlyList<(string Text, bool Match)> Snippet);
}
