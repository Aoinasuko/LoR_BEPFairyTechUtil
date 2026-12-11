using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Xml;
using LOR_DiceSystem;
using Mod;

namespace BEPKeywordSet
{
    public static class Page_Keywords
    {
        private static readonly Dictionary<LorId, int> Waits = new Dictionary<LorId, int>();
        private static readonly Dictionary<LorId, int> BasePowers = new Dictionary<LorId, int>();
        private static readonly Dictionary<LorId, int> GroupCounts = new Dictionary<LorId, int>();
        private static readonly Dictionary<LorId, LorId> Choices = new Dictionary<LorId, LorId>();
        private static readonly HashSet<LorId> BannedPages = new HashSet<LorId>();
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

        private static readonly Dictionary<LorId, Evolution_Definition> Evolutions = new Dictionary<LorId, Evolution_Definition>();
        private static readonly HashSet<LorId> EvolutionTargets = new HashSet<LorId>();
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

        private static readonly Dictionary<LorId, Incineration_Definition> IncinerationPages =
            new Dictionary<LorId, Incineration_Definition>();
        private sealed class Choice_GeneratedFace
        {
            internal int Wait;
            internal int GroupCount;
            internal LorId Next;
            internal Incineration_Definition Incineration;
            internal Evolution_Definition Evolution;
            internal bool Banned;
        }
        private static readonly Dictionary<LorId, Choice_GeneratedFace> Generated = new Dictionary<LorId, Choice_GeneratedFace>();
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
            else Generated[page] = new Choice_GeneratedFace { Wait = wait, Next = nextFace, Incineration = incineration, Evolution = evolution, Banned = banned, GroupCount = groupCount };
        }

        public static bool IsBanned(LorId page) => page != null &&
            (Generated.TryGetValue(page, out var face) ? face.Banned : BannedPages.Contains(page));

        public static bool TryGetEvolution(LorId page, out int uses, out LorId target)
        {
            var definition = GetEvolution(page);
            uses = definition?.Uses ?? 0;
            target = definition?.Target;
            return definition != null;
        }

        internal static Evolution_Definition GetEvolution(LorId page)
        {
            if (page == null) return null;
            if (Generated.TryGetValue(page, out var face)) return face.Evolution;
            return Evolutions.TryGetValue(page, out var evolution) ? evolution : null;
        }

        internal static bool IsEvolutionTarget(LorId page) => page != null && EvolutionTargets.Contains(page);

        public static bool HasIncineration(LorId page) => GetIncineration(page) != null;

        public static int GetGroupCombatCount(LorId page)
        {
            if (page == null) return 0;
            if (Generated.TryGetValue(page, out var face)) return face.GroupCount;
            return GroupCounts.TryGetValue(page, out int count) ? count : 0;
        }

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

        internal static Incineration_Definition GetIncineration(LorId page)
        {
            if (page == null) return null;
            if (Generated.TryGetValue(page, out var face)) return face.Incineration;
            return IncinerationPages.TryGetValue(page, out var burn) ? burn : null;
        }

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
            wait = 0;
            if (source != null && Generated.TryGetValue(source, out var face))
            {
                wait = face.Wait;
                return wait > 0;
            }
            return source != null && Waits.TryGetValue(source, out wait);
        }

        public static bool TryGetChoiceTarget(LorId source, out LorId target)
        {
            target = null;
            if (source != null && Generated.TryGetValue(source, out var face))
            {
                target = face.Next;
                return target != null;
            }
            return source != null && Choices.TryGetValue(source, out target);
        }

        // For adapters to existing page scripts. XML is loaded before mod initializers run.
        public static bool TryRegisterChoiceTarget(LorId source, LorId target)
        {
            if (source == null || target == null || source.id < 0 || target.id < 0
                || source == target || Choices.ContainsKey(source)) return false;
            Choices.Add(source, target);
            return true;
        }

        internal static void Reload()
        {
            Waits.Clear();
            BasePowers.Clear();
            GroupCounts.Clear();
            Choices.Clear();
            BannedPages.Clear();
            Evolutions.Clear();
            EvolutionTargets.Clear();
            IncinerationPages.Clear();
            Generated.Clear();
            CardXml.ReadAll(ReadPage);
        }

        internal static void ReadPage(XmlElement card, LorId source)
        {
            string packageId = source.packageId;
            var recollection = card["Recollection"];
            var choice = card["Choice"];
            var incineration = card["Incineration"];
            var evolution = card["Evolution"];
            var group = card["GroupCombat"];
            if (group != null)
            {
                if (ReadNumber(group, "Count", out int count) && count > 0) GroupCounts[source] = count;
                else Warn(source + ": GroupCombat requires a positive Count.");
            }
            var basePower = card["BasePower"];
            if (basePower != null)
            {
                if (ReadNumber(basePower, "Value", out int power)) BasePowers[source] = power;
                else Warn(source + ": BasePower requires an integer Value.");
            }
            bool banned = card["Banned"] != null || (card["Keyword"] != null &&
                card.SelectSingleNode("Keyword[.='BEPBanned']") != null);
            if (recollection == null && choice == null && incineration == null && evolution == null && !banned) return;
            if (banned) BannedPages.Add(source);
            if (evolution != null)
            {
                if (ReadNumber(evolution, "Uses", out int uses) && uses > 0 &&
                    ReadNumber(evolution, "ID", out int targetId) && targetId >= 0)
                {
                    string pid = evolution.GetAttribute("Pid").Trim();
                    var target = LorId.MakeLorId(new LorIdXml(pid, targetId), packageId);
                    if (target == source) Warn(source + ": Evolution points to the same page.");
                    else
                    {
                        Evolutions[source] = new Evolution_Definition(uses, target);
                        EvolutionTargets.Add(target);
                    }
                }
                else Warn(source + ": Evolution requires positive Uses and a non-negative target ID.");
            }
            if (incineration != null)
            {
                int cost = 0;
                if (incineration.HasAttribute("Cost") && (!ReadNumber(incineration, "Cost", out cost) || cost < 0))
                    Warn(source + ": Incineration Cost must be a non-negative integer.");
                else
                {
                    string script = incineration.GetAttribute("Script").Trim();
                    var scripts = script.Length == 0 ? Array.Empty<string>() : new[] { script };
                    IncinerationPages[source] = new Incineration_Definition(cost, scripts);
                }
            }

            if (recollection != null)
            {
                if (ReadNumber(recollection, "Wait", out int wait) && wait > 0)
                    Waits[source] = wait;
                else
                    Warn(source + ": Recollection requires a positive Wait.");
            }
            if (choice != null)
            {
                if (!ReadNumber(choice, "ID", out int targetId) || targetId < 0)
                {
                    Warn(source + ": Choice requires a non-negative ID.");
                    return;
                }
                string pid = choice.GetAttribute("Pid").Trim();
                var target = LorId.MakeLorId(new LorIdXml(pid, targetId), packageId);
                if (target != source)
                    Choices[source] = target;
                else
                    Warn(source + ": Choice points to the same page.");
            }
        }

        private static bool ReadNumber(XmlElement element, string attribute, out int value)
        {
            return int.TryParse(element.GetAttribute(attribute), NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }

        internal static void Warn(string message)
        {
            Singleton<ModContentManager>.Instance.AddWarningLog("[B.E.P Keyword Set] " + message);
        }
    }
}
