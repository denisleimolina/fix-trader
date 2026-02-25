using System.Diagnostics;
using System.Diagnostics.Metrics;
using QuickFix;
using QuickFix.Fields;
using QuickFix.FIX44;
using Trading.Common.Domain;
using Message = QuickFix.Message;
using Side = QuickFix.Fields.Side;

namespace Trading.Server.Infrastructure;

public class FixServerApplication : MessageCracker, IApplication
{
    private readonly IOrderBook _orderBook;
    private readonly Histogram<double> _processLatency;
    private readonly Counter<long> _orderAccepted;
    private readonly Counter<long> _orderRejected;
    private readonly Counter<long> _cancelRejected;
    private readonly Counter<long> _cancelAccepted;

    public FixServerApplication(IOrderBook orderBook)
    {
        _orderBook = orderBook;
        var meter = new Meter("Trading.Server");
        _processLatency = meter.CreateHistogram<double>("server_process_latency", "ms", "Tempo de processamento no servidor por mensagem FIX");
        _orderAccepted = meter.CreateCounter<long>("server_order_accepted", unit: "count", description: "Ordens aceitas");
        _orderRejected = meter.CreateCounter<long>("server_order_rejected", unit: "count", description: "Ordens rejeitadas");
        _cancelAccepted = meter.CreateCounter<long>("server_cancel_accepted", unit: "count", description: "Cancelamentos aceitos");
        _cancelRejected = meter.CreateCounter<long>("server_cancel_rejected", unit: "count", description: "cancelamentos rejeitados");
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

    public void OnMessage(NewOrderSingle message, SessionID sessionId)
    {
        var start = Stopwatch.GetTimestamp();
        var symbol = message.Symbol.Value;
        var side = message.Side.Value == Side.BUY ? Common.Domain.Side.Buy : Common.Domain.Side.Sell;
        var quantity = (int)message.OrderQty.Value;
        var price = message.Price.Value;
        var clOrdId = message.ClOrdID.Value;
        
        var order = new Order(clOrdId, symbol, side, quantity, price, DateTime.UtcNow);

        if (_orderBook.AddOrder(order, out var errorMessage))
        {
            var response = new ExecutionReport(
                new OrderID(Guid.NewGuid().ToString()),
                new ExecID(Guid.NewGuid().ToString()),
                new ExecType(ExecType.TRADE),
                new OrdStatus(OrdStatus.FILLED),
                message.Symbol,
                message.Side,
                new LeavesQty(0),
                new CumQty(message.OrderQty.Value),
            new AvgPx(message.Price.Value))
            {
                ClOrdID = message.ClOrdID
            };

            _orderAccepted.Add(1);
            var elapsed = (double)(Stopwatch.GetTimestamp() - start) * 1000 / Stopwatch.Frequency;
            _processLatency.Record(elapsed, new KeyValuePair<string, object?>("type", "new_order"));
            Session.SendToTarget(response, sessionId);
        }
        else
        {
            // ✅ Fixed: respond with ExecutionReport(REJECTED) instead of OrderCancelReject
            var reject = new ExecutionReport(
                new OrderID("NONE"),
                new ExecID(Guid.NewGuid().ToString()),
                new ExecType(ExecType.REJECTED),
                new OrdStatus(OrdStatus.REJECTED),
                message.Symbol,
                message.Side,
                new LeavesQty(0),
                new CumQty(0),
                new AvgPx(0))
            {
                ClOrdID = message.ClOrdID,
                Text = new Text(errorMessage)
            };

            _orderRejected.Add(1);
            var elapsed = (double)(Stopwatch.GetTimestamp() - start) * 1000 / Stopwatch.Frequency;
            _processLatency.Record(elapsed, new KeyValuePair<string, object?>("type", "new_order"));
            Session.SendToTarget(reject, sessionId);
        }
    }

    public void OnMessage(OrderCancelRequest message, SessionID sessionId)
    {
        var start = Stopwatch.GetTimestamp();
        if (_orderBook.CancelOrder(message.OrigClOrdID.Value))
        {
            var response = new ExecutionReport(
                new OrderID(Guid.NewGuid().ToString()),
                new ExecID(Guid.NewGuid().ToString()),
                new ExecType(ExecType.CANCELLED),
                new OrdStatus(OrdStatus.CANCELED),
                message.Symbol,
                message.Side,
                new LeavesQty(0),
                new CumQty(0),
                new AvgPx(0))
            {
                ClOrdID = message.ClOrdID,
                OrigClOrdID = message.OrigClOrdID
            };

            _cancelAccepted.Add(1);
            var elapsed = (double)(Stopwatch.GetTimestamp() - start) * 1000 / Stopwatch.Frequency;
            _processLatency.Record(elapsed, new KeyValuePair<string, object?>("type", "cancel"));
            Session.SendToTarget(response, sessionId);
        }
        else
        {
            var reject = new OrderCancelReject(
                new OrderID("NONE"),
                message.ClOrdID,
                message.OrigClOrdID,
                new OrdStatus(OrdStatus.REJECTED),
                new CxlRejResponseTo(CxlRejResponseTo.ORDER_CANCEL_REQUEST))
            {
                CxlRejReason = new CxlRejReason(CxlRejReason.UNKNOWN_ORDER)
            };

            _cancelRejected.Add(1);
            var elapsed = (double)(Stopwatch.GetTimestamp() - start) * 1000 / Stopwatch.Frequency;
            _processLatency.Record(elapsed, new KeyValuePair<string, object?>("type", "new_cancel"));
            Session.SendToTarget(reject, sessionId);            
        }    
    }
}