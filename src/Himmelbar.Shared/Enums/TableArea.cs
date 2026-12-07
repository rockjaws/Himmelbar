using System.Text.Json.Serialization;

namespace Himmelbar.Shared.Enums;

/// <summary>
/// Where a table is located (enum TableArea in the class diagram): indoors or on the rooftop terrace.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<TableArea>))]
public enum TableArea
{
    Indoor = 0,
    Rooftop = 1
}
