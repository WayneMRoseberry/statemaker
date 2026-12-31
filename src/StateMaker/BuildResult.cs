namespace StateMaker;

/// <summary>
/// A state machine and the limits that cut it short, from
/// <see cref="StateMachineBuilder.BuildWithReport"/>. When both flags are false, the machine
/// is complete, even if its size or depth equals a limit.
/// </summary>
/// <param name="StateMachine">The machine that was built.</param>
/// <param name="MaxStatesReached">A rule produced a new state that was left out because of
/// <see cref="BuilderConfig.MaxStates"/>.</param>
/// <param name="MaxDepthReached">A state at <see cref="BuilderConfig.MaxDepth"/> had a rule
/// that could still be applied.</param>
public sealed record BuildResult(StateMachine StateMachine, bool MaxStatesReached, bool MaxDepthReached);
