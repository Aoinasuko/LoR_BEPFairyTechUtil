using System;
using System.Collections.Generic;
using System.Reflection;
using BEPFTU.Base;
using DeviceOfHermes;
using HarmonyLib;
using Mod;
using UnityEngine;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("PackageChecks")]

namespace BEPFTU.CustomBattleSymbol
{
    public sealed class Entry : ModInitializer
    {
        internal const string HarmonyId = "bep.fairytechutil.custombattlesymbol";

        public override void OnInitializeMod()
        {
            if (Harmony.HasAnyPatches(HarmonyId)) return;
            var harmony = new Harmony(HarmonyId);
            try
            {
                // Install save protection before exposing any runtime gift IDs.
                harmony.PatchAll(typeof(Entry).Assembly);
                Attribution.Install();
                BattleSymbolServices.Icon = SymbolArtwork.Icon;
                BattleSymbolServices.Resolve = BattleSymbols.CreateGift;
                BattleSymbolServices.IsUnlocked = LibraryUnlocks.IsUnlocked;
                BattleSymbolServices.CanUnlock = LibraryUnlocks.CanUnlock;
                BattleSymbolServices.Unlock = LibraryUnlocks.Unlock;
                Catalog.Load();
            }
            catch (Exception error)
            {
                harmony.UnpatchSelf();
                Singleton<ModContentManager>.Instance.AddErrorLog("[BEPFTU.CustomBattleSymbol] " + error);
            }
        }
    }

    [HarmonyPatch(typeof(GiftXmlList), nameof(GiftXmlList.Init))]
    internal static class NativeGiftsReady
    {
        private static void Postfix() => Catalog.Load();
    }

    [HarmonyPatch(typeof(GiftXmlList), nameof(GiftXmlList.GetData))]
    internal static class GiftLookup
    {
        private static void Postfix(int id, ref GiftXmlInfo __result)
        {
            if (__result == null) __result = Catalog.Find(id)?.Info;
        }
    }

    // A native title stores an integer gift reference separately from the inventory.
    // Symbols only supply an equipment name, never a permanent title component.
    [HarmonyPatch(typeof(GiftInventory), nameof(GiftInventory.GetAllGiftsListForTitle))]
    internal static class Titles
    {
        private static void Postfix(List<GiftModel> __result) => __result.RemoveAll(gift => Catalog.Find(gift) != null);
    }

    [HarmonyPatch]
    internal static class GiftLabels
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return typeof(GiftModel).Method(nameof(GiftModel.GetName));
            yield return AccessTools.PropertyGetter(typeof(GiftModel), nameof(GiftModel.GiftName));
            yield return AccessTools.PropertyGetter(typeof(GiftModel), nameof(GiftModel.GiftDesc));
            yield return AccessTools.PropertyGetter(typeof(GiftModel), nameof(GiftModel.GiftAcquireCondition));
            yield return AccessTools.PropertyGetter(typeof(GiftModel), nameof(GiftModel.GiftPrefix));
            yield return AccessTools.PropertyGetter(typeof(GiftModel), nameof(GiftModel.GiftPostfix));
        }

        private static bool Prefix(GiftModel __instance, MethodBase __originalMethod, ref string __result)
        {
            var symbol = Catalog.Find(__instance);
            if (symbol == null) return true;
            switch (__originalMethod.Name)
            {
                case "get_GiftDesc": __result = symbol.Description; break;
                case "get_GiftAcquireCondition": __result = symbol.Condition; break;
                case "get_GiftPostfix": __result = ""; break;
                default: __result = symbol.Name; break;
            }
            return false;
        }
    }

    // BattleUnitPassiveDetail.Init calls this for each equipped gift before it
    // creates Key Page passives. Ruina owns Init, ordering and event dispatch.
    [HarmonyPatch(typeof(GiftModel), nameof(GiftModel.CreateScripts))]
    internal static class GiftScripts
    {
        private static void Postfix(GiftModel __instance, List<PassiveAbilityBase> __result)
        {
            var symbol = Catalog.Find(__instance);
            if (symbol != null) Append(symbol, __result);
        }

        internal static void Append(SymbolDefinition symbol, List<PassiveAbilityBase> result)
        {
            foreach (var type in symbol.Scripts)
            {
                try
                {
                    var effect = (PassiveAbilityBase)Activator.CreateInstance(type);
                    effect.name = symbol.Name;
                    effect.desc = symbol.Description;
                    effect.Hide();
                    result.Add(effect);
                }
                catch (Exception error) { Catalog.Warn(type.FullName, error); }
            }
        }
    }
}
