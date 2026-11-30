using ContextMenuManager.Services;
using Xunit;

namespace ContextMenuManager.Tests;

public class ExplorerRestarterTests
{
    [Fact]
    public void Restart_StopsExplorerBeforeStartingIt()
    {
        List<string> calls = new();

        ExplorerRestarter.Restart(
            () => calls.Add("stop"),
            () => calls.Add("start"));

        Assert.Equal(new[] { "stop", "start" }, calls);
    }

    [Fact]
    public void Restart_DoesNotStartExplorerIfStoppingFails()
    {
        bool started = false;

        Assert.Throws<InvalidOperationException>(() => ExplorerRestarter.Restart(
            () => throw new InvalidOperationException("stop failed"),
            () => started = true));

        Assert.False(started);
    }
}
