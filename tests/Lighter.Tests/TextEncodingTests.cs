using System.IO;
using System.Text.RegularExpressions;

namespace Lighter.Tests;

public sealed class TextEncodingTests
{
    private static readonly Regex Mojibake = new(
        "\u00e2\u20ac|\u00e2\u2020|\u00e2[\u201c\u201d\u2013\u2014\u2022\u2026\u2122\u0153\u017e\u00a2\u00a3]|\u00c3[\u0080-\u00bf]|\u00c2[\u0080-\u00bf]|\ufffd",
        RegexOptions.Compiled);

    private static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".md", ".cs", ".xaml", ".json", ".yml", ".yaml", ".xml", ".iss", ".ps1", ".txt", ".csv", ".html", ".css", ".js"
    };

    private static readonly HashSet<string> SkippedDirectories = new(StringComparer.OrdinalIgnoreCase)
    {
        "bin", "obj", ".git", "dist", "packages", "node_modules"
    };

    [Fact]
    public void SourceAndDocsContainNoMojibake()
    {
        var root = FindRepositoryRoot();
        var failures = new List<string>();

        foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
        {
            if (!Extensions.Contains(Path.GetExtension(file)))
            {
                continue;
            }

            var relative = Path.GetRelativePath(root, file);
            if (relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                .Any(part => SkippedDirectories.Contains(part)))
            {
                continue;
            }

            var text = File.ReadAllText(file);
            if (Mojibake.IsMatch(text))
            {
                failures.Add(relative);
            }
        }

        Assert.True(failures.Count == 0, "Mojibake found in: " + string.Join(", ", failures));
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Lighter.sln")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("Could not locate the repository root.");
    }
}
