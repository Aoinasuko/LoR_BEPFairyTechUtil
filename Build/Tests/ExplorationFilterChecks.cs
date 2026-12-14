using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using BEPFTU.Base;
using BEPFTU.PageExplorationBattle;
using HarmonyLib;
using LimbusBufManager;
using UI;

internal static class ExplorationFilterChecks
{
    private static int warnings, completed;
    private static void NextPostfix() => completed++;

    private static bool CaptureWarning(object __0)
    {
        Program.Require(__0.ToString().Contains("Skipping RedFrogBufUtil"), __0.ToString());
        warnings++;
        return false;
    }

    internal static void Run()
    {
        var harmony = new Harmony("bep.fairytechutil.exploration.filter.tests");
        var active = AccessTools.Property(typeof(ExplorationServices), nameof(ExplorationServices.Active));
        try
        {
            LimbusKeywordFilter.Install();
            Program.Require(!harmony.GetPatchedMethods().Any(), "Unexpected patch without the optional filter.");
            harmony.Patch(AccessTools.Method(typeof(UnityEngine.Debug), "LogWarning", new[] { typeof(object) }),
                prefix: new HarmonyMethod(typeof(ExplorationFilterChecks), nameof(CaptureWarning)));
            var open = AccessTools.DeclaredMethod(typeof(ExplorationFilterChecks), nameof(Open));
            harmony.Patch(open, postfix: new HarmonyMethod(typeof(PatchMethod_LimbusBuf.UIEquipPageInventoryPanel_OnOpen), "Postfix"));
            harmony.Patch(open, postfix: new HarmonyMethod(typeof(ExplorationFilterChecks), nameof(NextPostfix)) { priority = Priority.Last });
            var panel = Panel();
            active.SetValue(null, true);
            RequireFailure(panel);
            Program.Require(completed == 0, "The unguarded failure did not stop panel initialization.");

            LimbusKeywordFilter.Install(harmony, Harmony.GetPatchInfo(open));
            LimbusKeywordFilter.Install(harmony, Harmony.GetPatchInfo(open));
            UILimbusKeywordManager.Attempts = 0;
            for (int i = 0; i < 19; i++) Open(panel);
            Program.Require(UILimbusKeywordManager.Attempts == 1 && warnings == 1 && completed == 19,
                "The filter failed repeatedly or interrupted the remaining UI callbacks.");
            active.SetValue(null, false);
            RequireFailure(panel);
            active.SetValue(null, true);
            var other = Panel();
            UILimbusKeywordManager.Unrelated = true;
            RequireFailure(other);
            UILimbusKeywordManager.Unrelated = false;
            UILimbusBufKeywordFilterGroup.Slots.Add(1);
            Open(other);
            Program.Require(completed == 20 && UILimbusKeywordManager.Attempts == 4 && warnings == 1,
                "A working filter or a different panel was disabled.");
        }
        finally
        {
            active.SetValue(null, false);
            harmony.UnpatchSelf();
        }
        Console.WriteLine("PASS exploration key-page filter failure, repeated opens and normal campaign behavior.");
    }

    private static UIEquipPageInventoryPanel Panel() =>
        (UIEquipPageInventoryPanel)FormatterServices.GetUninitializedObject(typeof(UIEquipPageInventoryPanel));

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Open(UIEquipPageInventoryPanel panel) { } // Stand in for Unity's native rendering.

    private static void RequireFailure(UIEquipPageInventoryPanel panel)
    {
        try { Open(panel); }
        catch (ArgumentOutOfRangeException) { return; }
        throw new InvalidOperationException("An unrelated or campaign error was hidden.");
    }
}

// Reproduce the optional mod's call chain without requiring a Workshop subscription.
namespace LimbusBufManager
{
    internal static class PatchMethod_LimbusBuf
    {
        internal static class UIEquipPageInventoryPanel_OnOpen
        {
            public static void Postfix(UIEquipPageInventoryPanel panel) => UILimbusKeywordManager.FilterInitUI(panel);
        }
    }

    internal static class UILimbusKeywordManager
    {
        internal static int Attempts;
        internal static bool Unrelated;

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void FilterInitUI(UIEquipPageInventoryPanel instance)
        {
            Attempts++;
            if (Unrelated) throw new ArgumentOutOfRangeException("other");
            UILimbusBufKeywordFilterGroup.SetData();
        }
    }

    internal static class UILimbusBufKeywordFilterGroup
    {
        internal static readonly List<int> Slots = new List<int>();

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void SetData() => _ = Slots[0];
    }
}
