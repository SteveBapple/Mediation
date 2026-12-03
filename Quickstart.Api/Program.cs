using Meditation;
using Quickstart.Application.Common.Interceptors;
using Quickstart.Application.Ping.Queries.Pong;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services.AddScoped<IInterceptor, ConsoleInterceptor>();
builder.Services.AddScoped<PingPongQueryHandler>();
builder.Services.AddScoped<IDispatcher, Dispatcher>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.MapGet("/ping", async (IDispatcher dispatcher, CancellationToken cancellationToken) =>
    {
        var response = await dispatcher.Dispatch(
            new PingPongQuery { Ping = "Ping" },
            cancellationToken);

        return Results.Ok(response);
    })
    .WithName("Ping");

app.Run();