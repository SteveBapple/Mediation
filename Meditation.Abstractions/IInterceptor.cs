namespace Meditation;

/// <summary>
/// Defines a contract for intercepting and handling behaviors during request execution and response processing.
/// </summary>
public interface IInterceptor
{
    /// <summary>
    /// Handles the interception and processing of a request asynchronously.
    /// </summary>
    /// <param name="request">The request object that needs to be intercepted and processed.</param>
    /// <returns>A task representing the asynchronous operation.</returns>
    Task OnRequestAsync(object request);

    /// <summary>
    /// Handles the interception and processing of a response asynchronously.
    /// </summary>
    /// <param name="request">The original request object related to the response.</param>
    /// <param name="response">
    /// The response object to be intercepted and processed. Can be null if not applicable or an exception was thrown.
    /// </param>
    /// <returns>A task representing the asynchronous operation.</returns>
    Task OnResponseAsync(object request, object? response);
}