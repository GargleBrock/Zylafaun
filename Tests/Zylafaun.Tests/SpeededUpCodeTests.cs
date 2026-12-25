using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Linq;
using Xunit;
using Zylafaun.Services.Infrastructure;
using Zylafaun.Services.Settings;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling D600 (2026-12-24): speeded-up code, on or off, set in the Inspector. Each test works
/// on a copy of the program file in a folder of its own.
/// </summary>
public sealed class SpeededUpCodeTests : IDisposable
{
    private readonly string _folder =
        Path.Combine(Path.GetTempPath(), "Zylafaun.SpeededUpCode." + Guid.NewGuid().ToString("N"));
    private readonly string _programFile;

    public SpeededUpCodeTests()
    {
        Directory.CreateDirectory(_folder);
        _programFile = Path.Combine(_folder, "Zylafaun.dll");
        File.Copy(typeof(SpeededUpCode).Assembly.Location, _programFile);
    }

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    [Fact]
    public void The_switch_is_off_unless_he_turns_it_on()
        => Assert.False(new SharedSettings().SpeededUpCode);

    /// <summary>
    /// The suite is run on the ordinary code, which is slower: a composing search that is
    /// finished in its time only on speeded-up code would otherwise pass here and fail for him
    /// (it happened on 2026-12-24).
    /// </summary>
    [Fact]
    public void The_tests_run_on_ordinary_code()
    {
        if (!SpeededUpCode.CanBeSwitched) return;
        Assert.False(SpeededUpCode.InUse,
            "This suite ran on speeded-up code. Build again without -p:Optimize=true.");
    }

    [Fact]
    public void Switching_changes_one_byte_and_switching_back_restores_the_file()
    {
        if (!SpeededUpCode.CanBeSwitched) return;
        byte[] ordinary = File.ReadAllBytes(_programFile);
        Assert.False(SpeededUpCode.IsSpeededUp(_programFile));

        SpeededUpCode.Write(_programFile, speededUp: true);
        Assert.True(SpeededUpCode.IsSpeededUp(_programFile));
        byte[] speededUp = File.ReadAllBytes(_programFile);
        Assert.Equal(ordinary.Length, speededUp.Length);
        Assert.Single(ordinary.Where((b, i) => b != speededUp[i]));

        SpeededUpCode.Write(_programFile, speededUp: false);
        Assert.False(SpeededUpCode.IsSpeededUp(_programFile));
        Assert.True(ordinary.AsSpan().SequenceEqual(File.ReadAllBytes(_programFile)));
    }

    /// <summary>
    /// A running copy holds its program file mapped into memory, as here. (The file is not loaded
    /// as a program: a second Zylafaun in this process would mislead the window tests.)
    /// </summary>
    [Fact]
    public void A_program_file_in_use_can_be_switched()
    {
        if (!SpeededUpCode.CanBeSwitched) return;
        MemoryMappedFile running;
        using (var file = new FileStream(_programFile, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
            running = MemoryMappedFile.CreateFromFile(file, null, 0, MemoryMappedFileAccess.Read, HandleInheritability.None, leaveOpen: true);
        using (running)
        using (running.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read))
        {
            Assert.ThrowsAny<IOException>(() => File.WriteAllBytes(_programFile, [0]));
            SpeededUpCode.Write(_programFile, speededUp: true);
            Assert.True(SpeededUpCode.IsSpeededUp(_programFile));
        }
    }

    /// <summary>
    /// The time still says when the program was built (the Inspector log shows it), but is not the
    /// same: the next build puts the ordinary file back only where the time differs.
    /// </summary>
    [Fact]
    public void The_file_written_keeps_the_time_of_its_build_but_for_a_millisecond()
    {
        var built = new DateTime(2026, 12, 24, 12, 0, 0, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(_programFile, built);
        SpeededUpCode.Write(_programFile, speededUp: true);
        Assert.Equal(built.AddMilliseconds(1), File.GetLastWriteTimeUtc(_programFile));
    }
}
