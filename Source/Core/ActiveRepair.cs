using System.Linq;
using System;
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

        internal static Hediff_Injury Wound(Pawn p,ActiveDef d)=>p.health.hediffSet.hediffs
            .OfType<Hediff_Injury>().Where(h=>Amount(p,h,d)>0).OrderByDescending(h=>Amount(p,h,d)).FirstOrDefault();

        internal static bool Valid(Pawn p,Thing t,ActiveDef d)
        {
            return t!=null&&t.Spawned&&t.Map==p.Map&&t.def==d.material&&ActiveMath.Enough(t.stackCount,d.cost)&&
                p.Map.IsPlayerHome&&t.GetSlotGroup()?.parent is Zone_Stockpile&&
                (t.Faction==null||t.Faction==Faction.OfPlayer)&&!t.IsForbidden(Faction.OfPlayer)&&!t.IsBurning()&&
                GenSight.LineOfSight(p.Position,t.Position,p.Map,true)&&
                (p.CanReserve(t)||(p.CurJob?.def==d.job&&p.Map.reservationManager.ReservedBy(t,p,p.CurJob)))&&Wound(p,d)!=null;
        }

        // Remote repair consumes nearby stored stone, not a walk-to-item job.
        // Native path checks for a one-cell pawn must not reject a legal large-creature repair.
        internal static Thing FindMaterial(Pawn p,ActiveDef d)=>
            CellRect.CenteredOn(p.Position,d.range).Cells.Where(c=>c.InBounds(p.Map)&&
                ActiveMath.Within(c.x-p.Position.x,c.z-p.Position.z,d.range))
            .SelectMany(c=>c.GetThingList(p.Map)).Where(t=>Valid(p,t,d))
            .Distinct().OrderBy(t=>t.Position.DistanceToSquared(p.Position)).ThenBy(t=>t.thingIDNumber).FirstOrDefault();

        // No yield between split and settlement. Pay only for an observable native severity decrease.
        internal static bool Commit(Pawn p,Job job,ActiveDef d,Func<bool> live)
        {
            var t=job.targetA.Thing;
            if(!live()||!ActiveOrders.Valid(p,d,job.targetA)||!p.Map.reservationManager.ReservedBy(t,p,job))return false;
            var wound=Wound(p,d);
            if(wound==null)return false;
            var map=p.Map;var pos=t.Position;
            float amount=Amount(p,wound,d),before=wound.Severity;
            if(amount<=0)return false;
            var held=t.SplitOff(d.cost);
            try
            {
                if(live()&&p.health.hediffSet.hediffs.Contains(wound)&&Amount(p,wound,d)>=amount)
                    wound.Heal(amount);
            }
            finally
            {
                if(wound.Severity<before)
                {
                    held.Destroy(DestroyMode.Vanish);
                    Log.Message($"[MSKF] repair #{p.thingIDNumber} {wound.Part.def.defName} healed={before-wound.Severity} cost={d.cost} {d.material.defName}");
                }
                else if(!held.Destroyed&&!held.Spawned&&(t==held||!t.Spawned||!t.TryAbsorbStack(held,true)))
                {
                    if(!held.Destroyed&&!held.Spawned)GenSpawn.Spawn(held,pos,map);
                }
            }
            return wound.Severity<before;
        }
    }
}
