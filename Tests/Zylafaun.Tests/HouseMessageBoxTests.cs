using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using Xunit;
using Zylafaun.Views.Dialogs;

namespace Zylafaun.Tests;

/// <summary>
/// D427 second amendment (his order 2026-11-19: "convert all the Windows message boxes to
/// ours"): no program file shows a Windows message box; every one goes through
/// <see cref="HouseMessageBox"/> or <see cref="MessageBoxLite"/>.
/// </summary>
public class HouseMessageBoxTests
{
    [Fact]
    public void No_program_file_shows_a_Windows_message_box()
    {
        string root = RepoRoot();
        var call = new Regex(@"(?<![A-Za-z_])MessageBox\.Show\(");
        var offenders = new List<string>();
        foreach (var file in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(root, file);
            if (relative.StartsWith("bin", StringComparison.OrdinalIgnoreCase)
                || relative.StartsWith("obj", StringComparison.OrdinalIgnoreCase)
                || relative.StartsWith("Tests", StringComparison.OrdinalIgnoreCase)
                || relative.StartsWith("Tools", StringComparison.OrdinalIgnoreCase)
                || relative.StartsWith("RetiredFeatures", StringComparison.OrdinalIgnoreCase)
                || relative.StartsWith(".", StringComparison.Ordinal)
                // The one place allowed: the fallback when there is no program object.
                || relative.Equals(Path.Combine("Views", "Dialogs", "HouseMessageBox.cs"), StringComparison.OrdinalIgnoreCase))
                continue;

            int lineNumber = 0;
            foreach (var line in File.ReadLines(file))
            {
                lineNumber++;
                if (call.IsMatch(line))
                    offenders.Add($"{relative}:{lineNumber}");
            }
        }
        Assert.True(offenders.Count == 0,
            "These lines show a Windows message box; use HouseMessageBox.Show or MessageBoxLite:\n"
            + string.Join("\n", offenders));
    }

    [Theory]
    [InlineData(MessageBoxImage.None, MessageBoxLiteMode.Informational)]
    [InlineData(MessageBoxImage.Information, MessageBoxLiteMode.Informational)]
    [InlineData(MessageBoxImage.Question, MessageBoxLiteMode.OptionSelection)]
    [InlineData(MessageBoxImage.Warning, MessageBoxLiteMode.InvalidOperation)]
    [InlineData(MessageBoxImage.Error, MessageBoxLiteMode.InvalidOperation)]
    public void The_Windows_icon_decides_the_inner_border(MessageBoxImage icon, MessageBoxLiteMode expected)
        => Assert.Equal(expected, HouseMessageBox.ModeFor(icon));

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Zylafaun.csproj")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }
}
