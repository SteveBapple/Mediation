namespace Meditation;

/// <summary>
/// Represents a promise interface for defining request types.
/// </summary>
public interface IRequest
{
}

/// <summary>
/// Represents a promise interface for defining request types.
/// </summary>
public interface IRequest<out TResponse> : IRequest
{
}