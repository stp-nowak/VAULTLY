using Vaultly.Accounts.Domain.Accounts;
using Vaultly.Accounts.Domain.Postings;
using Vaultly.Accounts.PublicTypes.Commands;
using Vaultly.Core;
using Vaultly.Core.Amounts;
using Vaultly.Core.Messaging;

namespace Vaultly.Accounts.Application.Features.Postings.PostStatement;

public sealed class PostStatementHandler(IAccountRepository accounts, IPostingRepository postings, IUnitOfWork unitOfWork)
    : ICommandHandler<PostStatementCommand, DeclineReason?>
{
    public async Task<DeclineReason?> Handle(PostStatementCommand request, CancellationToken cancellationToken)
    {
        var account = await accounts.GetAsync(new AccountId(request.AccountId), new OwnerId(request.OwnerId), cancellationToken);
        if (account is null)
        {
            return DeclineReason.AccountNotFound;
        }

        var known = (await postings.GetAsync([.. request.Items.Select(item => new TransactionId(item.TransactionId))], cancellationToken))
            .ToDictionary(posting => posting.Id);
        if (known.Values.Any(posting => posting.HasApplied(request.StepId)))
        {
            return null;
        }

        if (known.Values.Any(posting => posting.AccountId != account.Id))
        {
            return DeclineReason.AccountNotFound;
        }

        if (new Currency(request.Currency) != account.Currency)
        {
            return DeclineReason.CurrencyMismatch;
        }

        if (account.IsClosed)
        {
            return DeclineReason.AccountClosed;
        }

        foreach (var item in request.Items)
        {
            var id = new TransactionId(item.TransactionId);
            if (!known.TryGetValue(id, out var posting))
            {
                posting = Posting.Start(id, account.Id);
                postings.Add(posting);
            }

            Apply(request, item, posting, account);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return null;
    }

    private static void Apply(PostStatementCommand request, StatementItem item, Posting posting, Account account)
    {
        var previousEffect = posting.Effect;
        if (request.Operation == StatementPostingOperation.Revert)
        {
            posting.Delete(request.StepId);
        }
        else
        {
            posting.Book(new Money(item.Amount, account.Currency).Amount, item.BookedOn, request.StepId);
        }

        if (account.IsBeforeOpening(posting.BookedOn))
        {
            account.ExtendHistory(previousEffect, posting.Effect);
        }
        else
        {
            account.ApplyPosting(previousEffect, posting.Effect);
        }
    }
}
