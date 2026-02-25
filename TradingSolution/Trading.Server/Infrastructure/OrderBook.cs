using System.Collections.Concurrent;
using Trading.Common.Domain;

namespace Trading.Server.Infrastructure;

public class OrderBook : IOrderBook
{
    private readonly ConcurrentDictionary<string, Order> _orders = new();

    public bool AddOrder(Order order, out string errorMessage)
    {
        errorMessage = string.Empty;
        
        //validations
        if (order.Symbol != "PETR4" && order.Symbol != "VALE3")
        {
            errorMessage = "Symbol invalid ";
            return false;
        }

        if (order.Quantity <= 0 || order.Quantity >= 100000)
        {
            errorMessage = "Quantity invalid";
            return false;
        }

        if (order.Price <= 0 || order.Price >= 1000 || (order.Price * 100) % 1 != 0)
        {
            errorMessage = "Price invalid ";
            return false;
        }

        if (!_orders.TryAdd(order.ClOrdId, order))
        {
            errorMessage = "Order ID already exists";
            return false;
        }
        
        return true;
    }

    public bool CancelOrder(string clOrdId)
    {
        return _orders.TryRemove(clOrdId, out _);
    }

    public IEnumerable<OrderSnapshotDto> GetSnapshot()
    {
        return _orders.Values
            .OrderBy(o => o.Symbol)
            .ThenBy(o => o.Side)
            .ThenBy(o => o.Price)
            .ThenBy(o => o.CreatedAt)
            .Select(o => new OrderSnapshotDto(
                o.Symbol,
                o.Side.ToString(),
                o.Quantity,
                o.Price
            ));
    }
}

