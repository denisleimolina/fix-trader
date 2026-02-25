using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Metrics;
using QuickFix;
using QuickFix.Logger;
using QuickFix.Store;
using Trading.Common.Domain;
using Trading.Server.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<IOrderBook, OrderBook>();
builder.Services.AddSingleton<FixServerApplication>();

builder.Services.AddOpenTelemetry()
    .WithMetrics(metrics => metrics
        .AddMeter("Trading.Server")
        .AddAspNetCoreInstrumentation()
        .AddPrometheusExporter());

var app = builder.Build();

app.UseOpenTelemetryPrometheusScrapingEndpoint();

var orderBook = app.Services.GetRequiredService<IOrderBook>();
var fixApp = app.Services.GetRequiredService<FixServerApplication>();

//configuracao Fix
var settings = new SessionSettings("server.cfg");
var storeFactory = new FileStoreFactory(settings);
var logFactory = new FileLogFactory(settings);
var acceptor = new ThreadedSocketAcceptor(fixApp, storeFactory, settings, logFactory);

app.Lifetime.ApplicationStarted.Register(() => acceptor.Start());
app.Lifetime.ApplicationStopping.Register(() => acceptor.Stop());


//terceira interface - Snapshot(rest/Json)
app.MapGet("/snapshot",() =>
{
    var snapshot = orderBook.GetSnapshot();
    return Results.Ok(snapshot);
});

app.Run();

