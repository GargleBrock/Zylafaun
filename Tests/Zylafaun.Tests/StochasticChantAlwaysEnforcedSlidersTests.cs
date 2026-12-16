using Xunit;
using Zylafaun.Services.Infrastructure.StochasticChant.Core;

namespace Zylafaun.Tests;

public class StochasticChantAlwaysEnforcedSlidersTests
{
    [Fact]
    public void HardConstraints_DefaultConfig_AreEnabled()
    {
        var config = StochasticChantConfig.CreateDefault();

        Assert.True(config.HardRejectAmbitusViolation);
        Assert.True(config.HardRejectMaxRepeatRunExceeded);
        Assert.True(config.HardRejectMaxLeapSizeExceeded);
        Assert.True(config.HardRejectForbiddenDegrees);
        Assert.True(config.HardRejectUnreachableCadence);
    }
}
