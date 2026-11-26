// Timing for the skirmish setup menu (game 1.0.65).
//
// Vanilla: picking a design from a fleet's Add Ship dropdown runs
// SkirmishShipListItemController.OnShipDropdownChanged -> AddSpecificShip ->
// StartMenuController.PopulateSkirmishDropdowns, which rebuilds the location,
// hab and faction dropdowns and calls PopulateShipDropdown on every row of
// both fleets (each refills a dropdown with every skirmish design and loads
// the row's hull sprites in SetShipDamageImages), then SetFleetScores. Adding,
// duplicating, removing and changing a ship all take the same path. Opening
// an Add Ship dropdown runs SetAddShipButtonDropdownTooltipDelegates, which
// builds a summary tooltip for every design.
//
// This file changes no behavior. It times those methods (see Timing.cs) and
// reports the fleet sizes and design count with each logged frame.
using System;
using System.Reflection;
using HarmonyLib;
using PavonisInteractive.TerraInvicta;

namespace TIPerfUISkirmish
{
    internal static class SkirmishTiming
    {
        private static StartMenuController menu;

        internal static void Apply(Harmony harmony)
        {
            Type item = typeof(SkirmishShipListItemController);
            Type start = typeof(StartMenuController);

            foreach (string name in new[]
            {
                "OnShipDropdownChanged",
                "AddSpecificShip",
                "AddShipSelected",
                "DuplicateShip",
                "OnTrashSelected",
                "PopulateShipDropdown",
                "SetShipDamageImages",
                "SetTooltipDelegate",
                "SetAddShipButtonDropdownTooltipDelegates",
            })
            {
                Timing.Instrument(harmony, Require(item, name), "Row." + name);
            }

            foreach (string name in new[]
            {
                "InitializeSkirmishMenu",
                "PopulateSkirmishDropdowns",
                "SetFleetScores",
                "OnShipDropdownChanged",
            })
            {
                Timing.Instrument(harmony, Require(start, name), "Menu." + name);
            }

            // Dropdown list creation (Unity.TextMeshPro). Optional: the game
            // still loads without it, but a slow open would show up only as an
            // uninstrumented long frame.
            MethodInfo show = AccessTools.TypeByName("TMPro.TMP_Dropdown") is Type dd
                ? AccessTools.DeclaredMethod(dd, "Show", Type.EmptyTypes)
                : null;
            if (show != null)
            {
                Timing.Instrument(harmony, show, "TMP_Dropdown.Show");
            }
            else
            {
                Main.Logger.Warning("TMP_Dropdown.Show not found; dropdown opening is not timed.");
            }

            // Callees of the per-design loop in PopulateShipDropdown and of the
            // dropdown tooltips, counted only inside the methods above.
            Type ship = typeof(TISpaceShipTemplate);
            Detail(harmony, Require(ship, "TemplateSpaceCombatValue"), "Ship.TemplateSpaceCombatValue");
            Detail(harmony, Require(ship, "UnnormalizedTemplateSpaceCombatValue"), "Ship.UnnormalizedTemplateSpaceCombatValue");
            Detail(harmony, AccessTools.PropertyGetter(ship, "fullClassName"), "Ship.fullClassName");
            Detail(harmony, Require(ship, "quickSummary"), "Ship.quickSummary");
            Detail(harmony, Require(typeof(TIDataTemplate), "displayNameCurrentForStartScreen"), "Template.displayNameCurrentForStartScreen");
            Detail(harmony, AccessTools.DeclaredMethod(typeof(Loc), "T", new[] { typeof(string), typeof(object[]) }), "Loc.T(args)");
            Detail(harmony, AccessTools.DeclaredMethod(typeof(Loc), "T", new[] { typeof(string) }), "Loc.T");
            if (AccessTools.TypeByName("TMPro.TMP_Dropdown") is Type tmp)
            {
                Detail(harmony, AccessTools.DeclaredMethod(tmp, "ClearOptions"), "TMP_Dropdown.ClearOptions");
                Detail(harmony, AccessTools.DeclaredMethod(tmp, "RefreshShownValue"), "TMP_Dropdown.RefreshShownValue");
                Detail(harmony, AccessTools.PropertySetter(tmp, "value"), "TMP_Dropdown.set_value");
                Detail(harmony, AccessTools.DeclaredMethod(tmp, "SetValueWithoutNotify"), "TMP_Dropdown.SetValueWithoutNotify");
            }

            HarmonyMethod capture = new HarmonyMethod(typeof(SkirmishTiming), nameof(CaptureMenu));
            harmony.Patch(Require(start, "InitializeSkirmishMenu"), prefix: capture);
            harmony.Patch(Require(start, "PopulateSkirmishDropdowns"), prefix: capture);

            Timing.AddContext(Context);
            Timing.AddWatchedMenu(IsOpen);
        }

        private static MethodInfo Require(Type type, string name)
        {
            MethodInfo m = AccessTools.DeclaredMethod(type, name);
            if (m == null)
            {
                throw new MissingMethodException(type.FullName, name);
            }
            return m;
        }

        // Optional target: logged and skipped when absent.
        private static void Detail(Harmony harmony, MethodInfo target, string name)
        {
            if (target == null)
            {
                Main.Logger.Warning(name + " not found; not timed.");
                return;
            }
            Timing.Instrument(harmony, target, name, detail: true);
        }

        private static void CaptureMenu(StartMenuController __instance) => menu = __instance;

        private static bool IsOpen()
        {
            ListManagerBase[] lists = menu != null ? menu.skirmishShipLists : null;
            return lists != null && lists.Length > 0 && lists[0] != null && lists[0].gameObject.activeInHierarchy;
        }

        private static string Context()
        {
            if (menu == null || menu.skirmishShipLists == null || menu.skirmishShipLists.Length < 2)
            {
                return null;
            }
            int a = menu.skirmishShipLists[0] != null ? menu.skirmishShipLists[0].size : -1;
            int b = menu.skirmishShipLists[1] != null ? menu.skirmishShipLists[1].size : -1;
            string fix = Main.Settings.CacheStartMenuLookup ? "on" : "off";
            return $"skirmish fleets {a}+{b}, designs {menu.ships?.Count ?? -1}, lookup cache {fix}";
        }
    }
}
