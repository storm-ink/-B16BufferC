namespace B16BufferC.Core.StateMachines;

/// <summary>
/// SC State 状态机: INIT(1)→PAUSED(2)⇄AUTO(3) 经由 PAUSING(4)
/// </summary>
public static class ScStateMachine
{
    private static readonly HashSet<(SCState, SCState)> ValidTransitions = new()
    {
        (SCState.INIT, SCState.PAUSED),
        (SCState.PAUSED, SCState.AUTO),
        (SCState.AUTO, SCState.PAUSING),
        (SCState.PAUSING, SCState.PAUSED),
        (SCState.PAUSED, SCState.PAUSING),
        (SCState.PAUSING, SCState.AUTO),
    };

    /// <summary>检查状态跳转是否合法</summary>
    public static bool CanTransition(SCState from, SCState to) =>
        from == to || ValidTransitions.Contains((from, to));
}
