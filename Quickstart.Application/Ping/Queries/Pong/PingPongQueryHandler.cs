using Meditation;

namespace Quickstart.Application.Ping.Queries.Pong;

public class PingPongQueryHandler : IHandler<PingPongQuery, string>
{
    public Task<string> HandleAsync(PingPongQuery request, CancellationToken cancellationToken)
    {
        return Task.FromResult($"Pong: {request.Ping}");
    }
}