namespace PropertyBooking.Api.Common;

public static class DateTimeExtensions
{
    /// <summary>
    /// Normalises an incoming DateTime to UTC.
    /// Values with an offset (parsed as Local) are converted; values with no
    /// offset (Unspecified) are treated as already being UTC.
    /// </summary>
    public static DateTime ToUtc(this DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };
}
