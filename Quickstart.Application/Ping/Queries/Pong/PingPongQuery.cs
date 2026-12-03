using Meditation;

namespace Quickstart.Application.Ping.Queries.Pong;

public class PingPongQuery : IRequest<string>
{
    public string Ping { get; set; }
}