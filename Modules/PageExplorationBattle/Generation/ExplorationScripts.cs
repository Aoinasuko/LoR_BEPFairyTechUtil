using System.Collections.Generic;
using BEPKeywordSet;
using HarmonyLib;
using LOR_DiceSystem;

namespace BEPFTU.PageExplorationBattle
{
    internal static class ExplorationScripts
    {
        // Key by behavior, not page ID. Linked dice can copy the script onto
        // another die, and saved cards can outlive a change to the XML tables.
        private static readonly Dictionary<string, ExplorationEffect> Effects = new Dictionary<string, ExplorationEffect>();
        private const string Page = "BEPFTUExplorePage_";
        private const string Die = "BEPFTUExploreDie_";

        internal static string Register(ExplorationEffect effect, bool page)
        {
            string key = (page ? Page : Die) + effect.When + "_" + effect.Action + "_" + effect.Amount;
            // Keep existing script names stable for saved pages and recipes.
            // Only properties that change the behavior belong in this key.
            if (effect.Then != EffectAction.None) key += "_Then_" + effect.Then + "_" + effect.ThenAmount;
            if (effect.When == Trigger.Incinerate) key += "_Cost_" + effect.Incineration;
            if (effect.All) key += "_All";
            if (effect.Condition != EffectCondition.None) key += "_If_" + effect.Condition;
            if (effect.Recollection != 0) key += "_Wait_" + effect.Recollection;
            if (effect.Special != SpecialAction.None) key += "_Special_" + effect.Special;
            if (!Effects.ContainsKey(key)) Effects.Add(key, effect.Copy());
            return key;
        }

        private sealed class PageAbility : DiceCardSelfAbilityBase
        {
            private readonly ExplorationEffect effect;
            private BattlePlayingCardDataInUnitModel resolved;
            internal PageAbility(ExplorationEffect effect) { this.effect = effect; }
            public override string[] Keywords => effect.Keywords;
            public override void OnStartBattle() => Resolve(Trigger.Start);
            public override void OnUseCard() => Resolve(Trigger.Use);
            public override void OnStartParrying() => Resolve(Trigger.Clash);
            public override void OnStartOneSideAction() => Resolve(Trigger.OneSide);
            public override void OnSucceedAttack() => Resolve(Trigger.Hit);
            public override void OnSucceedAreaAttack(BattleUnitModel target) => Resolve(Trigger.Hit, target);
            public override void OnWinParryingAtk() => Resolve(Trigger.Win);
            public override void OnWinParryingDef() => Resolve(Trigger.Win);
            public override void OnLoseParrying() => Resolve(Trigger.Lose);

            private void Resolve(Trigger trigger, BattleUnitModel victim = null)
            {
                if (effect.Special == SpecialAction.None)
                {
                    effect.Apply(trigger, card, victim);
                    return;
                }
                // Claim the first activation before adding any bonus rolls.
                // A reused die can trigger this callback again in the same play.
                if (resolved == card || !effect.Matches(trigger, card, victim)) return;
                // Another inscription may already have reserved this reroll.
                if (effect.Special == SpecialAction.Reuse && card.currentBehavior?.isBonusAttack == true) return;
                resolved = card;
                ExplorationSpecial.Apply(effect, card, victim);
            }
        }

        private sealed class BurnAbility : Incineration_Ability
        {
            private readonly ExplorationEffect effect;
            internal BurnAbility(ExplorationEffect effect) { this.effect = effect; }
            public override string[] Keywords => effect.Keywords;
            public override void OnIncinerate(BattleUnitModel owner, BattleDiceCardModel page) => effect.Incinerate(owner);
        }

        private sealed class DieAbility : DiceCardAbilityBase
        {
            private readonly ExplorationEffect effect;
            internal DieAbility(ExplorationEffect effect) { this.effect = effect; }
            public override string[] Keywords => effect.Keywords;
            public override void OnSucceedAttack() => effect.Apply(Trigger.Hit, card);
            public override void OnSucceedAreaAttack(BattleUnitModel target) => effect.Apply(Trigger.Hit, card, target);
            public override void OnWinParrying() => effect.Apply(Trigger.Win, card);
            public override void OnLoseParrying() => effect.Apply(Trigger.Lose, card);
            public override void OnDrawParrying() => effect.Apply(Trigger.Draw, card);
            public override void OnRollDice() =>
                effect.Apply(behavior.DiceVanillaValue % 2 == 0 ? Trigger.Even : Trigger.Odd, card);
        }

        [HarmonyPatch(typeof(AssemblyManager), nameof(AssemblyManager.CreateInstance_DiceCardSelfAbility))]
        private static class CreatePageScript
        {
            private static bool Prefix(string name, ref DiceCardSelfAbilityBase __result)
            {
                if (name == null || !Effects.TryGetValue(name, out var effect) || !name.StartsWith(Page)) return true;
                if (effect.When == Trigger.Incinerate) __result = new BurnAbility(effect);
                else __result = new PageAbility(effect);
                return false;
            }
        }

        [HarmonyPatch(typeof(AssemblyManager), nameof(AssemblyManager.CreateInstance_DiceCardAbility))]
        private static class CreateDieScript
        {
            private static bool Prefix(string name, ref DiceCardAbilityBase __result)
            {
                if (name == null || !Effects.TryGetValue(name, out var effect) || !name.StartsWith(Die)) return true;
                __result = new DieAbility(effect);
                return false;
            }
        }

        [HarmonyPatch(typeof(BattleCardAbilityDescXmlList), nameof(BattleCardAbilityDescXmlList.GetAbilityDesc), typeof(string))]
        private static class ScriptDescription
        {
            private static bool Prefix(string id, ref List<string> __result)
            {
                if (id == null || !Effects.TryGetValue(id, out var effect)) return true;
                __result = new List<string> { effect.Text };
                return false;
            }
        }

        [HarmonyPatch(typeof(BattleCardAbilityDescXmlList), nameof(BattleCardAbilityDescXmlList.GetAbilityKeywords_byScript))]
        private static class KeywordList
        {
            private static bool Prefix(string scriptName, ref List<string> __result)
            {
                if (scriptName == null || !Effects.TryGetValue(scriptName, out var effect)) return true;
                __result = new List<string>(effect.Keywords);
                return false;
            }
        }

        private static DiceCardXmlInfo Lookup(LorId id) => id?.packageId == ExplorationGenerator.PackageId ?
            ItemXmlDataList.instance.GetCardItem(id, errNull: true) : null;

        [HarmonyPatch(typeof(BattleCardDescXmlList), nameof(BattleCardDescXmlList.GetCardName))]
        private static class PageName
        {
            private static void Postfix(LorId cardID, ref string __result) =>
                __result = Lookup(cardID)?.workshopName ?? __result;
        }

        [HarmonyPatch(typeof(BattleCardDescXmlList), nameof(BattleCardDescXmlList.GetAbilityDesc))]
        private static class PageText
        {
            private static void Postfix(LorId cardID, ref string __result) =>
                __result = Lookup(cardID)?.ScriptDesc ?? __result;
        }

        [HarmonyPatch(typeof(BattleCardDescXmlList), nameof(BattleCardDescXmlList.GetBehaviourDesc))]
        private static class DieText
        {
            private static void Postfix(LorId cardID, int behaviourIdx, ref string __result)
            {
                var dice = Lookup(cardID)?.DiceBehaviourList;
                if (dice != null && behaviourIdx >= 0 && behaviourIdx < dice.Count)
                    __result = dice[behaviourIdx].Desc;
            }
        }

        [HarmonyPatch(typeof(BookXmlInfo), nameof(BookXmlInfo.Desc), MethodType.Getter)]
        private static class BookText
        {
            private static bool Prefix(BookXmlInfo __instance, ref List<string> __result)
            {
                if (__instance.workshopID != ExplorationGenerator.PackageId) return true;
                string[] excerpts =
                {
                    "請求書に書かれた宛名だけは、今でもはっきり覚えてる。帰る場所のない奴に、何を届けろっていうんだか。",
                    "夜の路地で足音が一つ増えたら、走らずに角を曲がれ。もう一つ増えたら……そのときは、運次第だ。",
                    "依頼を選べるほど偉くもないし、選ばずに済むほど強くもない。だから、せめて帰り道は自分で決めるんだ。",
                    "あの店のお茶はひどく渋かった。それでも仕事の後には決まって立ち寄った。いつもの席が、まだ空いてる気がして。",
                    "誰も覚えちゃいない小さな出来事だって、書き残せばいつかは誰かが読む。そう思うと、少し気が楽になった。"
                };
                string text = __instance.InnerName.StartsWith("探索司書・")
                    ? "最初に渡されたのは、真っ白な目録と一束のページだった。ここにどんな名前が並ぶのか、今はまだ誰にも分からない。"
                    : excerpts[__instance._id % excerpts.Length];
                __result = new List<string> { text };
                return false;
            }
        }
    }
}
