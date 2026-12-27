using System.Text;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;

namespace SmartClash;

public record PendingCheck(Document Doc, List<Clash> Clashes, List<string> Notes, double ToleranceMm);

public static class FailureHandler
{
    public static readonly FailureDefinitionId Id = new(new Guid("C82F5A10-3E64-4B9D-9F27-6A1D0B48E7C3"));
    public static PendingCheck? Pending;
    public static readonly HashSet<string> Accepted = new(); // overrides, this session

    public static void OnFailures(object? sender, FailuresProcessingEventArgs e)
    {
        var accessor = e.GetFailuresAccessor();
        var ours = accessor.GetFailureMessages()
            .Where(m => m.GetFailureDefinitionId() == Id).ToList();
        var check = Pending;
        if (ours.Count == 0 || check == null || !check.Doc.Equals(accessor.GetDocument())) return;
        Pending = null;

        if (Ask(check))
        {
            foreach (var m in ours) accessor.DeleteWarning(m);
            foreach (var c in check.Clashes) Accepted.Add(c.Key);
            Log(check, "Override");
        }
        else
        {
            var options = accessor.GetFailureHandlingOptions();
            options.SetClearAfterRollback(true);
            accessor.SetFailureHandlingOptions(options);
            e.SetProcessingResult(FailureProcessingResult.ProceedWithRollBack);
            Log(check, "Cancel");
        }
    }

    // True = keep the change.
    private static bool Ask(PendingCheck check)
    {
        var details = new StringBuilder();
        foreach (var c in check.Clashes.Take(20))
            details.AppendLine(
                $"[{c.Severity}] {c.Changed.Id.Value} {c.Changed.Category} ({c.Changed.Family}: {c.Changed.Type})" +
                $"  ↔  {c.Existing.Id.Value} {c.Existing.Category} ({c.Existing.Family}: {c.Existing.Type})");
        if (check.Clashes.Count > 20) details.AppendLine($"…and {check.Clashes.Count - 20} more (see history.csv).");

        var first = check.Clashes.FirstOrDefault();
        var dialog = new TaskDialog("Smart Clash Prevention")
        {
            MainInstruction = first == null ? "This change was not fully checked"
                : $"{check.Clashes.Count} clash(es) detected",
            MainContent = string.Join("\n", check.Notes) + (first == null ? "" :
                $"\nElement {first.Changed.Id.Value} ({first.Changed.Category}) vs " +
                $"{first.Existing.Id.Value} ({first.Existing.Category})" +
                $"\nTolerance: {check.ToleranceMm} mm"),
            ExpandedContent = details.ToString(),
            AllowCancellation = false
        };
        dialog.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "Cancel this change",
            "Roll back the insertion or edit.");
        dialog.AddCommandLink(TaskDialogCommandLinkId.CommandLink2, "Override and continue",
            "Keep the change and record the decision.");
        dialog.DefaultResult = TaskDialogResult.CommandLink1;
        return dialog.Show() == TaskDialogResult.CommandLink2;
    }

    private static void Log(PendingCheck check, string action)
    {
        try
        {
            Directory.CreateDirectory(ClashSettings.Folder);
            var file = Path.Combine(ClashSettings.Folder, "history.csv");
            if (!File.Exists(file))
                File.AppendAllText(file, "Time,Document,NewOrChangedId,ExistingId,Severity,Action\n");
            var title = check.Doc.Title.Replace("\"", "\"\"");
            File.AppendAllLines(file, check.Clashes.Select(c =>
                $"{DateTime.Now:s},\"{title}\",{c.Changed.Id.Value},{c.Existing.Id.Value},{c.Severity},{action}"));
        }
        catch (Exception) { /* logging must never block modeling (e.g. CSV open in Excel) */ }
    }
}
