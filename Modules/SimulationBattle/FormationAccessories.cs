using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Xml;
using BEPFTU.Base;

namespace BEPFTU.SimulationBattle
{
    internal static class FormationAccessories
    {
        private static SparringEquipment Shop => SparringEquipment.Current;

        internal static void Copy(BookModel source, BookModel destination)
        {
            if (Shop != null) Attach(destination, Shop.EquippedId(source));
        }

        internal static void Write(BookModel book, XmlElement element, Action<string> require)
        {
            var id = Shop?.EquippedId(book);
            if (id == null) return;
            require("BEPFTU.Shop");
            if (id.packageId != Shop.BundledPackage) require(id.packageId);
            FormationRoster.SetId(FormationRoster.Add(element, "Accessory"), id);
        }

        internal static void Read(BookModel book, XmlElement element)
        {
            var slot = FormationRoster.One(element, "Accessory", true);
            if (Shop == null)
            {
                if (slot != null)
                    throw new InvalidDataException(FormationShare.Text(
                        "アクセサリページを使用するには「ショップ」を有効にしてください。",
                        "Enable Library shop to use accessory pages."));
                return;
            }
            Attach(book, slot == null ? null : FormationRoster.Id(slot));
        }

        private static void Attach(BookModel book, LorId id)
        {
            if (!Shop.Attach(book, id))
                throw new InvalidDataException(FormationShare.Text(
                    "アクセサリページが見つかりません。", "Accessory page unavailable.") + " " + id);
        }

        internal static void CaptureTrialState(List<FieldInfo> fields, List<object> roots)
        {
            if (Shop == null) return;
            // Replace any values already discovered through Harmony with the trial state.
            int offset = roots.Count - fields.Count;
            foreach (var pair in Shop.TrialState())
            {
                int index = fields.IndexOf(pair.Field);
                if (index >= 0) roots[offset + index] = pair.Value;
                else
                {
                    fields.Add(pair.Field);
                    roots.Add(pair.Value);
                }
            }
        }

        internal static void Clear(IEnumerable<BookModel> books) => Shop?.Clear(books);
    }
}
