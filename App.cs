using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace SmartClash;

public class App : IExternalApplication
{
    private ClashUpdater? _updater;

    public Result OnStartup(UIControlledApplication app)
    {
        FailureDefinition.CreateFailureDefinition(
            FailureHandler.Id, FailureSeverity.Warning, "Smart Clash: check this change.");

        _updater = new ClashUpdater(app.ActiveAddInId);
        // Optional = true: colleagues without the add-in are not prompted about it.
        UpdaterRegistry.RegisterUpdater(_updater, true);

        var filter = new ElementMulticategoryFilter(ClashEngine.Categories);
        UpdaterRegistry.AddTrigger(_updater.GetUpdaterId(), filter, Element.GetChangeTypeElementAddition());
        UpdaterRegistry.AddTrigger(_updater.GetUpdaterId(), filter, Element.GetChangeTypeGeometry());

        app.ControlledApplication.FailuresProcessing += FailureHandler.OnFailures;
        return Result.Succeeded;
    }

    public Result OnShutdown(UIControlledApplication app)
    {
        app.ControlledApplication.FailuresProcessing -= FailureHandler.OnFailures;
        if (_updater != null) UpdaterRegistry.UnregisterUpdater(_updater.GetUpdaterId());
        return Result.Succeeded;
    }
}
