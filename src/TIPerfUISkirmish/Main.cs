using System;
using HarmonyLib;
using UnityEngine;
using UnityModManagerNet;

namespace TIPerfUISkirmish
{
    public class Settings : UnityModManager.ModSettings
    {
        // Log per-method timings for frames that contain an instrumented call.
        public bool Timing = true;

        // Frames at or above this real time are logged. Idle frames are about
        // 17 ms at 60 fps.
        public int FrameThresholdMs = 50;

        // Fix: reuse the start menu controller instead of searching the scene
        // on every GameControl.scenarioTemplate read (StartMenuLookup.cs).
        public bool CacheStartMenuLookup = true;

        public override void Save(UnityModManager.ModEntry modEntry) => Save(this, modEntry);
    }

    public static class Main
    {
        internal static Settings Settings;
        internal static UnityModManager.ModEntry.ModLogger Logger;

        private static string thresholdText;

        public static bool Load(UnityModManager.ModEntry modEntry)
        {
            Logger = modEntry.Logger;
            Settings = UnityModManager.ModSettings.Load<Settings>(modEntry);
            thresholdText = Settings.FrameThresholdMs.ToString();

            Harmony harmony = new Harmony(modEntry.Info.Id);
            try
            {
                SkirmishTiming.Apply(harmony);
                StartMenuLookup.Apply(harmony);
            }
            catch (Exception e)
            {
                // Load all or nothing.
                harmony.UnpatchAll(modEntry.Info.Id);
                Logger.Error("Failed to load: " + e);
                return false;
            }

            modEntry.OnUpdate = (entry, dt) => Timing.OnFrame();
            modEntry.OnGUI = OnGUI;
            modEntry.OnSaveGUI = entry => Settings.Save(entry);
            return true;
        }

        private static void OnGUI(UnityModManager.ModEntry modEntry)
        {
            Settings.CacheStartMenuLookup = GUILayout.Toggle(Settings.CacheStartMenuLookup, " Fix: cache the start menu lookup (no restart needed)");
            Settings.Timing = GUILayout.Toggle(Settings.Timing, " Log menu timings to the UMM log");
            GUILayout.BeginHorizontal();
            GUILayout.Label("Log frames at or above (ms)", GUILayout.ExpandWidth(false));
            thresholdText = GUILayout.TextField(thresholdText, GUILayout.Width(60));
            if (int.TryParse(thresholdText, out int ms) && ms > 0)
            {
                Settings.FrameThresholdMs = ms;
            }
            GUILayout.EndHorizontal();
        }
    }
}
