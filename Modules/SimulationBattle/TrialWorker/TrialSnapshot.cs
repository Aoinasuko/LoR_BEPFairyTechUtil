using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Xml;

namespace BEPFTU.SimulationBattle
{
    internal static class TrialSnapshot
    {
        private const BindingFlags Static = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly;
        private static readonly FieldInfo CardScript = typeof(BattleDiceCardModel).GetField("_script", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly Type[] Singletons =
        {
            typeof(BattleObjectManager), typeof(Singleton<StageController>), typeof(LibraryModel),
            typeof(Singleton<SpecialCardListModel>), typeof(Singleton<InventoryModel>), typeof(Singleton<BookInventoryModel>),
            typeof(Singleton<DropBookInventoryModel>)
        };

        internal static byte[] Capture(BattleUnitModel actor, XmlElement environment, List<string> omissions)
        {
            var roots = Singletons.Select(x => x.GetField("_instance", Static).GetValue(null)).ToList();
            roots.Add(actor);
            var types = new HashSet<Type>();
            bool hasInscription = false;
            foreach (var unit in BattleObjectManager.instance.GetList())
            {
                foreach (var passive in unit.passiveDetail.PassiveList) if (passive != null) types.Add(passive.GetType());
                foreach (var buf in unit.bufListDetail.GetActivatedBufList()) if (buf != null) types.Add(buf.GetType());
                foreach (var card in unit.allyCardDetail.GetAllDeck())
                {
                    if (FormationComposition.IsInscription(card.GetID())) hasInscription = true;
                    var script = CardScript.GetValue(card);
                    if (script != null) types.Add(script.GetType());
                    foreach (var buf in card.GetBufList()) if (buf != null) types.Add(buf.GetType());
                }
            }
            foreach (var patch in environment.Children("patch"))
            {
                var type = Type.GetType(patch["callback"].GetAttribute("type"), false);
                for (; type != null; type = type.DeclaringType) types.Add(type);
            }
            // State such as per-unit counters often lives in a helper class separate from the UI patch.
            var activated = new HashSet<string>(environment.Children("mod").Select(x => x.GetAttribute("name")));
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies().Where(x => activated.Contains(x.FullName)))
            {
                // Workshop dependency packs may also ship parts of the desktop .NET framework.
                // Reflecting every framework type forces Mono to resolve unsupported desktop assemblies.
                if (assembly == typeof(TrialSnapshot).Assembly ||
                    !assembly.GetReferencedAssemblies().Any(x => x.Name == "Assembly-CSharp")) continue;
                Type[] declared;
                try { declared = assembly.GetTypes(); }
                catch (ReflectionTypeLoadException ex) { declared = ex.Types; }
                catch (Exception error) { omissions.Add(assembly.GetName().Name + ": " + error.GetBaseException().Message); continue; }
                foreach (var type in declared)
                {
                    if (type == null || type.ContainsGenericParameters) continue;
                    try
                    {
                        if (type.GetFields(Static).Any(f => HasBattleKey(f.FieldType))) types.Add(type);
                    }
                    catch (Exception error) { omissions.Add(type.FullName + ": " + error.GetBaseException().Message); }
                }
            }
            var fields = new List<FieldInfo>();
            if (hasInscription)
            {
                var keywords = AppDomain.CurrentDomain.GetAssemblies()
                    .Select(a => a.GetType("BEPKeywordSet.Page_Keywords", false)).FirstOrDefault(t => t != null);
                if (keywords != null) types.Add(keywords);
            }
            WorkerStaticState.Capture(types, fields, roots, omissions);
            FormationComposition.CaptureTrialState(hasInscription, fields, roots, omissions);
            FormationAccessories.CaptureTrialState(fields, roots);
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
            {
                writer.Write(fields.Count);
                foreach (var field in fields) { writer.Write(field.DeclaringType.AssemblyQualifiedName); writer.Write(field.Name); }
                WorkerGraph.Write(stream, roots.ToArray(), omissions, fields);
                return stream.ToArray();
            }
        }

        private static bool HasBattleKey(Type t)
        {
            if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(ConditionalWeakTable<,>))
            {
                var key = t.GetGenericArguments()[0];
                if (typeof(LOR_DiceSystem.DiceCardXmlInfo).IsAssignableFrom(key) ||
                    typeof(LOR_DiceSystem.DiceBehaviour).IsAssignableFrom(key) ||
                    typeof(DiceCardSelfAbilityBase).IsAssignableFrom(key) ||
                    typeof(DiceCardAbilityBase).IsAssignableFrom(key)) return true;
            }
            return typeof(BattleUnitModel).IsAssignableFrom(t) || typeof(BattleDiceCardModel).IsAssignableFrom(t) ||
                t.IsGenericType && t.GetGenericArguments().Any(HasBattleKey);
        }

        internal sealed class Batch
        {
            private readonly byte[] bytes;
            private FieldInfo[] fields;
            private object[] roots;
            private TrialCheckpoint checkpoint;
            private bool supported = true;

            internal Batch(byte[] snapshot) { bytes = snapshot; }

            internal BattleUnitModel Reset()
            {
                WorkerCatalog.Reset();
                bool ready = false;
                if (checkpoint != null)
                {
                    try { ready = checkpoint.Restore(); }
                    catch (Exception) { supported = false; }
                }
                if (!ready)
                {
                    WorkerGraph.ReleaseViews();
                    checkpoint = null;
                    using (var stream = new MemoryStream(bytes, false))
                    using (var reader = new BinaryReader(stream, Encoding.UTF8, true))
                    {
                        fields = new FieldInfo[reader.ReadInt32()];
                        for (int i = 0; i < fields.Length; i++)
                            fields[i] = Type.GetType(reader.ReadString(), true).GetField(reader.ReadString(), Static);
                        roots = WorkerGraph.Read(stream, nodes =>
                        {
                            if (!supported) return;
                            try { checkpoint = new TrialCheckpoint(nodes); }
                            catch (Exception) { supported = false; }
                        });
                    }
                }
                for (int i = 0; i < Singletons.Length; i++)
                    Singletons[i].GetField("_instance", Static).SetValue(null, roots[i]);
                for (int i = 0; i < fields.Length; i++) fields[i].SetValue(null, roots[Singletons.Length + 1 + i]);
                const int seed = 73219;
                UnityEngine.Random.InitState(seed);
                RandomUtil.randomValue = new Random(seed);
                return (BattleUnitModel)roots[Singletons.Length];
            }
        }
    }
}
