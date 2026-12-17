namespace Vaultly.Accounts.PublicTypes.Commands;

/// <summary>Reply to <see cref="PostStatement"/>: nothing of the step was applied.</summary>
public sealed record StatementDeclined(Guid StepId, Guid ImportId, DeclineReason Reason);
