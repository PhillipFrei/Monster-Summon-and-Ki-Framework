using System.Linq;
using System;
using System.Collections.Generic;
using Verse;
using Verse.AI;
using RimWorld;

namespace MSKF
{
    internal static class ActiveRepair
    {
        private static float Amount(Pawn p,Hediff_Injury wound,ActiveDef d)
        {
            var set=p.health.hediffSet;
            if(wound.Part==null||wound.IsPermanent()||set.PartIsMissing(wound.Part))return 0;
            return ActiveMath.Repair(wound.Severity,wound.Part.def.GetMaxHealth(p)-set.GetPartHealth(wound.Part),d.heal);
        }

        internal static Hediff_Injury Wound(Pawn p,ActiveDef d)=>p?.health?.hediffSet?.hediffs
            .OfType<Hediff_Injury>().Where(h=>Amount(p,h,d)>0).OrderByDescending(h=>Amount(p,h,d)).FirstOrDefault();

        // Shared with the availability query, reservation, commit and diagnostics.
        // Return stable non-localized reason IDs for logs, not assumptions about a failed old test.
        internal static string Rejection(Pawn p,Thing t,ActiveDef d)
        {
            if(p==null||!p.Spawned||p.Map==null||d==null)return "actor unavailable";
            if(t==null)return "no stack";
            if(!t.Spawned||t.Map!=p.Map)return "stack unavailable";
            if(t.def!=d.material)return "wrong material";
            if(!ActiveMath.Enough(t.stackCount,d.cost))return "insufficient stack";
            var diff=t.Position-p.Position;
            if(!ActiveMath.Within(diff.x,diff.z,d.range))return "outside range";
            if(!p.Map.IsPlayerHome)return "not player home";
            if(!(t.GetSlotGroup()?.parent is Zone_Stockpile))return "not in stockpile";
            if(t.Faction!=null&&t.Faction!=Faction.OfPlayer)return "foreign material";
            if(t.IsForbidden(Faction.OfPlayer))return "forbidden";
            if(t.IsBurning())return "burning";
            if(!GenSight.LineOfSight(p.Position,t.Position,p.Map,true))return "no line of sight";
            if(!p.CanReserve(t)&&!(p.CurJob?.def==d.job&&p.Map.reservationManager.ReservedBy(t,p,p.CurJob)))
                return "reserved or unavailable";
            if(Wound(p,d)==null)return "no reparable injury";
            return null;
        }
        internal static bool Valid(Pawn p,Thing t,ActiveDef d)=>Rejection(p,t,d)==null;

        internal static Thing FindMaterial(Pawn p,ActiveDef d)
        {
            if(p==null||!p.Spawned||p.Map==null||d?.material==null)return null;
            // Availability may be queried every GUI frame. Bound the scan by
            // ability range instead of walking every stockpile on the map.
            var map=p.Map;var center=p.Position;
            return CellRect.CenteredOn(center,d.range).Cells.Where(c=>c.InBounds(map)&&
                ActiveMath.Within(c.x-center.x,c.z-center.z,d.range))
                .SelectMany(c=>c.GetThingList(map)).Where(t=>t.def==d.material).Distinct()
                .Where(t=>Valid(p,t,d)).OrderBy(t=>t.Position.DistanceToSquared(center))
                .ThenBy(t=>t.thingIDNumber).FirstOrDefault();
        }

        internal static string Diagnose(Pawn p,ActiveDef d)
        {
            if(p==null||!p.Spawned||d?.material==null)return "actor or material definition unavailable";
            var wound=Wound(p,d);
            var stacks=p.Map.listerThings.ThingsOfDef(d.material).OrderBy(t=>t.Position.DistanceToSquared(p.Position))
                .ThenBy(t=>t.thingIDNumber).Take(12).ToArray();
            return "wound="+(wound?.Label??"none")+" (permanent and missing parts excluded), required="+d.cost+
                " range="+d.range+"; nearest stacks: "+(stacks.Length==0?"none":string.Join("; ",stacks.Select(t=>
                    t.ThingID+" count="+t.stackCount+" at "+t.Position+" "+(Rejection(p,t,d)??"eligible"))));
        }

        // All material and wound conditions checked before splitting. Native healing
        // may remove the injury; settle using observed result, not a second ability gate.
        internal static bool Commit(Pawn p,Job job,ActiveDef d,Func<bool> live)
        {
            var t=job.targetA.Thing;
            string rejection=Rejection(p,t,d);
            if(!live()||rejection!=null||!p.Map.reservationManager.ReservedBy(t,p,job))
            {
                Log.Message("[MSKF] repair refused: "+(rejection??"control or reservation lost")+"; "+Diagnose(p,d));
                return false;
            }
            var wound=Wound(p,d);
            if(wound==null)return false;
            var map=p.Map;var pos=t.Position;
            float amount=Amount(p,wound,d),before=wound.Severity;
            if(amount<=0)return false;
            Thing held=null;
            bool paid=false;
            try
            {
                held=t.SplitOff(d.cost);
                if(held==null||held.Destroyed||held.stackCount!=d.cost)
                    throw new InvalidOperationException("native split did not return exact material count");
                // SplitOff can return the whole original stack. Isolate it if still spawned.
                if(held.Spawned)held.DeSpawn();
                if(live()&&p.health.hediffSet.hediffs.Contains(wound)&&Amount(p,wound,d)>=amount)
                    wound.Heal(amount);
            }
            finally
            {
                bool removed=!p.health.hediffSet.hediffs.Contains(wound);
                paid=ActiveMath.RepairSucceeded(before,wound.Severity,removed)&&held!=null&&!held.Destroyed;
                if(paid)
                {
                    held.Destroy(DestroyMode.Vanish);
                    Log.Message("[MSKF] repair #"+p.thingIDNumber+" "+wound.Part?.def.defName+
                        " healed="+(removed?before:before-wound.Severity)+" cost="+d.cost+" "+d.material.defName);
                }
                else if(held!=null&&!held.Destroyed&&!held.Spawned)
                {
                    // Native absorption may be partial; never lose the remainder.
                    if(t!=held&&t.Spawned&&t.Map==map)t.TryAbsorbStack(held,true);
                    if(!held.Destroyed&&!held.Spawned)GenSpawn.Spawn(held,pos,map);
                    Log.Message("[MSKF] repair not paid; material restored; "+Diagnose(p,d));
                }
            }
            return paid;
        }
    }
}
