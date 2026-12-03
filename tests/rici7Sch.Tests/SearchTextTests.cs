using rici7Sch.Services;

namespace rici7Sch.Tests
{
    /// <summary>検索用の正規化 (全角/半角・ひらがな/カタカナ・大文字/小文字) と、表記ゆれのある検索。</summary>
    public class SearchTextTests
    {
        private readonly HelpCatalog _catalog = Samples.Catalog();

        [Theory]
        [InlineData("ＰＤＦ", "pdf")]
        [InlineData("Duplex", "duplex")]
        [InlineData("トナー", "となー")]
        [InlineData("ﾄﾅｰ", "となー")]
        [InlineData("ｶﾞｲﾄﾞ", "がいど")]
        [InlineData("ﾊﾟﾝﾁ", "ぱんち")]
        [InlineData("ヴ", "ゔ")]
        [InlineData("１２３", "123")]
        [InlineData("ひらがな", "ひらがな")]
        public void Fold_absorbs_spelling_variants(string input, string expected)
        {
            Assert.Equal(expected, SearchText.Fold(input));
        }

        [Fact]
        public void Map_points_back_to_original_characters()
        {
            // "ｶﾞ" (2 文字) は "が" (1 文字) になり、元の位置 0 を指す
            var n = SearchText.Normalize("aｶﾞb");
            Assert.Equal("aがb", n.Text);
            Assert.Equal([0, 1, 3], n.Map);
            Assert.Equal((1, 3), n.ToOriginal(1, 1));
            Assert.Equal((3, 4), n.ToOriginal(2, 1));
        }

        [Fact]
        public void Map_handles_characters_that_expand()
        {
            // "㈱" は NFKC で "(株)" の 3 文字になる。どの部分に一致しても元の 1 文字を指す
            var n = SearchText.Normalize("x㈱y");
            Assert.Equal("x(株)y", n.Text);
            Assert.Equal((1, 2), n.ToOriginal(2, 1));
            Assert.Equal((0, 2), n.ToOriginal(0, 3));
        }

        [Theory]
        [InlineData("とな")]
        [InlineData("ﾄﾅｰ")]
        [InlineData("トナー")]
        public void Kana_and_width_variants_find_the_same_topic(string query)
        {
            var hit = Assert.Single(_catalog.Search(query));
            Assert.Equal("MARGINS", hit.Topic.Id);
            // 強調は元の本文の文字 (カタカナ) のまま
            Assert.Contains(hit.Snippet, s => s.Match && s.Text.StartsWith("トナ", StringComparison.Ordinal));
        }

        [Fact]
        public void Full_width_latin_matches_english_text_and_title()
        {
            Assert.Equal("MARGINS", _catalog.Search("ＢＩＮＤＩＮＧ")[0].Topic.Id);
            Assert.Equal("DUPLEX", _catalog.Search("ＤＵＰＬＥＸ")[0].Topic.Id);
        }

        [Fact]
        public void Count_ignores_variants()
        {
            Assert.Equal(2, HelpSearch.Count("トナー と となー", "ﾄﾅｰ"));
            Assert.Equal(0, HelpSearch.Count("abc", " "));
        }

        [Fact]
        public void Snippet_highlights_original_text_for_folded_match()
        {
            var parts = HelpSearch.Snippet("前 ｶﾞｲﾄﾞ 後", ["ガイド"]);
            Assert.Equal([("前 ", false), ("ｶﾞｲﾄﾞ", true), (" 後", false)], parts);
        }
    }
}
