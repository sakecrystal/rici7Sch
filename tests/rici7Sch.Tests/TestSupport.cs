using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using rici7Sch.Services;

namespace rici7Sch.Tests
{
    /// <summary>ContentRootPath だけを持つ最小の IWebHostEnvironment。</summary>
    internal sealed class FakeEnvironment(string contentRoot) : IWebHostEnvironment
    {
        public string ContentRootPath { get; set; } = contentRoot;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = contentRoot;
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ApplicationName { get; set; } = "rici7Sch";
        public string EnvironmentName { get; set; } = "Testing";
    }

    internal static class Samples
    {
        /// <summary>tests/rici7Sch.Tests/Samples (Data/*.json の小さな見本) を読み込んだカタログ。</summary>
        public static HelpCatalog Catalog() =>
            new(new FakeEnvironment(Path.Combine(AppContext.BaseDirectory, "Samples")));

        /// <summary>空のフォルダーを読み込んだカタログ (Data/ がない場合)。</summary>
        public static HelpCatalog EmptyCatalog() =>
            new(new FakeEnvironment(Path.Combine(AppContext.BaseDirectory, "does-not-exist")));
    }
}
