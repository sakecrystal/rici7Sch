using System.Reflection;
using rici7Sch.Pages.Topics;
using rici7Sch.Services;

namespace rici7Sch.Tests
{
    /// <summary>
    /// tools/convert_help.py が生成した 140 件の PageModel が、生成された Data/*.json と食い違っていないかを確かめる。
    /// 変換ツールを再実行したあとに走らせると、生成のずれに気づける。
    /// </summary>
    public class GeneratedTopicsTests
    {
        private static readonly string[] KnownStylesheets = ["mshtmlExpNonbrand", "mshtmlExp2nd"];

        private static readonly string ProjectDir =
            Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "rici7Sch"));

        private static readonly HelpCatalog RealCatalog = new(new FakeEnvironment(ProjectDir));

        public static TheoryData<string> ModelTypes()
        {
            var data = new TheoryData<string>();
            foreach (var t in GeneratedModels()) data.Add(t.Name);
            return data;
        }

        private static IEnumerable<Type> GeneratedModels() =>
            typeof(TopicPageModel).Assembly.GetTypes()
                .Where(t => t.IsSubclassOf(typeof(TopicPageModel)) && !t.IsAbstract)
                .OrderBy(t => t.FullName);

        private static TopicPageModel Create(string typeName) =>
            (TopicPageModel)Activator.CreateInstance(GeneratedModels().Single(t => t.Name == typeName))!;

        [Fact]
        public void One_model_per_topic()
        {
            var ids = GeneratedModels().Select(t => ((TopicPageModel)Activator.CreateInstance(t)!).TopicId).ToList();
            Assert.Equal(140, ids.Count);
            Assert.Equal(ids.Count, ids.Distinct(StringComparer.OrdinalIgnoreCase).Count());
            Assert.Equal(RealCatalog.Topics.Select(t => t.Id).Order(StringComparer.OrdinalIgnoreCase),
                         ids.Order(StringComparer.OrdinalIgnoreCase));
        }

        [Theory]
        [MemberData(nameof(ModelTypes))]
        public void Model_matches_catalog_and_source(string typeName)
        {
            var model = Create(typeName);
            var topic = RealCatalog.Find(model.TopicId);
            Assert.NotNull(topic);

            // 元ファイルが存在する
            Assert.True(File.Exists(Path.Combine(ProjectDir, "HelpSource", model.SourceFile)), model.SourceFile);
            // スタイルシートは topics.json と一致
            Assert.Equal(topic.Stylesheet, model.Stylesheet);
            Assert.Contains(model.Stylesheet, KnownStylesheets);
            Assert.False(string.IsNullOrWhiteSpace(model.OriginalTitle));

            // 参照先・ポップアップ先はすべて実在のトピック
            foreach (var id in model.LinkedTopics.Concat(model.PopupTopics))
                Assert.True(RealCatalog.Find(id) is not null, $"{model.TopicId} → {id}");

            // 見出しの ID は重複しない
            var sectionIds = model.Sections.Select(s => s.Id).ToList();
            Assert.Equal(sectionIds.Count, sectionIds.Distinct().Count());
            Assert.All(model.Sections, s => Assert.InRange(s.Level, 1, 2));
            Assert.True(model.DropdownCount >= 0);
        }

        [Theory]
        [MemberData(nameof(ModelTypes))]
        public void Sections_and_dropdowns_exist_in_view(string typeName)
        {
            var model = Create(typeName);
            var view = Path.Combine(ProjectDir, "Pages", "Topics", model.TopicId + ".cshtml");
            Assert.True(File.Exists(view), view);
            var markup = File.ReadAllText(view);

            foreach (var s in model.Sections)
                Assert.True(markup.Contains($"id=\"{s.Id}\"") || markup.Contains($"name=\"{s.Id}\""),
                    $"{model.TopicId}: 見出し #{s.Id} が本文にない");

            // ドロップダウンは変換時に <button data-help-dropdown="..."> になる
            Assert.Equal(model.DropdownCount, CountOccurrences(markup, "data-help-dropdown="));
        }

        private static int CountOccurrences(string text, string term)
        {
            int n = 0, i = 0;
            while ((i = text.IndexOf(term, i, StringComparison.Ordinal)) >= 0) { n++; i += term.Length; }
            return n;
        }
    }
}
