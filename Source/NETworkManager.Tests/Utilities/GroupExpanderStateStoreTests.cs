using System.Collections.Generic;
using NETworkManager.Controls;
using NETworkManager.Utilities;
using Xunit;

namespace NETworkManager.Tests.Utilities;

public class GroupExpanderStateStoreTests
{
    [Fact]
    public void UnknownGroupIsExpanded()
    {
        Assert.True(new GroupExpanderStateStore()["10.0.0.1"]);
    }

    [Fact]
    public void ChangeRaisesTheEventsOnce()
    {
        var store = new GroupExpanderStateStore();
        var propertyNames = new List<string>();
        var changes = new List<(string, bool)>();

        store.PropertyChanged += (_, e) => propertyNames.Add(e.PropertyName);
        store.GroupExpandedChanged += (_, e) => changes.Add((e.GroupName, e.IsExpanded));

        store["10.0.0.1"] = false;
        store["10.0.0.1"] = false;

        Assert.False(store["10.0.0.1"]);
        Assert.Equal(["Item[10.0.0.1]"], propertyNames);
        Assert.Equal([("10.0.0.1", false)], changes);
    }

    [Fact]
    public void LoadStateReplacesAllWithoutEvents()
    {
        var store = new GroupExpanderStateStore();
        store["10.0.0.1"] = false;

        var events = 0;
        store.PropertyChanged += (_, _) => events++;
        store.GroupExpandedChanged += (_, _) => events++;

        store.LoadState(new Dictionary<string, bool> { ["10.0.0.2"] = false });

        Assert.True(store["10.0.0.1"]);
        Assert.False(store["10.0.0.2"]);

        // A new scan: all expanded again
        store.LoadState(null);

        Assert.True(store["10.0.0.2"]);
        Assert.Equal(0, events);
    }
}
