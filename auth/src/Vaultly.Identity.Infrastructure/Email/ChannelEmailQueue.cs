using System.Threading.Channels;

using Serilog;

using Vaultly.Identity.Application.Email;

namespace Vaultly.Identity.Infrastructure.Email;

/// <summary>
/// In-memory queue drained by <see cref="EmailDeliveryService"/>. Mails still queued when the process stops are
/// lost; for reset links that is acceptable, the user asks again.
/// </summary>
internal sealed class ChannelEmailQueue(ILogger logger) : IEmailQueue
{
    private const int Capacity = 1000;

    private readonly Channel<EmailMessage> _channel = Channel.CreateBounded<EmailMessage>(
        new BoundedChannelOptions(Capacity) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true });

    private readonly ILogger _logger = logger.ForContext<ChannelEmailQueue>();

    public ChannelReader<EmailMessage> Reader => _channel.Reader;

    public void Enqueue(EmailMessage message)
    {
        if (!_channel.Writer.TryWrite(message))
        {
            _logger.Error("Email queue is full, dropped the email {Subject}", message.Subject);
        }
    }
}
