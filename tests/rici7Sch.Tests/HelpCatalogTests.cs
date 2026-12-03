using rici7Sch.Services;

namespace rici7Sch.Tests
{
    /// <summary>HelpCatalog の目次・前後トピック・被リンク・索引キーワード。</summary>
    public class HelpCatalogTests
    {
        private readonly HelpCatalog _catalog = Samples.Catalog();

        [Fact]
        public void Loads_all_data_files()
        {
            Assert.Equal(4, _catalog.Topics.Count());
            Assert.Equal(2, _catalog.Toc.Count);
            Assert.Equal(2, _catalog.Keywords.Count);
            Assert.True(_catalog.Options.WebSearch.Enabled);
            Assert.Equal("Web 検索", _catalog.Options.WebSearch.ButtonLabel);
        }

        [Fact]
        public void Missing_data_folder_gives_empty_catalog()
        {
            var empty = Samples.EmptyCatalog();
            Assert.Empty(empty.Topics);
            Assert.Empty(empty.Toc);
            Assert.Empty(empty.Search("両面"));
            Assert.Null(empty.GetNavigation("INTRO"));
        }

        [Fact]
        public void Find_is_case_insensitive()
        {
            Assert.Equal("DUPLEX", _catalog.Find("duplex")?.Id);
            Assert.Null(_catalog.Find("NOPE"));
        }

        [Fact]
        public void Sequence_follows_toc_order_without_duplicates()
        {
            // 目次の 4 つめ ("duplex") は DUPLEX と大文字小文字違いの重複なので除かれる
            Assert.Equal(["INTRO", "DUPLEX", "MARGINS"], _catalog.Sequence);
        }

        [Fact]
        public void Topics_not_in_toc_are_listed()
        {
            Assert.Equal(["POPUP_NOTE"], _catalog.TopicsNotInToc.Select(t => t.Id));
        }

        [Fact]
        public void Navigation_has_breadcrumb_and_neighbours()
        {
            var nav = _catalog.GetNavigation("margins")!;
            Assert.Equal("MARGINS", nav.Topic.Id);
            Assert.Equal(["印刷の設定", "詳細"], nav.Breadcrumb.Select(b => b.Title));
            Assert.Equal("DUPLEX", nav.Previous?.Id);
            Assert.Null(nav.Next);

            var first = _catalog.GetNavigation("INTRO")!;
            Assert.Null(first.Previous);
            Assert.Equal("DUPLEX", first.Next?.Id);
            Assert.Empty(first.Breadcrumb);
        }

        [Fact]
        public void Navigation_for_topic_outside_toc_has_no_neighbours()
        {
            var nav = _catalog.GetNavigation("POPUP_NOTE")!;
            Assert.Null(nav.Previous);
            Assert.Null(nav.Next);
            Assert.Empty(nav.Breadcrumb);
        }

        [Fact]
        public void Navigation_for_unknown_topic_is_null()
        {
            Assert.Null(_catalog.GetNavigation("NOPE"));
        }

        [Fact]
        public void ReferencesTo_lists_each_referring_topic_once_ordered_by_title()
        {
            // INTRO は DUPLEX を 2 回参照しているが 1 回だけ数える
            Assert.Equal(["とじしろ", "はじめに"], _catalog.ReferencesTo("DUPLEX").Select(t => t.Title));
            Assert.Equal(["DUPLEX"], _catalog.ReferencesTo("POPUP_NOTE").Select(t => t.Id));
            Assert.Empty(_catalog.ReferencesTo("INTRO"));
        }

        [Fact]
        public void KeywordsFor_ignores_case_duplicates()
        {
            Assert.Equal(["両面", "とじしろ"], _catalog.KeywordsFor("MARGINS").Select(k => k.Keyword));
            Assert.Equal(["両面"], _catalog.KeywordsFor("duplex").Select(k => k.Keyword));
            Assert.Empty(_catalog.KeywordsFor("INTRO"));
        }

        [Fact]
        public void Urls_include_anchor_when_present()
        {
            Assert.Equal("/Topics/DUPLEX", HelpCatalog.TopicUrl("DUPLEX", null));
            Assert.Equal("/Topics/MARGINS#binding", HelpCatalog.TopicUrl("MARGINS", "binding"));
            Assert.Equal("/Topics/RPCS/IDH_HOW_CREEP", HelpCatalog.TopicUrl("RPCS/IDH_HOW_CREEP", ""));
            Assert.Equal("/Topics/INTRO", _catalog.Toc[0].Url);
            Assert.Equal("/Topics/MARGINS#binding", _catalog.Toc[1].Children[1].Children[0].Url);
            Assert.Null(_catalog.Toc[1].Url); // 「本」(フォルダ) は URL を持たない
        }

        [Fact]
        public void Flatten_and_Contains_walk_nested_nodes()
        {
            var flat = HelpCatalog.Flatten(_catalog.Toc).ToList();
            Assert.Equal(6, flat.Count);
            Assert.Equal(("とじしろ", 2), (flat[4].Node.Title, flat[4].Depth));

            var settings = _catalog.Toc[1];
            Assert.True(HelpCatalog.Contains(settings, "margins"));
            Assert.False(HelpCatalog.Contains(settings, "INTRO"));
            Assert.False(HelpCatalog.Contains(settings, null));
        }
    }
}
