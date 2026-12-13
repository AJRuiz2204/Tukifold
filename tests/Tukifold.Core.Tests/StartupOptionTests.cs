using Tukifold.Core.Settings;

namespace Tukifold.Core.Tests;

public sealed class StartupOptionTests
{
    [Theory]
    [InlineData(StartupStatus.Enabled, true, true)]
    [InlineData(StartupStatus.Disabled, false, true)]
    [InlineData(StartupStatus.DisabledByUser, false, false)]
    [InlineData(StartupStatus.DisabledByPolicy, false, false)]
    [InlineData(StartupStatus.EnabledByPolicy, true, false)]
    [InlineData(StartupStatus.NotPackaged, false, false)]
    [InlineData(StartupStatus.Unavailable, false, false)]
    public void For_ShowsWhatWindowsAllows(StartupStatus status, bool isOn, bool canChange)
    {
        Assert.Equal(new StartupOption(isOn, canChange), StartupOption.For(status));
    }
}
