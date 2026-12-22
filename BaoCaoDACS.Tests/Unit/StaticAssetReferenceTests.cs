using System.Text.RegularExpressions;
using Xunit;

namespace BaoCaoDACS.Tests.Unit;

public class StaticAssetReferenceTests
{
    [Fact]
    public void StaticAssetReferencesMatchExactFileNames()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(root.FullName, "BaoCaoDACS.sln")))
        {
            root = root.Parent ?? throw new DirectoryNotFoundException("Cannot locate BaoCaoDACS.sln");
        }

        var project = Path.Combine(root.FullName, "BaoCaoDACS");
        var webRoot = Path.Combine(project, "wwwroot");
        var assets = Directory.EnumerateFiles(webRoot, "*", SearchOption.AllDirectories)
            .Select(file => "/" + Path.GetRelativePath(webRoot, file).Replace('\\', '/'))
            .ToHashSet(StringComparer.Ordinal);

        var sources = Directory.EnumerateDirectories(Path.Combine(project, "Areas"), "Views", SearchOption.AllDirectories)
            .Append(Path.Combine(project, "Views"))
            .Append(Path.Combine(webRoot, "css"))
            .Append(Path.Combine(webRoot, "js"));

        // Capture only the web path, leaving any tilde, query or fragment outside the group.
        var reference = new Regex(
            """(?:^|["'`(]\s*)~?(/(?:css|js|lib|images|img|Models|fonts|chart\.js)/[^"'`<>?#@\s()]+\.[a-z0-9]+)(?=["'`?#)]|\s|$)""",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        var errors = new List<string>();
        foreach (var file in sources.SelectMany(dir => Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories)))
        {
            var lineNumber = 0;
            foreach (var line in File.ReadLines(file))
            {
                lineNumber++;
                foreach (Match match in reference.Matches(line))
                {
                    var path = match.Groups[1].Value;
                    if (assets.Contains(path))
                        continue;

                    var suggestion = assets.FirstOrDefault(asset => asset.Equals(path, StringComparison.OrdinalIgnoreCase));
                    var hint = suggestion is null ? " (file missing)" : $" (did you mean {suggestion}?)";
                    errors.Add($"{Path.GetRelativePath(project, file)}:{lineNumber} -> {path}{hint}");
                }
            }
        }

        Assert.True(errors.Count == 0, string.Join(Environment.NewLine, errors));
    }
}
