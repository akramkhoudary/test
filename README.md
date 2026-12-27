# Smart Clash Prevention: MVP (Stage 2)

Status: **not yet compiled or tested** (no Revit API in the authoring environment).

## Build and install
1. Install Revit 2025 and the .NET 8 SDK.
2. Close Revit.
3. In this folder run `dotnet build -c Release`
   (other install path: add `-p:RevitDir="D:\...\Revit 2025"`).
4. The build copies the files to `%AppData%\Autodesk\Revit\Addins\2025`.
5. Start Revit and choose "Always Load".

## Settings
`%AppData%\SmartClash\settings.json` is created on the first check. Set `ToleranceMm`
(0, 5, 10 or any value). History is in `history.csv` in the same folder.

## Test first (rollback is the main risk)
In a copy of a model, for each: click **Cancel**, confirm the change is gone, the undo
list is sane and no second Revit dialog appears.

1. Pipe through a beam
2. Move a clear duct into a column
3. Equipment family placed into a wall
4. Paste a group of several clashing elements
5. Pipe with auto-created elbows (should not report its own fittings)

Then: no-clash placement (silent), override then move again (warns again),
3 mm gap at tolerance 0 (silent) and 5 (Warning).

## Known limits
- No linked models, insulation check, category pairs, ignore rules or WPF UI yet.
- Curved surfaces are tessellated, so clearance values are approximate (sub-mm to verify).
- Overrides are remembered for the current Revit session only.
- Editing an element with an existing clash reports that clash once per session/position.
- Phases are ignored: demolished elements can be reported.
