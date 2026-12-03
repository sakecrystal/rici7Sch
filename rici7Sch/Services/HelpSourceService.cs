using System.Text;
using System.Text.RegularExpressions;

namespace rici7Sch.Services
{
    /// <summary>
    /// 移植元の RoboHelp 資産 (HelpSource/) を実行時に読み込むサービス。
    /// RoboHHRE.lng (UI 文言)・.brs・.glo・eHelp.xml・画像・元の HTML トピックを扱う。
    /// </summary>
    public sealed partial class HelpSourceService
    {

        private readonly HelpCatalog _catalog;
        private readonly Dictionary<string, string> _htmlFiles;           // ID → 物理パス
        private readonly Encoding _sourceEncoding;
        private readonly Lazy<IReadOnlyList<HelpImage>> _images;

        public string Root { get; }
        public string HtmlRoot { get; }

        /// <summary>UI 文言: RoboHHRE.lng (英語) に RoboHHRE.ja.lng (日本語) を重ねたもの。[セクション][キー] = 文言</summary>
        public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Strings { get; }
        /// <summary>RoboHHRE.lng (元の英語の文言)。</summary>
        public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> OriginalStrings { get; }
        /// <summary>RoboHHRE.ja.lng (日本語訳)。</summary>
        public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> JapaneseStrings { get; }
        public IReadOnlyList<GlossaryTerm> Glossary { get; }
        public IReadOnlyList<BrowseSequence> BrowseSequences { get; }
        public string? FirstPage { get; }

        public HelpSourceService(IWebHostEnvironment env, HelpCatalog catalog)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            _sourceEncoding = Encoding.GetEncoding(1252);
            _catalog = catalog;
            _images = new(LoadImages);
            Root = Path.Combine(env.ContentRootPath, "HelpSource");
            HtmlRoot = Path.Combine(Root, "HTMLFILE");

            _htmlFiles = Directory.Exists(HtmlRoot)
                ? Directory.EnumerateFiles(HtmlRoot, "*.htm", SearchOption.AllDirectories)
                    .ToDictionary(
                        f => Path.ChangeExtension(Path.GetRelativePath(HtmlRoot, f), null).Replace('\\', '/'),
                        f => f, StringComparer.OrdinalIgnoreCase)
                : new(StringComparer.OrdinalIgnoreCase);

            var lngFiles = Directory.Exists(Root) ? Directory.GetFiles(Root, "*.lng") : [];
            OriginalStrings = HelpSourceParsers.LoadLng(lngFiles.FirstOrDefault(f => !f.EndsWith(".ja.lng", StringComparison.OrdinalIgnoreCase)));
            JapaneseStrings = HelpSourceParsers.LoadLng(lngFiles.FirstOrDefault(f => f.EndsWith(".ja.lng", StringComparison.OrdinalIgnoreCase)));
            Strings = HelpSourceParsers.Merge(OriginalStrings, JapaneseStrings);
            Glossary = HelpSourceParsers.LoadGlossary(FindFile("*.glo"));
            BrowseSequences = HelpSourceParsers.LoadBrowseSequences(FindFile("*.brs"));
            FirstPage = HelpSourceParsers.LoadFirstPage(Path.Combine(Root, "eHelp.xml"));
        }

        private string? FindFile(string pattern) =>
            Directory.Exists(Root) ? Directory.EnumerateFiles(Root, pattern).FirstOrDefault() : null;

        /// <summary>日本語の文言 (なければ英語) を返す。'&amp;' やアクセスキー表記 (&amp;G) は取り除く。</summary>
        public string T(string section, string key, string fallback) =>
            Strings.TryGetValue(section, out var s) && s.TryGetValue(key, out var v) && v.Length > 0
                ? AccessKeyRegex().Replace(v, "")
                : fallback;

        // ------------------------------------------------------------------ 元 HTML トピック

        public bool HasHtml(string id) => _htmlFiles.ContainsKey(id);

        /// <summary>パスで見つからないとき、ファイル名が一意に一致するトピック ID を返す (元データのリンク切れ対策)。</summary>
        public string? FindByFileName(string id)
        {
            var name = Path.GetFileName(id);
            var hits = _htmlFiles.Keys.Where(k => string.Equals(Path.GetFileName(k), name, StringComparison.OrdinalIgnoreCase)).ToList();
            return hits.Count == 1 ? hits[0] : null;
        }

        /// <summary>
        /// 元のトピック HTML を返す。CSS / ehlpdhtm.js / 画像の参照だけを wwwroot の配置に合わせて書き換える。
        /// トピック間の相対リンクと BSSCPopup / kadovTextPopup は元のまま動作させる。
        /// </summary>
        public string? ReadOriginalHtml(string id)
        {
            if (!_htmlFiles.TryGetValue(id, out var path)) return null;
            var html = File.ReadAllText(path, _sourceEncoding);
            html = AssetRefRegex().Replace(html, m =>
            {
                var p = m.Groups["path"].Value;
                var url = p.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
                    ? "/images/help/" + p["image/".Length..]
                    : p.EndsWith(".js", StringComparison.OrdinalIgnoreCase) ? "/js/" + p : "/css/" + p;
                return $"{m.Groups["attr"].Value}=\"{url}\"";
            });
            html = CharsetRegex().Replace(html, "charset=utf-8");
            return html;
        }

        // ------------------------------------------------------------------ 資産一覧 (Resources ページ)

        public IReadOnlyList<HelpSourceFile> ProjectFiles()
        {
            if (!Directory.Exists(Root)) return [];
            var htmlCount = _htmlFiles.Count;
            var imageCount = Directory.Exists(Path.Combine(Root, "image"))
                ? Directory.GetFiles(Path.Combine(Root, "image")).Length : 0;
            var list = new List<HelpSourceFile>
            {
                new("HTMLFILE/", "HTMLFILE", DirSize(HtmlRoot), "フォルダー",
                    $"元のヘルプトピック ({htmlCount} ファイル)", "トピック (変換して使用)、Classic ビューアー (元のまま)"),
                new("image/", "image", DirSize(Path.Combine(Root, "image")), "フォルダー",
                    $"トピックで使う画像 ({imageCount} ファイル)", "トピック、Classic ビューアー、資料ページのギャラリー"),
            };
            foreach (var f in Directory.EnumerateFiles(Root).OrderBy(f => f))
            {
                var name = Path.GetFileName(f);
                var (kind, role, used) = Path.GetExtension(f).ToLowerInvariant() switch
                {
                    ".hhc" => ("目次", "ブックとページの構成", "目次サイドバー、ヘッダー、ホーム、Classic"),
                    ".hhk" => ("索引", "キーワードと該当トピック", "索引ページ、Classic の索引タブ"),
                    ".brs" => ("ブラウズシーケンス", "前へ / 次へ の順序", BrowseSequences.Count > 0 ? "Classic の前へ/次へ" : "Classic の前へ/次へ (空のため目次順を使用)"),
                    ".glo" => ("用語集", "用語と定義", Glossary.Count > 0 ? "Classic の用語集タブ" : "Classic の用語集タブ (空)"),
                    ".lng" when name.EndsWith(".ja.lng", StringComparison.OrdinalIgnoreCase) => ("UI 文言 (日本語)", "RoboHHRE.lng の日本語訳", "Classic ビューアーの表示、資料ページ"),
                    ".lng" => ("UI 文言", "WebHelp 画面の文言 (元の英語)", "日本語訳がない文言、資料ページ"),
                    ".xml" => ("eHelp オプション", "WebSearch ボタンの設定", "ヘッダーと Classic の Web 検索ボタン"),
                    ".gif" => ("画像", "mshtmlExp*.css の P.T3 / P.T4 の行頭記号", "wwwroot/css/t3.gif"),
                    _ => ("ファイル", "", ""),
                };
                list.Add(new(name, name, new FileInfo(f).Length, kind, role, used));
            }
            return list;
        }

        /// <summary>画像と使用トピックの一覧。全 HTML を読むため、初回に作った結果を使い回す (元資産は実行中に変わらない)。</summary>
        public IReadOnlyList<HelpImage> Images() => _images.Value;

        private List<HelpImage> LoadImages()
        {
            var dir = Path.Combine(Root, "image");
            if (!Directory.Exists(dir)) return [];
            var usage = new Dictionary<string, List<TopicInfo>>(StringComparer.OrdinalIgnoreCase);
            foreach (var (id, path) in _htmlFiles)
            {
                var topic = _catalog.Find(id);
                if (topic is null) continue;
                var text = File.ReadAllText(path, _sourceEncoding);
                foreach (Match m in ImageRefRegex().Matches(text))
                {
                    var l = usage.TryGetValue(m.Groups[1].Value, out var x) ? x : usage[m.Groups[1].Value] = [];
                    if (!l.Contains(topic)) l.Add(topic);
                }
            }
            return Directory.EnumerateFiles(dir, "*.gif").OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                .Select(f =>
                {
                    var name = Path.GetFileName(f);
                    return new HelpImage(name, "/images/help/" + name, new FileInfo(f).Length,
                        usage.GetValueOrDefault(name) ?? []);
                }).ToList();
        }

        private static long DirSize(string dir) =>
            Directory.Exists(dir) ? Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length) : 0;

        // ------------------------------------------------------------------ 正規表現 (ビルド時に生成)

        /// <summary>元 HTML の CSS / ehlpdhtm.js / 画像への相対参照。</summary>
        [GeneratedRegex("(?<attr>href|src)=\"(?:\\.\\./)+(?<path>mshtmlExp[^\"]*\\.css|ehlpdhtm\\.js|image/[^\"]+)\"", RegexOptions.IgnoreCase)]
        private static partial Regex AssetRefRegex();

        /// <summary>.lng の '&amp;' とアクセスキー表記 (&amp;G)。</summary>
        [GeneratedRegex(@"\(&.\)|&")]
        private static partial Regex AccessKeyRegex();

        [GeneratedRegex("charset=windows-1252", RegexOptions.IgnoreCase)]
        private static partial Regex CharsetRegex();

        /// <summary>元 HTML が参照している画像 (image/xxx.gif)。</summary>
        [GeneratedRegex("image/([A-Za-z0-9_.-]+\\.gif)", RegexOptions.IgnoreCase)]
        private static partial Regex ImageRefRegex();
    }
}
