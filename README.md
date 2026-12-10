# M98B (SPT 4.1.x bundle mod)

Barrett M98B bolt-action sniper rifle, .338 Lapua Magnum (vanilla ammo), standard 5-round and extended 10-round magazines.
Requires WTT-ServerCommonLib (com.wtt.commonlib). Built like the GOL mod (clone of the DVL-10, slots added from config.json).

## Build
1. `dotnet build -c Release` in this folder (.NET 10 SDK). `WTT-ServerCommonLib.dll` is already next to `M98B.csproj`.
2. Copy the contents of `bin/Release/net10.0/` to `SPT/user/mods/M98B/`. It must hold M98B.dll, config.json, bundles.json, db/ and bundles/.

## Slots (config.json > extraSlots)
| slot | accepts |
|---|---|
| mod_sight_front | iron front sights (from M4A1 / HK 416A5) |
| mod_sight_rear | iron rear sights, **carry handles removed** (by English name "carry handle" and by internal name) |
| mod_mount, mod_mount_001 | all vanilla mounts |
| mod_mount_002 | **only** "Magpul M-LOK Bipod Mount (M98B)" |
| mod_tactical_000 / 001 | tactical devices |
| mod_ghillie | M98B Ghillie wrap (optional pack) |
| mod_ghillie_scope | M98B Ghillie scope cover (optional pack) |
| mod_muzzle, mod_scope, mod_magazine | silencers of .338 rifles / the DVL-10's scope list / the two M98B magazines |

The bipod mount is a clone of the vanilla Magpul M-LOK Bipod Mount (same model) whose `mod_bipod` slot takes **only** the BT10 V8 Atlas
(6644920d49817dc7d505ca71) and the SV-98 bipod (56ea8222d2720b69698b4567). A clone is used so the vanilla mount keeps working on other guns.
To use the vanilla mount instead: in config.json put `671126b049e181972e0681fa` in the mod_mount_002 `onlyItems`, and in `itemSlotFilters` use that id as `item`
(this changes the vanilla mount for every weapon).

## Ghillie (optional pack)
The ghillie meshes are not in m98b.bundle (M98BSplitGhillie moves them to their own prefabs), so they need their own bundles:
1. Unity: **Tarkov Tools > M98B > Build ghillie bundles** (`Unity/Editor/M98BBuildGhillieBundles.cs`) -> `ghillie_m98b.bundle`, `ghillie_scope_m98b.bundle`.
2. Copy both into `optional/ghillie/bundles/ghillie/` (or straight to `<mod>/bundles/ghillie/`).
3. Copy `optional/ghillie/db/CustomItems/ghillie_m98b.json` into `db/CustomItems/`, the `bundles/ghillie/` folder into `bundles/`, and replace `bundles.json` with `optional/ghillie/bundles.json`. Rebuild.
Until then the two ghillie slots are simply not added (the log says "ghillie item ... not installed") and nothing else is affected.

## Not tested (no .NET / game here)
- The C# was not compiled. Server log lines start with `[M98B]`, `[M98B slots]`, `[M98B muzzle]`.
- Caliber (.338 Lapua), magazine sizes (5 / 10), weight, price and ergonomics are my assumptions: change them in config.json.
- The ghillie prefabs were authored at the rifle origin; the slots sit at an offset, so check the alignment in game.

## Ghillie client plugin (M98BGhillie.dll)
Built automatically after the server build when `GameDir` has `BepInEx\core\BepInEx.dll` and `EscapeFromTarkov_Data\Managed\UnityEngine.CoreModule.dll`.
Use your real game folder: `dotnet build -c Release /p:GameDir="D:\SPT"`. The dll lands in `ClientGhillie\bin\Release\net472\`, in `bin\Release\net10.0\ClientGhillie\` and in `BepInEx\plugins\M98BGhillie\`.
