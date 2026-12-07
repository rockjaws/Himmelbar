using System.Text.Json.Serialization;

namespace Himmelbar.Shared.Enums;

/// <summary>
/// Progress of an order (enum OrderStatus in the class diagram).
/// The order of the values matters: an order may only move forward through these states.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<OrderStatus>))]
public enum OrderStatus
{
    Received = 0,
    Preparing = 1,
    Ready = 2,
    Delivered = 3
}
