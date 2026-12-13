using System;
using System.Collections.Generic;
using System.Linq;
using BEPFTU.DevAnimationEditer;
using LOR_DiceSystem;

internal static class VanillaChecks
{
    internal static void Run()
    {
        // Exercise the distributed importer against real game implementations, with
        // no scene, RencounterManager, live units or mod-provided scripts available.
        var pages = new List<DiceCardXmlInfo>();
        foreach (var script in VanillaAnimation.Scripts.Keys.Concat(new[] { "", "HanaSpecial" }))
        {
            foreach (CardRange range in Enum.GetValues(typeof(CardRange)))
            {
                var page = new DiceCardXmlInfo(new LorId(pages.Count + 1));
                page.Spec.Ranged = range;
                page.DiceBehaviourList.Add(new DiceBehaviour { Type = BehaviourType.Def, Detail = BehaviourDetail.Guard });
                page.DiceBehaviourList.Add(new DiceBehaviour
                {
                    Type = BehaviourType.Atk, Detail = BehaviourDetail.Slash, MotionDetail = MotionDetail.J,
                    Dice = 4, EffectRes = "SourceEffect", ActionScript = script
                });
                pages.Add(page);
            }
        }
        var workshop = new DiceCardXmlInfo(new LorId("other.mod", 1));
        workshop.DiceBehaviourList.Add(new DiceBehaviour { Type = BehaviourType.Atk, Detail = BehaviourDetail.Hit });
        pages.Add(workshop);
        ItemXmlDataList.instance.InitCardInfo(pages);
        Singleton<BattleCardDescXmlList>.Instance.Init(new Dictionary<LorId, LOR_XML.BattleCardDesc>());

        var entries = VanillaAnimations.List();
        Program.Require(entries.Count == (VanillaAnimation.Scripts.Count + 2) * 4 &&
            entries.All(e => e.Die == 2) && entries.Select(e => e.CardId).Distinct().Count() == entries.Count,
            "Expected one vanilla attack per page across all four attack ranges.");
        foreach (var entry in entries)
        {
            var range = pages[entry.CardId - 1].Spec.Ranged;
            bool area = range == CardRange.FarArea || range == CardRange.FarAreaEach;
            var kind = range == CardRange.FarArea ? AttackKind.Mass :
                range == CardRange.FarAreaEach ? AttackKind.MassEach :
                range == CardRange.Far ? AttackKind.Ranged : AttackKind.Single;
            Program.Require((area || range == CardRange.Near || range == CardRange.Far) && entry.Kind == kind &&
                (range != CardRange.Far || entry.Label.Contains("[Far]")),
                "Unexpected attack range or wrong attack type.");
            var steps = entry.Import();
            var animation = AttackAnimation.Create(steps);
            animation.Kind = entry.Kind;
            animation.Validate();
            bool partial = area ? entry.Script.Length > 0 : entry.Script == "HanaSpecial";
            Program.Require(entry.IsPartial == partial && entry.Label.Contains("[Motion]") == partial,
                "A script requiring live units was not identified as a partial import.");
            if (area)
            {
                Program.Require(entry.Label.Contains("[" + range + "]") &&
                    steps.Count == 2 && steps.All(s => s.Pose == ActionDetail.Slash && s.Move == CharMoveState.Stop) &&
                    steps[0].Duration == 1f && steps[1].Duration == .5f && steps[1].Timing == EffectTiming.PRE &&
                    steps[1].VisualTiming == EffectTiming.PRE && steps[1].Effect == "SourceEffect",
                    "Area import lost its motion, effect or timing, or executed a single-target script.");
            }
            else if (entry.IsPartial || entry.Script == "")
            {
                bool melee = range == CardRange.Near;
                Program.Require(steps.Count == (melee ? 2 : 1) && steps[0].Pose == ActionDetail.Slash &&
                    steps[0].Move == (melee ? CharMoveState.MoveForward : CharMoveState.Stop) &&
                    steps[0].Effect == "SourceEffect", "The die's own motion or visual was lost.");
            }
            int effectStep = area ? 1 : 0;
            steps[effectStep].Effect = "Edited";
            Program.Require(pages[entry.CardId - 1].DiceBehaviourList[1].EffectRes == "SourceEffect" &&
                entry.Import()[effectStep].Effect != "Edited", "Imported data changed the original die or another import.");
        }

        var flash = entries.First(e => e.Kind == AttackKind.Single && e.Script == "dawnAction").Import().Single();
        Program.Require(flash.Pose == ActionDetail.Hit && flash.Move == CharMoveState.MoveForward &&
            flash.Distance == 30f && flash.Duration == .5f && !flash.Turn &&
            flash.Timing == EffectTiming.PRE && flash.VisualTiming == EffectTiming.PRE && flash.Effect == "SourceEffect",
            "Flash of Sunup lost its forward dash, visual or impact timing.");
        var delayed = entries.First(e => e.Kind == AttackKind.Single && e.Script == "BlackSilence_LongSword").Import();
        Program.Require(delayed.Count == 3 && delayed[1].VisualTiming == EffectTiming.PRE &&
            delayed[1].Effect != "SourceEffect" && delayed[2].Timing == EffectTiming.PRE,
            "Script-specific visual and hit timings collapsed together.");
        var multi = entries.First(e => e.Kind == AttackKind.Single && e.Script == "Bayyard_BreakTwoPoint").Import();
        Program.Require(multi.Count(s => s.VisualTiming == EffectTiming.PRE) == 2 && multi[0].Effect != multi[1].Effect,
            "A scripted attack lost its second visual.");
        Console.WriteLine("PASS vanilla die isolation, both area ranges, fallback and {0} scripted imports.", VanillaAnimation.Scripts.Count);
    }
}
