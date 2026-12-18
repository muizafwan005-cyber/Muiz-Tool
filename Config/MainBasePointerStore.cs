using System;
using System.IO;
using System.Text.Json;

namespace RFTool.Config;

// Menyimpan Base Pointer utama ke disk agar tetap ada setelah aplikasi ditutup.
// Lokasi: %LocalAppData%\MuizTool\base-pointer.json
// (di luar folder aplikasi, jadi tidak hilang saat file aplikasi diganti/update)
internal sealed class MainBasePointerSettings
{
    public string ModuleName { get; set; } = "RF_Online.bin";
    public string Offset { get; set; } = "CA5BC0";
}

internal static class MainBasePointerStore
{
    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "MuizTool",
        "base-pointer.json");

    public static MainBasePointerSettings? Load()
    {
        try
        {
            if (!File.Exists(SettingsPath))
                return null;

            return JsonSerializer.Deserialize<MainBasePointerSettings>(
                File.ReadAllText(SettingsPath));
        }
        catch
        {
            return null;
        }
    }

    public static void Save(string moduleName, long offset)
    {
        string? directory = Path.GetDirectoryName(SettingsPath);

        if (string.IsNullOrWhiteSpace(directory))
            return;

        Directory.CreateDirectory(directory);

        string json = JsonSerializer.Serialize(
            new MainBasePointerSettings
            {
                ModuleName = moduleName,
                Offset = offset.ToString("X")
            },
            new JsonSerializerOptions { WriteIndented = true });

        File.WriteAllText(SettingsPath, json);
    }
}
