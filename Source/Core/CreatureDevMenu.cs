using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using RimWorld;
using Verse;

namespace MSKF
{
    // One scoped menu. Every deferred action rechecks DevMode, exact selection and map.
    internal static class CreatureDevMenu
    {
        internal static bool Eligible(Pawn pawn, CreatureProfileDef profile) =>
            Prefs.DevMode && pawn != null && !pawn.Dead && !pawn.Destroyed && pawn.Spawned &&
            pawn.Map == Find.CurrentMap && Find.Selector.SingleSelectedThing == pawn &&
            profile != null && profile.race == pawn.def && pawn.health?.hediffSet != null;

        internal static Gizmo Command(Pawn pawn, CreatureProfileDef profile) =>
            CreatureGizmos.Action("MSKF_DevMenu".Translate(), "MSKF_DevMenuDesc".Translate(),
                "UI/Commands/ViewRange", () => Open(pawn, profile));

        private static void Open(Pawn p, CreatureProfileDef profile)
        {
            if (!Eligible(p, profile)) return;
            var options = new List<FloatMenuOption>();
            void Add(string key, Action action) => options.Add(new FloatMenuOption(key.Translate(), () =>
            { if (Eligible(p, profile)) action(); }));
            Add("MSKF_DevReset", () =>
            {
                if (p is ActivePawn active) ActiveMath.ResetCooldowns(active.until);
                PlayerAuraState.DebugResetCooldown(p);
                Log.Message("[MSKF] DEV cooldown reset only for " + p.ThingID);
            });
            Add("MSKF_DevHeal", () => Confirm(p, profile, "MSKF_DevHealConfirm", () => Heal(p)));
            // Native Health tab parts exist independently of geometric hit zones.
            // These are explicit DevMode operations, not combat anatomy gates.
            Add("MSKF_DevDamage", () => Parts(p, profile, false));
            Add("MSKF_DevDestroy", () => Parts(p, profile, true));
            var overlay = p.Map.GetComponent<HitZoneOverlay>();
            if (overlay != null)
            {
                var keys = new[]{"MSKF_DevZones","MSKF_DevFootprint","MSKF_DevPath"};
                for(int i=profile.UsesGeometricHitZones?0:1;i<keys.Length;i++)
                {
                    int kind=i;
                    options.Add(new FloatMenuOption(keys[i].Translate().ToString()+
                        (overlay.Visible(p,i)?" [ON]":" [OFF]"), () =>
                        { if(Eligible(p,profile)) overlay.ToggleFor(p,kind); }));
                }
            }
            Add("MSKF_DevStatus", () => Report(p, profile, false));
            Add("MSKF_DevReport", () => Report(p, profile, true));
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private static void Confirm(Pawn p, CreatureProfileDef profile, string key, Action action)
        {
            if(!Eligible(p,profile)) return;
            Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(key.Translate(), () =>
            { if(Eligible(p,profile)) action(); }, true));
        }

        private static string PartLabel(BodyPartRecord part) =>
            part.Label + " [" + part.def.defName + " #" + part.body.AllParts.IndexOf(part) + "]";

        private static void Parts(Pawn p, CreatureProfileDef profile, bool destroy)
        {
            if(!Eligible(p,profile)) return;
            var set=p.health.hediffSet;
            var options=new List<FloatMenuOption>();
            foreach(var part in set.GetNotMissingParts().ToArray())
            {
                var chosen=part;
                options.Add(new FloatMenuOption(PartLabel(part)+" HP "+set.GetPartHealth(part).ToString("F1"),
                    () => Confirm(p,profile,"MSKF_DevDamageConfirm", () =>
                    {
                        if(p.health.hediffSet.PartIsMissing(chosen)) return;
                        // Debug injuries are direct native health operations, deliberately bypass armor.
                        // Missing-part hediff invokes native health consequences (including possible death).
                        if(destroy)
                            p.health.AddHediff(HediffDefOf.MissingBodyPart,chosen);
                        else
                        {
                            var bruise=DefDatabase<HediffDef>.GetNamedSilentFail("Bruise");
                            if(bruise==null)
                            {
                                Log.Warning("[MSKF] DEV damage refused: native Bruise definition unavailable.");
                                return;
                            }
                            var injury=HediffMaker.MakeHediff(bruise,p,chosen);
                            injury.Severity=Math.Min(5f,Math.Max(0.1f,set.GetPartHealth(chosen)));
                            p.health.AddHediff(injury,chosen);
                        }
                        Log.Message("[MSKF] DEV "+(destroy?"destroy":"damage")+" "+p.ThingID+" "+PartLabel(chosen));
                    })));
            }
            if(options.Count>0) Find.WindowStack.Add(new FloatMenu(options));
        }

        private static void Heal(Pawn p)
        {
            // Restore missing parts, including descendants; remove injuries (including scars)
            // and harmful health conditions. Preserve non-harmful implants and genes.
            var set=p.health.hediffSet;
            foreach(var part in p.RaceProps.body.AllParts.ToArray())
                if(set.PartIsMissing(part) && (part.parent==null || !set.PartIsMissing(part.parent)))
                    p.health.RestorePart(part);
            foreach(var h in set.hediffs.ToArray())
                if(h is Hediff_Injury || h.def.isBad)
                    if(set.hediffs.Contains(h)) p.health.RemoveHediff(h);
            Log.Message("[MSKF] DEV heal "+p.ThingID+"; missing parts restored; beneficial hediffs retained.");
        }

        private static void Report(Pawn p, CreatureProfileDef profile, bool full)
        {
            var s=new StringBuilder();
            s.AppendLine("[MSKF] DEV "+p.ThingID+" profile="+profile.defName+" tick="+Find.TickManager.TicksGame);
            s.AppendLine("geometric hit zones="+profile.UsesGeometricHitZones+" custom anatomy effects="+profile.experimentalAnatomyEffects);
            var collision=p.Map.GetComponent<FootprintCollision>();
            if(collision!=null)
            {
                var r=collision.Shape(p);
                s.AppendLine("rumpf profile="+profile.collisionWidth+"x"+profile.collisionLength+" facing="+p.Rotation.AsInt+
                    " active rect="+r.MinX+","+r.MinZ+".."+r.MaxX+","+r.MaxZ+" cells="+r.Area+
                    " orientation-aware="+collision.NeedsFacing(p)+" rumpf combat="+profile.rumpfCombatContact+
                    " contact hooks="+RumpfCombatContact.IsReady);
            }
            if(profile.experimentalAnatomyEffects) foreach(var rule in profile.partAbilityRules)
            {
                var status=PartAbilityRules.Evaluate(p,profile,rule.id,out string reason);
                s.AppendLine(rule.id+": "+status+" "+reason);
                foreach(var group in rule.groups)
                    foreach(var spec in group.parts)
                    {
                        var part=BodyPartMapping.Resolve(p.def,spec.bodyPart,spec.bodyPartIndex);
                        if(part!=null) s.AppendLine("  "+PartLabel(part)+" HP "+p.health.hediffSet.GetPartHealth(part).ToString("F1")+
                            "/"+part.def.GetMaxHealth(p).ToString("F1")+" threshold="+spec.minimumHealthFraction+" missing="+p.health.hediffSet.PartIsMissing(part));
                    }
            }
            foreach(var d in profile.activeSkills.Where(d=>d!=null))
            {
                var availability=CreatureAbilityApi.Query(p,d);
                s.AppendLine(d.defName+" cooldown="+availability.CooldownTicks+" gate="+availability.Block+" "+availability.Reason+
                    " range="+availability.Range+" cost="+availability.Cost);
                if(d.effect==ActiveEffect.Repair)
                    s.AppendLine("  repair "+ActiveRepair.Diagnose(p,d)+" (stock check not a reservation)");
            }
            var motion=CreatureMotionApi.LastExecution(p);
            s.AppendLine("last motion="+motion.Ability+" job="+motion.JobId+" stage="+motion.Stage+" reason="+motion.Reason);
            var last=CreatureAbilityApi.LastExecution(p);
            s.AppendLine("last ability="+last.Ability+" job="+last.JobId+" stage="+last.Stage+" reason="+last.Reason);
            if(profile.suppressionAura!=null)
                s.AppendLine("aura="+PlayerAuraState.ModeFor(p)+" cooldown="+PlayerAuraState.DebugCooldown(p)+
                    " gate="+(PlayerAuraState.Unavailable(p)??"ready"));
            if(full)
            {
                s.AppendLine("race="+p.def.defName+" mech="+p.RaceProps.IsMechanoid+" organic="+p.RaceProps.IsFlesh+
                    " faction="+p.Faction?.Name+" drafted="+p.Drafted+" downed="+p.Downed+" mental="+p.InMentalState+
                    " control="+IndependentPlayerControl.CanIssueOrders(p)+" stunned="+(p.stances?.stunner?.Stunned==true)+
                    " fullBodyBusy="+(p.stances?.FullBodyBusy==true)+" stance="+p.stances?.curStance?.GetType().Name+
                    " stanceTicks="+(p.stances?.curStance is Stance_Busy busy?busy.ticksLeft:0)+
                    " weapon="+(p.equipment?.Primary?.def.defName??"none")+" position="+p.Position+
                    " job="+p.CurJobDef+" moving="+(p.pather?.Moving==true)+" path nodes="+(p.pather?.curPath?.NodesLeftCount??0));
                if(p is ActivePawn active)
                    s.AppendLine("fortress="+active.Anchored+" auto="+active.autoSkills+" ward="+active.ward?.ThingID);
                s.AppendLine("food tracker="+(p.needs?.food!=null)+" energy tracker="+(p.needs?.energy!=null)+" rest tracker="+(p.needs?.rest!=null)+
                    " life hooks="+CreatureLifePolicy.IsReady+" independent hooks="+IndependentPlayerControl.IsReady+
                    " footprint hooks="+PlayerFootprintOrders.IsReady+" mouse hooks="+IndependentPlayerControl.MouseReady+
                    " weapon hooks="+CreatureWeaponPolicy.IsReady+" aura hooks="+SuppressionNativeHooks.IsReady);
                foreach(var part in p.RaceProps.body.AllParts)
                    s.AppendLine(PartLabel(part)+" HP "+p.health.hediffSet.GetPartHealth(part).ToString("F1")+
                        "/"+part.def.GetMaxHealth(p).ToString("F1")+" missing="+p.health.hediffSet.PartIsMissing(part));
                foreach(var h in p.health.hediffSet.hediffs)
                    s.AppendLine("hediff "+h.def.defName+" severity="+h.Severity+" part="+h.Part?.Label);
            }
            Log.Message(s.ToString());
            Find.WindowStack.Add(new Dialog_MessageBox(full ? "MSKF: "+p.ThingID+" – Player.log" : s.ToString()));
        }
    }
}
