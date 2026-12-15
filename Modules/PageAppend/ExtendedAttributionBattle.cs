using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using DeviceOfHermes;
using HarmonyLib;
using UnityEngine;

namespace BEPPageAppend
{
    internal static class ExtendedAttributionBattle
    {
        private const int RequiredEmotion = 3;
        private static readonly ConditionalWeakTable<BattleUnitPassiveDetail, Loadout> Loadouts =
            new ConditionalWeakTable<BattleUnitPassiveDetail, Loadout>();
        private static readonly AccessTools.FieldRef<BattleUnitPassiveDetail, List<PassiveAbilityBase>> PassiveList =
            typeof(BattleUnitPassiveDetail).FieldRefAccess<List<PassiveAbilityBase>>("_passiveList");

        private sealed class Slot
        {
            internal BookPassiveInfo Info;
            internal PassiveAbilityBase Ability;
            internal bool Resume = true;
        }

        // Display rows are never added to the combat model. In particular, HasPassive<T>()
        // and native scripts which inspect the list directly cannot see a dormant ability.
        internal sealed class DisplayRow : PassiveAbilityBase { }

        internal sealed class Loadout
        {
            private readonly List<Slot> slots;
            private bool active;
            internal bool UnitCreated, WaveStarted;

            internal Loadout(IEnumerable<PassiveXmlInfo> passives)
            {
                slots = passives.Where(p => p != null && !p.isLock)
                    .Select(p => new Slot { Info = new BookPassiveInfo { passive = p } }).ToList();
            }

            internal void UpdateLevel(BattleUnitModel unit, int emotion)
            {
                if (active == (emotion >= RequiredEmotion)) return;
                active = emotion >= RequiredEmotion;
                // SetEmotionLevel can run inside another passive's callback. Publish a new
                // list so the dispatcher can finish iterating its current snapshot.
                var abilities = new List<PassiveAbilityBase>(unit.passiveDetail.PassiveList);
                var added = new List<PassiveAbilityBase>();
                foreach (var slot in slots)
                {
                    if (!active)
                    {
                        if (slot.Ability != null) slot.Resume = abilities.Remove(slot.Ability);
                        continue;
                    }
                    if (!slot.Resume) continue;
                    if (slot.Ability == null)
                    {
                        var data = slot.Info.passive;
                        string script = string.IsNullOrEmpty(data.script) ? data.id.id.ToString() : data.script;
                        var ability = Singleton<AssemblyManager>.Instance.CreateInstance_PassiveAbility(script);
                        if (ability == null) continue;
                        ability.id = data.id;
                        ability.name = slot.Info.name;
                        ability.desc = slot.Info.desc;
                        ability.rare = data.rare;
                        ability.isNegative = data.isNegative;
                        ability.InnerTypeId = data.InnerTypeId;
                        slot.Ability = ability;
                        added.Add(ability);
                    }
                    if (!slot.Ability.destroyed) abilities.Add(slot.Ability);
                }
                PassiveList(unit.passiveDetail) = abilities;
                foreach (var ability in added)
                {
                    try { ability.Init(unit); }
                    catch (Exception ex) { ability.destroyed = true; Debug.LogException(ex); }
                }
                // Native book passives receive Init, OnUnitCreated and OnWaveStart, in that
                // order. Deliver only the startup events that have already taken place.
                if (UnitCreated) Deliver(added, ability => ability.OnUnitCreated());
                if (WaveStarted) Deliver(added, ability => ability.OnWaveStart());
            }

            private void Deliver(List<PassiveAbilityBase> added, Action<PassiveAbilityBase> callback)
            {
                foreach (var ability in added)
                {
                    if (!active || !ability.isActiavted) continue;
                    try { callback(ability); }
                    catch (Exception ex) { Debug.LogException(ex); }
                }
            }

            internal List<PassiveAbilityBase> Display(List<PassiveAbilityBase> native)
            {
                var visible = new List<PassiveAbilityBase>(native);
                foreach (var slot in slots)
                {
                    var ability = slot.Ability;
                    int index = ability == null ? -1 : visible.IndexOf(ability);
                    if (active && index < 0) continue;
                    if (slot.Info.passive.isHide || (ability != null && (ability.isHide || ability.destroyed))) continue;
                    var row = new DisplayRow
                    {
                        // Rarity providers look up the original passive by its full LorId
                        // when drawing a row, including while the battle ability is dormant.
                        id = slot.Info.passive.id,
                        name = ability?.name ?? slot.Info.name,
                        desc = L10n.Get("AttrEmotionHint") + "\n" + (ability?.desc ?? slot.Info.desc),
                        rare = slot.Info.passive.rare,
                        isNegative = slot.Info.passive.isNegative,
                        InnerTypeId = slot.Info.passive.InnerTypeId
                    };
                    if (index >= 0) visible[index] = row;
                    else visible.Add(row);
                }
                return visible.FindAll(p => !p.isHide);
            }
        }

        internal static bool TryGet(BattleUnitModel unit, out Loadout state)
        {
            state = null;
            return unit?.passiveDetail != null && Loadouts.TryGetValue(unit.passiveDetail, out state);
        }

        [HarmonyPatch(typeof(BattleUnitPassiveDetail), nameof(BattleUnitPassiveDetail.Init))]
        private static class Initialize
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(BattleUnitPassiveDetail __instance, BattleUnitModel ____self)
            {
                Loadouts.Remove(__instance);
                var passives = ____self.faction == Faction.Enemy
                    ? EnemyAttributionCatalog.ForUnit(____self.UnitData?.unitData?.EnemyUnitId, ____self.Book)
                    : ExtendedAttribution.GetPassives(____self.Book);
                if (____self.faction == Faction.Enemy)
                    passives.RemoveAll(p => __instance.PassiveList.Concat(__instance.ReadyPassiveList).Any(native =>
                        native.id == p.id || (p.InnerTypeId != -1 && p.InnerTypeId == native.InnerTypeId)));
                if (passives.Count == 0) return;
                var state = new Loadout(passives);
                Loadouts.Add(__instance, state);
                state.UpdateLevel(____self, ____self.emotionDetail.EmotionLevel);
            }
        }

        [HarmonyPatch(typeof(BattleUnitPassiveDetail), nameof(BattleUnitPassiveDetail.OnUnitCreated))]
        private static class UnitCreated
        {
            [HarmonyPriority(Priority.Last)]
            private static void Prefix(BattleUnitPassiveDetail __instance)
            {
                if (Loadouts.TryGetValue(__instance, out var state)) state.UnitCreated = true;
            }
        }

        [HarmonyPatch(typeof(BattleUnitPassiveDetail), nameof(BattleUnitPassiveDetail.OnWaveStart))]
        private static class WaveStarted
        {
            [HarmonyPriority(Priority.Last)]
            private static void Prefix(BattleUnitPassiveDetail __instance)
            {
                if (Loadouts.TryGetValue(__instance, out var state)) state.WaveStarted = true;
            }
        }

        private static void SyncEmotion(BattleUnitModel unit)
        {
            if (TryGet(unit, out var state)) state.UpdateLevel(unit, unit.emotionDetail.EmotionLevel);
        }

        [HarmonyPatch(typeof(BattleUnitEmotionDetail), "LevelUp")]
        private static class LevelUp
        {
            [HarmonyPriority(Priority.Last)]
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                // The level is assigned before max Light is calculated and refilled. Waiting
                // for OnLevelUpEmotion would miss that refill for max-Light passives.
                var level = typeof(BattleUnitEmotionDetail).Field("_emotionLevel");
                var result = new List<CodeInstruction>();
                foreach (var instruction in instructions)
                {
                    result.Add(instruction);
                    if (instruction.opcode != OpCodes.Stfld || !Equals(instruction.operand, level)) continue;
                    result.Add(new CodeInstruction(OpCodes.Ldarg_0));
                    result.Add(CodeInstruction.LoadField(typeof(BattleUnitEmotionDetail), "_self"));
                    result.Add(CodeInstruction.Call(typeof(ExtendedAttributionBattle), nameof(SyncEmotion)));
                }
                return result;
            }
        }

        [HarmonyPatch(typeof(BattleUnitEmotionDetail), nameof(BattleUnitEmotionDetail.SetEmotionLevel))]
        private static class SetLevel
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(BattleUnitModel ____self)
            {
                SyncEmotion(____self);
            }
        }
    }
}
