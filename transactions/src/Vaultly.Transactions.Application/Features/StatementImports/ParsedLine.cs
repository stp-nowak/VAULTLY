using Vaultly.Transactions.Domain.Transactions;

namespace Vaultly.Transactions.Application.Features.StatementImports;

/// <param name="Currency">As spelled in the file.</param>
public sealed record ParsedLine(StatementLine Line, string Currency);
