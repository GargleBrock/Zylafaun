using System.Diagnostics;
using System.Reflection;
using Xunit;
using Zylafaun.Services.Settings;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling D619 (2026-12-31): every build of the program is optimized, the development build
/// too, so the user composes, and the tests run, on the same fast code.
/// </summary>
public class OptimizedCodeTests
{
    [Fact]
    public void The_program_is_built_with_optimized_code()
    {
        var mark = typeof(SharedSettings).Assembly.GetCustomAttribute<DebuggableAttribute>();
        Assert.True(mark is not { IsJITOptimizerDisabled: true },
            "Zylafaun.dll was built without optimizing: <Optimize>true</Optimize> is missing from Zylafaun.csproj, or was overridden.");
    }
}
