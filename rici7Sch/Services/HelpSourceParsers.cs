using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace rici7Sch.Services
{
    /// <summary>
    /// RoboHelp のプロジェクトファイル (.lng / .glo / .brs / eHelp.xml) を読む関数群。
    /// どれもファイルがない・空・壊れている場合は空の値を返し、例外を投げない。
    /// </summary>
    public static partial class HelpSourceParsers
    {
        /// <summary>.lng を 2 つ重ねる (overlay の値が優先)。セクション名・キーは大文字小文字を区別しない。</summary>
        public static Dictionary<string, IReadOnlyDictionary<string, string>> Merge(
            IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> baseStrings,
            IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> overlay)
        {
            var result = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var section in baseStrings.Keys.Union(overlay.Keys, StringComparer.OrdinalIgnoreCase))
            {
                var merged = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                if (baseStrings.TryGetValue(section, out var b)) foreach (var (k, v) in b) merged[k] = v;
                if (overlay.TryGetValue(section, out var o)) foreach (var (k, v) in o) merged[k] = v;
                result[section] = merged;
            }
            return result;
        }

        /// <summary>.lng (INI 形式: [セクション] と キー=値、; で始まる行はコメント) を読む。</summary>
        public static Dictionary<string, IReadOnlyDictionary<string, string>> LoadLng(string? path)
        {
            var result = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            if (path is null) return result;
            Dictionary<string, string>? current = null;
            foreach (var raw in File.ReadLines(path))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith(';')) continue;
                if (line.StartsWith('[') && line.EndsWith(']'))
                {
                    current = new(StringComparer.OrdinalIgnoreCase);
                    result[line[1..^1]] = current;
                    continue;
                }
                var eq = line.IndexOf('=');
                if (eq <= 0 || current is null) continue;
                current[line[..eq].Trim()] = line[(eq + 1)..].Trim();
            }
            return result;
        }

        /// <summary>.glo: 「用語 [TAB] 定義」の行形式、または XML (&lt;term name=..&gt;定義&lt;/term&gt;) を読む。</summary>
        public static List<GlossaryTerm> LoadGlossary(string? path)
        {
            if (path is null) return [];
            var text = File.ReadAllText(path).Trim();
            if (text.Length == 0) return [];
            if (text.StartsWith('<'))
            {
                try
                {
                    return XDocument.Parse(text).Descendants()
                        .Where(e => e.Attribute("name") is not null || e.Element("term") is not null)
                        .Select(e => new GlossaryTerm(
                            (string?)e.Attribute("name") ?? (string?)e.Element("term") ?? "",
                            (string?)e.Element("definition") ?? e.Value))
                        .Where(t => t.Term.Length > 0).OrderBy(t => t.Term).ToList();
                }
                catch (System.Xml.XmlException) { return []; }
            }
            return text.Split('\n')
                .Select(l => l.Split('\t', 2))
                .Where(p => p.Length == 2)
                .Select(p => new GlossaryTerm(p[0].Trim(), p[1].Trim()))
                .OrderBy(t => t.Term).ToList();
        }

        /// <summary>.brs: XML 形式 (&lt;browsesequence name=..&gt;&lt;item url=..&gt;) を読む。空の場合は 0 件。</summary>
        public static List<BrowseSequence> LoadBrowseSequences(string? path)
        {
            if (path is null) return [];
            var text = File.ReadAllText(path).Trim();
            if (text.Length == 0 || !text.StartsWith('<')) return [];
            try
            {
                return XDocument.Parse(text).Descendants()
                    .Where(e => e.Name.LocalName.Equals("browsesequence", StringComparison.OrdinalIgnoreCase))
                    .Select(e => new BrowseSequence(
                        (string?)e.Attribute("name") ?? "Sequence",
                        e.Descendants().Select(i => (string?)i.Attribute("url") ?? (string?)i.Attribute("src"))
                            .Where(u => u is not null)
                            .Select(u => Path.ChangeExtension(u!.Replace('\\', '/'), null)
                                .Replace("HTMLFILE/", "", StringComparison.OrdinalIgnoreCase))
                            .ToList()))
                    .ToList();
            }
            catch (System.Xml.XmlException) { return []; }
        }

        /// <summary>eHelp.xml の FIRST-PAGE (NOT-SET のときは null)。</summary>
        public static string? LoadFirstPage(string path)
        {
            if (!File.Exists(path)) return null;
            var m = FirstPageRegex().Match(File.ReadAllText(path));
            return m.Success && m.Groups[1].Value != "NOT-SET" ? m.Groups[1].Value : null;
        }

        [GeneratedRegex("FIRST-PAGE=\"([^\"]*)\"")]
        private static partial Regex FirstPageRegex();
    }
}
