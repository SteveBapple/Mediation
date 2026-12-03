namespace Meditation;

/// <summary>
/// Represents a handler that processes a request of a specified type.
/// </summary>
/// <typeparam name="TRequest">The type of the request to handle. Must implement <see cref="IRequest"/>.</typeparam>
public interface IHandler<in TRequest>
where TRequest : IRequest
{
    /// <summary>
    /// Handles the specified request asynchronously.
    /// </summary>
    /// <param name="request">
    /// The request to handle. Must implement <see cref="IRequest"/> or <see cref="IRequest{TResponse}"/> depending on
    /// the context.
    /// </param>
    /// <param name="cancellationToken">A cancellation token used to observe cancellation requests while handling the operation.</param>
    /// <returns>A task representing the asynchronous operation, which may include a response if applicable.</returns>
    Task HandleAsync(TRequest request, CancellationToken cancellationToken);
}

/// <summary>
/// Represents a handler responsible for processing requests of a specified type and returning a response.
/// </summary>
/// <typeparam name="TRequest">
/// The type of the request to handle. Must implement <see cref="IRequest{TResponse}"/>.
/// </typeparam>
/// <typeparam name="TResponse">The type of the response produced after handling the request.</typeparam>
public interface IHandler<in TRequest, TResponse>
where TRequest : IRequest<TResponse>
{
    /// <summary>
    /// Processes the specified request asynchronously.
    /// </summary>
    /// <typeparam name="TRequest">
    /// The type of the request being handled. Must implement <see cref="IRequest"/>.
    /// </typeparam>
    /// <param name="request">The request to be processed.</param>
    /// <param name="cancellationToken">A cancellation token to observe while waiting for the task to complete.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    Task<TResponse> HandleAsync(TRequest request, CancellationToken cancellationToken);
}