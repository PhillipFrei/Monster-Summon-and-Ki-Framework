using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace MSKF
{
    public sealed class CreationRecipe : DefModExtension
    {
        public PawnKindDef kind;
        public ThingDef material;
        public int cost=30,delay=600,range=12;
        public string icon;
    }

    // One staged operation per site. The original stack remains in storage until
    // the pawn is live and controllable. Native reservations always win.
    public sealed class CreationSite : Building
    {
        private CreationRecipe Recipe=>def.GetModExtension<CreationRecipe>();
        private Thing source;
        private IntVec3 center;
        private int due;
        private bool Ready=>Spawned&&Map.IsPlayerHome&&Faction==Faction.OfPlayer&&
            IndependentPlayerControl.IsReady&&PlayerFootprintOrders.IsReady&&Recipe?.kind?.race!=null&&
            Recipe.delay>0&&Recipe.range>0&&Recipe.range<=50&&Recipe.cost>0;
        private CreatureProfileDef Profile=>PlayerFootprintOrders.TryProfile(Recipe.kind.race,out var p)?p:null;
        private RumpfRect Envelope(IntVec3 center)=>FootprintCollision.SpawnEnvelope(Profile,center);

        private bool Material(Thing t)=>Ready&&t!=null&&t.Spawned&&t.Map==Map&&t.def==Recipe.material&&
            (t.Faction==null||t.Faction==Faction.OfPlayer)&&ActiveMath.Enough(t.stackCount,Recipe.cost)&&
            t.Position.InHorDistOf(Position,Recipe.range)&&t.GetSlotGroup()?.parent is Zone_Stockpile&&
            t.IsInValidStorage()&&!t.IsForbidden(Faction.OfPlayer)&&!t.IsBurning()&&!Map.reservationManager.IsReserved(t);

        private bool Free(IntVec3 c)=>Ready&&Profile!=null&&c.IsValid&&c.InBounds(Map)&&
            c.InHorDistOf(Position,Recipe.range)&&!c.Fogged(Map)&&
            Map.GetComponent<FootprintCollision>().SpaceFree(Envelope(c));

        public override IEnumerable<Gizmo> GetGizmos()
        {
            foreach(var g in base.GetGizmos())yield return g;
            if(Faction!=Faction.OfPlayer||Find.Selector.NumSelected!=1||Recipe==null)yield break;
            if(due!=0)
            {
                yield return CreatureGizmos.Action("MSKF_CancelCreate".Translate(),
                    "MSKF_Wait".Translate(Math.Max(0,due-Find.TickManager.TicksGame)),Recipe.icon,Cancel);
                yield break;
            }
            yield return CreatureGizmos.Action("MSKF_Create".Translate(),
                "MSKF_CreateDesc".Translate(Recipe.cost,Recipe.range,Recipe.delay),Recipe.icon,()=>{
                    Find.Targeter.BeginTargeting(new TargetingParameters{canTargetLocations=true,canTargetPawns=false,canTargetBuildings=false},
                        x=>Begin(x.Cell),x=>{
                            if(!Ready||Map!=Find.CurrentMap||!x.IsValid)return;
                            GenDraw.DrawRadiusRing(Position,Recipe.range);
                            GenDraw.DrawFieldEdges(Envelope(x.Cell).Cells().Select(c=>new IntVec3(c.x,0,c.z)).Where(c=>c.InBounds(Map)).ToList(),
                                Free(x.Cell)?Color.green:Color.red);
                        },x=>Ready&&Map==Find.CurrentMap&&Free(x.Cell));
                },Ready?null:"MSKF_CreateUnavailable".Translate().ToString());
        }

        private void Begin(IntVec3 cell)
        {
            if(due!=0||!Free(cell))return;
            source=Map.listerThings.ThingsOfDef(Recipe.material).Where(Material)
                .OrderBy(x=>x.Position.DistanceToSquared(Position)).ThenBy(x=>x.thingIDNumber).FirstOrDefault();
            if(source==null){Messages.Message("MSKF_NoStone".Translate(),MessageTypeDefOf.RejectInput,false);return;}
            center=cell;due=Find.TickManager.TicksGame+Recipe.delay;
            Log.Message($"[MSKF] creation pending #{thingIDNumber} at {center} until {due}");
        }

        private void Cancel(){source=null;due=0;}
        public override void DeSpawn(DestroyMode mode=DestroyMode.Vanish){Cancel();base.DeSpawn(mode);}
        // Pending orders are intentionally transient. Loading cancels them with no charge.
        protected override void Tick()
        {
            base.Tick();
            if(due==0||Find.TickManager.TicksGame<due)return;
            var stack=source;Cancel();
            Pawn created=null;
            bool paid=false;
            string reason="material or spawn envelope changed";
            try
            {
                if(!Material(stack)||!Free(center))return;
                created=PawnGenerator.GeneratePawn(Recipe.kind,Faction.OfPlayer);
                CreatureWeaponPolicy.EnsureNewSpawnUnarmed(created,DefDatabase<CreatureProfileDef>.AllDefsListForReading.FirstOrDefault(p=>p.race==created.def));
                if(!Free(center)||!Material(stack))return;
                GenSpawn.Spawn(created,center,Map);
                reason="native spawn, independent control, footprint or material validation failed";
                if(!IndependentPlayerControl.CanIssueOrders(created)||created.drafter==null||!created.IsPlayerControlled||
                    created.Position!=center||!Map.GetComponent<FootprintCollision>().CanOccupy(created,center)||!Material(stack))return;
                var payment=stack.SplitOff(Recipe.cost);
                payment.Destroy(DestroyMode.Vanish);
                paid=true;
                Log.Message($"[MSKF] created #{created.thingIDNumber} at {center} paid {Recipe.cost} {Recipe.material.defName}");
            }
            catch(Exception ex){reason="native creation exception";Log.Error("[MSKF] creation failed: "+ex);}
            finally
            {
                if(!paid)
                {
                    Log.Message("[MSKF] creation cancelled: "+reason+" at "+center);
                    if(created!=null&&!created.Destroyed)created.Destroy(DestroyMode.Vanish);
                    Messages.Message("MSKF_CreateStopped".Translate(),MessageTypeDefOf.RejectInput,false);
                }
            }
        }
    }
}
