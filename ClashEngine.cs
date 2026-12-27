using Autodesk.Revit.DB;

namespace SmartClash;

public record ElementInfo(ElementId Id, string Category, string Family, string Type);
public record Clash(ElementInfo Changed, ElementInfo Existing, string Severity, string Key);

public class ClashEngine
{
    public static readonly List<BuiltInCategory> Categories = new()
    {
        BuiltInCategory.OST_MechanicalEquipment,
        BuiltInCategory.OST_PipeCurves, BuiltInCategory.OST_PipeFitting,
        BuiltInCategory.OST_PipeAccessory, BuiltInCategory.OST_FlexPipeCurves,
        BuiltInCategory.OST_DuctCurves, BuiltInCategory.OST_DuctFitting,
        BuiltInCategory.OST_DuctAccessory, BuiltInCategory.OST_FlexDuctCurves,
        BuiltInCategory.OST_CableTray, BuiltInCategory.OST_CableTrayFitting,
        BuiltInCategory.OST_Conduit, BuiltInCategory.OST_ConduitFitting,
        BuiltInCategory.OST_StructuralFraming, BuiltInCategory.OST_StructuralColumns,
        BuiltInCategory.OST_Columns, BuiltInCategory.OST_Walls,
        BuiltInCategory.OST_Floors, BuiltInCategory.OST_Ceilings,
        BuiltInCategory.OST_GenericModel
    };

    private const double MinVolume = 1e-6; // cubic feet
    private readonly Document _doc;
    private readonly double _tol;          // feet

    public ClashEngine(Document doc, double toleranceMm)
    {
        _doc = doc;
        _tol = UnitUtils.ConvertToInternalUnits(Math.Max(0, toleranceMm), UnitTypeId.Millimeters);
    }

    public IEnumerable<Clash> Check(Element element)
    {
        var box = element.get_BoundingBox(null);
        var solids = Solids(element);
        if (box == null || solids.Count == 0) yield break;

        var pad = new XYZ(_tol, _tol, _tol);
        var candidates = new FilteredElementCollector(_doc)
            .WherePasses(new ElementMulticategoryFilter(Categories))
            .WhereElementIsNotElementType()
            .WherePasses(new BoundingBoxIntersectsFilter(new Outline(box.Min - pad, box.Max + pad)))
            .ToElements();

        var connected = Connected(element);
        foreach (var other in candidates)
        {
            if (other.Id == element.Id || connected.Contains(other.Id)) continue;
            if (IsHostPair(element, other) || JoinGeometryUtils.AreElementsJoined(_doc, element, other)) continue;
            if (other.DesignOption is { IsPrimary: false } opt && opt.Id != element.DesignOption?.Id) continue;

            var severity = Classify(solids, Solids(other));
            if (severity != null)
                yield return new Clash(Info(element), Info(other), severity, Key(element, other));
        }
    }

    private string? Classify(List<Solid> a, List<Solid> b)
    {
        bool booleanFailed = false;
        foreach (var x in a)
        foreach (var y in b)
        {
            try
            {
                var common = BooleanOperationsUtils.ExecuteBooleanOperation(x, y, BooleanOperationsType.Intersect);
                if (common != null && common.Volume > MinVolume) return "Critical";
            }
            catch (Autodesk.Revit.Exceptions.InvalidOperationException) { booleanFailed = true; }
        }

        if (_tol <= 0 && !booleanFailed) return null;

        var first = a.SelectMany(MeshDistance.Triangles).ToList();
        var second = b.SelectMany(MeshDistance.Triangles).ToList();
        var gap = MeshDistance.Minimum(first, second, _tol);

        if (booleanFailed && gap < 1e-6) return "Unverified (solid test failed)";
        return _tol > 0 && gap < _tol - 1e-9 ? "Warning" : null;
    }

    private static List<Solid> Solids(Element e)
    {
        var result = new List<Solid>();
        Collect(e.get_Geometry(new Options { DetailLevel = ViewDetailLevel.Fine }), result);
        return result;
    }

    private static void Collect(GeometryElement? geometry, List<Solid> result)
    {
        if (geometry == null) return;
        foreach (var obj in geometry)
        {
            if (obj is Solid s && s.Volume > MinVolume) result.Add(s);
            else if (obj is GeometryInstance i) Collect(i.GetInstanceGeometry(), result);
        }
    }

    private static HashSet<ElementId> Connected(Element e)
    {
        var ids = new HashSet<ElementId>();
        var manager = e switch
        {
            MEPCurve curve => curve.ConnectorManager,
            FamilyInstance fi => fi.MEPModel?.ConnectorManager,
            _ => null
        };
        if (manager == null) return ids;

        foreach (Connector c in manager.Connectors)
        {
            if (c.ConnectorType != ConnectorType.End && c.ConnectorType != ConnectorType.Curve) continue;
            foreach (Connector r in c.AllRefs) ids.Add(r.Owner.Id);
        }
        return ids;
    }

    private static bool IsHostPair(Element a, Element b) =>
        (a as FamilyInstance)?.Host?.Id == b.Id || (b as FamilyInstance)?.Host?.Id == a.Id;

    private ElementInfo Info(Element e)
    {
        var type = _doc.GetElement(e.GetTypeId()) as ElementType;
        return new ElementInfo(e.Id, e.Category?.Name ?? "?", type?.FamilyName ?? "?", type?.Name ?? e.Name);
    }

    // Includes both positions, so an override lapses when either element moves or resizes.
    private string Key(Element a, Element b)
    {
        static string Stamp(Element e)
        {
            var bb = e.get_BoundingBox(null);
            return bb == null ? e.UniqueId : FormattableString.Invariant(
                $"{e.UniqueId}:{bb.Min.X:F3},{bb.Min.Y:F3},{bb.Min.Z:F3},{bb.Max.X:F3},{bb.Max.Y:F3},{bb.Max.Z:F3}");
        }
        var parts = new[] { Stamp(a), Stamp(b) };
        Array.Sort(parts, StringComparer.Ordinal);
        return $"{_doc.PathName}|{_doc.Title}|{parts[0]}|{parts[1]}";
    }
}
