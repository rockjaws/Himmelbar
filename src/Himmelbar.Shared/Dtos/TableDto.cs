using Himmelbar.Shared.Enums;

namespace Himmelbar.Shared.Dtos;

/// <summary>A table in the bar. QrCode is the value encoded in the table's QR code (e.g. "terrace-04").</summary>
public record TableDto(int Id, int TableNumber, TableArea Area, int SeatCount, bool IsOpen, string QrCode);
