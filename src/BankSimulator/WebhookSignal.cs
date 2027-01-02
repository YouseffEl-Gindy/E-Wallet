using System.Threading.Channels;

namespace EWallet.BankSimulator;

/// <summary>
/// Wakes up the <see cref="WebhookSender"/> when a new webhook is waiting. It is only in memory: the table knows what must be
/// sent, and the sender looks there when the app starts (TDR-008).
/// </summary>
internal sealed class WebhookSignal
{
    // Room for one: setting it again before the sender has looked changes nothing.
    private readonly Channel<bool> _channel = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

    public void Set() => _channel.Writer.TryWrite(true);

    public void Clear() => _channel.Reader.TryRead(out _);

    /// <summary>Until it is set. It stays set until <see cref="Clear"/>.</summary>
    public Task WaitAsync(CancellationToken cancellationToken) => _channel.Reader.WaitToReadAsync(cancellationToken).AsTask();
}
