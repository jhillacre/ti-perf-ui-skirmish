// Start menu: cache the StartMenuController lookup (game 1.0.65).
//
// Vanilla: GameControl.scenarioTemplate returns _scenarioMetaTemplate, which
// is set only once a game starts. Before that (the whole start menu) it calls
// Object.FindObjectOfType<StartMenuController>() on every read, a search of
// every object in the scene. Loc.T_Scenario reads it on every call, and
// TIDataTemplate.displayNameCurrentForStartScreen calls Loc.T_Scenario. The
// skirmish menu's ship lists call displayNameCurrentForStartScreen (through
// TISpaceShipTemplate.fullClassName) three times per design on a ship row and
// once on an Add Ship row, at about 0.5 ms each. That is nearly all of the time
// an add, remove or change takes.
//
// Change: while _scenarioMetaTemplate is null, keep the StartMenuController
// found by the first search and reuse it while its GameObject is active (the
// objects FindObjectOfType can return). Otherwise, or when no controller is
// found, run the vanilla getter. The result is the same object vanilla would
// find, so the returned template is unchanged.
using System;
using HarmonyLib;
using PavonisInteractive.TerraInvicta;
using UnityEngine;

namespace TIPerfUISkirmish
{
    internal static class StartMenuLookup
    {
        private static AccessTools.FieldRef<GameControl, TIMetaTemplate> scenarioMetaTemplate;
        private static StartMenuController cached;
        private static bool failed;

        internal static void Apply(Harmony harmony)
        {
            scenarioMetaTemplate = AccessTools.FieldRefAccess<GameControl, TIMetaTemplate>("_scenarioMetaTemplate");
            var getter = AccessTools.PropertyGetter(typeof(GameControl), "scenarioTemplate")
                ?? throw new MissingMethodException(typeof(GameControl).FullName, "get_scenarioTemplate");
            Timing.Instrument(harmony, getter, "GameControl.scenarioTemplate", detail: true);
            harmony.Patch(getter, prefix: new HarmonyMethod(typeof(StartMenuLookup), nameof(Prefix)));
        }

        private static bool Prefix(GameControl __instance, ref TIMetaTemplate __result)
        {
            if (failed || !Main.Settings.CacheStartMenuLookup)
            {
                return true;
            }
            try
            {
                if (scenarioMetaTemplate(__instance) != null)
                {
                    return true;
                }
                if (cached == null || !cached.gameObject.activeInHierarchy)
                {
                    cached = UnityEngine.Object.FindObjectOfType<StartMenuController>();
                    if (cached == null)
                    {
                        return true;
                    }
                }
                __result = cached.GetSelectedScenarioMetaTemplate();
                return false;
            }
            catch (Exception e)
            {
                failed = true;
                Main.Logger.Error("Start menu lookup cache disabled after an error: " + e);
                return true;
            }
        }
    }
}
