using MusicServiceApi.Enums;

namespace MusicServiceApi.Models;

public class Order
{
    public Guid OrderId { get; init; }
    public int UserId { get; set; }
    public OrderStatus Status { get; set; }
    public decimal TotalPrice { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime ReservationExpiresAt { get; set; }
}
