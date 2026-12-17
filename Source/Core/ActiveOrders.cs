using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace MSKF
{
    public enum ActiveEffect { Roll, Quake, Throw, Repair, Hurl }
    public sealed class ActiveDef : Def
    {
        public JobDef job;
        public ActiveEffect effect;
        public string rule,alternateRule,icon,category="NativeSpecial";
        public ThingDef projectile,material;
        public int autoPriority,minTargets=1;
        public string gripPart,secondGripPart;
        public float maxSize=1.5f,sizeResistance=.3f;
        public int cost,heal;
        public int radius,stun;
        public int range,speed,damage,buildingDamage,rockDamage,push,cooldown,warmup;
        public float penetration=.2f;
        public bool friendlyFire;
        public override IEnumerable<string> ConfigErrors()
        {
            foreach(var error in base.ConfigErrors())yield return error;
            if(job?.driverClass!=typeof(ActiveJob)||string.IsNullOrEmpty(rule)||string.IsNullOrEmpty(icon)||
                (category!="Movement"&&category!="NativeSpecial")||range<0||range>60||cooldown<1||warmup<0||
                (effect==ActiveEffect.Repair&&(material==null||material.category!=ThingCategory.Item||cost<1||heal<1))||
                (effect==ActiveEffect.Hurl&&(string.IsNullOrEmpty(gripPart)||!float.IsFinite(maxSize)||maxSize<=0||
                    !float.IsFinite(sizeResistance)||sizeResistance<0||range<1))||
                radius<0||radius>30||stun<0||stun>120||
                (effect==ActiveEffect.Throw&&projectile?.thingClass!=typeof(ActiveRock))||
                damage<0||buildingDamage<0||rockDamage<0||push<0||push>3||!float.IsFinite(penetration)||penetration<0||
                (effect==ActiveEffect.Roll&&(speed<=0||range<1)))
                yield return "Invalid active skill configuration: "+defName;
        }
    }

    public static class ActiveOrders
    {
        internal static long Now=>Find.TickManager.TicksGame;
        internal static string Gate(Pawn p,ActiveDef d,ActiveJob running=null)
        {
            CheckGate(p,d,out string reason,running);
            return reason;
        }

        internal static AbilityBlock CheckGate(Pawn p,ActiveDef d,out string reason,ActiveJob running=null)
        {
            reason=null;
            if(!(p is ActivePawn a)||!CreatureGizmos.TryProfile(p,out var profile)||d==null||
                !profile.activeSkills.Contains(d)||p.Map==null)
            {reason="MSKF_NoControl".Translate();return AbilityBlock.Control;}
            if(p.Dead||p.Destroyed||p.Downed)
            {reason="MSKF_NativeDowned".Translate();return AbilityBlock.Control;}
            if(p.InMentalState)
            {reason="MSKF_NativeMental".Translate();return AbilityBlock.Control;}
            if(!IndependentPlayerControl.CanIssueOrders(p)||!p.Drafted||!SuppressionNativeHooks.IsReady)
            {reason="MSKF_NoControl".Translate();return AbilityBlock.Control;}
            if(p.stances.stunner.Stunned)
            {reason="MSKF_NativeStunned".Translate();return AbilityBlock.Control;}
            if(d.effect==ActiveEffect.Roll&&(p.Map.GetComponent<FootprintCollision>()?.RadiusFor(p)??0)==0)
            {reason="MSKF_NoControl".Translate();return AbilityBlock.Control;}
            if(a.Anchored&&d.effect==ActiveEffect.Roll)
            {reason="MSKF_Anchored".Translate();return AbilityBlock.Anchored;}
            if(profile.activeSkills.Count(x=>x?.job==d.job)!=1)
            {reason="MSKF_NoControl".Translate();return AbilityBlock.InvalidDefinition;}
            if(running==null)
            {
                if(p.jobs.curDriver is ActiveJob&&p.CurJob?.playerForced==true)
                {reason="MSKF_ActiveJobBusy".Translate();return AbilityBlock.Busy;}
                if(p.stances.FullBodyBusy)
                {reason="MSKF_NativeStanceBusy".Translate();return AbilityBlock.Busy;}
                if(a.until.TryGetValue(d.defName,out long end)&&end>Now)
                {reason="MSKF_Wait".Translate((int)ActiveMath.Remaining(end,Now));return AbilityBlock.Cooldown;}
            }
            else if(p.jobs.curDriver!=running)
            {reason="MSKF_Channel".Translate();return AbilityBlock.Busy;}
            if(PartAbilityRules.Evaluate(p,profile,d.rule,out _)!=PartAbilityStatus.Available&&
                (d.alternateRule==null||PartAbilityRules.Evaluate(p,profile,d.alternateRule,out _)!=PartAbilityStatus.Available))
            {reason="MSKF_Parts".Translate();return AbilityBlock.Anatomy;}
            if(d.effect==ActiveEffect.Repair&&ActiveRepair.Wound(p,d)==null)
            {reason="MSKF_NoWound".Translate();return AbilityBlock.NoWound;}
            if(SuppressionAura.IsSuppressed(p,d.category,out _))
            {reason="MSKF_Suppressed".Translate();return AbilityBlock.Suppressed;}
            return AbilityBlock.None;
        }

        internal static bool Valid(Pawn p,ActiveDef d,LocalTargetInfo target,bool manual=true)
        {
            if(p==null||d==null||!p.Spawned||p.Map==null||!target.IsValid||!target.Cell.InBounds(p.Map)||
                target.HasThing&&(!target.Thing.Spawned||target.Thing.Map!=p.Map))return false;
            var diff=target.Cell-p.Position;
            if(!ActiveMath.Within(diff.x,diff.z,d.range))return false;
            if(d.effect==ActiveEffect.Hurl)return Grip.Eligible(p,d,target.Pawn,manual);
            if(d.effect==ActiveEffect.Repair)return ActiveRepair.Valid(p,target.Thing,d);
            if(d.effect==ActiveEffect.Quake)return target.Cell==p.Position;
            if(d.effect==ActiveEffect.Throw)return !target.HasThing&&diff!=IntVec3.Zero&&
                !p.Position.Roofed(p.Map)&&!target.Cell.Roofed(p.Map)&&GenSight.LineOfSight(p.Position,target.Cell,p.Map,true);
            var state=p.Map.GetComponent<FootprintCollision>();
            return !target.HasThing&&diff!=IntVec3.Zero&&state.Active&&state.RadiusFor(p)>0&&!ActiveJob.RollBlocked(p,p.Position,p.Position)
                &&state.Shape(p,target.Cell,p.Rotation.AsInt).Fits(p.Map.Size.x,p.Map.Size.z);
        }

        public static bool Order(Pawn p,ActiveDef d,LocalTargetInfo target)
        {
            return CreatureAbilityApi.TryStart(p,d,target,out _);
        }

        internal static IEnumerable<Gizmo> Commands(Pawn p,CreatureProfileDef profile)
        {
            if(Find.Selector.NumSelected!=1)yield break;
            if(p.jobs?.curDriver is ActiveJob)
            {
                int id=p.CurJob.loadID;
                yield return CreatureGizmos.Action("MSKF_AbilityCancel".Translate(),"MSKF_AbilityCancelDesc".Translate(),
                    "UI/Commands/ForbidOff",()=>CreatureAbilityApi.TryCancel(p,id));
            }
            foreach(var d in profile.activeSkills)
            {
                if(d==null||d.ConfigErrors().Any())continue;
                string desc=(d.defName+"Desc").Translate(d.range,d.damage,d.cooldown,d.buildingDamage,d.radius,d.stun,d.cost,d.heal);
                yield return CreatureGizmos.Action(d.defName.Translate(),desc,d.icon,()=>{
                    var available=CreatureAbilityApi.Query(p,d);
                    if(!available.Available){Messages.Message(available.Reason,MessageTypeDefOf.RejectInput,false);return;}
                    if(d.effect==ActiveEffect.Hurl){Grip.Target(p,d);return;}
                    if(d.effect==ActiveEffect.Quake){Order(p,d,p.Position);return;}
                    if(d.effect==ActiveEffect.Repair)
                    {
                        var material=available.SuggestedMaterial;
                        if(material==null){Messages.Message("MSKF_NoRepairMaterial".Translate(d.cost,d.range),MessageTypeDefOf.RejectInput,false);return;}
                        if(!Order(p,d,material))Messages.Message("MSKF_RepairOrderFailed".Translate(),MessageTypeDefOf.RejectInput,false);
                        return;
                    }
                    Find.Targeter.BeginTargeting(new TargetingParameters{canTargetLocations=d.effect!=ActiveEffect.Repair,canTargetPawns=false,
                        mapObjectTargetsMustBeAutoAttackable=false,canTargetBuildings=false,canTargetItems=d.effect==ActiveEffect.Repair},x=>Order(p,d,x),
                        x=>Preview(p,d,x),x=>p.Map==Find.CurrentMap&&CreatureAbilityApi.Query(p,d,AbilitySource.Manual,x).Available,p);
                },CreatureAbilityApi.Query(p,d).Reason);
            }
        }

        private static void Preview(Pawn p,ActiveDef d,LocalTargetInfo x)
        {
            if(!p.Spawned||p.Map!=Find.CurrentMap)return;
            GenDraw.DrawRadiusRing(p.Position,d.range);
            if(!x.IsValid||!x.Cell.InBounds(p.Map))return;
            if(!Valid(p,d,x)){GenDraw.DrawFieldEdges(new List<IntVec3>{x.Cell},Color.red);return;}
            if(d.effect==ActiveEffect.Repair)
            {
                GenDraw.DrawFieldEdges(new List<IntVec3>{x.Cell},Color.green);return;
            }
            if(d.effect==ActiveEffect.Throw)
            {
                GenDraw.DrawFieldEdges(ActiveImpact.Circle(p.Map,x.Cell,d.radius),Color.yellow);
                return;
            }
            var delta=x.Cell-p.Position;
            var cells=new HashSet<IntVec3>();
            var last=p.Position;
            var state=p.Map.GetComponent<FootprintCollision>();
            IntVec3 contact=IntVec3.Invalid;
            bool blocked=false;
            foreach(var step in ActiveMath.Line(delta.x,delta.z))
            {
                var cell=p.Position+new IntVec3(step.x,0,step.z);
                if(!blocked&&ActiveJob.RollBlocked(p,last,cell)){contact=cell;blocked=true;}
                foreach(var c in ActiveJob.Sweep(p,last,cell))cells.Add(c);
                last=cell;
            }
            GenDraw.DrawFieldEdges(cells.ToList(),blocked?Color.yellow:Color.green);
            GenDraw.DrawFieldEdges(new List<IntVec3>{x.Cell},Color.white);
            if(blocked)GenDraw.DrawFieldEdges(state.Shape(p,contact,p.Rotation.AsInt).Cells().Select(c=>new IntVec3(c.x,0,c.z)).Where(c=>c.InBounds(p.Map)).ToList(),Color.red);
        }
    }
}
