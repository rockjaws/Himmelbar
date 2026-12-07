using System.Text.Json.Serialization;

namespace Himmelbar.Shared.Enums;

/// <summary>
/// The kinds of manual stock adjustment staff can register (Should Have "Manuel lagerregulering").
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<StockAdjustmentType>))]
public enum StockAdjustmentType
{
    /// <summary>A delivery arrived: the quantity is added to stock.</summary>
    Delivery = 0,

    /// <summary>Shrinkage or waste (spilled, broken, expired): the quantity is removed from stock.</summary>
    Waste = 1,

    /// <summary>A stock count: the counted quantity replaces the stock level in the system.</summary>
    Count = 2
}
