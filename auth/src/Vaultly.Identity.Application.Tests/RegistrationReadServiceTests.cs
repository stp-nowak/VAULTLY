using Microsoft.EntityFrameworkCore;

using NUnit.Framework;

using Vaultly.Identity.Domain.AuthorizationRequests;
using Vaultly.Identity.Domain.Registrations;
using Vaultly.Identity.Domain.Sessions;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Infrastructure.Persistence;
using Vaultly.Identity.Infrastructure.Registrations;

namespace Vaultly.Identity.Application.Tests;

[TestFixture]
public sealed class RegistrationReadServiceTests
{
    private static readonly DateTimeOffset Now = new(2025, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly TokenHash Hash = new("hash:link");

    [Test]
    public async Task FindPendingAsync_ReturnsTheEmailOfAPendingLink()
    {
        await using var dbContext = CreateDbContext();
        await AddRegistrationAsync(dbContext, expiresAt: Now.AddMinutes(10));

        var found = await new RegistrationReadService(dbContext).FindPendingAsync(Hash, Now, CancellationToken.None);

        Assert.That(found!.Email, Is.EqualTo("ada@example.com"));
    }

    [Test]
    public async Task FindPendingAsync_ForAnExpiredLink_ReturnsNull()
    {
        await using var dbContext = CreateDbContext();
        await AddRegistrationAsync(dbContext, expiresAt: Now.AddMinutes(10));

        var found = await new RegistrationReadService(dbContext).FindPendingAsync(Hash, Now.AddMinutes(10), CancellationToken.None);

        Assert.That(found, Is.Null);
    }

    [Test]
    public async Task FindPendingAsync_WhenTheEmailAlreadyHasAnAccount_ReturnsNull()
    {
        await using var dbContext = CreateDbContext();
        await AddRegistrationAsync(dbContext, expiresAt: Now.AddMinutes(10));
        dbContext.Users.Add(User.Create(new EmailAddress("ada@example.com"), new PersonName("Ada"), emailVerified: true, Now));
        await dbContext.SaveChangesAsync();

        var found = await new RegistrationReadService(dbContext).FindPendingAsync(Hash, Now, CancellationToken.None);

        Assert.That(found, Is.Null);
    }

    [Test]
    public async Task FindPendingAsync_ForAnUnknownLink_ReturnsNull()
    {
        await using var dbContext = CreateDbContext();

        var found = await new RegistrationReadService(dbContext).FindPendingAsync(Hash, Now, CancellationToken.None);

        Assert.That(found, Is.Null);
    }

    private static async Task AddRegistrationAsync(IdentityDbContext dbContext, DateTimeOffset expiresAt)
    {
        dbContext.Registrations.Add(Registration.Start(new EmailAddress("ada@example.com"), AuthorizationRequestId.New(), Hash, Now.AddMinutes(-1), expiresAt));
        await dbContext.SaveChangesAsync();
    }

    private static IdentityDbContext CreateDbContext()
        => new(new DbContextOptionsBuilder<IdentityDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options);
}
