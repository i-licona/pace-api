namespace Pace.Application.Athletes;

public enum RevisionState { Missing, Invalid, NonMatching, Exact }
public readonly record struct RevisionCondition(RevisionState State, Guid? ExpectedVersion = null);
