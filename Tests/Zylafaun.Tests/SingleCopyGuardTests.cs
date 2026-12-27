using System;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Security.Principal;
using System.Threading;
using Xunit;
using Zylafaun.Services.Infrastructure;

namespace Zylafaun.Tests;

/// <summary>
/// Ruling D510 (2026-11-15): the released program runs one copy at a time; a later copy hands
/// the running one the file it was started on and ends. Each test claims a name of its own, so
/// no running copy of the program is touched.
/// </summary>
public sealed class SingleCopyGuardTests
{
    private static string FreshName() => "Zylafaun.OneCopy.Test." + Guid.NewGuid().ToString("N");

    [Fact]
    public void A_second_copy_finds_the_name_taken_until_the_first_gives_it_up()
    {
        string name = FreshName();
        var first = SingleCopyGuard.TryClaim(name);
        Assert.NotNull(first);
        Assert.Null(SingleCopyGuard.TryClaim(name));
        first!.Dispose();
        using var next = SingleCopyGuard.TryClaim(name);
        Assert.NotNull(next);
    }

    [Fact]
    public void A_later_copy_hands_over_its_file_or_nothing()
    {
        string name = FreshName();
        using var running = SingleCopyGuard.TryClaim(name)!;
        string? received = "unset";
        using var arrived = new AutoResetEvent(false);
        running.Summoned += path => { received = path; arrived.Set(); };

        string file = @"E:\Some Folder\a piece.zycomp";
        Assert.True(SingleCopyGuard.HandToRunningCopy(name, file));
        Assert.True(arrived.WaitOne(TimeSpan.FromSeconds(5)), "the running copy was not reached");
        Assert.Equal(file, received);

        // Started with no file: the running copy is still told, so it comes to the front.
        Assert.True(SingleCopyGuard.HandToRunningCopy(name, null));
        Assert.True(arrived.WaitOne(TimeSpan.FromSeconds(5)), "the second hand-over was not heard");
        Assert.Null(received);
    }

    /// <summary>
    /// Ruling D602: the pipe between two copies is open to this Windows account and to no
    /// other. Without the option that says so, Windows also lets every account read from it.
    /// </summary>
    [Fact]
    public void Only_this_Windows_account_may_use_the_pipe()
    {
        string name = FreshName();
        using var running = SingleCopyGuard.TryClaim(name)!;
        using var pipe = new NamedPipeClientStream(".", name + ".pipe",
            PipeAccessRights.Write | PipeAccessRights.ReadPermissions,
            PipeOptions.None, TokenImpersonationLevel.None, HandleInheritability.None);
        pipe.Connect(3000);

        using var account = WindowsIdentity.GetCurrent();
        var allowed = pipe.GetAccessControl()
            .GetAccessRules(includeExplicit: true, includeInherited: true, typeof(SecurityIdentifier))
            .Cast<PipeAccessRule>()
            .Select(rule => rule.IdentityReference.Value);
        Assert.Equal(new[] { account.Owner!.Value }, allowed);
    }

    [Fact]
    public void With_no_copy_running_a_hand_over_reaches_nothing()
    {
        Assert.False(SingleCopyGuard.HandToRunningCopy(FreshName(), null, timeoutMs: 200));
    }
}
