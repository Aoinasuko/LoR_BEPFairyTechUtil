using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using GameSave;
using LOR_DiceSystem;

[assembly: InternalsVisibleTo("BEPFTU.SimulationBattle")]
[assembly: InternalsVisibleTo("BEPFTU.RuinaDuelPatch")]

namespace BEPFTU.Base
{
    // These are the parts of a fusion that survive a transfer to a different save.
    // Never transfer an inventory instance ID or a reference to the reserved book.
    internal sealed class SparringFusion
    {
        internal LorId Material;
        internal string Name;
        internal bool Forbidden;
        internal int Hp, Break, Resistance;
        internal AtkResist ResistValue;
        internal List<LorId> Passives;
        internal DiceCardXmlInfo Legend;
    }

    // PageAppend registers this optional bridge. Neither feature loads the other DLL.
    internal abstract class SparringPages
    {
        internal static SparringPages Current { get; set; }

        internal abstract SaveData ExportRecipes();
        internal abstract DiceCardXmlInfo[] Sources(DiceCardXmlInfo page);
        internal abstract DiceCardXmlInfo Compose(string owner, DiceCardXmlInfo basis, DiceCardXmlInfo material,
            int baseDie, int materialDie, bool append, bool? forbidden, string name,
            int? temporaryId = null, int? nameSlot = null);
        internal abstract void ClearTemporary(string owner);

        internal abstract BookXmlInfo OriginalBook(BookXmlInfo book);
        internal abstract SparringFusion GetFusion(BookModel book);
        internal abstract void ApplyFusion(BookModel book, SparringFusion fusion);
        internal abstract IEnumerable<(BookModel Book, List<PassiveXmlInfo> Skills)> GetDonors(BookModel book);
        internal abstract void ApplyExtra(BookModel book, List<(BookModel Book, List<PassiveXmlInfo> Skills)> donors);
        internal abstract void CopyExtra(BookModel source, BookModel destination);
        internal abstract IEnumerable<FieldInfo> TrialFields(bool hasInscription);
    }
}
