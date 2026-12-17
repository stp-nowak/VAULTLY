namespace Vaultly.Accounts.PublicTypes.Commands;

/// <summary>Reply to <see cref="PostStatement"/>: the account reflects every transaction of the step.</summary>
public sealed record StatementPosted(Guid StepId, Guid ImportId);
