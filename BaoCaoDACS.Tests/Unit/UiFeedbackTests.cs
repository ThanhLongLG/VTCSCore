using System.Text.RegularExpressions;
using Xunit;

namespace BaoCaoDACS.Tests.Unit;

public class UiFeedbackTests
{
    private static string ProjectDirectory()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "BaoCaoDACS.sln")))
        {
            root = root.Parent ?? throw new DirectoryNotFoundException("Cannot locate BaoCaoDACS.sln");
        }

        return Path.Combine(root.FullName, "BaoCaoDACS");
    }

    [Fact]
    public void NativeDialogsAreLimitedToFeedbackFallbacks()
    {
        var project = ProjectDirectory();
        var scripts = Path.Combine(project, "wwwroot", "js");
        var files = new[] { "Views", "Areas" }
            .SelectMany(dir => Directory.EnumerateFiles(Path.Combine(project, dir), "*.cshtml", SearchOption.AllDirectories))
            .Concat(Directory.EnumerateFiles(scripts, "*.js", SearchOption.AllDirectories));

        // Ignore plugin methods such as Bootstrap's jQuery alert dismissal.
        var nativeCall = new Regex(@"(?<![\w$.])(?:(?:window|globalThis)\s*\.\s*)?(?:alert|confirm)\s*\(");
        foreach (var file in files)
        {
            var path = Path.GetRelativePath(project, file).Replace('\\', '/');
            if (path.Contains("/lib/") || path == "wwwroot/js/ui-feedback.js") continue;
            Assert.False(nativeCall.IsMatch(File.ReadAllText(file)), $"Native dialog in {path}");
        }
    }

    [Theory]
    [InlineData("_Layout.cshtml")]
    [InlineData("Admin_layout.cshtml")]
    public void LayoutRendersFlashMessagesOnce(string layout)
    {
        var markup = File.ReadAllText(Path.Combine(ProjectDirectory(), "Views", "Shared", layout));
        Assert.Single(Regex.Matches(markup, @"<partial\s+name=""_FlashMessages""\s*/>"));
    }
}
