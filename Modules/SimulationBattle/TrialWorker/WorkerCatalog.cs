using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace BEPFTU.SimulationBattle
{
    // These are the live, post-mod catalogs. In particular the deck and passive lookups
    // are used when an effect creates a book/unit in the middle of a scene.
    internal static class WorkerCatalog
    {
        private static readonly FieldInfo[] Fields = FindFields();

        private static FieldInfo[] FindFields()
        {
            var fields = new List<FieldInfo>();
            var types = new[] {
                typeof(ItemXmlDataList), typeof(DeckXmlList), typeof(BookXmlList), typeof(PassiveXmlList),
                typeof(EmotionCardXmlList), typeof(EmotionEgoXmlList), typeof(GiftXmlList), typeof(FormationXmlList),
                typeof(EnemyUnitClassInfoList), typeof(StageClassInfoList), typeof(BattleCardDescXmlList),
                typeof(BattleCardAbilityDescXmlList), typeof(BattleEffectTextsXmlList), typeof(PassiveDescXmlList),
                typeof(BookDescXmlList), typeof(AbnormalityAbilityTextXmlList), typeof(LocalizedTextLoader)
            };
            const BindingFlags flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            foreach (var type in types)
            {
                var field = type.GetField("_instance", flags) ?? type.BaseType.GetField("_instance", flags);
                if (field == null) throw new MissingFieldException(type.FullName, "_instance");
                fields.Add(field);
            }
            foreach (var name in new[] { "_dic", "_currentLanguage", "_isLoaded", "_yame" })
                fields.Add(typeof(TextDataModel).GetField(name, flags));
            return fields.ToArray();
        }

        internal static void Capture(Stream stream)
        {
            var roots = new object[Fields.Length];
            for (int i = 0; i < Fields.Length; i++) roots[i] = Fields[i].GetValue(null);
            WorkerGraph.Write(stream, roots);
        }

        private static byte[] original;
        private static object[] originalRoots;
        private static TrialCheckpoint baseline;
        private static bool canCheckpoint = true;

        internal static void Initialize(byte[] bytes)
        {
            original = bytes;
            Reset();
        }

        internal static void Reset()
        {
            bool ready = false;
            if (baseline != null)
            {
                try { ready = baseline.Restore(); }
                catch (Exception) { canCheckpoint = false; }
            }
            if (!ready)
            {
                baseline = null;
                using (var stream = new MemoryStream(original, false))
                    originalRoots = WorkerGraph.Read(stream, nodes =>
                    {
                        if (!canCheckpoint) return;
                        try { baseline = new TrialCheckpoint(nodes); }
                        catch (Exception) { canCheckpoint = false; }
                    });
                if (originalRoots.Length != Fields.Length) throw new InvalidDataException("Mismatched combat catalog.");
            }
            for (int i = 0; i < Fields.Length; i++) Fields[i].SetValue(null, originalRoots[i]);
        }
    }
}
