using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPPageAppend
{
    // The passive's package identifies its donor package; the numeric ID is the donor's ID.
    // Two workshops can therefore supply different legacies for the same numeric page ID.
    internal static class CoreFusionLore
    {
        private const string PackagePrefix = "@" + Entry.PackageId + ".lore.";
        private const string Script = "BEPPageAppendCoreLore";
        private static readonly ConditionalWeakTable<DiceCardXmlInfo, PassiveXmlInfo> Definitions =
            new ConditionalWeakTable<DiceCardXmlInfo, PassiveXmlInfo>();

        internal static LorId PassiveId(LorId page) => new LorId(PackagePrefix + page.packageId, page.id);
        private static bool IsLore(LorId id) =>
            id?.packageId != null && id.packageId.StartsWith(PackagePrefix, StringComparison.Ordinal);

        internal static DiceCardXmlInfo Source(BookModel book)
        {
            var ids = book?.ClassInfo?.EquipEffect?.PassiveList;
            if (ids != null)
                foreach (var id in ids)
                    if (IsLore(id)) return Resolve(id);
            return null;
        }

        private static DiceCardXmlInfo Resolve(LorId id)
        {
            var source = new LorId(id.packageId.Substring(PackagePrefix.Length), id.id);
            var page = CompositionStore.ResolveLegacySource(source);
            return CanUse(page) && page.id == source ? page : null;
        }

        internal static bool CanUse(DiceCardXmlInfo page) =>
            page?.Spec != null && page.optionList != null && !page.isError && !BEPFTU.Base.PageProtection.IsBlank(page) &&
            (!string.IsNullOrWhiteSpace(page.Script) || HasSingleUse(page));

        // Other mods also report temporary deck removal through IsExhaustOnUse.
        // Only the printed option grants Single-use to all of the wearer's cards.
        internal static bool HasSingleUse(DiceCardXmlInfo page) => Effects.HasPrintedSingleUse(page);

        // PassiveXmlInfo stores an int. Use the source definition's Light cost,
        // independent of in-hand discounts, buffs and the wearer's current Light.
        internal static int Cost(DiceCardXmlInfo page) => page?.Spec == null ? 0 :
            (int)Math.Max(0L, Math.Min(int.MaxValue, 2L * page.Spec.Cost + 2));
        internal static string Name(DiceCardXmlInfo page) => L10n.Format("FusionLoreName", page.Name);
        internal static string Description(DiceCardXmlInfo page) =>
            L10n.Format("FusionLoreDesc", Effects.PageEffectText(page, includeExhaust: true));

        [HarmonyPatch(typeof(PassiveXmlList), nameof(PassiveXmlList.GetData), typeof(LorId))]
        private static class ResolvePassive
        {
            [HarmonyPriority(Priority.Last)]
            private static bool Prefix(LorId id, ref PassiveXmlInfo __result)
            {
                if (!IsLore(id)) return true;
                var page = Resolve(id);
                if (page == null) return false;
                __result = Definitions.GetValue(page, key => new PassiveXmlInfo
                {
                    workshopID = id.packageId, _id = id.id, script = Script, rare = Rarity.Unique,
                    CanGivePassive = false, CanReceivePassive = false
                });
                // Reflect the current catalogue cost and language, including on cached rows.
                __result.cost = Cost(page);
                __result.name = Name(page);
                __result.desc = Description(page);
                return false;
            }
        }
    }

    // The game discovers passive scripts by class name. Its book and battle UIs both
    // render this native passive; CoreLoreBattle binds the effects before hand callbacks.
    public sealed class PassiveAbility_BEPPageAppendCoreLore : PassiveAbilityBase { }
}
