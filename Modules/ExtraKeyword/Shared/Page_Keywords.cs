using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Xml;
using BEPFTU.Base;
using LOR_DiceSystem;
using Mod;
using UnityEngine;

namespace BEPKeywordSet
{
    public static class Page_Keywords
    {
        private static readonly Dictionary<LorId, PageFace> Pages = new Dictionary<LorId, PageFace>();
        private static readonly Dictionary<LorId, PageFace> Generated = new Dictionary<LorId, PageFace>();
        private static readonly Dictionary<LorId, int> BasePowers = new Dictionary<LorId, int>();
        private static readonly HashSet<LorId> EvolutionTargets = new HashSet<LorId>();

        internal sealed class Evolution_Definition
        {
            internal readonly int Uses;
            internal readonly LorId Target;

            internal Evolution_Definition(int uses, LorId target)
            {
                Uses = uses;
                Target = target;
            }
        }

        internal sealed class Incineration_Definition
        {
            internal readonly int Cost;
            internal readonly string[] Scripts;

            internal Incineration_Definition(int cost, string[] scripts)
            {
                Cost = cost;
                Scripts = scripts;
            }
        }

        internal sealed class PageFace
        {
            internal int Wait, GroupCount;
            internal LorId Next;
            internal Incineration_Definition Incineration;
            internal Evolution_Definition Evolution;
            internal bool Banned;
            internal KeywordBinding[] Keywords = Array.Empty<KeywordBinding>();

            internal KeywordBinding Find<T>() where T : BEPExtraKeyword_Base
            {
                foreach (var entry in Keywords)
                    if (entry.Definition.Effect is T) return entry;
                return null;
            }
        }

        private static PageFace GetFace(LorId page)
        {
            if (page == null) return null;
            return Generated.TryGetValue(page, out var face) || Pages.TryGetValue(page, out face) ? face : null;
        }

        private static readonly ConditionalWeakTable<DiceCardSelfAbilityBase, object> RecollectionWrappers =
            new ConditionalWeakTable<DiceCardSelfAbilityBase, object>();

        // Generated prints are owned by the caller. Clear each entry (0, null) when removing
        // the corresponding print, including when replacing a save slot's generated cards.
        public static void SetGeneratedPageKeywords(LorId page, int wait, LorId nextFace)
            => ConfigureGeneratedFace(page, wait, nextFace, null);

        internal static void ConfigureGeneratedFace(LorId page, int wait, LorId nextFace,
            Incineration_Definition incineration, Evolution_Definition evolution = null, bool banned = false, int groupCount = 0)
        {
            if (page == null || page.id < 0) throw new ArgumentOutOfRangeException(nameof(page));
            if (wait < 0) throw new ArgumentOutOfRangeException(nameof(wait));
            if (nextFace != null && (nextFace.id < 0 || nextFace == page)) throw new ArgumentException(nameof(nextFace));
            if (wait == 0 && nextFace == null && incineration == null && evolution == null && !banned && groupCount == 0) Generated.Remove(page);
            else Generated[page] = new PageFace { Wait = wait, Next = nextFace, Incineration = incineration, Evolution = evolution, Banned = banned, GroupCount = groupCount };
        }

        public static bool IsBanned(LorId page) => GetFace(page)?.Banned == true;

        public static bool TryGetEvolution(LorId page, out int uses, out LorId target)
        {
            var definition = GetEvolution(page);
            uses = definition?.Uses ?? 0;
            target = definition?.Target;
            return definition != null;
        }

        internal static Evolution_Definition GetEvolution(LorId page) => GetFace(page)?.Evolution;
        internal static bool IsEvolutionTarget(LorId page) => page != null && EvolutionTargets.Contains(page);
        public static bool HasIncineration(LorId page) => GetIncineration(page) != null;
        public static int GetGroupCombatCount(LorId page) => GetFace(page)?.GroupCount ?? 0;

        public static bool TryGetBasePower(LorId page, out int value)
        {
            value = 0;
            return page != null && BasePowers.TryGetValue(page, out value);
        }

        public static bool TryGetIncinerationCost(LorId page, out int cost)
        {
            var burn = GetIncineration(page);
            cost = burn?.Cost ?? 0;
            return burn != null;
        }

        internal static string[] GetIncinerationScripts(LorId page) => GetIncineration(page)?.Scripts;

        internal static Incineration_Definition GetIncineration(LorId page) => GetFace(page)?.Incineration;

        public static void MarkRecollectionChildren(DiceCardSelfAbilityBase wrapper, DiceCardSelfAbilityBase[] children)
        {
            if (wrapper == null || children == null) return;
            if (Array.Exists(children, HandlesRecollection))
                RecollectionWrappers.GetValue(wrapper, _ => new object());
        }

        internal static bool HandlesRecollection(DiceCardSelfAbilityBase ability) =>
            ability != null && !PageInscription_Effects.IsLoreOnlyRecollection(ability) &&
            (ability is Recollection_Ability || RecollectionWrappers.TryGetValue(ability, out _));

        internal static bool IsGenerated(LorId page) => page != null && Generated.ContainsKey(page);

        internal static bool TryGetNextGeneratedFace(LorId page, out LorId next)
        {
            next = null;
            return page != null && Generated.TryGetValue(page, out var face) && (next = face.Next) != null;
        }

        public static bool TryGetRecollectionWait(LorId source, out int wait)
        {
            wait = GetFace(source)?.Wait ?? 0;
            return wait > 0;
        }

        public static bool TryGetChoiceTarget(LorId source, out LorId target)
        {
            target = GetFace(source)?.Next;
            return target != null;
        }

        // For adapters to existing page scripts. XML is loaded before mod initializers run.
        public static bool TryRegisterChoiceTarget(LorId source, LorId target)
        {
            if (source == null || target == null || source.id < 0 || target.id < 0 || source == target) return false;
            if (!Pages.TryGetValue(source, out var face)) Pages.Add(source, face = new PageFace());
            if (face.Next != null) return false;
            face.Next = target;
            return true;
        }

        private static KeywordCatalog catalog;
        internal static KeywordCatalog Catalog
        {
            get => catalog ?? (catalog = LoadBuiltIns());
            set => catalog = value;
        }

        private static KeywordCatalog LoadBuiltIns()
        {
            var result = new KeywordCatalog(Warn);
            result.Load(ModPaths.ModRoot);
            return result;
        }

        internal static void Reload()
        {
            Pages.Clear();
            BasePowers.Clear();
            EvolutionTargets.Clear();
            Generated.Clear();
            Catalog = LoadBuiltIns();
            Catalog.LoadActiveMods();
            CardXml.ReadAll(ReadPage);
        }

        internal static void ReadPage(XmlElement card, LorId source)
        {
            // BasePower belongs to ExtraDice. Keep the page-level query available independently.
            if (card["BasePower"] is XmlElement power)
            {
                if (int.TryParse(power.GetAttribute("Value"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value))
                    BasePowers[source] = value;
                else Catalog.Warn(source + ": BasePower requires an integer Value.");
            }

            PageFace face = null;
            List<KeywordBinding> entries = null;
            if (card["BEPExtraKeyword"] != null)
            {
                foreach (XmlElement item in card.SelectNodes("BEPExtraKeyword/li"))
                {
                    // Only direct text names the keyword. Child elements belong to this entry's arguments.
                    string id = "";
                    foreach (XmlNode child in item.ChildNodes)
                        if (child is XmlText || child is XmlCDataSection) id += child.Value;
                    Bind(id.Trim(), item, false);
                }
            }
            LegacyPageKeywords.Read(card, (id, item) => Bind(id, item, true), message => Catalog.Warn(source + ": " + message));
            if (entries == null || entries.Count == 0) return;
            face.Keywords = entries.ToArray();
            Pages[source] = face;
            if (face.Evolution != null) EvolutionTargets.Add(face.Evolution.Target);

            void Bind(string id, XmlElement item, bool legacy)
            {
                var definition = Catalog.Find(id);
                if (definition == null)
                {
                    Catalog.Warn(source + ": unknown BEPExtraKeyword '" + id + "'.");
                    return;
                }
                if (entries == null)
                {
                    face = new PageFace();
                    entries = new List<KeywordBinding>();
                }
                foreach (var existing in entries)
                {
                    // Built-in effects have a single state per face, even when an alias uses a different ID.
                    if (existing.Definition == definition || (definition.Effect is IPageKeyword &&
                        definition.Effect.GetType() == existing.Definition.Effect?.GetType()))
                    {
                        if (!legacy) Catalog.Warn(source + ": duplicate keyword " + id + ".");
                        return;
                    }
                }
                try
                {
                    var entry = new KeywordBinding(definition, item);
                    (definition.Effect as IPageKeyword)?.Apply(face, source, entry);
                    entries.Add(entry);
                }
                catch (FormatException error) { Catalog.Warn(source + ": " + id + " - " + error.Message); }
            }
        }

        internal static KeyCode? ActionKey<T>(LorId id) where T : BEPExtraKeyword_Base => GetFace(id)?.Find<T>()?.Key;

        internal static bool Dispatch(BattleDiceCardModel card, BattleUnitModel owner, bool selected, KeyCode key, bool shiftHeld)
        {
            var face = GetFace(card?.GetID());
            if (face == null) return false;
            foreach (var entry in face.Keywords)
            {
                var effect = entry.Definition.Effect;
                if (effect == null || effect is IPageKeyword) continue;
                var context = new ExtraKeywordContext(entry, card, owner, selected, shiftHeld);
                try
                {
                    switch (key)
                    {
                        case KeyCode.Tab: if (effect.OnTab(context)) return true; break;
                        case KeyCode.LeftShift:
                        case KeyCode.RightShift: if (effect.OnShift(context)) return true; break;
                        case KeyCode.A: if (effect.OnA(context)) return true; break;
                    }
                }
                catch (Exception error) { Catalog.Warn(context.Id + ": " + error.GetBaseException().Message); }
            }
            return false;
        }

        internal static void AddTooltips(DiceCardXmlInfo card, List<string> output)
        {
            var id = card.id;
            var face = GetFace(id);
            if (face != null)
                foreach (var entry in face.Keywords) Add(entry.Tooltip);

            // Generated, inscribed and script-registered faces can have effects without an XML entry.
            if (PageInscription_Adapter.GroupCount(card) > 0) Fallback<BEPExtraKeyword_GroupCombat>("GroupCombat");
            if (PageInscription_Adapter.IsBanned(card)) Fallback<BEPExtraKeyword_Banned>("Banned");
            if (PageInscription_Adapter.EvolutionOf(card) != null) Fallback<BEPExtraKeyword_Evolution>("Evolution");
            if (face?.Incineration != null) Fallback<BEPExtraKeyword_Incineration>("Incineration");
            Incineration_Scripts.AddKeywords(face?.Incineration?.Scripts, output);
            if (face?.Wait > 0) Fallback<BEPExtraKeyword_Reminiscence>("Reminiscence");
            if (face?.Next != null || card.Keywords.Contains("ChangePageChoice")) Fallback<BEPExtraKeyword_Choice>("Choice");

            void Fallback<T>(string name) where T : BEPExtraKeyword_Base
            {
                if (face?.Find<T>() == null) Add(Catalog.Find(name)?.Tooltip);
            }

            void Add(string tooltip)
            {
                if (!string.IsNullOrEmpty(tooltip) && !output.Contains(tooltip)) output.Add(tooltip);
            }
        }

        internal static void Warn(string message)
        {
            Singleton<ModContentManager>.Instance.AddWarningLog("[B.E.P Keyword Set] " + message);
        }
    }
}
