namespace Our.Umbraco.MailQueue.Delivery;

internal static class RetrySchedule
{
    /// <summary>The first delay, doubled for every failure after the first, up to the maximum.</summary>
    public static TimeSpan GetDelay(int failures, TimeSpan initial, TimeSpan maximum)
    {
        if (initial <= TimeSpan.Zero || maximum <= TimeSpan.Zero)
        {
            // A configuration mistake must not turn into a loop that hammers the mail server.
            return TimeSpan.FromMinutes(1);
        }

        // 2^30 minutes is far beyond any maximum, and stopping there keeps the arithmetic in range.
        double ticks = initial.Ticks * Math.Pow(2, Math.Clamp(failures - 1, 0, 30));
        return ticks >= maximum.Ticks ? maximum : TimeSpan.FromTicks((long)ticks);
    }
}
