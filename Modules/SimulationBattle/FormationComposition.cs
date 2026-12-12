using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using BEPFTU.Base;
using System.Xml;
using GameSave;
using LOR_DiceSystem;

namespace BEPFTU.SimulationBattle
{
    // A recipe ID belongs to the sender's save. Never resolve it in the recipient's inventory.
    internal sealed partial class FormationComposition : IDisposable
    {
        private const string Provider = "bep.pageappend";
        private const string Temporary = Provider + ".temporary";
        private const int RecipeLimit = 512;
        private const int MaxDepth = 64;
        private readonly string owner = Entry.PatchId + "." + Guid.NewGuid().ToString("N");
        private readonly XmlDocument doc;
        private readonly Action<string> requireMod;
        private readonly Dictionary<int, XmlElement> definitions = new Dictionary<int, XmlElement>();
        private readonly Dictionary<int, DiceCardXmlInfo> resolved = new Dictionary<int, DiceCardXmlInfo>();
        private readonly Dictionary<int, int> sourceCounts = new Dictionary<int, int>();
        private readonly HashSet<int> visiting = new HashSet<int>();
        private readonly HashSet<LorId> tracked = new HashSet<LorId>();
        private Dictionary<int, SaveData> saved;
        private bool disposed;
        internal XmlElement Recipes { get; }

        internal FormationComposition(XmlDocument doc, Action<string> requireMod, XmlElement recipes = null)
        {
            this.doc = doc;
            this.requireMod = requireMod;
            Recipes = recipes ?? doc.CreateElement("Recipes");
            foreach (var recipe in Recipes.ChildNodes.OfType<XmlElement>())
            {
                int slot = Number(recipe, "id");
                if (recipe.Name != "Recipe" || slot <= 0 || definitions.ContainsKey(slot) || definitions.Count >= RecipeLimit)
                    throw new InvalidDataException("合成レシピの一覧に重複または無効なIDがあります。");
                definitions.Add(slot, recipe);
            }
        }

        private static SparringPages Pages => SparringPages.Current ?? throw new InvalidDataException(
            FormationShare.Text("使用機能設定で「ページ追記・合成」を有効にしてください。", "Enable Page inscription and fusion (PageAppend)."));

        private static int Number(XmlElement element, string attribute)
        {
            if (!int.TryParse(element.GetAttribute(attribute), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int value))
                throw new InvalidDataException("数値を読み込めません: " + element.Name + "/" + attribute);
            return value;
        }

        private static bool Flag(XmlElement element, string attribute)
        {
            int value = Number(element, attribute);
            if (value != 0 && value != 1) throw new InvalidDataException("Invalid flag: " + element.Name + "/" + attribute);
            return value == 1;
        }

        private void ReportPackage(string package)
        {
            if (string.IsNullOrEmpty(package)) return;
            // Choice faces and enemy-catalog IDs are lookup namespaces, not workshop packages.
            const string face = "@bep.pageappend.face/";
            while (package.StartsWith(face, StringComparison.Ordinal))
            {
                requireMod?.Invoke("BEPFTU.ExtraKeyword");
                int separator = package.IndexOf('/', face.Length);
                if (separator < 0) return;
                package = package.Substring(separator + 1);
            }
            if (package.StartsWith("@", StringComparison.Ordinal) && package.EndsWith(".pageappend", StringComparison.Ordinal)
                && package.Length > "@.pageappend".Length)
            {
                requireMod?.Invoke("BEPFTU.PageAppend");
                package = package.Substring(1, package.Length - "@.pageappend".Length);
            }
            requireMod?.Invoke(package == Provider ? "BEPFTU.PageAppend" : package);
        }

        private static LorId ReadId(XmlElement element)
        {
            if (element == null) throw new InvalidDataException("ページ参照がありません。");
            return new LorId(element.GetAttribute("package"), Number(element, "id"));
        }

        private static void WriteId(XmlElement element, LorId id)
        {
            element.SetAttribute("package", id.packageId ?? "");
            element.SetAttribute("id", id.id.ToString(CultureInfo.InvariantCulture));
        }

        private XmlElement Child(XmlElement parent, string name)
        {
            var node = doc.CreateElement(name);
            parent.AppendChild(node);
            return node;
        }

        internal void WritePage(DiceCardXmlInfo page, XmlElement element)
        {
            WritePageReference(page.id, element, page);
        }

        private void WritePageReference(LorId id, XmlElement element, DiceCardXmlInfo page = null)
        {
            WriteId(element, id);
            var package = id.packageId ?? "";
            if (package == Temporary) throw new InvalidDataException("戦闘中だけ存在する合成ページは編成に保存できません: " + id);
            if ((page != null || package != Provider) && tracked.Add(id))
            {
                FormationDependencies.TrackPage(id, ReportPackage);
                // Static guest pages may be exposed as playable cards by a content mod. Include both
                // source providers even when the composed card only advertises the first ability.
                if (package.StartsWith("@", StringComparison.Ordinal) && package.EndsWith(".pageappend", StringComparison.Ordinal))
                {
                    var definition = page ?? ItemXmlDataList.instance.GetCardItem(id, true);
                    if (definition != null)
                        foreach (var ingredient in Pages.Sources(definition))
                            if (tracked.Add(ingredient.id)) FormationDependencies.TrackPage(ingredient.id, ReportPackage);
                }
            }
            if (package != Provider) return;
            requireMod?.Invoke("BEPFTU.PageAppend");
            if (definitions.ContainsKey(id.id)) return;
            if (!visiting.Add(id.id) || visiting.Count > MaxDepth || definitions.Count + visiting.Count > RecipeLimit)
                throw new InvalidDataException("合成レシピの参照が循環しているか上限を超えています。");
            try
            {
                if (saved == null)
                {
                    saved = new Dictionary<int, SaveData>();
                    var entries = Pages.ExportRecipes();
                    foreach (SaveData row in entries)
                        if (row.GetData("slot") != null) saved.Add(row.GetInt("slot"), row);
                }
                if (!saved.TryGetValue(id.id, out var entry))
                    throw new InvalidDataException("使用中の合成レシピが見つかりません: " + id);
                var recipe = doc.CreateElement("Recipe");
                foreach (var key in new[] { "mode", "baseDie", "materialDie" })
                    recipe.SetAttribute(key, entry.GetInt(key).ToString(CultureInfo.InvariantCulture));
                if (entry.GetData("forbidden") != null)
                    recipe.SetAttribute("forbidden", entry.GetInt("forbidden").ToString(CultureInfo.InvariantCulture));
                recipe.SetAttribute("id", element.GetAttribute("id"));
                string name = entry.GetData("name")?.GetStringSelf() ?? page?.Name;
                if (!string.IsNullOrEmpty(name)) recipe.SetAttribute("name", name);
                WritePageReference(new LorId(entry.GetString("basePid"), entry.GetInt("baseId")), Child(recipe, "Basis"));
                WritePageReference(new LorId(entry.GetString("materialPid"), entry.GetInt("materialId")), Child(recipe, "Material"));
                Recipes.AppendChild(recipe);
                definitions.Add(id.id, recipe);
            }
            finally { visiting.Remove(id.id); }
        }

        internal DiceCardXmlInfo ReadPage(XmlElement element, LorId id)
        {
            if (disposed) throw new ObjectDisposedException(nameof(FormationComposition));
            ReportPackage(id.packageId);
            if (id.packageId != Provider)
            {
                if (id.packageId == Temporary) throw new InvalidDataException("戦闘専用IDはインポートできません: " + id);
                var page = ItemXmlDataList.instance.GetCardItem(id, true);
                if (page == null || page.isError || page.id != id)
                    throw new InvalidDataException("バトルページが見つかりません: " + id);
                return page;
            }
            if (resolved.TryGetValue(id.id, out var rebuilt)) return rebuilt;
            if (!definitions.TryGetValue(id.id, out var recipe))
                throw new InvalidDataException("編成ファイルに合成レシピがありません: " + id);
            if (!visiting.Add(id.id) || visiting.Count > MaxDepth)
                throw new InvalidDataException("合成レシピの参照が循環しているか深すぎます。");
            try
            {
                var basisId = ReadId(recipe["Basis"]);
                var materialId = ReadId(recipe["Material"]);
                var basis = ReadPage(recipe["Basis"], basisId);
                var material = ReadPage(recipe["Material"], materialId);
                int count = SourceCount(basisId) + SourceCount(materialId);
                // A small XML DAG can otherwise expand exponentially when Compose concatenates all source effects.
                if (count > RecipeLimit) throw new InvalidDataException("合成ページの素材数が上限を超えています。");
                int mode = Number(recipe, "mode");
                int baseDie = Number(recipe, "baseDie");
                int materialDie = Number(recipe, "materialDie");
                if (mode < 0 || mode > 2 || (mode == 0 ? baseDie != -1 || materialDie != -1 :
                    baseDie < 0 || baseDie >= basis.DiceBehaviourList.Count || materialDie < 0 || materialDie >= material.DiceBehaviourList.Count)
                    || (mode == 2 && string.IsNullOrEmpty(material.DiceBehaviourList[materialDie].Script)))
                    throw new InvalidDataException("合成レシピのダイス指定を再現できません: " + id);
                bool? forbidden = recipe.HasAttribute("forbidden") ? Flag(recipe, "forbidden") : (bool?)null;
                rebuilt = Pages.Compose(owner, basis, material, baseDie, materialDie, mode == 2, forbidden, recipe.GetAttribute("name"));
                resolved.Add(id.id, rebuilt);
                sourceCounts.Add(id.id, count);
                return rebuilt;
            }
            finally { visiting.Remove(id.id); }
        }

        private int SourceCount(LorId id) => id.packageId == Provider ? sourceCounts[id.id] : 1;

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (resolved.Count != 0) Pages.ClearTemporary(owner);
            resolved.Clear();
        }
    }
}
