using System.Text.Json.Serialization;

namespace Himmelbar.Shared.Enums;

/// <summary>
/// The work station that prepares a product. Used to split the order overview by station
/// (user story "Ordreoverblik": "opdelt efter arbejdsstation").
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<Station>))]
public enum Station
{
    Bar = 0,
    Kitchen = 1
}

/// <summary>Which station prepares which product category, and which station a role works at.</summary>
public static class StationRules
{
    /// <summary>Snacks/food are made in the kitchen; every drink is made in the bar.</summary>
    public static Station For(ProductCategory category) =>
        category == ProductCategory.Snack ? Station.Kitchen : Station.Bar;

    /// <summary>
    /// The station a staff member sees by default: bartenders the bar, kitchen staff the kitchen,
    /// and owners everything (null).
    /// </summary>
    public static Station? DefaultFor(StaffRole role) => role switch
    {
        StaffRole.Bartender => Station.Bar,
        StaffRole.Kitchen => Station.Kitchen,
        _ => null
    };
}
