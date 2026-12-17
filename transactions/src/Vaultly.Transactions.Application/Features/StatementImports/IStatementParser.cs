using Vaultly.Transactions.Domain.StatementImports;

namespace Vaultly.Transactions.Application.Features.StatementImports;

/// <summary>Reads the statement files of one bank.</summary>
public interface IStatementParser
{
    StatementFormat Format { get; }

    /// <summary>The statement, or <c>null</c> when the file is not in this format.</summary>
    /// <exception cref="InvalidStatementException">It is in this format but cannot be imported.</exception>
    ParsedStatement? Parse(byte[] file);
}
