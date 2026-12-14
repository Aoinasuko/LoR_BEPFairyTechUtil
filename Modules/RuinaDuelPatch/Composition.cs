using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using GameSave;
using HarmonyLib;
using LOR_DiceSystem;
using UnityEngine;

namespace BEPFTU.RuinaDuelPatch
{
    internal static class Composition
    {
        private const string Duel = "RuinaDuel.Battle.Composition";
        private const string Masters = "RuinaDuel.Battle.MasterDefinitions";
        private const string Exchange = "RuinaDuel.Battle.CompositionExchange";
        private const string Metadata = Entry.Id + ".v1";
        private const string Util = Base.ModPaths.PackageId;
        private const string Lore = "@bep.pageappend.lore.";
        private static Func<SaveData, List<string>, SaveData> normalize;
        private static Func<SaveData, SaveData> denormalize;
        private static Action<BookModel, SaveData> restoreSlots;
        private static Func<bool> isHost;
        private static Func<DiceCardXmlInfo, string> signature;
        private static List<string> problems;
        private static HashSet<string> shared;
        private static bool inBattle;
        internal static string Features { get; private set; }

        private sealed class Local
        {
            public BookModel Original;
            public SaveData Snapshot;
            public BookModel Battle;
        }

        private static readonly Dictionary<UnitDataModel, Local> local = new Dictionary<UnitDataModel, Local>();

        private static HarmonyMethod Hook(string name) => new HarmonyMethod(typeof(Composition), name);

        internal static void Install(Harmony harmony)
        {
            Features = string.Join(",", new[] { "Base", "PageAppend", "PageExplorationBattle",
                "Shop", "ExtraKeyword", "ExtraDice", "ExtraHand", "SubTargetSelect" }.Where(Base.Features.IsActive));
            normalize = Bridge.Bind<Func<SaveData, List<string>, SaveData>>(Duel, "NormalizeLorIds");
            denormalize = Bridge.Bind<Func<SaveData, SaveData>>(Duel, "DenormalizeLorIds");
            restoreSlots = Bridge.Bind<Action<BookModel, SaveData>>(Duel, "RestorePassiveSlots");
            isHost = Bridge.Bind<Func<bool>>("RuinaDuel.Net.SteamLobby", "get_IsHost");
            signature = Bridge.Bind<Func<DiceCardXmlInfo, string>>(Masters, "CardSignature");
            problems = (List<string>)AccessTools.Field(Bridge.Type(Duel), "LastRebuildProblems").GetValue(null);
            shared = (HashSet<string>)AccessTools.Field(Bridge.Type("RuinaDuel.Net.P2PTransport"),
                "AllowedPackages").GetValue(null);

            harmony.Patch(Bridge.Method(Duel, "SnapshotLocal"), prefix: Hook(nameof(Reset)));
            harmony.Patch(Bridge.Method(Duel, "Snapshot"), prefix: Hook(nameof(BeginSnapshot)),
                transpiler: Hook(nameof(WriteHook)), finalizer: Hook(nameof(EndConversion)));
            harmony.Patch(Bridge.Method(Duel, "AddBookDefinition"), prefix: Hook(nameof(BaseDefinition)));
            harmony.Patch(Bridge.Method(Duel, "ValidateForeignPackages"), prefix: Hook(nameof(RequirePatch)));
            harmony.Patch(Bridge.Method(Duel, "IsForeign"), prefix: Hook(nameof(PackageOwner)));
            harmony.Patch(Bridge.Method(Duel, "RebuildPeerUnits"), Hook(nameof(BeginRebuild)),
                Hook(nameof(BuildLocalCopies)), Hook(nameof(ReadHook)), Hook(nameof(EndConversion)), null);
            harmony.Patch(Bridge.Method(Duel, "RegisterPeerDefinitions"), prefix: Hook(nameof(ImportPeer)));
            harmony.Patch(Bridge.Method(Exchange, "OnBattleStarted"), postfix: Hook(nameof(Activate)));
            harmony.Patch(Bridge.Method(Exchange, "ClearBarrierState"), postfix: Hook(nameof(Reset)));
            harmony.Patch(AccessTools.PropertyGetter(typeof(UnitDataModel), nameof(UnitDataModel.bookItem)),
                postfix: Hook(nameof(UseBattleCopy)));
            harmony.Patch(Bridge.Method(Masters, "DecodeCard"), postfix: Hook(nameof(RestoreMetadata)));
        }

        // Hook just the unit loop, never BookModel.GetSaveData, which is also used
        // by real library saves. The light snapshot includes our data in the
        // fingerprint used when a player changes equipment after clicking Ready.
        private static IEnumerable<CodeInstruction> WriteHook(IEnumerable<CodeInstruction> instructions,
            MethodBase __originalMethod)
        {
            var unit = __originalMethod.GetMethodBody().LocalVariables.Single(v => v.LocalType == typeof(UnitDataModel));
            var target = Bridge.Method(Duel, "NormalizeLorIds");
            int count = 0;
            foreach (var instruction in instructions)
            {
                if (instruction.Calls(target))
                {
                    yield return new CodeInstruction(OpCodes.Ldloc_S, checked((byte)unit.LocalIndex));
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    instruction.operand = AccessTools.Method(typeof(Composition), nameof(WriteUnit));
                    count++;
                }
                yield return instruction;
            }
            if (count != 1) throw new InvalidOperationException("Unsupported RuinaDuel snapshot layout.");
        }

        private static SaveData WriteUnit(SaveData data, List<string> invalid, UnitDataModel unit, bool full)
        {
            var book = unit.bookItem;
            var patch = new SaveData();
            patch.AddData("features", new SaveData(Features));
            patch.AddData("deck", new SaveData(book.GetCurrentDeckIndex()));
            Accessories.Write(book, patch);
            data.AddData(Metadata, patch);
            GeneratedPages.Export(book, data);
            var result = normalize(data, invalid);
            if (full && result.GetData("generated") != null)
                local[unit] = new Local { Original = book, Snapshot = result };
            return result;
        }

        // Two copies of one key page may have different fusions. Only its common
        // basis belongs in RuinaDuel's global dictionary keyed by LorId.
        private static bool BaseDefinition(SaveData __0, string __1, ref BookXmlInfo __2)
        {
            if (__2 == null) return true;
            __2 = Base.SparringPages.Current?.OriginalBook(__2) ?? __2;
            if (__2.workshopID != "bep.fairytechutil.pageexplorationbattle") return true;
            __0.AddData(__1 + "Def", new SaveData(""));
            __0.AddData(__1 + "Sig", new SaveData(""));
            return false;
        }

        private static bool RequirePatch(ref bool __result, ref string __1)
        {
            // RuinaDuel fingerprints all loaded feature assemblies under the Util package.
            if (shared.Contains(Util)) return true;
            __1 = "B.E.P Fairy Tech Util";
            __result = false;
            return false;
        }

        private static void PackageOwner(ref string __0)
        {
            // A legacy passive embeds its source package. Preserve RuinaDuel's
            // ordinary package check for non-BEP workshop ingredients.
            if (__0?.StartsWith(Lore, StringComparison.Ordinal) == true) __0 = __0.Substring(Lore.Length);
            if (GeneratedPages.IsDynamic(__0)) __0 = Util;
        }

        private static void BeginSnapshot(out PackageScope __state) => __state = new PackageScope();
        private static void EndConversion(PackageScope __state) => __state?.Dispose();

        private static void BeginRebuild(out PackageScope __state)
        {
            __state = new PackageScope();
            foreach (var item in local.Values) item.Battle = null;
            GeneratedPages.Clear();
        }

        private static void ImportPeer(SaveData __0)
        {
            var config = __0.GetData(Metadata)?.GetData("features")?.GetStringSelf();
            if (config != Features)
            {
                problems.Add("B.E.P Fairy Tech Util features differ. Local [" + Features +
                    "] Peer [" + (config ?? "missing patch") + "]");
                throw new InvalidDataException("Incompatible B.E.P mod configuration.");
            }
            Import(__0, !isHost());
        }

        private static readonly string[] Decks = { "deck", "deck2", "deck3", "deck4" };

        // DeckModel.LoadFromSaveData sends excess copies to the player's real
        // inventory. A temporary page must never enter that path. Keep the four
        // portable lists aside and resolve them after master registration.
        private static void Import(SaveData unit, bool host)
        {
            if (unit.GetData("generated") == null) return;
            GeneratedPages.Import(unit, host);
            var saved = unit.GetData("book").GetDictionarySelf();
            var lists = new SaveData();
            foreach (string key in Decks)
            {
                if (!saved.TryGetValue(key, out var deck)) continue;
                if (deck.GetListCount() > 256) throw new InvalidDataException("Oversized B.E.P deck.");
                lists.AddData(key, deck);
                saved[key] = new SaveData(SaveDataType.List);
            }
            unit.AddData("battleDecks", lists);
        }

        // RestorePassiveSlots(book, unit.GetData("passiveSlots")) becomes
        // RestoreBook(book, unit), inside the original per-unit error handler
        // and before EquipBook or the HP/passive calculations in Init.
        private static IEnumerable<CodeInstruction> ReadHook(IEnumerable<CodeInstruction> instructions)
        {
            var code = instructions.ToList();
            int index = code.FindIndex(i => i.Calls(Bridge.Method(Duel, "RestorePassiveSlots")));
            if (index < 2 || !code[index - 1].Calls(AccessTools.Method(typeof(SaveData), nameof(SaveData.GetData))) ||
                code[index - 2].opcode != OpCodes.Ldstr || (string)code[index - 2].operand != "passiveSlots")
                throw new InvalidOperationException("Unsupported RuinaDuel peer reconstruction layout.");
            code[index].operand = AccessTools.Method(typeof(Composition), nameof(RestoreBook));
            code.RemoveRange(index - 2, 2);
            return code;
        }

        private static void RestoreBook(BookModel book, SaveData data)
        {
            restoreSlots(book, data.GetData("passiveSlots"));
            var lists = data.GetData("battleDecks");
            if (lists != null)
            {
                for (int i = 0; i < Decks.Length; i++)
                {
                    var entries = lists.GetData(Decks[i]);
                    if (entries == null) continue;
                    var cards = book.GetDeckAll_nocopy()[i].GetCardList_nocopy();
                    cards.Clear();
                    foreach (var entry in entries)
                    {
                        var id = LorId.LoadFromSaveData(entry);
                        var card = ItemXmlDataList.instance.GetCardItem(id, true);
                        if (card == null || card.isError || card.id != id)
                            throw new InvalidDataException("Missing combat page " + id);
                        cards.Add(card);
                    }
                }
            }
            GeneratedPages.Rebuild(book, data);
            var patch = data.GetData(Metadata);
            Accessories.Read(book, patch);
            int deck = patch.GetInt("deck");
            if (deck < 0 || deck >= book.GetDeckAll_nocopy().Count)
                throw new InvalidDataException("Invalid active deck.");
            if (book.IsMultiDeck()) book.ChangeDeck(deck);
        }

        private static void BuildLocalCopies()
        {
            if (problems.Count > 0) return;
            try
            {
                foreach (var pair in local)
                {
                    var item = pair.Value;
                    var data = denormalize(item.Snapshot);
                    Import(data, isHost());
                    var saved = data.GetData("book");
                    var id = LorId.LoadFromSaveData(saved.GetData("id"));
                    var basis = Singleton<BookXmlList>.Instance.GetData(id, true);
                    if (basis == null || basis.isError || basis.id != id)
                        throw new InvalidDataException("Missing local key page " + id);
                    var copy = new BookModel(basis);
                    copy.LoadFromSaveDataExceptId(saved);
                    RestoreBook(copy, data);
                    copy.owner = item.Original.owner;
                    copy.basicBookOwner = item.Original.basicBookOwner;
                    item.Battle = copy;
                }
                Debug.Log(Entry.Tag + "Rebuilt peer equipment and " + local.Count + " local generated loadout(s).");
            }
            catch (Exception e)
            {
                problems.Add("B.E.P local equipment could not be rebuilt: " + e.GetBaseException().Message);
                Debug.LogError(Entry.Tag + e);
            }
        }

        private static void Activate() => inBattle = true;

        private static void UseBattleCopy(UnitDataModel __instance, ref BookModel __result)
        {
            if (inBattle && local.TryGetValue(__instance, out var item) &&
                item.Battle != null && ReferenceEquals(item.Original, __result))
                __result = item.Battle;
        }

        // Definition blobs in placements and state repairs describe ordinary XML.
        // Keep the runtime associations for generated faces and compound effects.
        private static void RestoreMetadata(ref DiceCardXmlInfo __result)
        {
            if (!inBattle || __result == null || !GeneratedPages.TryCard(__result.id, out var source)) return;
            if (signature(source) == signature(__result)) __result = source;
        }

        private static void Reset()
        {
            inBattle = false;
            local.Clear();
            GeneratedPages.Clear();
        }
    }
}
