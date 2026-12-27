using Autodesk.Revit.DB;

namespace SmartClash;

public class ClashUpdater : IUpdater
{
    private readonly UpdaterId _id;

    public ClashUpdater(AddInId addIn) =>
        _id = new UpdaterId(addIn, new Guid("A1C4E2B7-6D39-4F58-8B0A-2E9C7D513F46"));

    public void Execute(UpdaterData data)
    {
        var doc = data.GetDocument();
        FailureHandler.Pending = null;
        if (doc.IsFamilyDocument) return;

        var settings = ClashSettings.Load();
        if (!settings.Enabled) return;

        var changed = data.GetAddedElementIds()
            .Concat(data.GetModifiedElementIds()).Distinct().ToList();
        if (changed.Count == 0) return;

        var clashes = new List<Clash>();
        var notes = new List<string>();

        if (changed.Count > settings.MaxElementsPerChange)
        {
            notes.Add($"{changed.Count} elements changed, above the limit of " +
                      $"{settings.MaxElementsPerChange}. They were NOT checked.");
        }
        else
        {
            var engine = new ClashEngine(doc, settings.ToleranceMm);
            var seen = new HashSet<(long, long)>();
            int failed = 0;

            foreach (var id in changed)
            {
                try
                {
                    var element = doc.GetElement(id);
                    if (element == null) continue;
                    foreach (var c in engine.Check(element))
                    {
                        var a = c.Changed.Id.Value;
                        var b = c.Existing.Id.Value;
                        if (!seen.Add((Math.Min(a, b), Math.Max(a, b)))) continue;
                        if (!FailureHandler.Accepted.Contains(c.Key)) clashes.Add(c);
                    }
                }
                catch (Exception) { failed++; }
            }
            if (failed > 0) notes.Add($"{failed} element(s) could not be checked.");
        }

        if (clashes.Count == 0 && notes.Count == 0) return;

        FailureHandler.Pending = new PendingCheck(doc, clashes, notes, settings.ToleranceMm);
        var failure = new FailureMessage(FailureHandler.Id);
        var ids = clashes.Select(c => c.Changed.Id).Distinct().ToList();
        if (ids.Count > 0) failure.SetFailingElements(ids);
        doc.PostFailure(failure);
    }

    public UpdaterId GetUpdaterId() => _id;
    public string GetUpdaterName() => "Smart Clash Prevention";
    public string GetAdditionalInformation() => "Checks new and changed elements for clashes.";
    public ChangePriority GetChangePriority() => ChangePriority.MEPSystems;
}
