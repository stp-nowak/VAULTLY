using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

using Serilog;

using Vaultly.Identity.Application.Email;

namespace Vaultly.Identity.Infrastructure.Email;

internal sealed class EmailDeliveryService(
    ChannelEmailQueue queue,
    IEmailSender sender,
    IOptions<SmtpOptions> options,
    ILogger logger) : BackgroundService
{
    private readonly ChannelEmailQueue _queue = queue;
    private readonly IEmailSender _sender = sender;
    private readonly SmtpOptions _options = options.Value;
    private readonly ILogger _logger = logger.ForContext<EmailDeliveryService>();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var message in _queue.Reader.ReadAllAsync(stoppingToken))
        {
            await DeliverAsync(message, stoppingToken);
        }
    }

    internal async Task DeliverAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        if (!_options.IsConfigured)
        {
            _logger.Warning("Email not sent, SMTP is not configured: {Message}", message);
            return;
        }

        try
        {
            await _sender.SendAsync(message, cancellationToken);
            _logger.Information("Sent {Message}", message);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Only the message's ToString: its body holds secrets such as reset links.
            _logger.Error(ex, "Failed to send {Message}", message);
        }
    }
}
