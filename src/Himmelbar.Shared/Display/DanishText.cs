using System.Globalization;
using Himmelbar.Shared.Enums;

namespace Himmelbar.Shared.Display;

/// <summary>
/// Danish display texts for enums, amounts and timestamps.
/// The code uses English names (traceability to the class diagram), while all user-facing text
/// must be Danish (Definition of Done: "Sprog og konsistens").
/// </summary>
public static class DanishText
{
    public static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("da-DK");

    // Time zone of the bar in Silkeborg. Falls back to the machine's local time if it is not installed.
    private static readonly TimeZoneInfo BarTimeZone = FindBarTimeZone();

    public static string For(OrderStatus status) => status switch
    {
        OrderStatus.Received => "Modtaget",
        OrderStatus.Preparing => "Under tilberedning",
        OrderStatus.Ready => "Klar til servering",
        OrderStatus.Delivered => "Leveret",
        _ => status.ToString()
    };

    public static string For(TableArea area) => area switch
    {
        TableArea.Indoor => "Indendørs",
        TableArea.Rooftop => "Tagterrasse",
        _ => area.ToString()
    };

    public static string For(ProductCategory category) => category switch
    {
        ProductCategory.Cocktail => "Cocktail",
        ProductCategory.Mocktail => "Mocktail",
        ProductCategory.Beer => "Øl",
        ProductCategory.Wine => "Vin",
        ProductCategory.Snack => "Snacks/Mad",
        _ => category.ToString()
    };

    public static string For(StaffRole role) => role switch
    {
        StaffRole.Owner => "Ejer",
        StaffRole.Bartender => "Bartender",
        StaffRole.Kitchen => "Køkken",
        _ => role.ToString()
    };

    /// <summary>Formats an amount as "95,00 kr."</summary>
    public static string Price(decimal amount) => amount.ToString("C", Culture);

    /// <summary>Converts a UTC timestamp to the bar's local time.</summary>
    public static DateTime ToBarTime(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), BarTimeZone);

    /// <summary>Formats a UTC timestamp as "07-12-2026 21:34".</summary>
    public static string DateAndTime(DateTime utc) => ToBarTime(utc).ToString("dd-MM-yyyy HH:mm", Culture);

    /// <summary>Formats a UTC timestamp as "21:34".</summary>
    public static string Time(DateTime utc) => ToBarTime(utc).ToString("HH:mm", Culture);

    private static TimeZoneInfo FindBarTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Europe/Copenhagen");
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            return TimeZoneInfo.Local;
        }
    }
}
