using System;
using System.Globalization;
using System.IO;

namespace RFTool.RFPrivate.Config;

internal static class RFPrivateBasePointerStore
{
    private const long DefaultOffset = 0x01F3B5F8;
    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "MuizTool",
        "rf-private-base-pointer.txt");

    public static long Load()
    {
        try
        {
            string value = File.ReadAllText(SettingsPath).Trim();
            if (long.TryParse(value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out long offset) &&
                offset > 0 && offset <= 0x7FFFFFFF)
                return offset;
        }
        catch { }
        return DefaultOffset;
    }

    public static void Save(long offset)
    {
        if (offset <= 0 || offset > 0x7FFFFFFF)
            throw new ArgumentOutOfRangeException(nameof(offset));

        string? directory = Path.GetDirectoryName(SettingsPath);
        if (string.IsNullOrWhiteSpace(directory)) return;
        Directory.CreateDirectory(directory);
        File.WriteAllText(SettingsPath, offset.ToString("X8", CultureInfo.InvariantCulture));
    }
}
