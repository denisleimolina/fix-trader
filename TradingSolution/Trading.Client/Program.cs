using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Metrics;
using QuickFix;
using QuickFix.Fields;
using QuickFix.FIX44;
using QuickFix.Logger;
using QuickFix.Store;
using QuickFix.Transport;
using Trading.Client.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<FixClientApplication>();
builder.Services.AddHttpClient();

builder.Services.AddOpenTelemetry()
    .WithMetrics(metrics => metrics
        .AddMeter("Trading.Client")
        .AddAspNetCoreInstrumentation()
        .AddHttpClientInstrumentation()
        .AddPrometheusExporter());

var app = builder.Build();

app.UseOpenTelemetryPrometheusScrapingEndpoint();

var fixApp = app.Services.GetRequiredService<FixClientApplication>();
var httpClientFactory = app.Services.GetRequiredService<IHttpClientFactory>();

//configura Fix

var settings = new SessionSettings("client.cfg");
var storeFactory = new FileStoreFactory(settings);
var logFactory = new FileLogFactory(settings);
var initiator = new SocketInitiator(fixApp, storeFactory, settings, logFactory);

app.Lifetime.ApplicationStarted.Register(() => initiator.Start());
app.Lifetime.ApplicationStopping.Register(() => initiator.Stop());

SessionID sessionId = new SessionID("FIX.4.4","CLIENT", "SERVER");

//primeira intarface - nova ordem
app.MapPost("/order", async (OrderRequest req) =>
{
    var nos = new NewOrderSingle(
            new ClOrdID(req.ClOrdId),
            new Symbol(req.Symbol),
            new Side(req.Side == "1" ? Side.BUY : Side.SELL),
            new TransactTime(DateTime.UtcNow),
            new OrdType(OrdType.LIMIT)
        );
    nos.OrderQty = new OrderQty(req.Quantity);
    nos.Price = new Price(req.Price);

    var response = await fixApp.SendOrderAndWaitResponse(nos, sessionId, req.ClOrdId);
    return Results.Ok(response.ToString());
});

//segunda intarface - cancelamento
app.MapDelete("/order/{clOrdId}", async (string clOrdId, [FromQuery] string symbol, [FromQuery] string side) =>
{
    var ocr = new OrderCancelRequest(
            new OrigClOrdID(clOrdId),
            new ClOrdID("C" + clOrdId),
            new Symbol(symbol),
            new Side(side == "1" ? Side.BUY : Side.SELL),
            new TransactTime(DateTime.UtcNow)
    );

    var response = await fixApp.SendOrderAndWaitResponse(ocr, sessionId, "C" + clOrdId);
    return Results.Ok(response.ToString());
});

//terceira intarface - snapshot
app.MapGet("/snapshot", async () =>
{
    var client = httpClientFactory.CreateClient();
    var response = await client.GetAsync("http://server:8080/snapshot");
    var content = await response.Content.ReadAsStringAsync();
    return Results.Content(content, "application/json");

});

app.Run();

public record OrderRequest(string ClOrdId, string Symbol, string Side, int Quantity, decimal Price);