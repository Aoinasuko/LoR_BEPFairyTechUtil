using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using LOR_DiceSystem;

namespace BEPKeywordSet
{
    internal static partial class PageInscription_Adapter
    {
        internal const string PreviewPackage = "bep.pageappend.preview";
        private const string FacePrefix = "@bep.pageappend.face/";
        private const string TemporaryPackage = "bep.pageappend.temporary";

        private sealed class PageInscription_Face
        {
            internal DiceCardXmlInfo Page, Basis, Material;
            internal int Wait;
            internal int GroupCount;
            internal Page_Keywords.Incineration_Definition Incineration;
            internal Page_Keywords.Evolution_Definition Evolution;
            internal bool Banned;
            internal int Index;
            internal PageInscription_Face[] Family;
        }

        // A recipe can be a hidden ancestor in an older save. Keep its derived definitions
        // reachable from that recipe without publishing any of its IDs in the game catalog.
        private static readonly ConditionalWeakTable<DiceCardXmlInfo, PageInscription_Face> Definitions =
            new ConditionalWeakTable<DiceCardXmlInfo, PageInscription_Face>();
        private static readonly Dictionary<LorId, DiceCardXmlInfo> PrivatePages = new Dictionary<LorId, DiceCardXmlInfo>();
        private static readonly Dictionary<LorId, DiceCardXmlInfo> Owners = new Dictionary<LorId, DiceCardXmlInfo>();

        private delegate DiceCardXmlInfo PageInscription_ComposePrint(DiceCardXmlInfo basis, DiceCardXmlInfo material,
            LorId id, int baseDie, int materialDie, bool effectOnly);
        private static PageInscription_ComposePrint composePrint;
        private static Func<DiceCardXmlInfo, bool> isForbidden;
        private static Action<DiceCardXmlInfo, bool> setForbidden;
        private static Func<DiceCardXmlInfo, DiceCardXmlInfo> copyPrint;
        [ThreadStatic] private static bool buildingFaces;

        internal static bool IsPrivatePackage(string package) => package == PreviewPackage ||
            (package != null && package.StartsWith(FacePrefix, StringComparison.Ordinal));

        internal static bool TryGetFace(LorId id, out DiceCardXmlInfo page)
        {
            page = null;
            return id != null && PrivatePages.TryGetValue(id, out page);
        }

        internal static bool HasKeyword(LorId id) =>
            Page_Keywords.IsBanned(id) || Page_Keywords.GetEvolution(id) != null || Page_Keywords.HasIncineration(id) ||
            Page_Keywords.GetGroupCombatCount(id) > 0 || Page_Keywords.TryGetRecollectionWait(id, out _) || Other(id) != null;

        private static DiceCardXmlInfo Other(LorId id)
        {
            if (!Page_Keywords.TryGetChoiceTarget(id, out var next)) return null;
            var other = TryGetFace(next, out var stored) ? stored : ItemXmlDataList.instance.GetCardItem(next, true);
            return other?.Spec != null && !other.isError && other.id != id ? other : null;
        }

        private static DiceCardXmlInfo Other(DiceCardXmlInfo page)
        {
            if (!Definitions.TryGetValue(page, out var face)) return Other(page.id);
            return face.Family.Length == 1 ? null : face.Family[(face.Index + 1) % face.Family.Length].Page;
        }

        private static int Wait(DiceCardXmlInfo page)
        {
            if (Definitions.TryGetValue(page, out var face)) return face.Wait;
            return Page_Keywords.TryGetRecollectionWait(page.id, out int value) ? value : 0;
        }

        private static Page_Keywords.Incineration_Definition Burn(DiceCardXmlInfo page) =>
            Definitions.TryGetValue(page, out var face) ? face.Incineration : Page_Keywords.GetIncineration(page.id);

        internal static int GroupCount(DiceCardXmlInfo page) =>
            Definitions.TryGetValue(page, out var face) ? face.GroupCount : Page_Keywords.GetGroupCombatCount(page.id);

        internal static Page_Keywords.Evolution_Definition EvolutionOf(DiceCardXmlInfo page) =>
            Definitions.TryGetValue(page, out var face) ? face.Evolution : Page_Keywords.GetEvolution(page.id);

        internal static bool IsBanned(DiceCardXmlInfo page) => page != null &&
            (Definitions.TryGetValue(page, out var face) ? face.Banned : Page_Keywords.IsBanned(page.id));

        // Workbench prints may be rendered before their IDs are published.
        internal static bool TryGetIncinerationCost(DiceCardXmlInfo page, out int cost)
        {
            var burn = Burn(page);
            cost = burn?.Cost ?? 0;
            return burn != null;
        }

        private static LorId FaceId(LorId root, int index) =>
            new LorId(FacePrefix + index.ToString(CultureInfo.InvariantCulture) + "/" + root.packageId, root.id);

        // This postfix only attaches definitions. The owning API publishes them when it
        // actually registers the page, so failed purchases and hidden ancestors leave no IDs.
        private static void Composed(DiceCardXmlInfo basePage, DiceCardXmlInfo material, LorId resultId,
            int baseDie, int materialDie, bool effectOnly, DiceCardXmlInfo __result)
        {
            if (buildingFaces || __result == null) return;
            var alternateBase = Other(basePage);
            var alternateMaterial = Other(material);
            var front = MakeFace(__result, basePage, material);
            if (alternateBase == null && alternateMaterial == null && front.Wait == 0 &&
                front.Incineration == null && front.Evolution == null && !front.Banned && front.GroupCount == 0) return;
            var faces = new List<PageInscription_Face> { front };
            buildingFaces = true;
            try
            {
                if (alternateBase != null) Add(alternateBase, material);
                if (alternateBase != null && alternateMaterial != null) Add(alternateBase, alternateMaterial);
                if (alternateMaterial != null) Add(basePage, alternateMaterial);
            }
            finally { buildingFaces = false; }
            // Deck legality belongs to the crafted page, regardless of its displayed Choice face.
            if (faces.Exists(face => face.Banned))
                foreach (var face in faces) face.Banned = true;
            Attach(faces.ToArray());

            void Add(DiceCardXmlInfo basisFace, DiceCardXmlInfo materialFace)
            {
                LorId id = FaceId(resultId, faces.Count);
                var page = BuildAlternate(basisFace, materialFace, material, id, baseDie, materialDie, effectOnly);
                faces.Add(MakeFace(page, basisFace, materialFace));
            }
        }

        private static DiceCardXmlInfo BuildAlternate(DiceCardXmlInfo basis, DiceCardXmlInfo material,
            DiceCardXmlInfo donor, LorId id, int baseDie, int materialDie, bool append)
        {
            if (baseDie < 0) return composePrint(basis, material, id, -1, -1, false);
            int count = basis.DiceBehaviourList.Count;
            int index = Math.Max(0, Math.Min(baseDie, count - 1));
            if (count > 0 && ReferenceEquals(material, donor))
                return composePrint(basis, material, id, index, materialDie, append);

            var page = composePrint(basis, material, id, -1, -1, false);
            // Use the host to build the selected die. It records its exact originating
            // script/slot and every appended ability in its own private copy/dispatch tables.
            var editingBasis = basis;
            if (count == 0)
            {
                editingBasis = basis.Copy();
                editingBasis.DiceBehaviourList = new List<DiceBehaviour> { donor.DiceBehaviourList[materialDie] };
            }
            var edited = composePrint(editingBasis, donor, id, index, materialDie, append && count > 0);
            if (count == 0) page.DiceBehaviourList.Add(edited.DiceBehaviourList[index]);
            else page.DiceBehaviourList[index] = edited.DiceBehaviourList[index];
            return page;
        }

        private static PageInscription_Face MakeFace(DiceCardXmlInfo page, DiceCardXmlInfo basis, DiceCardXmlInfo material)
        {
            long total = (long)Wait(basis) + Wait(material);
            return new PageInscription_Face { Page = page, Basis = basis, Material = material, Wait = (int)Math.Min(int.MaxValue, total),
                GroupCount = (int)Math.Min(int.MaxValue, (long)GroupCount(basis) + GroupCount(material)),
                Incineration = CombineBurns(Burn(basis), Burn(material)),
                Evolution = EvolutionOf(basis) ?? EvolutionOf(material), Banned = IsBanned(basis) || IsBanned(material) };
        }

        private static Page_Keywords.Incineration_Definition CombineBurns(Page_Keywords.Incineration_Definition basis,
            Page_Keywords.Incineration_Definition material)
        {
            if (basis == null) return material;
            if (material == null) return basis;
            var scripts = new string[basis.Scripts.Length + material.Scripts.Length];
            basis.Scripts.CopyTo(scripts, 0);
            material.Scripts.CopyTo(scripts, basis.Scripts.Length);
            int cost = (int)Math.Min(int.MaxValue, (long)basis.Cost + material.Cost);
            return new Page_Keywords.Incineration_Definition(cost, scripts);
        }

        private static void Attach(PageInscription_Face[] family)
        {
            for (int index = 0; index < family.Length; index++)
            {
                var face = family[index];
                face.Index = index;
                face.Family = family;
                Definitions.Add(face.Page, face);
                if (face.Banned && !face.Page.Keywords.Contains("BEPBanned"))
                    face.Page.Keywords.Add("BEPBanned");
                if (face.Incineration != null && !face.Page.Keywords.Contains("BEPIncineration"))
                    face.Page.Keywords.Add("BEPIncineration");
                Incineration_Scripts.AddKeywords(face.Incineration?.Scripts, face.Page.Keywords);
                if (face.Evolution != null && !face.Page.Keywords.Contains("BEPEvolution"))
                    face.Page.Keywords.Add("BEPEvolution");
                if (index > 0 && !face.Page.optionList.Contains(CardOption.NoInventory))
                    face.Page.optionList.Add(CardOption.NoInventory);
                if (face.Wait > 0 && !face.Page.Keywords.Contains("BEPReturnCard"))
                    face.Page.Keywords.Add("BEPReturnCard");
                if (family.Length > 1 && !face.Page.Keywords.Contains("ChangePageChoice"))
                    face.Page.Keywords.Add("ChangePageChoice");
            }
        }

        private static void CopyFamily(DiceCardXmlInfo source, DiceCardXmlInfo root)
        {
            if (!Definitions.TryGetValue(source, out var first)) return;
            var family = new PageInscription_Face[first.Family.Length];
            for (int i = 0; i < family.Length; i++)
            {
                var original = first.Family[i];
                var page = i == 0 ? root : copyPrint(original.Page);
                family[i] = new PageInscription_Face { Page = page, Basis = original.Basis, Material = original.Material,
                    Wait = original.Wait, Incineration = original.Incineration, Evolution = original.Evolution,
                    Banned = original.Banned, GroupCount = original.GroupCount };
            }
            Attach(family);
        }

        private static void RefreshNames(DiceCardXmlInfo root)
        {
            if (!Definitions.TryGetValue(root, out var first)) return;
            for (int i = 1; i < first.Family.Length; i++)
            {
                var face = first.Family[i];
                face.Page.workshopName = face.Basis.Name + " + " + face.Material.Name +
                    " (" + (i + 1) + "/" + first.Family.Length + ")";
            }
        }

        private static void Register(DiceCardXmlInfo root)
        {
            if (root == null || !Definitions.TryGetValue(root, out var first)) return;
            if (Owners.TryGetValue(root.id, out var previous))
            {
                if (ReferenceEquals(previous, root)) return;
                Unregister(previous);
            }
            RefreshNames(root);
            Owners.Add(root.id, root);
            for (int i = 1; i < first.Family.Length; i++)
            {
                var page = first.Family[i].Page;
                // Use the final grade, including that of a restored recipe. Each
                // destination's own printed cost can differ from the crafted face.
                setForbidden(page, isForbidden(root));
                var id = FaceId(root.id, i);
                page.workshopID = id.packageId;
                page._id = id.id;
            }
            foreach (var face in first.Family)
            {
                if (face.Index > 0 || root.workshopID == PreviewPackage) PrivatePages[face.Page.id] = face.Page;
                var next = first.Family.Length > 1 ? first.Family[(face.Index + 1) % first.Family.Length].Page.id : null;
                Page_Keywords.ConfigureGeneratedFace(face.Page.id, face.Wait, next, face.Incineration, face.Evolution, face.Banned, face.GroupCount);
            }
        }

        private static void Unregister(DiceCardXmlInfo root)
        {
            if (root == null || !Owners.TryGetValue(root.id, out var owner) || !ReferenceEquals(owner, root) ||
                !Definitions.TryGetValue(root, out var first)) return;
            foreach (var face in first.Family)
            {
                PrivatePages.Remove(face.Page.id);
                Page_Keywords.SetGeneratedPageKeywords(face.Page.id, 0, null);
            }
            Owners.Remove(root.id);
        }
    }
}
