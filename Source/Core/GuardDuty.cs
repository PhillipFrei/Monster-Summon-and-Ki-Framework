using System.Collections.Generic;
using System.Linq;
using Verse;
using RimWorld;
using Verse.AI;

namespace MSKF
{
    internal static class GuardDuty
    {
        private static bool Ally(ActivePawn p,Pawn other)=>other!=null&&other!=p&&other.Spawned&&
            !other.Dead&&other.Map==p.Map&&!other.HostileTo(p)&&other.Faction!=null&&
            (other.Faction==Faction.OfPlayer||other.Faction.RelationKindWith(Faction.OfPlayer)==FactionRelationKind.Ally);

        internal static IEnumerable<Gizmo> Commands(ActivePawn p,string icon)
        {
            yield return CreatureGizmos.Action("MSKF_Guard".Translate(),"MSKF_GuardDesc".Translate(),icon,()=>{
                Find.Targeter.BeginTargeting(new TargetingParameters{canTargetPawns=true,canTargetBuildings=false},
                    x=>{if(Ally(p,x.Pawn))
                    {
                        Clear(p);
                        if(p.OwnAutoMelee)p.jobs.EndCurrentJob(JobCondition.InterruptForced);
                        p.autoMeleeJob=-1;p.ward=x.Pawn;p.guardAt=0;
                        Log.Message($"[MSKF] guard assigned #{p.thingIDNumber} -> {p.ward.thingIDNumber}");
                    }},null,
                    x=>p.Spawned&&p.Drafted&&Ally(p,x.Pawn),p);
            },p.Drafted&&!p.Anchored?null:"MSKF_NoControl".Translate().ToString());
            if(p.ward!=null)yield return CreatureGizmos.Action("MSKF_Unguard".Translate(),p.ward.LabelShort,icon,()=>Clear(p));
        }

        private static bool Own(ActivePawn p)=>p.guardJob>=0&&p.CurJob?.loadID==p.guardJob;
        internal static void Clear(ActivePawn p)
        {
            p.ward=null;
            if(Own(p))p.jobs.EndCurrentJob(JobCondition.InterruptForced);
            p.guardJob=-1;
            p.guardMisses=0;
        }

        private static void Start(ActivePawn p,string name,LocalTargetInfo target)
        {
            var j=JobMaker.MakeJob(DefDatabase<JobDef>.GetNamed(name),target);
            j.playerForced=true; // explicit delegated order, not the debug movement branch
            p.guardJob=j.loadID;
            Log.Message($"[MSKF] guard #{p.thingIDNumber} {name} -> {target}");
            p.jobs.StartJob(j,JobCondition.InterruptForced);
            p.guardJob=p.CurJob==j?j.loadID:-1;
        }

        internal static void Think(ActivePawn p)
        {
            var w=p.ward;
            if(!Ally(p,w)||!p.Drafted||p.Anchored||!IndependentPlayerControl.CanIssueOrders(p))
            {Clear(p);return;}
            if(!CreatureGizmos.TryProfile(p,out var profile)||p.jobs.jobQueue.Count!=0||p.stances.FullBodyBusy)return;
            int range=profile.guardRange;
            if(Own(p))
            {
                var target=p.CurJob.targetA;
                if(target.Cell.InHorDistOf(w.Position,range)&&
                    (!target.HasThing||(p.Position.InHorDistOf(w.Position,range)&&target.Pawn!=null&&target.Pawn.Spawned&&!target.Pawn.Dead&&!target.Pawn.Downed&&target.Pawn.HostileTo(p))))return;
                p.jobs.EndCurrentJob(JobCondition.InterruptForced);
            }
            if(p.jobs.curDriver is ActiveJob||p.pather.Moving||
                Find.TickManager.TicksGame<p.guardAt)return;
            if(p.CurJob!=null&&!p.CurJobDef.isIdle&&p.CurJobDef!=JobDefOf.Wait_Combat&&p.CurJobDef!=JobDefOf.Wait)return;
            var threat=p.Map.mapPawns.AllPawnsSpawned.Where(v=>!v.Dead&&!v.Downed&&v.HostileTo(p)&&
                !v.Position.Fogged(p.Map)&&v.Position.InHorDistOf(w.Position,range))
                .OrderByDescending(v=>v.TargetCurrentlyAimingAt.Thing==w||v.CurJob?.targetA.Thing==w)
                .ThenBy(v=>v.Position.DistanceToSquared(w.Position)).FirstOrDefault();
            p.guardAt=Find.TickManager.TicksGame+120;
            if(threat!=null&&p.Position.InHorDistOf(w.Position,range))
            {
                if(p.autoSkills){CreatureTactics.Think(p);if(p.jobs.curDriver is ActiveJob)return;}
                Start(p,"MSKF_FootprintMelee",threat);return;
            }
            var state=p.Map.GetComponent<FootprintCollision>();
            int spacing=state.RadiusFor(p)+state.RadiusFor(w)+2;
            if(p.Position.InHorDistOf(w.Position,spacing+1)){p.guardMisses=0;return;}
            if(++p.guardMisses>5)
            {
                Messages.Message("MSKF_Lost".Translate(),MessageTypeDefOf.RejectInput,false);
                Clear(p);return;
            }
            var cells=CellRect.CenteredOn(w.Position,spacing).Cells.Where(x=>x.InBounds(p.Map)&&x.InHorDistOf(w.Position,spacing+1)&&
                state.CanOccupyAny(p,x)&&x.Standable(p.Map)).OrderBy(x=>x.DistanceToSquared(p.Position)).ToList();
            if(cells.Count>0)Start(p,"MSKF_FootprintMove",cells[(p.guardMisses-1)%cells.Count]);
        }
    }
}
