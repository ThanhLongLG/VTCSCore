using System.Text.RegularExpressions;
using Xunit;

namespace BaoCaoDACS.Tests.Unit;

public class UiAssetTests
{
    private static readonly Dictionary<string, string> Views = LoadViews();

    private static Dictionary<string, string> LoadViews()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "BaoCaoDACS.sln")))
            root = root.Parent ?? throw new DirectoryNotFoundException("Cannot locate BaoCaoDACS.sln");

        var project = Path.Combine(root.FullName, "BaoCaoDACS");
        return new[] { "Views", "Areas" }
            .SelectMany(dir => Directory.EnumerateFiles(Path.Combine(project, dir), "*.cshtml", SearchOption.AllDirectories))
            .ToDictionary(file => Path.GetRelativePath(project, file).Replace('\\', '/'), File.ReadAllText);
    }

    private static void AssertAbsent(string pattern, string prefix = "")
    {
        var forbidden = new Regex(pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        foreach (var (path, markup) in Views)
        {
            if (!path.StartsWith(prefix, StringComparison.Ordinal))
                continue;

            var match = forbidden.Match(markup);
            Assert.False(match.Success, $"{path} contains {match.Value}");
        }
    }

    [Fact]
    public void ViewsAvoidLibraryCdns() =>
        AssertAbsent("""//(?:cdn\.jsdelivr\.net|cdnjs\.cloudflare\.com)/[^\s"'<>]*(?:bootstrap|sweetalert2|font-?awesome)""");

    [Fact]
    public void ViewsAvoidFontAwesomeClasses() =>
        AssertAbsent("""(?<![\w-])fa-[\w-]+""");

    [Fact]
    public void AdminViewsInheritBootstrapIconsFromLayout() =>
        AssertAbsent("""<link\b[^>]*\bhref\s*=\s*[^>]*bootstrap-icons""", "Areas/Admin/Views/");

    [Fact]
    public void ViewsKeepStaticStylesInStylesheets()
    {
        AssertAbsent(@"<style\b");
        AssertAbsent("""\sstyle\s*=\s*(?:"[^"@]*"|'[^'@]*')""");
    }

    [Theory]
    [InlineData("Views/Shared/_Layout.cshtml", true)]
    [InlineData("Views/Shared/Admin_layout.cshtml", true)]
    [InlineData("Views/ChamDiem/Index.cshtml", false)]
    public void PagesLoadLocalLibraries(string path, bool requiresBundle)
    {
        var markup = Views[path];
        Assert.Matches("""<link\b[^>]*\shref\s*=\s*["']~/lib/bootstrap/dist/css/bootstrap\.min\.css["']""", markup);
        Assert.Matches("""<link\b[^>]*\shref\s*=\s*["']~/lib/bootstrap-icons/font/bootstrap-icons\.min\.css["']""", markup);
        Assert.Matches("""<script\b[^>]*\ssrc\s*=\s*["']~/lib/sweetalert2/dist/sweetalert2\.all\.min\.js["']""", markup);
        if (requiresBundle)
            Assert.Matches("""<script\b[^>]*\ssrc\s*=\s*["']~/lib/bootstrap/dist/js/bootstrap\.bundle\.min\.js["']""", markup);
    }

    [Fact]
    public void AdminLayoutLoadsEachThemeOnceInHead()
    {
        var layouts = new[] { "Views/Shared/_Layout.cshtml", "Views/Shared/Admin_layout.cshtml" };
        var files = new[] { "tokens.css", "components.css", "motion.css", "shell.css" };

        foreach (var path in layouts)
        {
            var layout = Views[path];
            var head = Regex.Match(layout, @"(?is)<head\b.*?</head>").Value;
            foreach (var file in files)
            {
                var link = $@"<link\b[^>]*{Regex.Escape(file)}[^>]*>";
                var tag = Assert.Single(Regex.Matches(layout, link));
                Assert.Contains(tag.Value, head);
                Assert.Contains("asp-append-version=\"true\"", tag.Value);
            }
        }
    }

    [Fact]
    public void ThongKeUsesLayoutAndExternalStyles()
    {
        var markup = Views["Areas/Admin/Views/ThongKe/Index.cshtml"];
        Assert.DoesNotMatch(@"(?i)<(?:!doctype|/?(?:html|head|body))\b", markup);
        Assert.Matches(@"ViewData\[""Title""\]\s*=\s*""Thống kê""", markup);
        Assert.Matches("""@section\s+Styles\s*\{[^}]*<link\b[^>]*href\s*=\s*["']~/css/thongke\.css["']""", markup);
    }
}
