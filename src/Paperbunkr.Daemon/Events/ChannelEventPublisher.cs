using System.Threading.Channels;

namespace Paperbunkr.Daemon.Events;

public interface IEventPublisher
{
    void Publish(DaemonEvent daemonEvent);
}

public sealed class ChannelEventPublisher : IEventPublisher
{
    private readonly Channel<DaemonEvent> _channel = Channel.CreateUnbounded<DaemonEvent>(
        new UnboundedChannelOptions { SingleReader = true });

    public ChannelReader<DaemonEvent> Reader => _channel.Reader;

    public void Publish(DaemonEvent daemonEvent) => _channel.Writer.TryWrite(daemonEvent);

    public void Complete() => _channel.Writer.TryComplete();
}
