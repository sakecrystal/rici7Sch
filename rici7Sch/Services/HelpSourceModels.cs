namespace rici7Sch.Services
{
    // 移植元の RoboHelp 資産 (HelpSource/) から読み込むデータのモデル。

    /// <summary>HelpSource 内のファイル情報。</summary>
    public sealed record HelpSourceFile(string Name, string RelativePath, long Size, string Kind, string Role, string UsedBy);

    /// <summary>画像と、それを使っているトピック。</summary>
    public sealed record HelpImage(string Name, string Url, long Size, IReadOnlyList<TopicInfo> UsedBy);

    /// <summary>用語集 (.glo) の用語。</summary>
    public sealed record GlossaryTerm(string Term, string Definition);

    /// <summary>ブラウズシーケンス (.brs)。</summary>
    public sealed record BrowseSequence(string Name, IReadOnlyList<string> Topics);
}
