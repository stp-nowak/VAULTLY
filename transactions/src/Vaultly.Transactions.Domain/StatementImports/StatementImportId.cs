namespace Vaultly.Transactions.Domain.StatementImports;

public readonly record struct StatementImportId(Guid Value)
{
    public static StatementImportId New() => new(Guid.NewGuid());

    public override string ToString() => Value.ToString();
}
