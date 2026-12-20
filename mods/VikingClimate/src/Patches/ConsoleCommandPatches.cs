using HarmonyLib;
using VikingClimate.Features.Temperature.Services;

namespace VikingClimate.Patches
{
    [HarmonyPatch(typeof(Terminal), "InitTerminal")]
    public static class ConsoleCommandPatches
    {
        private static bool s_registered = false;

        [HarmonyPostfix]
        private static void Postfix()
        {
            if (s_registered) return;
            s_registered = true;

            new Terminal.ConsoleCommand(
                "vikingclimate_export_build",
                "Exports the connected building thermal graph around the player to JSON for VikingClimate.Tests.",
                args =>
                {
                    string buildName = args.Length > 1 ? args[1] : "exported_build";
                    if (Player.m_localPlayer == null)
                    {
                        args.Context?.AddString("[VikingClimate] Must be in-game with a local player.");
                        return;
                    }

                    if (ThermalBuildExporter.ExportNearbyDwelling(Player.m_localPlayer, buildName, out _, out string msg))
                    {
                        args.Context?.AddString("[VikingClimate] " + msg);
                        VikingClimatePlugin.Log.LogInfo(msg);
                    }
                    else
                    {
                        args.Context?.AddString("[VikingClimate] Export failed: " + msg);
                    }
                });
        }
    }
}
