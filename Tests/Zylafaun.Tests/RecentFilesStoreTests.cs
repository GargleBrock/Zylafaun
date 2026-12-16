using System;
using System.IO;
using System.Linq;
using Xunit;
using Zylafaun.Services;

namespace Zylafaun.Tests;

/// <summary>D426: File ▸ Open Recent's list — most recent first, each file once, at most ten.</summary>
public class RecentFilesStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "ZylafaunRecentFiles_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    private string P(string name) => Path.Combine(@"C:\Pieces", name);

    [Fact]
    public void An_empty_store_lists_nothing()
        => Assert.Empty(new RecentFilesStore(_dir).Load());

    [Fact]
    public void The_file_used_last_stands_first_and_each_file_once_whatever_its_case()
    {
        var store = new RecentFilesStore(_dir);
        store.Add(P("a.zycomp"));
        store.Add(P("b.mid"));
        store.Add(P("A.ZYCOMP"));

        var listed = new RecentFilesStore(_dir).Load();
        Assert.Equal(2, listed.Count);
        Assert.Equal(P("A.ZYCOMP"), listed[0]);
        Assert.Equal(P("b.mid"), listed[1]);
    }

    [Fact]
    public void The_list_keeps_the_ten_most_recent()
    {
        var store = new RecentFilesStore(_dir);
        for (int i = 1; i <= 12; i++) store.Add(P($"piece{i}.zycomp"));

        var listed = store.Load();
        Assert.Equal(RecentFilesStore.Capacity, listed.Count);
        Assert.Equal(P("piece12.zycomp"), listed.First());
        Assert.Equal(P("piece3.zycomp"), listed.Last());
    }

    [Fact]
    public void Remove_takes_one_file_off_and_Clear_empties_the_list()
    {
        var store = new RecentFilesStore(_dir);
        store.Add(P("a.zycomp"));
        store.Add(P("b.mid"));

        store.Remove(P("A.zycomp"));
        Assert.Equal(new[] { P("b.mid") }, store.Load());

        store.Clear();
        Assert.Empty(store.Load());
    }

    [Fact]
    public void An_unreadable_list_reads_as_empty_and_is_replaced_on_the_next_use()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, "RecentFiles.json"), "not json");
        var store = new RecentFilesStore(_dir);
        Assert.Empty(store.Load());

        store.Add(P("a.zycomp"));
        Assert.Equal(new[] { P("a.zycomp") }, store.Load());
    }
}
