using System;
using System.Linq;
using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace MSKF
{
    public sealed class ActiveJob : JobDriver
    {
        private Grip grip;
        private ActiveDef skill;
        private Map map;
        private IntVec3 expected;
        private readonly HashSet<int> hits=new HashSet<int>();
        private readonly HashSet<int> pawnContacts=new HashSet<int>();
        private Queue<IntVec3> route;
        private long ready;
        private bool loaded,started,finished,claimed;
        internal bool rolling;
        internal bool LocksRollFacing=>rolling;
        internal float angle;
        private string reason="interrupted";

        public override void ExposeData()
        {
            base.ExposeData();
            if(Scribe.mode==LoadSaveMode.LoadingVars)loaded=true;
        }
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            if(!CreatureGizmos.TryProfile(pawn,out var profile))return false;
            var d=profile.activeSkills.FirstOrDefault(x=>x?.job==job.def);
            if(d==null)return false;
            if(d.effect!=ActiveEffect.Repair)return true;
            bool ok=ActiveOrders.Valid(pawn,d,job.targetA)&&pawn.Reserve(job.targetA,job,1,-1,null,false);
            if(!ok)Log.Message("[MSKF] repair reservation rejected: "+ActiveRepair.Diagnose(pawn,d));
            return ok;
        }
        protected override IEnumerable<Toil> MakeNewToils()
        {
            var toil=ToilMaker.MakeToil("MSKF active skill");
            toil.defaultCompleteMode=ToilCompleteMode.Never;
            toil.tickIntervalAction=delta=>
            {
                try{Advance();}
                catch(Exception ex)
                {
                    Log.Error("[MSKF] active execution aborted; no automatic replay: "+ex);
                    Stop("execution exception");
                }
            };
            AddFinishAction(condition=>{
                grip?.Release();
                rolling=false;
                if(pawn is ActivePawn active)
                    active.abilityLifecycle.Advance(job.loadID,condition==JobCondition.Succeeded?AbilityStage.Succeeded:
                        condition==JobCondition.Incompletable||condition==JobCondition.Errored?AbilityStage.Failed:AbilityStage.Cancelled,reason);
                Log.Message($"[MSKF] active {job.def.defName} #{pawn.thingIDNumber} {condition} {reason}, hits={hits.Count}, rollPawnContacts={pawnContacts.Count}");
            });
            yield return toil;
        }

        private void Stop(string why,bool success=false)
        {
            if(finished||pawn.jobs.curDriver!=this)return;
            if(rolling&&pawn.Spawned&&pawn.Map==map)
            {
                var state=map.GetComponent<FootprintCollision>();
                var resting=state.Cells(pawn);
                int overlaps=Contacts(map,resting,pawn).OfType<Pawn>().Count(v=>v.Spawned&&!v.Dead&&!v.Downed);
                if(overlaps>0)Log.Message($"[MSKF] roll ended with {overlaps} pawn contact(s); normal movement may separate existing overlap");
            }
            finished=true;reason=why;rolling=false;
            EndJobWith(success?JobCondition.Succeeded:JobCondition.Incompletable);
        }
        private string LiveReason()
        {
            if(finished)return "finished";
            if(pawn.Map!=map)return "map changed";
            if(pawn.Position!=expected)return "position changed";
            return ActiveOrders.Gate(pawn,skill,this);
        }
        private bool Live()=>LiveReason()==null;
        private void Advance()
        {
            if(loaded)
            {
                if(pawn is ActivePawn saved)saved.abilityLifecycle.CancelLoaded(job.loadID,job.def.defName);
                pawn.pather.StopDead();
                finished=true;reason="load: no replay";
                EndJobWith(JobCondition.InterruptForced);
                return;
            }
            if(!started)
            {
                if(!job.playerForced&&(!(pawn is ActivePawn auto)||!auto.autoSkills||!auto.AutomationReady))
                {Stop("AI disabled or load settling");return;}
                if(!CreatureGizmos.TryProfile(pawn,out var profile)){Stop("profile");return;}
                skill=profile.activeSkills.FirstOrDefault(d=>d?.job==job.def);
                map=pawn.Map;expected=pawn.Position;
                if(pawn is ActivePawn actor&&actor.abilityLifecycle.JobId!=job.loadID)
                    actor.abilityLifecycle.Accept(job.loadID,skill?.defName??job.def.defName);
                if(skill==null||skill.ConfigErrors().Any()||!Live()||!ActiveOrders.Valid(pawn,skill,job.targetA,job.playerForced)||
                    (((ActivePawn)pawn).until.TryGetValue(skill.defName,out long until)&&until>ActiveOrders.Now))
                {
                    if(skill?.effect==ActiveEffect.Repair)Log.Message("[MSKF] repair invalid start: "+ActiveRepair.Diagnose(pawn,skill));
                    Stop("invalid start");return;
                }
                if(skill.effect==ActiveEffect.Hurl)
                {
                    grip=Grip.Begin(this,pawn,skill,job);
                    if(grip==null){Stop("grip invalid");return;}
                }
                pawn.pather.StopDead();
                started=true;ready=ActiveOrders.Now+skill.warmup;
                ((ActivePawn)pawn).abilityLifecycle.Advance(job.loadID,AbilityStage.WarmingUp);
                ((ActivePawn)pawn).until[skill.defName]=ActiveOrders.Now+skill.cooldown;
                Log.Message($"[MSKF] start {skill.defName} #{pawn.thingIDNumber} {expected} -> {job.targetA}");
            }
            if(!job.playerForced&&!((ActivePawn)pawn).autoSkills){Stop("AI disabled");return;}
            var liveReason=LiveReason();
            if(liveReason!=null){Stop(liveReason);return;}
            if(grip!=null&&!grip.Attached){Stop("grip lost");return;}
            if(ActiveOrders.Now<ready)return;
            if(route==null)
            {
                if(!ActiveOrders.Valid(pawn,skill,job.targetA,job.playerForced))
                {
                    if(skill.effect==ActiveEffect.Repair)Log.Message("[MSKF] repair target lost: "+ActiveRepair.Diagnose(pawn,skill));
                    Stop("target");return;
                }
                if(!ActiveMath.Claim(ref claimed)){Stop("duplicate");return;}
                ((ActivePawn)pawn).abilityLifecycle.Advance(job.loadID,AbilityStage.Executing);
                if(grip!=null)
                {
                    bool ok=grip.Throw(job.targetB.Cell);
                    Stop(ok?"hurled":"resisted or blocked",ok);return;
                }
                if(skill.effect==ActiveEffect.Repair)
                {
                    bool paid=ActiveRepair.Commit(pawn,job,skill,Live);
                    Stop(paid?"repaired":"no payment",paid);return;
                }
                if(skill.effect==ActiveEffect.Quake)
                {
                    ActiveImpact.Apply(pawn,skill,map,expected,Live,job.playerForced,hits);
                    Stop("quake",true);return;
                }
                if(skill.effect==ActiveEffect.Throw)
                {
                    var rock=(ActiveRock)GenSpawn.Spawn(skill.projectile,expected,map);
                    rock.skill=skill;
                    rock.manual=job.playerForced;
                    rock.Launch(pawn,job.targetA,job.targetA,ProjectileHitFlags.All,!skill.friendlyFire);
                    Stop("released",true);return;
                }
                rollFacing=pawn.Rotation.AsInt;
                var delta=job.targetA.Cell-expected;
                route=new Queue<IntVec3>(ActiveMath.Line(delta.x,delta.z).Select(s=>expected+new IntVec3(s.x,0,s.z)));
                rollSign=delta.x<0||(delta.x==0&&delta.z<0)?-1:1;
                rolling=true;
            }
            float budget=(ActiveOrders.Now-ready)*skill.speed/60f;
            while(route.Count>0)
            {
                var next=route.Peek();
                float dist=next.DistanceTo(expected);
                angle=Math.Min(budget,travelled+dist)*40*rollSign;
                if(budget<travelled+dist)return;
                if(!Step(next)){Stop(LiveReason()??"blocked");return;}
                travelled+=dist;route.Dequeue();
            }
            Stop("destination",true);
        }
        private int rollSign, rollFacing;
        private float travelled;
        internal static IEnumerable<IntVec3> Sweep(Pawn p,IntVec3 a,IntVec3 b,int? facing=null)
        {
            var state=p.Map.GetComponent<FootprintCollision>();
            int face=facing??p.Rotation.AsInt;
            // The swept rectangle is the union bounding box of adjacent placements;
            // diagonal sweep includes both intermediate cardinal placements.
            var rect=state.Shape(p,a,face).Union(state.Shape(p,b,face));
            foreach(var c in rect.Cells())yield return new IntVec3(c.x,0,c.z);
        }

        // Roll-specific sweep: ordinary pawns are contacts, not solid obstacles.
        // Never relax the shared footprint collision gate for ordinary movement.
        internal static bool Solid(Thing t)
        {
            return ActiveMath.RollSolid(t is Pawn,t is Building_Door,t is Building_Door door&&door.Open,
                t.def.passability==Traversability.Impassable,
                t is Building&&t.def.size.x*t.def.size.z>1&&t.def.passability!=Traversability.Standable);
        }

        internal static bool TerrainBlocked(Map m,IntVec3 c)=>
            !c.InBounds(m)||c.GetTerrain(m).passability==Traversability.Impassable;

        internal static bool RollBlocked(Pawn p,IntVec3 from,IntVec3 to,int? facing=null)
        {
            var m=p.Map;
            var cells=Sweep(p,from,to,facing).ToArray();
            return cells.Any(c=>TerrainBlocked(m,c))||
                cells.Any(c=>c.GetThingList(m).Any(t=>t!=p&&Solid(t)));
        }

        private bool Step(IntVec3 next)
        {
            var state=map.GetComponent<FootprintCollision>();
            if(!Live()||!state.Active||state.RadiusFor(pawn)==0||pawn.Rotation.AsInt!=rollFacing)return false;
            var cells=Sweep(pawn,expected,next,rollFacing).ToArray();
            if(cells.Any(c=>!c.InBounds(map)))return false;
            var contacts=Contacts(map,cells,pawn).OrderBy(t=>t.thingIDNumber).ToArray();
            // Always stop at a solid structure, even when the impact destroys it.
            var walls=cells.SelectMany(c=>c.GetThingList(map)).Where(t=>t!=pawn&&Solid(t))
                .Distinct().OrderBy(t=>t.thingIDNumber).ToArray();
            if(walls.Length>0)
            {
                foreach(var t in walls)
                {
                    if(!Live())break;
                    if(t.Spawned&&t.Map==map&&t is Building&&t.def.destroyable&&t.def.useHitPoints&&
                        skill.buildingDamage>0&&ActiveMath.First(hits,t.thingIDNumber))
                    {
                        var result=t.TakeDamage(new DamageInfo(DamageDefOf.Blunt,skill.buildingDamage,skill.penetration,-1,pawn));
                        Log.Message($"[MSKF] roll wall #{t.thingIDNumber} dealt={result.totalDamageDealt}");
                    }
                }
                return false;
            }
            if(cells.Any(c=>TerrainBlocked(map,c)))return false;
            // No pawn, including a multi-cell creature, is a structural stop.
            // Only ordinary pawns are optionally displaced; never teleport a large creature.
            foreach(var v in contacts.OfType<Pawn>())
            {
                if(!Live())return false;
                if(!v.Spawned||v.Map!=map||v.Dead)continue;
                bool eligible=CombatTargets.Damageable(pawn,v,job.playerForced,skill.friendlyFire,true);
                if(pawnContacts.Add(v.thingIDNumber))
                    Log.Message($"[MSKF] roll contact #{v.thingIDNumber} eligible={eligible} manual={job.playerForced}");
                if(eligible&&skill.damage>0&&ActiveMath.First(hits,v.thingIDNumber))
                {
                    var result=v.TakeDamage(new DamageInfo(DamageDefOf.Blunt,skill.damage,skill.penetration,-1,pawn));
                    Log.Message($"[MSKF] roll pawn #{v.thingIDNumber} dealt={result.totalDamageDealt}");
                }
                if(!Live())return false;
                // Displacement is best effort. If no legal side cell exists, roll over
                // the pawn without forcing it into a wall or stopping the roller.
                if(v.Spawned&&v.Map==map&&!v.Dead&&!v.Downed)Push(v,next,state);
            }
            if(!Live()||RollBlocked(pawn,expected,next,rollFacing))return false;
            pawn.Position=expected=next;
            pawn.Notify_Teleported(false,true);
            return true;
        }

        private bool Push(Pawn v,IntVec3 next,FootprintCollision state)
        {
            if(state.RadiusFor(v)!=0||v.Dead||v.InBed()||v.CurJob?.def==JobDefOf.LayDown)return false;
            var delta=next-expected;
            var side=new IntVec3(-delta.z,0,delta.x);
            var dirs=delta.x!=0&&delta.z!=0
                ?new[]{new IntVec3(-delta.x,0,0),new IntVec3(0,0,-delta.z),new IntVec3(delta.x,0,0),new IntVec3(0,0,delta.z)}
                :new[]{side,side * -1};
            foreach(var dir in dirs)
            {
                if(dir==IntVec3.Zero)continue;
                var at=v.Position;
                for(int i=1;i<=skill.push;i++)
                {
                    at+=dir;
                    if(!at.InBounds(map)||!at.Standable(map)||at.GetFirstPawn(map)!=null||
                        at.GetEdifice(map)!=null||at.GetDangerFor(v,map)!=Danger.None||state.Registered().Any(other=>other!=pawn&&state.RadiusFor(other)>0&&state.Shape(other).Contains(at.x,at.z)))break;
                    if(Sweep(pawn,expected,next,rollFacing).Contains(at))continue;
                    v.pather.StopDead();v.Position=at;v.Notify_Teleported();return true;
                }
            }
            return false;
        }

        internal static bool Allowed(Pawn caster,Thing t,ActiveDef d,bool manual=false)=>
            t is Pawn p?!p.Downed&&CombatTargets.Damageable(caster,p,manual,d.friendlyFire):
            (t.HostileTo(caster)||(t.Faction==null&&t.def.building?.isNaturalRock==true))&&
            t is Building&&t.def.destroyable&&t.def.useHitPoints;
        internal static IEnumerable<Thing> Contacts(Map map,IEnumerable<IntVec3> area,Pawn caster)
        {
            var cells=new HashSet<IntVec3>(area);
            var results=new HashSet<Thing>();
            foreach(var c in cells)
                foreach(var t in c.GetThingList(map))
                    if(t!=caster&&(t is Building||t is Pawn))results.Add(t);
            foreach(var p in map.GetComponent<FootprintCollision>().Registered())
            {
                if(p==caster)continue;
                int r=map.GetComponent<FootprintCollision>().RadiusFor(p);
                if(r>0&&map.GetComponent<FootprintCollision>().Cells(p).Any(cells.Contains))results.Add(p);
            }
            return results;
        }
    }
}
