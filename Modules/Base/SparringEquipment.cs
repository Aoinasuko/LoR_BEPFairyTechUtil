using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("BEPFTU.Shop")]

namespace BEPFTU.Base
{
    // The shop owns both the accessory catalog and the detached equipment slots.
    internal abstract class SparringEquipment
    {
        internal const string StagePackage = ModPaths.PackageId + ".simulationbattle";
        internal static SparringEquipment Current { get; set; }

        internal abstract string BundledPackage { get; }
        internal abstract LorId EquippedId(BookModel book);
        internal abstract bool Attach(BookModel book, LorId id);
        internal abstract void Clear(IEnumerable<BookModel> books);
        internal abstract IEnumerable<(FieldInfo Field, object Value)> TrialState();
    }
}
