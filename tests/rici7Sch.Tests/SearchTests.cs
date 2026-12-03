using rici7Sch.Services;

namespace rici7Sch.Tests
{
    /// <summary>全文検索 (HelpCatalog.Search / Tokenize)。</summary>
    public class SearchTests
    {
        private readonly HelpCatalog _catalog = Samples.Catalog();

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Empty_query_returns_nothing(string? query)
        {
            Assert.Empty(HelpCatalog.Tokenize(query));
            Assert.Empty(_catalog.Search(query));
        }

        [Fact]
        public void Tokenize_splits_words_keeps_phrases_and_removes_duplicates()
        {
            Assert.Equal(["両面", "長辺とじ"], HelpCatalog.Tokenize("両面  長辺とじ 両面"));
            Assert.Equal(["both sides", "paper"], HelpCatalog.Tokenize("\"both sides\" paper PAPER"));
        }

        [Fact]
        public void All_terms_must_match()
        {
            Assert.Equal(["DUPLEX"], _catalog.Search("両面 長辺とじ").Select(h => h.Topic.Id));
            Assert.Empty(_catalog.Search("両面 存在しない語"));
        }

        [Fact]
        public void English_original_text_and_title_are_searchable()
        {
            Assert.Equal("DUPLEX", _catalog.Search("both sides").First().Topic.Id);
            Assert.Equal("MARGINS", _catalog.Search("margins").First().Topic.Id);
        }

        [Fact]
        public void Phrase_query_matches_only_exact_phrase()
        {
            Assert.Equal(["DUPLEX"], _catalog.Search("\"both sides\"").Select(h => h.Topic.Id));
            Assert.Empty(_catalog.Search("\"sides both\""));
        }

        [Fact]
        public void Title_match_ranks_first()
        {
            var ids = _catalog.Search("両面印刷").Select(h => h.Topic.Id).ToList();
            Assert.Equal("DUPLEX", ids[0]);
            Assert.Contains("INTRO", ids);
            Assert.Contains("MARGINS", ids);
        }

        [Fact]
        public void Max_limits_result_count()
        {
            Assert.Single(_catalog.Search("両面印刷", max: 1));
        }

        [Fact]
        public void Snippet_marks_matches_and_rebuilds_text()
        {
            var hit = _catalog.Search("長辺とじ").Single();
            Assert.Contains(hit.Snippet, s => s.Match && s.Text == "長辺とじ");
            Assert.DoesNotContain(hit.Snippet, s => !s.Match && s.Text.Contains("長辺とじ"));
            Assert.Equal(hit.Topic.Text, string.Concat(hit.Snippet.Select(s => s.Text)));
        }

        [Fact]
        public void Snippet_of_long_text_is_trimmed_with_ellipsis()
        {
            var text = new string('あ', 300) + " 目印 " + new string('い', 300);
            var parts = HelpSearch.Snippet(text, ["目印"]);
            var joined = string.Concat(parts.Select(p => p.Text));
            Assert.StartsWith("…", joined);
            Assert.EndsWith("…", joined);
            Assert.True(joined.Length < text.Length);
            Assert.Contains(parts, p => p.Match && p.Text == "目印");
        }
    }
}
