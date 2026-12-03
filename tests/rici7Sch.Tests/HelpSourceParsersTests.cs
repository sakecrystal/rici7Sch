using rici7Sch.Services;

namespace rici7Sch.Tests
{
    /// <summary>RoboHelp のプロジェクトファイル (.lng / .glo / .brs / eHelp.xml) の読み込み。</summary>
    public sealed class HelpSourceParsersTests : IDisposable
    {
        private readonly string _dir = Directory.CreateTempSubdirectory("rici7Sch-tests-").FullName;

        public void Dispose() => Directory.Delete(_dir, recursive: true);

        private string Write(string name, string content)
        {
            var path = Path.Combine(_dir, name);
            File.WriteAllText(path, content);
            return path;
        }

        [Fact]
        public void LoadLng_reads_sections_and_skips_comments()
        {
            var path = Write("a.lng", "; comment\n[Toolbar]\nPrev = &Previous\nbroken line\n\n[toolbar]\nNext=Next\n");
            var lng = HelpSourceParsers.LoadLng(path);
            // 同名 (大文字小文字違い) のセクションは後のもので置き換わる
            Assert.Equal("Next", lng["TOOLBAR"]["next"]);
            Assert.False(lng["Toolbar"].ContainsKey("Prev"));
            Assert.Empty(HelpSourceParsers.LoadLng(null));
        }

        [Fact]
        public void Merge_prefers_overlay_and_keeps_base_only_keys()
        {
            var en = HelpSourceParsers.LoadLng(Write("en.lng", "[T]\nA=Apple\nB=Banana\n[Only]\nX=1\n"));
            var ja = HelpSourceParsers.LoadLng(Write("ja.lng", "[t]\nb=バナナ\n"));
            var merged = HelpSourceParsers.Merge(en, ja);
            Assert.Equal("Apple", merged["T"]["A"]);
            Assert.Equal("バナナ", merged["T"]["B"]);
            Assert.Equal("1", merged["Only"]["X"]);
        }

        [Fact]
        public void LoadGlossary_reads_tab_separated_lines_sorted()
        {
            var path = Write("g.glo", "Zeta\tlast\nAlpha\tfirst\nno tab here\n");
            Assert.Equal([new GlossaryTerm("Alpha", "first"), new GlossaryTerm("Zeta", "last")],
                         HelpSourceParsers.LoadGlossary(path));
        }

        [Fact]
        public void LoadGlossary_reads_xml_and_survives_broken_xml()
        {
            var xml = Write("x.glo", "<glossary><entry name=\"Duplex\">Both sides</entry></glossary>");
            Assert.Equal([new GlossaryTerm("Duplex", "Both sides")], HelpSourceParsers.LoadGlossary(xml));
            Assert.Empty(HelpSourceParsers.LoadGlossary(Write("bad.glo", "<glossary><oops>")));
            Assert.Empty(HelpSourceParsers.LoadGlossary(Write("empty.glo", "  ")));
            Assert.Empty(HelpSourceParsers.LoadGlossary(null));
        }

        [Fact]
        public void LoadBrowseSequences_normalizes_topic_paths()
        {
            var path = Write("s.brs",
                "<brs><browsesequence name=\"Main\"><item url=\"HTMLFILE\\RPCS\\IDH_HOW_CREEP.htm\"/><item src=\"HTMLFILE/IDH_DDUPLEX.htm\"/></browsesequence></brs>");
            var seq = Assert.Single(HelpSourceParsers.LoadBrowseSequences(path));
            Assert.Equal("Main", seq.Name);
            Assert.Equal(["RPCS/IDH_HOW_CREEP", "IDH_DDUPLEX"], seq.Topics);
            Assert.Empty(HelpSourceParsers.LoadBrowseSequences(Write("e.brs", "")));
            Assert.Empty(HelpSourceParsers.LoadBrowseSequences(Write("b.brs", "<brs>")));
        }

        [Theory]
        [InlineData("<x FIRST-PAGE=\"HTMLFILE/IDH_CONTENTS.htm\"/>", "HTMLFILE/IDH_CONTENTS.htm")]
        [InlineData("<x FIRST-PAGE=\"NOT-SET\"/>", null)]
        [InlineData("<x/>", null)]
        public void LoadFirstPage_ignores_not_set(string xml, string? expected)
        {
            Assert.Equal(expected, HelpSourceParsers.LoadFirstPage(Write("eHelp.xml", xml)));
        }

        [Fact]
        public void LoadFirstPage_missing_file_is_null()
        {
            Assert.Null(HelpSourceParsers.LoadFirstPage(Path.Combine(_dir, "none.xml")));
        }
    }
}
