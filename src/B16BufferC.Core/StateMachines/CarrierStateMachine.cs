namespace B16BufferC.Core.StateMachines;

/// <summary>Carrier 状态机: INSTALLED→过渡→STORED→COMPLETED/ALTERNATE</summary>
public static class CarrierStateMachine
{
    private static readonly Dictionary<CarrierState, CarrierState[]> Transitions = new()
    {
        [CarrierState.INSTALLED] = new[] { CarrierState.WAIT_IN, CarrierState.WAIT_OUT, CarrierState.TRANSFERRING },
        [CarrierState.WAIT_IN] = new[] { CarrierState.STORED },
        [CarrierState.WAIT_OUT] = new[] { CarrierState.INSTALLED },
        [CarrierState.TRANSFERRING] = new[] { CarrierState.STORED },
        [CarrierState.STORED] = new[] { CarrierState.COMPLETED, CarrierState.ALTERNATE },
        [CarrierState.COMPLETED] = new[] { CarrierState.WAIT_OUT },
        [CarrierState.ALTERNATE] = new[] { CarrierState.WAIT_OUT },
    };

    /// <summary>返回当前状态下的合法跳转目标</summary>
    public static CarrierState[] GetNextStates(CarrierState current) =>
        Transitions.TryGetValue(current, out var next) ? next : Array.Empty<CarrierState>();
}
