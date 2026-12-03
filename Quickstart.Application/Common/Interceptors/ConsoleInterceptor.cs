using System.Text.Json;
using Meditation;

namespace Quickstart.Application.Common.Interceptors;

public class ConsoleInterceptor : IInterceptor
{
    public Task OnRequestAsync(object request)
    {
        Console.WriteLine($"Request: {JsonSerializer.Serialize(request)}");
        return Task.CompletedTask;
    }

    public Task OnResponseAsync(object request, object? response)
    {
        Console.WriteLine($"Response: {JsonSerializer.Serialize(response)}");
        return Task.CompletedTask;
    }
}