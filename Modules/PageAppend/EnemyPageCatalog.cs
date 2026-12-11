using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPPageAppend
{
    // Stable IDs for pages defined by other mods, independent of save slots and temporary battle IDs.
    internal static class EnemyPageCatalog
    {
        private const string Suffix = ".pageappend";
        private static readonly Dictionary<LorId, EnemyPageRecipe> Recipes = new Dictionary<LorId, EnemyPageRecipe>();

        internal static bool IsRecipePackage(string package) => package != null &&
            package.Length > 1 + Suffix.Length && package[0] == '@' && package.EndsWith(Suffix, StringComparison.Ordinal);

        internal static bool TryGet(LorId id, out DiceCardXmlInfo page)
        {
            EnemyContentXml.EnsureLoaded();
            page = null;
            if (!Recipes.TryGetValue(id, out var recipe)) return false;
            page = recipe.Page;
            return true;
        }

        internal static void RefreshNames()
        {
            foreach (var recipe in Recipes.Values) recipe.Localize();
        }

        internal static void Register(XmlElement node, string host, HashSet<string> enabled)
        {
            var id = new LorId("@" + host + Suffix, EnemyPageRecipe.Positive(node.GetAttribute("id"), "Page id"));
            var recipe = EnemyPageRecipe.Read(node, id, host, enabled);
            if (recipe == null) return;
            if (Recipes.ContainsKey(id)) throw new InvalidDataException("Duplicate page ID: " + id);
            Recipes.Add(id, recipe);
        }

        internal static void Clear() => Recipes.Clear();

        // The model getters read workshopName directly. A card already in an enemy hand
        // can be a deep copy made before the last language change.
        private static void LocalizeCopy(DiceCardXmlInfo xml, ref string name)
        {
            if (IsRecipePackage(xml?.workshopID) && Recipes.TryGetValue(xml.id, out var recipe))
                name = xml.workshopName = recipe.Page.workshopName;
        }

        [HarmonyPatch(typeof(DiceCardXmlInfo), nameof(DiceCardXmlInfo.Name), MethodType.Getter)]
        private static class DefinitionName
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(DiceCardXmlInfo __instance, ref string __result) => LocalizeCopy(__instance, ref __result);
        }

        [HarmonyPatch]
        private static class ModelNames
        {
            private static IEnumerable<MethodBase> TargetMethods() => new MethodBase[]
            {
                AccessTools.Method(typeof(DiceCardItemModel), nameof(DiceCardItemModel.GetName)),
                AccessTools.Method(typeof(BattleDiceCardModel), nameof(BattleDiceCardModel.GetName))
            };

            [HarmonyPriority(Priority.Last)]
            private static void Postfix(DiceCardXmlInfo ____xmlData, ref string __result) => LocalizeCopy(____xmlData, ref __result);
        }
    }

    internal sealed class EnemyPageRecipe
    {
        internal DiceCardXmlInfo Page { get; private set; }
        private DiceCardXmlInfo basis, material;
        private string nameKey, fallback;

        internal void Localize()
        {
            if (!string.IsNullOrEmpty(nameKey) && TextDataModel.textDic.TryGetValue(nameKey, out string translation) &&
                !string.IsNullOrWhiteSpace(translation))
                Page.workshopName = translation;
            else
                Page.workshopName = string.IsNullOrEmpty(fallback) ? basis.Name + " + " + material.Name : fallback;
        }

        internal static EnemyPageRecipe Read(XmlElement page, LorId id, string host, HashSet<string> enabled)
        {
            foreach (var child in page.ChildNodes.OfType<XmlElement>())
                if (child.Name != "Base" && child.Name != "Material" && child.Name != "Name" && child.Name != "Requires")
                    throw new InvalidDataException("Unexpected <" + child.Name + "> in <Page>.");
            if (!EnemyContentXml.RequirementsMet(page, enabled)) return null;
            var basis = Ingredient(page, "Base", host, enabled);
            var material = Ingredient(page, "Material", host, enabled);
            var name = EnemyContentXml.Child(page, "Name");
            string mode = page.HasAttribute("mode") ? page.GetAttribute("mode") : "keep";
            int baseDie = -1, materialDie = -1;
            if (mode == "keep")
            {
                if (page.HasAttribute("baseDie") || page.HasAttribute("materialDie"))
                    throw new InvalidDataException("Omit die indices for mode=keep.");
            }
            else if (mode == "append" || mode == "replace")
            {
                baseDie = Positive(page.GetAttribute("baseDie"), "baseDie") - 1;
                materialDie = Positive(page.GetAttribute("materialDie"), "materialDie") - 1;
            }
            else throw new InvalidDataException("Expected keep, replace or append mode.");
            var recipe = new EnemyPageRecipe
            {
                basis = basis, material = material, nameKey = name?.GetAttribute("textId").Trim(),
                fallback = name?.InnerText.Trim(),
                Page = PageInscriptionApi.ComposeEnemyPage(id, basis, material, baseDie, materialDie, mode == "append")
            };
            recipe.Localize();
            return recipe;
        }

        private static DiceCardXmlInfo Ingredient(XmlElement page, string name, string host, HashSet<string> enabled)
        {
            var node = EnemyContentXml.Child(page, name);
            if (node == null) throw new InvalidDataException("Missing <" + name + ">.");
            var id = EnemyContentXml.ReadId(node, node.InnerText, host, enabled);
            if (PageInscriptionApi.IsInscribed(id)) throw new InvalidDataException("Already inscribed: " + id);
            var card = ItemXmlDataList.instance.GetCardItem(id, true);
            if (card == null || card.isError) throw new InvalidDataException("Source page not found: " + id);
            return card;
        }

        internal static int Positive(string input, string field)
        {
            if (int.TryParse(input.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int value) && value > 0)
                return value;
            throw new InvalidDataException("Expected a positive integer for " + field + ".");
        }
    }
}
