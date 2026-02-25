namespace Trading.Common.Domain;

public enum Side
{
    Buy = '1',
    Sell = '2'
}

public record Order(
    string ClOrdId,
    string Symbol,
    Side Side,
    int Quantity,
    decimal Price,
    DateTime CreatedAt
);

public record OrderSnapshotDto(
    string Symbol,
    string Side,
    int Quantity,
    decimal Price
);
public interface IOrderBook
{
    bool AddOrder(Order order, out string errorMessage);
    bool CancelOrder(string clOrdId);
    IEnumerable<OrderSnapshotDto> GetSnapshot();
}
    