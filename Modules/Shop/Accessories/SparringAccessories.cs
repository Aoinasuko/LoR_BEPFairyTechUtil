using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using BEPFTU.Base;
using UI;

namespace BEPLibraryShop
{
    // Detached key pages never own or reserve stock. Keep their slots out of the shop
    // save, even when an import fails before the stage can take ownership of the books.
    internal sealed class SparringAccessories : SparringEquipment
    {
        internal override string BundledPackage => Entry.PackageId;
        private static readonly ConditionalWeakTable<BookModel, LorId> Slots = new ConditionalWeakTable<BookModel, LorId>();

        internal static bool IsPreparing => BEPFTU.Base.Features.IsActive("SimulationBattle") &&
            UI.UIController.Instance?.CurrentUIPhase == UIPhase.BattleSetting &&
            Singleton<StageController>.Instance.GetStageModel()?.ClassInfo?.workshopID == StagePackage;

        internal static bool IsCopy(BookModel book) => book != null && Slots.TryGetValue(book, out _);

        // Called by the optional SimulationBattle assembly after both initializers have run.
        internal override LorId EquippedId(BookModel book) => ShopEconomy.Equipped(book)?.Id;

        internal override bool Attach(BookModel book, LorId id)
        {
            if (id != null && book?.ClassInfo != null && !ShopCatalog.IsPresent(book.ClassInfo)) return false;
            if (id != null && (!Entry.Ready || ShopCatalog.FindAccessory(id) == null)) return false;
            // An empty slot must override any accessory declared by the enemy deck XML.
            Slots.Add(book, id ?? LorId.None);
            return true;
        }

        internal override void Clear(IEnumerable<BookModel> books)
        {
            AccessoryBattle.EndSparring();
            foreach (var book in books) Slots.Remove(book);
        }

        internal override IEnumerable<(FieldInfo Field, object Value)> TrialState() => AccessoryBattle.TrialState();

        internal static bool TryGet(BookModel book, out LorId id) => Slots.TryGetValue(book, out id);
    }
}
