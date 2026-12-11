using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using LOR_DiceSystem;

namespace BEPSaveBattleFormation
{
    public sealed class ExtendedDonor
    {
        public int InstanceId;
        public string Package;
        public int BookId;
        [System.Xml.Serialization.XmlAttribute] public string FusionId;
        public List<ExtendedPassive> Passives = new List<ExtendedPassive>();
    }

    public sealed class ExtendedPassive
    {
        public string Package;
        public int Id;
    }

    internal static class CompositionBridge
    {
        private const string PackageId = "bep.pageappend";
        private static readonly Lazy<Binding> Optional = new Lazy<Binding>(Bind);
        private static readonly Func<bool> DeferSave = () => true;

        // Resolve after the library is open, when every enabled mod has finished initialization.
        private static Binding Bind()
        {
            if (!BEPFTU.Base.Features.IsActive("PageAppend")) return null;
            var host = AppDomain.CurrentDomain.GetAssemblies().Single(a => a.GetName().Name == "BEPFTU.PageAppend");
            return new Binding(host);
        }

        // PageAppend has no public API for the attribution editor. Keep the version-sensitive
        // names here and use its own validated draft and commit for all forward changes.
        private sealed class Binding
        {
            private const BindingFlags Flags = BindingFlags.NonPublic | BindingFlags.Public |
                BindingFlags.Static | BindingFlags.Instance;
            internal readonly FieldInfo Assigned, Donors;
            internal readonly MethodInfo Begin, Commit, Recipient, AddDonor, RemoveDonor, Select, GetPassives;
            internal readonly MethodInfo GetStorageWarning, GetCreatedPages;
            internal readonly Func<BookModel, string> GetKeyPageFusionId;

            internal Binding(Assembly assembly)
            {
                var extended = assembly.GetType("BEPPageAppend.ExtendedAttribution", true);
                var draft = assembly.GetType("BEPPageAppend.AttributionDraft", true);
                var pages = assembly.GetType("BEPPageAppend.PageInscriptionApi", true);
                var persistence = assembly.GetType("BEPPageAppend.CompositionPersistence", true);
                Assigned = Field(extended, "Assigned");
                Donors = Field(draft, "Donors");
                Begin = Method(extended, "Begin", typeof(BookModel));
                Commit = Method(extended, "Commit", draft, typeof(Func<bool>), typeof(string).MakeByRefType());
                Recipient = Method(extended, "Recipient", typeof(BookModel));
                AddDonor = Method(draft, "AddDonor", typeof(BookModel));
                RemoveDonor = Method(draft, "RemoveDonor", typeof(BookModel));
                Select = Method(draft, "Select", typeof(BookModel), typeof(LorId));
                GetPassives = Method(draft, "GetPassives", typeof(BookModel));
                GetStorageWarning = Method(persistence, "get_StorageWarning");
                GetCreatedPages = Method(pages, "GetCreatedPages");
                var identity = Method(pages, "GetKeyPageFusionId", typeof(BookModel));
                GetKeyPageFusionId = (Func<BookModel, string>)identity.CreateDelegate(typeof(Func<BookModel, string>));
            }

            private static FieldInfo Field(Type type, string name) =>
                type.GetField(name, Flags) ?? throw new MissingFieldException(type.FullName, name);
            private static MethodInfo Method(Type type, string name, params Type[] args) =>
                type.GetMethod(name, Flags, null, args, null) ?? throw new MissingMethodException(type.FullName, name);
            internal IDictionary Assignments => (IDictionary)Assigned.GetValue(null);
            internal List<BookModel> DraftDonors(object draft) => (List<BookModel>)Donors.GetValue(draft);
            internal string Warning => (string)GetStorageWarning.Invoke(null, null);
        }

        internal static string FusionId(BookModel book) => Optional.Value?.GetKeyPageFusionId?.Invoke(book);

        // Ordinary pages can use another ordinary copy, as in the original loadout format.
        // Fusions share their base's catalogue ID, so require both the physical book and
        // its saved fusion identity. Dismantling and fusing it again creates a different item.
        internal static bool MatchesBook(BookModel book, LorId id, int instance, string expectedFusion)
        {
            if (book?.ClassInfo == null || book.ClassInfo.isError || book.BookId != id) return false;
            var actual = FusionId(book);
            return string.IsNullOrEmpty(expectedFusion) ? string.IsNullOrEmpty(actual) :
                book.instanceId == instance && string.Equals(expectedFusion, actual, StringComparison.Ordinal);
        }

        internal static List<ExtendedDonor> Capture(BookModel book)
        {
            var saved = new List<ExtendedDonor>();
            var api = Optional.Value;
            if (api == null) return saved;
            string warning = api.Warning;
            if (warning != null) throw new InvalidOperationException(warning);
            object draft = api.Assignments[book];
            if (draft == null) return saved;
            foreach (var donor in api.DraftDonors(draft))
            {
                var selected = (List<PassiveXmlInfo>)api.GetPassives.Invoke(draft, new object[] { donor });
                saved.Add(new ExtendedDonor
                {
                    InstanceId = donor.instanceId,
                    Package = donor.BookId.packageId,
                    BookId = donor.BookId.id,
                    FusionId = FusionId(donor),
                    Passives = selected.Select(p => new ExtendedPassive { Package = p.id.packageId, Id = p.id.id }).ToList()
                });
            }
            return saved;
        }

        internal static bool CanEquip(BookModel book)
        {
            var api = Optional.Value;
            return api == null || (api.Warning == null && api.Recipient.Invoke(null, new object[] { book }) == null);
        }

        internal static bool IsDonorUnavailable(BookModel book)
        {
            var api = Optional.Value;
            return api != null && (!CanEquip(book) || api.Assignments.Contains(book));
        }

        internal static bool Clear(BookModel target) => Apply(target, null);

        internal static bool ReleaseDonor(BookModel recipient, BookModel donor)
        {
            var api = Optional.Value;
            if (api == null) return true;
            if (api.Warning != null) return false;
            if (api.Recipient.Invoke(null, new object[] { donor }) != recipient || recipient == null) return true;
            object draft = api.Begin.Invoke(null, new object[] { recipient });
            if (draft == null) return false;
            api.RemoveDonor.Invoke(draft, new object[] { donor });
            return Commit(api, draft);
        }

        internal static bool Apply(BookModel target, List<ExtendedDonor> desired,
            Action<BookModel> beforeDonorChange = null, BookModel transferSource = null)
        {
            var api = Optional.Value;
            bool empty = desired == null || desired.Count == 0;
            if (api == null) return empty;
            if (api.Warning != null) return false;
            if (empty && !api.Assignments.Contains(target)) return true;
            object draft = api.Begin.Invoke(null, new object[] { target });
            if (draft == null) return false;
            foreach (var donor in api.DraftDonors(draft).ToArray())
                api.RemoveDonor.Invoke(draft, new object[] { donor });
            object previousSource = transferSource == null || transferSource == target ? null : api.Assignments[transferSource];
            bool committed = false;
            try
            {
                if (!empty)
                {
                    foreach (var row in desired)
                        if (!AddDonor(api, draft, row, previousSource == null ? null : transferSource)) return false;
                }
                if (beforeDonorChange != null)
                    foreach (var donor in api.DraftDonors(draft)) beforeDonorChange(donor);
                // PageAppend returns newly reserved donors' cards and rolls back those changes
                // itself on failure. The equipment transaction saves the completed floor.
                committed = Commit(api, draft);
                return committed;
            }
            finally
            {
                if (!committed && previousSource != null) api.Assignments[transferSource] = previousSource;
            }
        }

        private static bool AddDonor(Binding api, object draft, ExtendedDonor row, BookModel transferSource)
        {
            if (row?.Passives == null || row.Passives.Any(p => p == null)) return false;
            var id = new LorId(row.Package ?? "", row.BookId);
            var ids = row.Passives.Select(p => new LorId(p.Package ?? "", p.Id)).ToList();
            var inventory = Singleton<BookInventoryModel>.Instance.GetBookListAll();
            var candidates = inventory.Where(b => MatchesBook(b, id, row.InstanceId, row.FusionId))
                .OrderByDescending(b => b.instanceId == row.InstanceId)
                .ThenByDescending(b => b.IsEmptyDeckAll());
            var donor = candidates.FirstOrDefault(b => (bool)api.AddDonor.Invoke(draft, new object[] { b }));
            if (donor == null && transferSource != null)
            {
                // Default pages belong to their librarian. Move only the original donor if
                // it is still reserved by that page with the exact saved passive selection.
                var source = api.Begin.Invoke(null, new object[] { transferSource });
                if (source == null) return false;
                donor = api.DraftDonors(source).Find(b => b.instanceId == row.InstanceId && MatchesBook(b, id, row.InstanceId, row.FusionId));
                if (donor == null) return false;
                var selected = (List<PassiveXmlInfo>)api.GetPassives.Invoke(source, new object[] { donor });
                if (selected.Count != ids.Count || !new HashSet<LorId>(selected.Select(p => p.id)).SetEquals(ids)) return false;
                api.RemoveDonor.Invoke(source, new object[] { donor });
                if (!Commit(api, source) || !(bool)api.AddDonor.Invoke(draft, new object[] { donor })) return false;
            }
            return donor != null && ids.All(passive =>
                (bool)api.Select.Invoke(draft, new object[] { donor, passive }));
        }

        private static bool Commit(Binding api, object draft) =>
            (bool)api.Commit.Invoke(null, new object[] { draft, DeferSave, null });

        internal static Action Checkpoint()
        {
            var api = Optional.Value;
            if (api == null) return () => { };
            var assignments = api.Assignments;
            var previous = new Dictionary<BookModel, object>();
            foreach (DictionaryEntry row in assignments) previous.Add((BookModel)row.Key, row.Value);
            // Begin edits a copy, and Commit replaces the draft. The previous entries remain intact.
            return () =>
            {
                assignments.Clear();
                foreach (var row in previous) assignments.Add(row.Key, row.Value);
            };
        }

        internal static bool IsAvailableCard(LorId id)
        {
            if (id.packageId != PackageId) return true;
            var api = Optional.Value;
            if (api == null || api.Warning != null) return false;
            var pages = (List<DiceCardXmlInfo>)api.GetCreatedPages.Invoke(null, null);
            var card = ItemXmlDataList.instance.GetCardItem(id, true);
            return card != null && !card.isError && card.id == id && pages.Any(p => ReferenceEquals(p, card));
        }
    }
}
