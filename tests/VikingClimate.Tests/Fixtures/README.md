# Real Valheim Build Fixtures

Drop `.json` files exported from Valheim into this folder (`VikingClimate.Tests/Fixtures/`) to automatically include your actual in-game builds in:
1. `ThermalEquilibriumTests` (equilibrium & conservation checks)
2. `Reports/dashboard.html` (3D/2D structure viewer + heat-over-time curve)

## How to Export a Build In-Game
1. Stand inside or next to your building in Valheim.
2. Open the F5 console and run:
   ```
   vikingclimate_export_build my_longhouse
   ```
3. Copy the exported file from:
   `<BepInEx/config>/VikingClimate_Builds/my_longhouse.json`
   into `VikingClimate.Tests/Fixtures/my_longhouse.json`.
4. Run `.\run-tests.ps1 -OpenDashboard`.
