using Microsoft.Extensions.Options;

using Moq;

using NUnit.Framework;

using Serilog;
using Serilog.Core;
using Serilog.Events;

using Vaultly.Identity.Application.Email;
using Vaultly.Identity.Domain.Users;
using Vaultly.Identity.Infrastructure.Email;

namespace Vaultly.Identity.Application.Tests;

[TestFixture]
public sealed class EmailDeliveryServiceTests
{
    private const string SecretLink = "https://login.test/reset-password?token=secret";

    private static readonly EmailMessage Mail = new(new EmailAddress("ada@example.com"), "Reset your Vaultly password", SecretLink, SecretLink);

    private Mock<IEmailSender> _sender = null!;
    private RecordingSink _log = null!;

    [SetUp]
    public void SetUp()
    {
        _sender = new Mock<IEmailSender>();
        _log = new RecordingSink();
    }

    [Test]
    public async Task Deliver_WhenSmtpIsConfigured_SendsTheMail()
    {
        await CreateService(new SmtpOptions { Host = "smtp.test" }).DeliverAsync(Mail, CancellationToken.None);

        _sender.Verify(x => x.SendAsync(Mail, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task Deliver_WithoutSmtp_SendsNothingAndLogsNoSecret()
    {
        await CreateService(new SmtpOptions()).DeliverAsync(Mail, CancellationToken.None);

        _sender.Verify(x => x.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>()), Times.Never);
        Assert.That(_log.Rendered, Has.Some.Contains("not configured"));
        Assert.That(_log.Logged, Has.All.Not.Contains("secret"));
    }

    [Test]
    public async Task Deliver_WhenSendingFails_LogsTheFailureWithoutTheBodyAndKeepsGoing()
    {
        _sender.Setup(x => x.SendAsync(It.IsAny<EmailMessage>(), It.IsAny<CancellationToken>())).ThrowsAsync(new IOException("connection refused"));

        await CreateService(new SmtpOptions { Host = "smtp.test" }).DeliverAsync(Mail, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(_log.Events.Single(x => x.Level == LogEventLevel.Error).Exception, Is.InstanceOf<IOException>());
            Assert.That(_log.Logged, Has.All.Not.Contains("secret"));
        });
    }

    [Test]
    public async Task Deliver_WhenSmtpIsConfigured_LogsOnlyTheSubject()
    {
        await CreateService(new SmtpOptions { Host = "smtp.test" }).DeliverAsync(Mail, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(_log.Rendered, Has.Some.Contains("Reset your Vaultly password"));
            Assert.That(_log.Logged, Has.All.Not.Contains("secret").And.All.Not.Contains("ada@example.com"));
        });
    }

    [Test]
    public void Queue_HandsMailsToTheReader()
    {
        var queue = new ChannelEmailQueue(new LoggerConfiguration().CreateLogger());

        queue.Enqueue(Mail);

        Assert.That(queue.Reader.TryRead(out var read) ? read : null, Is.SameAs(Mail));
    }

    private EmailDeliveryService CreateService(SmtpOptions options)
        => new(
            new ChannelEmailQueue(new LoggerConfiguration().CreateLogger()),
            _sender.Object,
            Microsoft.Extensions.Options.Options.Create(options),
            new LoggerConfiguration().MinimumLevel.Verbose().WriteTo.Sink(_log).CreateLogger());

    private sealed class RecordingSink : ILogEventSink
    {
        public List<LogEvent> Events { get; } = [];

        public IEnumerable<string> Rendered => Events.Select(x => x.RenderMessage());

        /// <summary>The rendered messages and every structured property, as log sinks would store them.</summary>
        public IEnumerable<string> Logged => Rendered.Concat(Events.SelectMany(x => x.Properties.Values.Select(v => v.ToString())));

        public void Emit(LogEvent logEvent) => Events.Add(logEvent);
    }
}
