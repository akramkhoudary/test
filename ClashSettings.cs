using System.Text.Json;

namespace SmartClash;

public class ClashSettings
{
    public bool Enabled { get; set; } = true;
    public double ToleranceMm { get; set; } = 0;
    public int MaxElementsPerChange { get; set; } = 50;

    public static string Folder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SmartClash");

    // Read on every check, so edits apply without restarting Revit.
    public static ClashSettings Load()
    {
        var file = Path.Combine(Folder, "settings.json");
        try
        {
            if (File.Exists(file))
                return JsonSerializer.Deserialize<ClashSettings>(File.ReadAllText(file)) ?? new();
            Directory.CreateDirectory(Folder);
            File.WriteAllText(file, JsonSerializer.Serialize(new ClashSettings()));
        }
        catch (Exception) { /* bad or locked file: use defaults */ }
        return new();
    }
}
