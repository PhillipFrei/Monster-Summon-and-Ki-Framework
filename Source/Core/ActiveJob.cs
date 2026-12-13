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
        private Queue<IntVec3> route;
        private long ready;
        private bool loaded,started,finished,claimed;
        internal bool rolling;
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
            return d!=null&&(d.effect!=ActiveEffect.Repair||
                (ActiveOrders.Valid(pawn,d,job.targetA)&&pawn.Reserve(job.targetA,job,1,-1,null,false)));
        }
        protected override IEnumerable<Toil> MakeNewToils()
        {
            var toil=ToilMaker.MakeToil("MSKF active skill");
            toil.defaultCompleteMode=ToilCompleteMode.Never;
            toil.tickIntervalAction=delta=>Advance();
            AddFinishAction(condition=>{
                grip?.Release();
                rolling=false;
                Log.Message($"[MSKF] active {job.def.defName} #{pawn.thingIDNumber} {condition} {reason}, hits={hits.Count}");
            });
            yield return toil;
        }

        private void Stop(string why,bool success=false)
        {
            if(finished||pawn.jobs.curDriver!=this)return;
            finished=true;reason=why;rolling=false;
            EndJobWith(success?JobCondition.Succeeded:JobCondition.Incompletable);
        }
        private bool Live()=>!finished&&pawn.Map==map&&pawn.Position==expected&&ActiveOrders.Gate(pawn,skill,this)==null;
        private void Advance()
        {
            if(loaded){Stop("load");return;}
            if(!started)
            {
                if(!CreatureGizmos.TryProfile(pawn,out var profile)){Stop("profile");return;}
                skill=profile.activeSkills.FirstOrDefault(d=>d?.job==job.def);
                map=pawn.Map;expected=pawn.Position;
                if(skill==null||skill.ConfigErrors().Any()||!Live()||!ActiveOrders.Valid(pawn,skill,job.targetA)||
                    (((ActivePawn)pawn).until.TryGetValue(skill.defName,out long until)&&until>ActiveOrders.Now))
                {Stop("invalid start");return;}
                if(skill.effect==ActiveEffect.Hurl)
                {
                    grip=Grip.Begin(this,pawn,skill,job);
                    if(grip==null){Stop("grip invalid");return;}
                }
                pawn.pather.StopDead();
                started=true;ready=ActiveOrders.Now+skill.warmup;
                ((ActivePawn)pawn).until[skill.defName]=ActiveOrders.Now+skill.cooldown;
                Log.Message($"[MSKF] start {skill.defName} #{pawn.thingIDNumber} {expected} -> {job.targetA}");
            }
            if(!job.playerForced&&!((ActivePawn)pawn).autoSkills){Stop("AI disabled");return;}
            if(!Live()){Stop("control, position, parts or suppression");return;}
            if(grip!=null&&!grip.Attached){Stop("grip lost");return;}
            if(ActiveOrders.Now<ready)return;
            if(route==null)
            {
                if(!ActiveOrders.Valid(pawn,skill,job.targetA)){Stop("target");return;}
                if(!ActiveMath.Claim(ref claimed)){Stop("duplicate");return;}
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
                    ActiveImpact.Apply(pawn,skill,map,expected,Live);
                    Stop("quake",true);return;
                }
                if(skill.effect==ActiveEffect.Throw)
                {
                    var rock=(ActiveRock)GenSpawn.Spawn(skill.projectile,expected,map);
                    rock.skill=skill;
                    rock.Launch(pawn,job.targetA,job.targetA,ProjectileHitFlags.All,!skill.friendlyFire);
                    Stop("released",true);return;
                }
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
                if(!Step(next)){Stop("blocked");return;}
                travelled+=dist;route.Dequeue();
            }
            Stop("destination",true);
        }
        private int rollSign;
        private float travelled;
        internal static IEnumerable<IntVec3> Sweep(IntVec3 a,IntVec3 b)
        {
            foreach(var s in ActiveMath.Sweep(a.x,a.z,b.x-a.x,b.z-a.z,1))yield return new IntVec3(s.x,0,s.z);
        }

        private bool Step(IntVec3 next)
        {
            var state=map.GetComponent<FootprintCollision>();
            if(!Live()||!state.CanOccupy(pawn,expected))return false;
            var cells=Sweep(expected,next).ToArray();
            if(cells.Any(c=>!c.InBounds(map)||c.GetTerrain(map).passability==Traversability.Impassable))return false;
            var contacts=Contacts(map,cells,pawn).OrderBy(t=>t is Pawn).ThenBy(t=>t.thingIDNumber).ToArray();
            foreach(var t in contacts)
            {
                if(!Live())return false;
                if(!t.Spawned||t.Map!=map)continue;
                var victim=t as Pawn;
                if(victim!=null&&victim.Downed)continue;
                if(victim==null&&(t is Building_Door door?door.Open:t.def.passability!=Traversability.Impassable))continue;
                if(!Allowed(pawn,t,skill))return false;
                int damage=victim==null?skill.buildingDamage:skill.damage;
                if(damage<=0||!ActiveMath.First(hits,t.thingIDNumber))return false;
                var result=t.TakeDamage(new DamageInfo(DamageDefOf.Blunt,damage,skill.penetration,-1,pawn));
                Log.Message($"[MSKF] roll #{t.thingIDNumber} dealt={result.totalDamageDealt}");
                if(!Live())return false;
                if(t.Spawned&&t.Map==map)
                {
                    if(victim==null)return false;
                    if(!victim.Downed&&!Push(victim,next,state))return false;
                }
            }
            if(!Live()||!state.CanStep(pawn,expected,next)||!state.CanOccupy(pawn,next))return false;
            // 1.7 Position re-registers the region, cover and thing grids. Reset the path
            // and drawer without interrupting this job, only after both sweep checks.
            pawn.Position=expected=next;
            pawn.Notify_Teleported(false,true);
            return true;
        }

        private bool Push(Pawn v,IntVec3 next,FootprintCollision state)
        {
            if(state.RadiusFor(v)!=0||!v.HostileTo(pawn)||v.Dead||v.InBed()||v.CurJob?.def==JobDefOf.LayDown)return false;
            var delta=next-expected;
            var side=new IntVec3(-delta.z,0,delta.x);
            var dirs=delta.x!=0&&delta.z!=0
                ?new[]{new IntVec3(delta.x,0,0),new IntVec3(0,0,delta.z)}
                :new[]{side,side * -1,delta};
            foreach(var dir in dirs)
            {
                if(dir==IntVec3.Zero)continue;
                var at=v.Position;
                for(int i=1;i<=skill.push;i++)
                {
                    at+=dir;
                    if(!at.InBounds(map)||!at.Standable(map)||at.GetFirstPawn(map)!=null||
                        at.GetEdifice(map)!=null||at.GetDangerFor(v,map)!=Danger.None||state.Registered().Any(other=>other!=pawn&&state.RadiusFor(other)>0&&CellRect.CenteredOn(other.Position,state.RadiusFor(other)).Contains(at)))break;
                    if(Sweep(expected,next).Contains(at))continue;
                    v.Position=at;v.Notify_Teleported();return true;
                }
            }
            return false;
        }

        internal static bool Allowed(Pawn caster,Thing t,ActiveDef d)=>
            t!=caster&&(t.HostileTo(caster)||(d.friendlyFire&&t is Pawn)||
              (t.Faction==null&&t.def.building?.isNaturalRock==true))&&
            (t is Pawn p?!p.Dead&&!p.Downed:t is Building&&t.def.destroyable&&t.def.useHitPoints);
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
                if(r>0&&CellRect.CenteredOn(p.Position,r).Cells.Any(cells.Contains))results.Add(p);
            }
            return results;
        }
    }
}
