using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Xml;
using BEPFTU.Base;
using HarmonyLib;
using LOR_DiceSystem;
using Mod;

namespace BEPKeywordSet
{
    internal static class DieDefinitions
    {
        private static readonly Dictionary<LorId, int> BasePowers = new Dictionary<LorId, int>();
        private static DieCatalog catalog;
        internal static DieCatalog Catalog
        {
            get => catalog ?? (catalog = LoadBuiltIns());
            set => catalog = value;
        }

        private static DieCatalog LoadBuiltIns()
        {
            var result = new DieCatalog(Warn);
            result.Load(ModPaths.ModRoot);
            return result;
        }

        internal static bool TryGetBasePower(LorId id, out int value)
        {
            value = 0;
            return id != null && BasePowers.TryGetValue(id, out value);
        }

        internal static void Reload()
        {
            BasePowers.Clear();
            bindings = new ConditionalWeakTable<DiceBehaviour, Binding[]>();
            Catalog = LoadBuiltIns();
            Catalog.LoadActiveMods();
            CardXml.ReadAll(ReadPage);
        }

        internal static void ReadPage(XmlElement card, LorId id)
        {
            if (card["BasePower"] is XmlElement power && ReadNumber(power, "Value", out int value))
                BasePowers[id] = value;
            var list = card["BehaviourList"];
            if (list == null || (list.SelectSingleNode("Behaviour[@BEPExtraDice]") == null && !LegacyDieAttributes.HasDice(list))) return;
            var dice = ItemXmlDataList.instance.GetCardItem(id, errNull: true)?.DiceBehaviourList;
            if (dice == null) return;
            int index = 0;
            foreach (XmlElement element in list.SelectNodes("Behaviour"))
            {
                if (index >= dice.Count) break;
                ReadDie(element, dice[index], id + ", die " + (index + 1), Warn);
                index++;
            }
        }

        internal static bool ReadNumber(XmlElement node, string attribute, out int number) =>
            int.TryParse(node.GetAttribute(attribute), NumberStyles.Integer, CultureInfo.InvariantCulture, out number);

        private static void Warn(string message) => Singleton<ModContentManager>.Instance.AddWarningLog("[BEPFTU.ExtraDice] " + message);

        internal static void ReadDie(XmlElement element, DiceBehaviour die, string source, Action<string> warn)
        {
            if (die == null) return;
            Clear(die);
            string id;
            int? power = null;
            if (element.HasAttribute("BEPExtraDice"))
            {
                id = element.GetAttribute("BEPExtraDice").Trim();
                if (element.HasAttribute("BEPExtraDicePower"))
                {
                    if (!ReadNumber(element, "BEPExtraDicePower", out int amount))
                    {
                        warn(source + ": BEPExtraDicePower requires a signed integer.");
                        return;
                    }
                    power = amount;
                }
            }
            else
            {
                id = LegacyDieAttributes.Read(element, source, warn, out power);
                if (id == null) return;
            }

            var definition = Catalog.Find(id);
            if (definition == null) warn(source + ": unknown BEPExtraDice '" + id + "'.");
            else if (!definition.Accepts(die)) warn(source + ": " + id + " cannot be used on " + die.Type + ".");
            else Bind(die, definition, power ?? definition.Power);
        }

        // A page specifies one definition. Temporary coin conversions and the duel
        // bridge can add marks at runtime. Copies share an immutable snapshot.
        internal sealed class Binding
        {
            internal readonly DieDefinition Definition;
            internal readonly int Power;
            internal Binding(DieDefinition definition, int power) { Definition = definition; Power = power; }
        }

        private static ConditionalWeakTable<DiceBehaviour, Binding[]> bindings =
            new ConditionalWeakTable<DiceBehaviour, Binding[]>();

        private static Binding[] Get(DiceBehaviour die) =>
            die != null && bindings.TryGetValue(die, out var entries) ? entries : Array.Empty<Binding>();

        internal static Binding Find<T>(DiceBehaviour die) where T : BEPExtraDice_Base
        {
            foreach (var entry in Get(die))
                if (entry.Definition.Effect is T) return entry;
            return null;
        }

        internal static DieStyle Style(DiceBehaviour die)
        {
            var entries = Get(die);
            foreach (var entry in entries)
                if (entry.Definition.Style.Animation != DieAnimation.Coin) return entry.Definition.Style;
            return entries.Length == 0 ? null : entries[0].Definition.Style;
        }

        internal static DieStyle CoinStyle(DiceBehaviour die)
        {
            var entries = Get(die);
            // A temporary conversion supersedes any purely decorative coin.
            for (int i = entries.Length - 1; i >= 0; i--)
                if (entries[i].Definition.Style.Animation == DieAnimation.Coin) return entries[i].Definition.Style;
            return null;
        }

        internal static void AddKeywords(DiceBehaviour die, List<string> keywords)
        {
            foreach (var entry in Get(die))
                foreach (var keyword in entry.Definition.Keywords)
                    if (!keywords.Contains(keyword)) keywords.Add(keyword);
        }

        internal static void Clear(DiceBehaviour die)
        {
            Void_Die.Unmark(die);
            bindings.Remove(die);
        }

        internal static void Mark(DiceBehaviour die, string id, int? power = null)
        {
            var definition = Catalog.Find(id);
            if (definition != null && definition.Accepts(die)) Bind(die, definition, power ?? definition.Power);
        }

        internal static void Bind(DiceBehaviour die, DieDefinition definition, int power)
        {
            var next = new Binding(definition, power);
            if (definition.Effect is BEPExtraDice_Void)
            {
                bindings.Remove(die);
                Void_Die.Apply(die);
            }
            if (bindings.TryGetValue(die, out var prior))
            {
                var entries = new List<Binding>(prior);
                entries.RemoveAll(item => item.Definition.Id == definition.Id ||
                    (item.Definition.Effect is BEPExtraDice_Coin && definition.Effect is BEPExtraDice_Coin));
                entries.Add(next);
                bindings.Remove(die);
                bindings.Add(die, entries.ToArray());
            }
            else bindings.Add(die, new[] { next });
        }

        [HarmonyPatch(typeof(DiceBehaviour), nameof(DiceBehaviour.Copy))]
        private static class Patch_Copy
        {
            private static void Postfix(DiceBehaviour __instance, DiceBehaviour __result)
            {
                if (bindings.TryGetValue(__instance, out var entries)) bindings.Add(__result, entries);
            }
        }

        // Ruina restores the initial bonuses on every reroll just before this
        // event. Run in that window, before the native die abilities execute.
        [HarmonyPatch(typeof(BattleDiceBehavior), nameof(BattleDiceBehavior.OnEventDiceAbility))]
        private static class Patch_BeforeRoll
        {
            private static void Prefix(BattleDiceBehavior __instance, DiceCardAbilityBase.DiceCardPassiveType dicePassiveType)
            {
                if (dicePassiveType == DiceCardAbilityBase.DiceCardPassiveType.BeforeRollDice)
                    Dispatch(__instance, true);
            }
        }

        [HarmonyPatch(typeof(BattleDiceBehavior), nameof(BattleDiceBehavior.RollDice))]
        private static class Patch_AfterRoll
        {
            private static void Postfix(BattleDiceBehavior __instance) => Dispatch(__instance, false);
        }

        private static void Dispatch(BattleDiceBehavior die, bool before)
        {
            foreach (var entry in Get(die.behaviourInCard))
            {
                var effect = entry.Definition.Effect;
                try
                {
                    if (before) effect?.BeforeRollDice(die, entry.Power);
                    else effect?.AfterRollDice(die, entry.Power);
                }
                catch (Exception error) { Warn(entry.Definition.Id + ": " + error.GetBaseException().Message); }
            }
        }
    }
}
