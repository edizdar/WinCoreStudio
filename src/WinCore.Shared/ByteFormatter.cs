namespace WinCore.Shared;

public static class ByteFormatter
{
    private static readonly string[] SizeUnits = ["B", "KB", "MB", "GB", "TB"];

    public static string FormatBytes(long bytes)
    {
        if (bytes < 0) bytes = 0;
        double value = bytes;
        var unit = 0;
        while (value >= 1024.0 && unit < SizeUnits.Length - 1)
        {
            value /= 1024.0;
            unit++;
        }

        return unit == 0
            ? $"{value:0} {SizeUnits[unit]}"
            : $"{value:0.##} {SizeUnits[unit]}";
    }

    public static string FormatSpeed(double bytesPerSecond)
    {
        if (bytesPerSecond < 0 || double.IsNaN(bytesPerSecond) || double.IsInfinity(bytesPerSecond))
            bytesPerSecond = 0;

        double value = bytesPerSecond;
        var unit = 0;
        while (value >= 1024.0 && unit < SizeUnits.Length - 1)
        {
            value /= 1024.0;
            unit++;
        }

        return unit == 0
            ? $"{value:0} B/s"
            : $"{value:0.#} {SizeUnits[unit]}/s";
    }
}
