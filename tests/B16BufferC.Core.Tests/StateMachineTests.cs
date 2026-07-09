using B16BufferC.Core;
using B16BufferC.Core.StateMachines;
using Xunit;

namespace B16BufferC.Core.Tests;

public class ScStateMachineTests
{
    [Theory]
    [InlineData(SCState.INIT, SCState.PAUSED, true)]
    [InlineData(SCState.PAUSED, SCState.AUTO, true)]
    [InlineData(SCState.AUTO, SCState.PAUSED, false)] // must go via PAUSING
    [InlineData(SCState.AUTO, SCState.PAUSING, true)]
    [InlineData(SCState.PAUSING, SCState.PAUSED, true)]
    [InlineData(SCState.INIT, SCState.AUTO, false)]
    [InlineData(SCState.PAUSED, SCState.INIT, false)]
    [InlineData(SCState.AUTO, SCState.INIT, false)]
    [InlineData(SCState.INIT, SCState.INIT, true)]
    [InlineData(SCState.AUTO, SCState.AUTO, true)]
    public void CanTransition_ReturnsExpected(SCState from, SCState to, bool expected)
    {
        Assert.Equal(expected, ScStateMachine.CanTransition(from, to));
    }
}

public class CarrierStateMachineTests
{
    [Theory]
    [InlineData(CarrierState.INSTALLED, new[] { CarrierState.WAIT_IN, CarrierState.WAIT_OUT, CarrierState.TRANSFERRING })]
    [InlineData(CarrierState.WAIT_IN, new[] { CarrierState.STORED })]
    [InlineData(CarrierState.STORED, new[] { CarrierState.COMPLETED, CarrierState.ALTERNATE })]
    [InlineData(CarrierState.COMPLETED, new[] { CarrierState.WAIT_OUT })]
    public void GetNextStates_ReturnsExpected(CarrierState current, CarrierState[] expected)
    {
        var result = CarrierStateMachine.GetNextStates(current);
        Assert.Equal(expected.OrderBy(x => x), result.OrderBy(x => x));
    }
}
