using System.Threading.Channels;

namespace LoginServer.Email;

public record EmailMessage(string To, string Subject, string Body);

public interface IEmailQueue
{
    void Enqueue(EmailMessage message);
}

public interface IEmailTransport
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}

/// <summary>
/// Sends email in the background, so a slow mail server doesn't hold up pages or reveal, through timing,
/// whether an address is registered. Queued messages are lost if the process stops.
/// </summary>
public class EmailQueue(IEmailTransport transport, ILogger<EmailQueue> logger) : BackgroundService, IEmailQueue
{
    private readonly Channel<EmailMessage> _messages = Channel.CreateBounded<EmailMessage>(1000);

    public void Enqueue(EmailMessage message)
    {
        if (!_messages.Writer.TryWrite(message))
        {
            logger.LogError("Email queue is full; dropped a message with subject {Subject}", message.Subject);
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var message in _messages.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await transport.SendAsync(message, stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Could not send an email with subject {Subject}", message.Subject);
            }
        }
    }
}
