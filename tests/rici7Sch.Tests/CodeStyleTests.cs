using System.Text.RegularExpressions;

namespace rici7Sch.Tests
{
    /// <summary>コードの書き方の決まりごと。</summary>
    public class CodeStyleTests
    {
        private static readonly string RepoRoot =
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

        /// <summary>namespace はブロック形式 (namespace X { ... }) で書く。ファイルスコープ形式 (namespace X;) は使わない。</summary>
        [Fact]
        public void Namespaces_are_block_scoped()
        {
            var fileScoped = new Regex(@"^\s*namespace\s+[\w.]+\s*;", RegexOptions.Multiline);
            var offenders = new[] { "rici7Sch", "tests" }
                .SelectMany(d => Directory.EnumerateFiles(Path.Combine(RepoRoot, d), "*.cs", SearchOption.AllDirectories))
                .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") &&
                            !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
                .Where(f => fileScoped.IsMatch(File.ReadAllText(f)))
                .Select(f => Path.GetRelativePath(RepoRoot, f))
                .ToList();
            Assert.Empty(offenders);
        }
    }
}
