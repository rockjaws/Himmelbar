using System.Text.Json.Serialization;

namespace Himmelbar.Shared.Enums;

/// <summary>
/// The role of a staff member (enum StaffRole in the class diagram).
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<StaffRole>))]
public enum StaffRole
{
    Owner = 0,
    Bartender = 1,
    Kitchen = 2
}
