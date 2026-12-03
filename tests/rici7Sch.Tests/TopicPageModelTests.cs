using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using rici7Sch.Pages.Topics;

namespace rici7Sch.Tests
{
    /// <summary>TopicPageModel (生成された各トピックの .cshtml.cs の基底クラス) をサンプルデータで確かめる。</summary>
    public class TopicPageModelTests
    {
        private sealed class DuplexModel : TopicPageModel
        {
            public override string TopicId => "DUPLEX";
            public override string OriginalTitle => "Duplex Printing";
            public override string Stylesheet => "mshtmlExp2nd";
            public override IReadOnlyList<TopicSection> Sections { get; } =
                [new("a", "A", 1), new("b", "B", 2), new("c", "C", 2)];
            public override IReadOnlyList<string> LinkedTopics { get; } = ["MARGINS", "margins", "MISSING"];
            public override IReadOnlyList<string> PopupTopics { get; } = ["POPUP_NOTE"];
        }

        private sealed class MinimalModel(string id) : TopicPageModel
        {
            public override string TopicId => id;
        }

        private static T WithContext<T>(T model) where T : PageModel
        {
            model.PageContext = new PageContext(new ActionContext(new DefaultHttpContext(), new RouteData(), new()))
            {
                ViewData = new ViewDataDictionary(new EmptyModelMetadataProvider(), new ModelStateDictionary()),
            };
            return model;
        }

        [Fact]
        public void OnGet_resolves_navigation_related_topics_and_keywords()
        {
            var model = WithContext(new DuplexModel());
            var result = model.OnGet(Samples.Catalog());

            Assert.IsType<PageResult>(result);
            Assert.Equal("両面印刷", model.Title);
            Assert.Equal("INTRO", model.Navigation.Previous?.Id);
            Assert.Equal("MARGINS", model.Navigation.Next?.Id);
            // 大文字小文字違いの重複と、存在しないトピックは除かれる。ポップアップ先も含む
            Assert.Equal(["MARGINS", "POPUP_NOTE"], model.RelatedTopics.Select(t => t.Id));
            // 関連トピックに載っているもの (MARGINS) は「参照しているトピック」に重ねて出さない
            Assert.Equal(["INTRO"], model.ReferencedBy.Select(t => t.Id));
            Assert.Equal(["両面"], model.Keywords.Select(k => k.Keyword));
        }

        [Fact]
        public void OnGet_sets_view_data_for_layout()
        {
            var model = WithContext(new DuplexModel());
            model.OnGet(Samples.Catalog());

            Assert.Equal("両面印刷", model.ViewData["Title"]);
            Assert.Equal("DUPLEX", model.ViewData["TopicId"]);
            Assert.Equal("mshtmlExp2nd", model.ViewData["Stylesheet"]);
            Assert.Equal(false, model.ViewData["Fragment"]);
        }

        [Fact]
        public void OnGetFragment_marks_response_as_fragment()
        {
            var model = WithContext(new DuplexModel());
            Assert.IsType<PageResult>(model.OnGetFragment(Samples.Catalog()));
            Assert.Equal(true, model.ViewData["Fragment"]);
        }

        [Fact]
        public void Unknown_topic_returns_404()
        {
            var model = WithContext(new MinimalModel("NOPE"));
            Assert.IsType<NotFoundResult>(model.OnGet(Samples.Catalog()));
            Assert.IsType<NotFoundResult>(model.OnGetFragment(Samples.Catalog()));
        }

        [Fact]
        public void Defaults_apply_when_generated_model_overrides_nothing()
        {
            var model = new MinimalModel("RPCS/IDH_HOW_CREEP");
            Assert.Equal("HTMLFILE/RPCS/IDH_HOW_CREEP.htm", model.SourceFile);
            Assert.Equal("mshtmlExpNonbrand", model.Stylesheet);
            Assert.Equal(0, model.DropdownCount);
            Assert.Empty(model.Sections);
            Assert.Empty(model.LinkedTopics);
            Assert.Empty(model.PopupTopics);
        }

        [Theory]
        [InlineData(2, false)]
        [InlineData(3, true)]
        public void Sections_are_shown_from_three_headings(int count, bool expected)
        {
            var model = new SectionsModel(count);
            Assert.Equal(expected, model.ShowSections);
        }

        private sealed class SectionsModel(int count) : TopicPageModel
        {
            public override string TopicId => "DUPLEX";
            public override IReadOnlyList<TopicSection> Sections { get; } =
                Enumerable.Range(0, count).Select(i => new TopicSection($"s{i}", $"S{i}", 2)).ToList();
        }
    }
}
