namespace EventManagement.Application.Common;

public static class DateTimeExtensions
{
    /// <summary>Normalises any incoming DateTime to UTC (unspecified values are assumed to already be UTC).</summary>
    public static DateTime AsUtc(this DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };
}
