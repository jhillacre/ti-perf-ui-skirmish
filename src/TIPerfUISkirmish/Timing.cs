// Method and frame timing.
//
// Each instrumented method gets a prefix and a finalizer. The prefix counts the
// call; the outermost call of a method (not a recursive or re-entrant one) is
// timed with Stopwatch, so a method's total is inclusive of the methods it
// calls and is never counted twice.
//
// Frames are timed from UMM's per-frame OnUpdate callback: the real time
// between two callbacks covers input handling (where UI click handlers run),
// the canvas layout and text mesh rebuild that follows at the end of the
// frame, and rendering. Whether OnUpdate runs before or after the EventSystem
// in a frame is not fixed, so a click's layout rebuild can fall into the next
// interval. A frame that held instrumented calls is therefore logged together
// with the frame after it.
//
// Detail methods (general-purpose callees such as Loc.T) are counted only while
// a non-detail method is on the stack, so they report what a menu spends on
// them and stay silent elsewhere.
//
// A frame with instrumented calls is logged when it reaches the threshold. A
// frame with no instrumented calls is logged when it reaches the threshold and
// a watched menu is open, which catches stalls in code not instrumented here.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;

namespace TIPerfUISkirmish
{
    internal static class Timing
    {
        private sealed class Stat
        {
            public string Name;
            public int Calls;
            public long Ticks;
            public bool Detail;
        }

        private static readonly Dictionary<MethodBase, Stat> stats = new Dictionary<MethodBase, Stat>();
        private static readonly Dictionary<MethodBase, int> depth = new Dictionary<MethodBase, int>();
        private static readonly List<Func<string>> contexts = new List<Func<string>>();
        private static readonly List<Func<bool>> watchedMenus = new List<Func<bool>>();

        private static int rootDepth;
        private static long lastFrame;
        private static bool frameHadCalls;
        private static bool reportNextFrame;
        private static bool failed;

        private static readonly double MsPerTick = 1000.0 / Stopwatch.Frequency;

        // Adds a line of state (sizes, counts) to each report.
        internal static void AddContext(Func<string> context) => contexts.Add(context);

        // Long frames with no instrumented call are logged while this is true.
        internal static void AddWatchedMenu(Func<bool> isOpen) => watchedMenus.Add(isOpen);

        internal static void Instrument(Harmony harmony, MethodBase target, string name, bool detail = false)
        {
            stats[target] = new Stat { Name = name, Detail = detail };
            depth[target] = 0;
            harmony.Patch(target,
                // First, so a later prefix that skips the original cannot
                // skip the timing prefix while the finalizer still runs.
                prefix: new HarmonyMethod(typeof(Timing), nameof(Prefix)) { priority = Priority.First },
                finalizer: new HarmonyMethod(typeof(Timing), nameof(Finalizer)));
        }

        private static bool Active => !failed && Main.Settings.Timing;

        // __state: 0 not tracked, -1 nested call, otherwise start timestamp.
        // A tracked non-detail call also holds rootDepth until its finalizer.
        private static void Prefix(MethodBase __originalMethod, out long __state)
        {
            __state = 0;
            if (!Active)
            {
                return;
            }
            try
            {
                Stat s = stats[__originalMethod];
                if (s.Detail && rootDepth == 0)
                {
                    return;
                }
                if (!s.Detail)
                {
                    rootDepth++;
                }
                s.Calls++;
                frameHadCalls = true;
                int d = depth[__originalMethod]++;
                __state = d == 0 ? Stopwatch.GetTimestamp() : -1;
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        private static void Finalizer(MethodBase __originalMethod, long __state)
        {
            if (__state == 0 || failed)
            {
                return;
            }
            try
            {
                depth[__originalMethod]--;
                if (!stats[__originalMethod].Detail)
                {
                    rootDepth--;
                }
                if (__state > 0)
                {
                    stats[__originalMethod].Ticks += Stopwatch.GetTimestamp() - __state;
                }
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        internal static void OnFrame()
        {
            long now = Stopwatch.GetTimestamp();
            long prev = lastFrame;
            lastFrame = now;
            if (prev == 0 || !Active)
            {
                Clear();
                reportNextFrame = false;
                return;
            }
            try
            {
                double frameMs = (now - prev) * MsPerTick;
                bool slow = frameMs >= Main.Settings.FrameThresholdMs;
                if (frameHadCalls && slow)
                {
                    Main.Logger.Log($"frame {frameMs:F1} ms | {Report()}");
                    reportNextFrame = true;
                }
                else if (reportNextFrame)
                {
                    string calls = frameHadCalls ? " | " + Report() : "";
                    Main.Logger.Log($"  next frame {frameMs:F1} ms{calls}");
                    reportNextFrame = frameHadCalls && slow;
                }
                else if (slow && watchedMenus.Any(open => open()))
                {
                    Main.Logger.Log($"frame {frameMs:F1} ms | no instrumented calls | {Context()}");
                }
                Clear();
            }
            catch (Exception e)
            {
                Fail(e);
            }
        }

        private static string Report()
        {
            StringBuilder sb = new StringBuilder();
            foreach (bool detail in new[] { false, true })
            {
                if (detail)
                {
                    sb.Append("callees: ");
                }
                foreach (Stat s in stats.Values.Where(x => x.Calls > 0 && x.Detail == detail).OrderByDescending(x => x.Ticks))
                {
                    sb.Append($"{s.Name} {s.Calls}x {s.Ticks * MsPerTick:F1} ms | ");
                }
            }
            sb.Append(Context());
            return sb.ToString();
        }

        private static string Context() => string.Join(", ", contexts.Select(c => c()).Where(c => !string.IsNullOrEmpty(c)));

        private static void Clear()
        {
            frameHadCalls = false;
            foreach (Stat s in stats.Values)
            {
                s.Calls = 0;
                s.Ticks = 0;
            }
        }

        private static void Fail(Exception e)
        {
            if (failed)
            {
                return;
            }
            failed = true;
            Main.Logger.Error("Timing disabled after an error: " + e);
        }
    }
}
