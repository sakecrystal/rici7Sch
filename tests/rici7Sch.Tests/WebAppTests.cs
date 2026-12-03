using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace rici7Sch.Tests
{
    /// <summary>アプリを起動して、トピックページ・本文だけの応答・旧 URL 互換を確かめる。</summary>
    public class WebAppTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
    {
        private HttpClient Client() =>
            factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        [Theory]
        [InlineData("/")]
        [InlineData("/Keywords")]
        [InlineData("/Keywords?k=duplex")]
        [InlineData("/Search?q=両面")]
        [InlineData("/Search?q=%22both+sides%22")]
        [InlineData("/Classic")]
        [InlineData("/Classic/HTMLFILE/IDH_DDUPLEX.htm")]
        [InlineData("/Resources")]
        [InlineData("/Privacy")]
        public async Task Pages_respond_ok(string url)
        {
            var res = await Client().GetAsync(url);
            Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        }

        [Fact]
        public async Task Topic_page_shows_generated_information()
        {
            var html = await Client().GetStringAsync("/Topics/IDH_DDUPLEX");
            Assert.Contains("data-topic-id=\"IDH_DDUPLEX\"", html);
            Assert.Contains("原文: <span lang=\"en\">2 Sided/Layout/Booklet</span>", html);
            Assert.Contains("このページの内容", html);
            Assert.Contains("href=\"#layout\"", html);
            Assert.Contains("関連トピック", html);
            Assert.Contains("href=\"/Topics/RPCS/IDH_HOW_CREEP\"", html);
            Assert.Contains("索引キーワード", html);
            // ドロップダウンのないページでは ehlpdhtm.js を読み込まない (URL は ehlpdhtm.{指紋}.js になる)
            Assert.DoesNotContain("/js/ehlpdhtm", html);
        }

        [Fact]
        public async Task Topic_with_dropdowns_loads_ehlpdhtm()
        {
            var html = await Client().GetStringAsync("/Topics/IDH_HOW_DUPLEX");
            Assert.Matches(@"<script src=""/js/ehlpdhtm[.\w]*\.js""", html);
            Assert.Contains("id=\"expandAll\"", html);
        }

        [Fact]
        public async Task Topic_with_popups_marks_popup_links()
        {
            var html = await Client().GetStringAsync("/Topics/IDH_HOW_CHAPTER");
            Assert.Contains("data-help-popup=\"true\"", html);
        }

        [Fact]
        public async Task Fragment_returns_body_without_layout()
        {
            var html = await Client().GetStringAsync("/Topics/IDH_DDUPLEX?handler=Fragment");
            Assert.StartsWith("<article class=\"topic-fragment\"", html.Trim());
            Assert.Contains("data-original-title=\"2 Sided/Layout/Booklet\"", html);
            Assert.DoesNotContain("<html", html);
            Assert.DoesNotContain("このページの内容", html);
        }

        [Fact]
        public async Task Old_robohelp_url_redirects_permanently()
        {
            var res = await Client().GetAsync("/HTMLFILE/RPCS/IDH_HOW_CREEP.htm");
            Assert.Equal(HttpStatusCode.MovedPermanently, res.StatusCode);
            Assert.Equal("/Topics/RPCS/IDH_HOW_CREEP", res.Headers.Location?.OriginalString);
        }

        [Theory]
        [InlineData("/")]
        [InlineData("/Topics/IDH_DDUPLEX")]
        [InlineData("/Classic/HTMLFILE/IDH_DDUPLEX.htm")]
        [InlineData("/css/site.css")]
        [InlineData("/Topics/NOPE")]
        public async Task Responses_have_security_headers(string url)
        {
            var res = await Client().GetAsync(url);
            Assert.Equal("nosniff", res.Headers.GetValues("X-Content-Type-Options").Single());
            Assert.Equal("SAMEORIGIN", res.Headers.GetValues("X-Frame-Options").Single());
            Assert.Equal("strict-origin-when-cross-origin", res.Headers.GetValues("Referrer-Policy").Single());
        }

        [Fact]
        public async Task Search_ignores_kana_and_width_variants()
        {
            var katakana = await Client().GetStringAsync("/Search?q=" + Uri.EscapeDataString("トナー"));
            var halfWidth = await Client().GetStringAsync("/Search?q=" + Uri.EscapeDataString("ﾄﾅｰ"));
            var hiragana = await Client().GetStringAsync("/Search?q=" + Uri.EscapeDataString("となー"));
            static int Hits(string html) => html.Split("<li class=\"search-result\">").Length - 1;
            Assert.True(Hits(katakana) > 0);
            Assert.Equal(Hits(katakana), Hits(halfWidth));
            Assert.Equal(Hits(katakana), Hits(hiragana));
        }

        [Theory]
        [InlineData("/Topics/NOPE")]
        [InlineData("/HTMLFILE/NOPE.htm")]
        [InlineData("/Classic/HTMLFILE/NOPE.htm")]
        public async Task Unknown_pages_return_404(string url)
        {
            var res = await Client().GetAsync(url);
            Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
        }
    }
}
