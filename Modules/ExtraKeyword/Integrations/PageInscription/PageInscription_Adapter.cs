using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Xml;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPKeywordSet
{
    // This adapter is installed only for PageAppend. No foreign assembly is needed to load
    // the Keyword Set, and the host keeps ownership of its inventory, save and recipe format.
    internal static partial class PageInscription_Adapter
    {
        private static FieldInfo temporaryPages, enemyRecipes;
        private static PropertyInfo enemyPrint;

        internal static void Install(Harmony harmony, Assembly pageAppend)
        {
            InstallCatalog(harmony, pageAppend);
            var menu = pageAppend.GetInscriptionType("MenuWindow");
            harmony.Patch(AccessTools.DeclaredMethod(menu, "Recompose"), Handler(nameof(PreviewBefore)), Handler(nameof(PreviewAfter)));
            harmony.Patch(AccessTools.DeclaredMethod(menu, "Commit"), Handler(nameof(PreviewBefore)), Handler(nameof(CommitAfter)));
            harmony.Patch(AccessTools.DeclaredMethod(menu, "Release"), Handler(nameof(PreviewClosed)));
            harmony.Patch(AccessTools.DeclaredMethod(menu, "OnDestroy"), Handler(nameof(PreviewClosed)));
        }

        private static void InstallCatalog(Harmony harmony, Assembly pageAppend)
        {
            var effects = pageAppend.GetInscriptionType("Effects");
            var readForbidden = AccessTools.DeclaredMethod(effects, "IsForbidden");
            var writeForbidden = AccessTools.DeclaredMethod(effects, "SetForbidden");
            isForbidden = (Func<DiceCardXmlInfo, bool>)readForbidden.CreateDelegate(typeof(Func<DiceCardXmlInfo, bool>));
            setForbidden = (Action<DiceCardXmlInfo, bool>)writeForbidden.CreateDelegate(typeof(Action<DiceCardXmlInfo, bool>));
            var store = pageAppend.GetInscriptionType("CompositionStore");
            var api = pageAppend.GetInscriptionType("PageInscriptionApi");
            var catalog = pageAppend.GetInscriptionType("EnemyPageCatalog");
            var recipe = pageAppend.GetInscriptionType("EnemyPageRecipe");
            var compose = AccessTools.DeclaredMethod(effects, "Compose");
            composePrint = (PageInscription_ComposePrint)compose.CreateDelegate(typeof(PageInscription_ComposePrint));
            copyPrint = (Func<DiceCardXmlInfo, DiceCardXmlInfo>)AccessTools.DeclaredMethod(effects, "CopyInscription")
                .CreateDelegate(typeof(Func<DiceCardXmlInfo, DiceCardXmlInfo>));
            temporaryPages = AccessTools.DeclaredField(api, "Temporary");
            enemyRecipes = AccessTools.DeclaredField(catalog, "Recipes");
            enemyPrint = AccessTools.DeclaredProperty(recipe, "Page");

            Hook(compose, postfix: nameof(Composed));
            Hook(AccessTools.DeclaredMethod(store, "Register"), postfix: nameof(PlayerRegistered));
            Hook(AccessTools.DeclaredMethod(store, "Unregister"), postfix: nameof(PlayerUnregistered));
            Hook(AccessTools.DeclaredMethod(store, "Reset"), postfix: nameof(DiscardDrafts));
            Hook(AccessTools.DeclaredMethod(store, "RefreshAutomaticNames"), postfix: nameof(RefreshAllNames));
            Hook(AccessTools.DeclaredMethod(api, "Register"), postfix: nameof(TemporaryRegistered));
            Hook(AccessTools.DeclaredMethod(api, "CopyTemporary"), postfix: nameof(TemporaryCopied));
            // A caller-supplied release enumerator can fail after retiring some pages.
            harmony.Patch(AccessTools.DeclaredMethod(api, "ClearTemporary"), finalizer: Handler(nameof(SweepTemporary)));
            harmony.Patch(AccessTools.DeclaredMethod(api, "ReleaseTemporary"), finalizer: Handler(nameof(SweepTemporary)));
            Hook(AccessTools.DeclaredMethod(catalog, "Register"), postfix: nameof(EnemyRegistered));
            Hook(AccessTools.DeclaredMethod(catalog, "Clear"), postfix: nameof(EnemyCleared));
            Hook(AccessTools.DeclaredMethod(catalog, "RefreshNames"), postfix: nameof(RefreshAllNames));
            Hook(AccessTools.DeclaredMethod(api, "IsInscribedPackage"), postfix: nameof(IsInscribed));
            Hook(AccessTools.DeclaredMethod(typeof(ItemXmlDataList), nameof(ItemXmlDataList.GetCardItem),
                new[] { typeof(LorId), typeof(bool) }), prefix: nameof(Lookup));

            void Hook(MethodInfo method, string prefix = null, string postfix = null)
            {
                harmony.Patch(method, Handler(prefix), Handler(postfix));
            }
        }

        private static HarmonyMethod Handler(string name) => name == null ? null :
            new HarmonyMethod(AccessTools.DeclaredMethod(typeof(PageInscription_Adapter), name));

        private static bool Lookup(LorId id, ref DiceCardXmlInfo __result)
        {
            if (!TryGetFace(id, out var page)) return true;
            __result = page;
            return false;
        }

        private static void IsInscribed(string package, ref bool __result)
        {
            if (!__result) __result = IsPrivatePackage(package);
        }

        private static void PlayerRegistered(DiceCardXmlInfo card) => Register(card);
        private static void PlayerUnregistered(DiceCardXmlInfo card) => Unregister(card);
        private static void TemporaryRegistered(DiceCardXmlInfo page) => Register(page);

        private static void TemporaryCopied(DiceCardXmlInfo source, DiceCardXmlInfo __result)
        {
            CopyFamily(source, __result);
            Register(__result);
        }

        private static void SweepTemporary()
        {
            // The host has already validated the release owner, and may have consumed a
            // one-shot enumerable. Read its resulting catalog rather than enumerate again.
            var surviving = (IDictionary)temporaryPages.GetValue(null);
            foreach (var root in Owners.Values.Where(page => page.workshopID == TemporaryPackage &&
                !surviving.Contains(page._id)).ToArray()) Unregister(root);
        }

        private static void EnemyRegistered(XmlElement node, string host)
        {
            if (!int.TryParse(node.GetAttribute("id").Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int id)) return;
            var recipes = (IDictionary)enemyRecipes.GetValue(null);
            var recipe = recipes[new LorId("@" + host + ".pageappend", id)];
            if (recipe != null) Register((DiceCardXmlInfo)enemyPrint.GetValue(recipe));
        }

        private static void EnemyCleared()
        {
            foreach (var root in Owners.Values.Where(page =>
                page.workshopID.StartsWith("@", StringComparison.Ordinal) &&
                page.workshopID.EndsWith(".pageappend", StringComparison.Ordinal)).ToArray())
                Unregister(root);
        }

        private static void RefreshAllNames()
        {
            foreach (var root in Owners.Values) RefreshNames(root);
        }

        private static void PreviewBefore(DiceCardXmlInfo ___composed, out DiceCardXmlInfo __state) =>
            __state = ___composed;

        private static void PreviewAfter(DiceCardXmlInfo ___composed, DiceCardXmlInfo __state)
        {
            if (!ReferenceEquals(___composed, __state)) Unregister(__state);
            if (___composed == null || !Definitions.TryGetValue(___composed, out _)) return;
            // MenuWindow uses the next player recipe ID for its draft. A separate package
            // allows the committed page to register before the screen releases its draft.
            ___composed.workshopID = PreviewPackage;
            if (!___composed.optionList.Contains(CardOption.NoInventory))
                ___composed.optionList.Add(CardOption.NoInventory);
            Register(___composed);
        }

        private static void CommitAfter(DiceCardXmlInfo ___composed, DiceCardXmlInfo __state)
        {
            if (!ReferenceEquals(___composed, __state)) Unregister(__state);
        }

        private static void PreviewClosed(DiceCardXmlInfo ___composed) => Unregister(___composed);

        private static void DiscardDrafts()
        {
            foreach (var root in Owners.Values.Where(page => page.workshopID == PreviewPackage).ToArray())
                Unregister(root);
        }
    }
}
