using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace InscribedReceptions
{
    // Native waves are renumbered after each win. Store the actual challenge act with its guests.
    internal sealed class ChallengeWaveInfo : StageWaveInfo
    {
        private static readonly MethodInfo ShallowCopy = AccessTools.Method(typeof(object), "MemberwiseClone");
        private static readonly int[] AdditionalGuests = { 5, 10, 20, 30 };
        private static readonly int[] SpeedIIIUnlocks = { 3, 9, 15, 26, 36 };
        private readonly int act;

        internal ChallengeWaveInfo(int act)
        {
            this.act = act;
            availableNumber = 5;
        }

        internal int GuestCount => 1 + Array.FindAll(AdditionalGuests, threshold => act >= threshold).Length;

        internal void ConfigureParty(List<UnitBattleDataModel> guests, Random random)
        {
            int boosted = Math.Min(guests.Count, Array.FindAll(SpeedIIIUnlocks, threshold => act >= threshold).Length);
            for (int i = 0; i < guests.Count; i++)
            {
                // Sample without replacement so precisely the scheduled number get Speed III.
                bool speedIII = boosted > 0 && random.Next(guests.Count - i) < boosted;
                Configure(guests[i], random, speedIII);
                if (speedIII) boosted--;
            }
        }

        internal void Configure(UnitBattleDataModel guest, Random random, bool speedIII)
        {
            var unit = guest.unitData;
            var appearance = unit.bookItem;
            // BookXmlInfo.Copy() returns the catalog object. Keep template lists read-only
            // and give this guest its own equipment stats and both native passive ID lists.
            var info = (BookXmlInfo)ShallowCopy.Invoke(appearance.ClassInfo, null);
            var stats = (BookEquipEffect)ShallowCopy.Invoke(info.EquipEffect, null);
            long growth = 5L * (act - 1);
            stats.Hp = (int)Math.Min(int.MaxValue, 200 + growth);
            stats.Break = (int)Math.Min(int.MaxValue, 100 + growth);
            stats.HpReduction = 0;
            stats.StartPlayPoint = stats.MaxPlayPoint = Math.Min(7, 4 + (act - 1) / 3);
            stats.PassiveList = ChallengePassives.Roll(random, speedIII);
            stats._PassiveList = stats.PassiveList.ConvertAll(id => new LorIdXml(id.packageId, id.id));
            info.EquipEffect = stats;
            info.RangeType = EquipRangeType.Hybrid;

            var book = new ChallengeBook(info);
            book.SetCharacterName(appearance.GetCharacterName());
            unit.EquipBook(book, isEnemySetting: true, force: true);
            // Native battle preparation reads the cached HP and passive models from this point.
            // Refreshhp recalculates both using the new book before the guest is displayed or deployed.
            guest.Refreshhp();
        }
    }

    internal sealed class ChallengeBook : BookModel
    {
        internal ChallengeBook(BookXmlInfo info) : base(info) { }
    }
}
