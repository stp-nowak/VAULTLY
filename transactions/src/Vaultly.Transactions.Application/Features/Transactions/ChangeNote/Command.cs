using Vaultly.Core.Messaging;

namespace Vaultly.Transactions.Application.Features.Transactions.ChangeNote;

/// <summary>Changes only the note, also of an imported transaction.</summary>
public sealed record ChangeNoteCommand(Guid OwnerId, Guid TransactionId, string? Note) : ICommand;
