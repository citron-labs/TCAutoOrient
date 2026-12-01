# TC Auto Orient - Automatic Installer

When an existing component is changed to a prepared AutoOrient family, the
add-in enables automatic orientation and recalculates its label layout on
Revit's next writable idle callback. If Revit preserves the element ID, the
add-in also checks the previous insertion point and attempts to restore it.
Mirrored devices are corrected with a hand flip or, if that does not clear
the mirror, a geometric reflection. These operations preserve the insertion
point and facing when Revit permits them. Revit reports replacement failures
for grouped, pinned or constrained devices. Devices already using a prepared
family retain their manual automatic-orientation setting.

The port count belongs to the family type. Changing it in a project affects
all instances of that type; project edits do not change the bundled family.
Vertical-face instances use the projected face normal to select the label
layout. Horizontal-face and level-based instances retain the
existing plan-direction calculation. Layouts use model directions; rotated
views may appear different. The latest vertical-face calculation has automated
tests but still requires live Revit rotation verification.

Existing prepared families with an older schema are checked in the family
editor for the instance quadrant parameter and receive the zero-port
visibility migration. The project type values are preserved. This migration
has not been verified on another computer.

Extract the complete ZIP and run **Install.cmd**. Select your installed Revit
versions and click Install. If Revit is running, use **Close Revit and Retry**
and save your work when Revit prompts you.

Start Revit and open or create a project. The add-in automatically loads
**TC - Base Wall Drop AutoOrient**, synchronizes device labels, and applies any
needed zero-port visibility upgrade. No manual family loading, preparation,
ribbon panel, or Update Labels command is required. Save the project normally
to retain the loaded family and changes.

## All-direction label swap

Port-number and cable-ID positions are exchanged for left, right, top, and
bottom-facing devices, including mirrored instances.

## Top/bottom label correction (v9 history)

Top/bottom-facing (north/south) devices now exchange the port-number and cable-ID
positions from v8. Left/right-facing (east/west) devices keep the v8 mapping.
Mirror correction and text rotation are retained. Reinstall with Install.cmd
and reopen your project to synchronize existing automatic devices.

All three release DLLs were rebuilt; 139 orientation checks passed.
The updated vertical layout has not been visually verified in live Revit.

## Left/right label and mirror correction (v8 history)

Only left/right-facing (east/west) devices exchange the port-number and cable-ID
positions from v7. Top/bottom-facing (north/south) devices keep the v7 mapping.

With TC Auto Orient enabled, mirrored instances are automatically corrected
on the next writable Revit idle callback. The correction keeps the same device
ID, insertion point and facing, then synchronizes its labels. It creates no copy.
Grouped devices and devices with automatic layout disabled are skipped. Unpin
pinned devices to allow correction; unsupported corrections are rolled back and
recorded in the Revit journal. Existing mirrored devices are also checked when
a project opens. Model XY determines left/right and top/bottom as before.

All three DLLs were rebuilt. The 2024 compatibility fixes below are retained.
Live visual layout and mirror correction have not yet been verified in Revit.

## Revit 2024 launch fix (v7)

The 2024 DLL now references the original 24.0.0.0 API, avoiding a dependency
on the developer machine's 2024.3.60 update. Setup also removes Windows
download-blocking metadata from the installed DLL after verifying its contents.
In v7, the 2025/2026 DLLs and all supplied families were unchanged.

Close Revit 2024, run Install.cmd, and select only 2024 to repair that version.
The screenshot alone does not identify the exact exception; if launch still
fails, expand Show details and capture the exception text.

Release builds for distribution use src/TCAutoOrient.csproj, which pins the
original 2024 API. build.ps1 is an optional local build against installed APIs.

## Included updated families

- `2024/TC - Base Wall Drop AutoOrient.rfa`: supplied Revit 2024 family.
- `2025/TC - Base Wall Drop AutoOrient.rfa`: supplied Revit 2025 family.

Setup installs the matching family beside the add-in DLL. Revit 2026 uses the
supplied 2025 family and upgrades it when loading; no native 2026 family was
provided. The supplied files are packaged unchanged and verified by SHA-256.

The add-in recognizes both the new family name and the older
`TC - Base Wall Drop1` family. Existing project type values are retained when
reloading a matching family. Older placed devices remain their existing family;
the new family becomes available for placement automatically.

## Automatic behavior

The all-direction number/ID swap is in effect. Rotating or placing devices
updates their label arrangement. A port count of zero hides the port number;
the cable ID and symbol remain visible. More than one port uses shading.

Opening projects and loading older prepared families queues setup for Revit's
next writable idle callback. Family documents are skipped. Read-only or busy
projects are deferred. A failed automatic setup reports the error in Revit;
resolve it and reopen the project to retry. Existing-family formula migrations
save a backup under `Documents/TC Auto Orient/<year>/`.

Devices with **TC Auto Orient** unchecked retain their manual layout. Grouped
devices are skipped by the rotation updater. Layout selection uses model XY,
not the rotation of each plan view. The add-in does not resolve collisions with
unrelated annotations.

## Installation details

Setup is offline and installs for the current Windows user without administrator
privileges. No .NET SDK, Visual Studio, or build is required. Separate DLLs are
included for Revit 2024 (.NET Framework 4.8) and 2025/2026 (.NET 8).

Files are installed under `%APPDATA%/Autodesk/Revit/Addins/<year>/`:

- `TCAutoOrient.addin`
- `TCAutoOrient/TCAutoOrient.dll`
- `TCAutoOrient/TC - Base Wall Drop AutoOrient.rfa`

Setup verifies DLL and family hashes and rolls back payload files if deployment
fails. Logs are under `%LOCALAPPDATA%/TCAutoOrient/SetupLogs/`.

Run **Uninstall.cmd** with Revit closed to remove the add-in. Family files and
projects are retained. The launchers use a process-only PowerShell policy
override; saved execution policies are unchanged.

Optional source build: `./install.ps1 -Version '2024,2025' -BuildFromSource`.
Only this developer mode requires a compiler and matching reference packs.

## Validation

Revit 2024/2025/2026 builds, 139 orientation checks, 14 installer checks,
9 bundled DLL/family checks, 8 simulated close-process checks, isolated
2024/2025 install/uninstall, and setup form construction passed. No live Revit
family-loading or ribbon-removal verification was performed for this release.
See `VALIDATION.txt` for details and historical results.


