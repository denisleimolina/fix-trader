using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using QuickFix;
using QuickFix.Fields;
using QuickFix.FIX44;
using Message = QuickFix.Message;

namespace Trading.Client.Infrastructure;

public class FixClientApplication : MessageCracker, IApplication
{
    private readonly ConcurrentDictionary<string, (TaskCompletionSource<Message> tcs, long startTime)>
        _pendingRequests = new();

    private readonly Histogram<double> _orderLatency;
    private readonly Counter<long> _orderSuccess;
    private readonly Counter<long> _orderError;
    private double _latencyMinMs = double.PositiveInfinity;
    private double _latencyMaxMs = 0.0;
    private readonly object _latencyLock = new();

    public FixClientApplication()
    {
        var meter = new Meter("Trading.Client");
        _orderLatency = meter.CreateHistogram<double>("order_latency", "ms", "Latência das ordens (T2-T1)");
        _orderSuccess = meter.CreateCounter<long>("order_success", "count", "Ordens processadas com sucesso.");
        _orderError = meter.CreateCounter<long>("order_error", "count", "Ordens com erro.");
        meter.CreateObservableGauge("order_latency_min_ms",
            () => new Measurement<double>(double.IsInfinity(_latencyMinMs) ? 0.0 : _latencyMinMs),
            description: "Latência minima observada (ms)");
        meter.CreateObservableGauge("order_latency_max_ms",
            () => new Measurement<double>(double.IsInfinity(_latencyMaxMs) ? 0.0 : _latencyMaxMs),
            description: "Latência máxima observada (ms)");
    }

    public void ToAdmin(Message message, SessionID sessionId) { }

    public void FromAdmin(Message message, SessionID sessionId) { }

    public void ToApp(Message message, SessionID sessionId) { }

    public void FromApp(Message message, SessionID sessionId)
    {
        Crack(message, sessionId);
    }

    public void OnCreate(SessionID sessionId) { }

    public void OnLogon(SessionID sessionId) { }

    public void OnLogout(SessionID sessionId) { }

    public void OnMessage(ExecutionReport message, SessionID sessionId)
    {
        if (_pendingRequests.TryRemove(message.ClOrdID.Value, out var entry))
        {
            var elapsed = (double)(Stopwatch.GetTimestamp() - entry.startTime) * 1000 / Stopwatch.Frequency;
            _orderLatency.Record(elapsed);
            lock (_latencyLock)
            {
                if (elapsed < _latencyMinMs) _latencyMinMs = elapsed;
                if (elapsed > _latencyMaxMs) _latencyMaxMs = elapsed;
            }

            if (message.OrdStatus.Value == OrdStatus.REJECTED)
            {
                _orderError.Add(1);
            }
            else
            {
                _orderSuccess.Add(1);
            }

            entry.tcs.SetResult(message);
        }
    }

    public void OnMessage(OrderCancelReject message, SessionID sessionId)
    {
        if (_pendingRequests.TryRemove(message.ClOrdID.Value, out var entry))
        {
            var elapsed = (double)(Stopwatch.GetTimestamp() - entry.startTime) * 1000 / Stopwatch.Frequency;
            _orderLatency.Record(elapsed);
            lock (_latencyLock)
            {
                if (elapsed < _latencyMinMs) _latencyMinMs = elapsed;
                if (elapsed > _latencyMaxMs) _latencyMaxMs = elapsed;
            }

            _orderError.Add(1);

            entry.tcs.SetResult(message);
        }
    }

    public async Task<Message> SendOrderAndWaitResponse(Message message, SessionID sessionId,
        string clOrdId)
    {
        var tcs = new TaskCompletionSource<Message>(TaskCreationOptions.RunContinuationsAsynchronously);
        var startTime = Stopwatch.GetTimestamp();
        _pendingRequests[clOrdId] = (tcs, startTime);

        if (!Session.SendToTarget(message, sessionId))
        {
            _pendingRequests.TryRemove(clOrdId, out _);
            _orderError.Add(1);
            throw new Exception("Failed to send FIX message");
        }

        try
        {
            return await tcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
        catch (TimeoutException)
        {
            _pendingRequests.TryRemove(clOrdId, out _);
            _orderError.Add(1);
            throw;
        }
    }
}