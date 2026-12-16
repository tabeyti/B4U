using B4U.Core.Models;
using B4U.Perforce;

namespace B4U.Tests;

public sealed class PerforceResolveExtensionTests
{
    [Theory]
    [InlineData(ResolveAction.Safe, "-as")]
    [InlineData(ResolveAction.Auto, "-am")]
    [InlineData(ResolveAction.ForceMerge, "-af")]
    [InlineData(ResolveAction.AcceptYours, "-ay")]
    [InlineData(ResolveAction.AcceptTheirs, "-at")]
    public void ResolveActionToFlag_MapsExpectedFlags(ResolveAction action, string expectedFlag)
    {
        string actual = PerforceServiceExtensions.ResolveActionToFlag(action);

        Assert.Equal(expectedFlag, actual);
    }

}
