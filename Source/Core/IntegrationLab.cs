using System;
using System.Collections.Generic;
using System.Linq;
using LudeonTK;
using RimWorld;
using Verse;

namespace MSKF
{
    internal static class IntegrationLab
    {
        [DebugAction("MSKF","Alpha 16: set up encounter (test save only)",actionType=DebugActionType.ToolMap,
            allowedGameStates=AllowedGameStates.PlayingOnMap)]
        private static void Setup()
        {
            var map=Find.CurrentMap;
            if(!Prefs.DevMode||map==null||!map.IsPlayerHome||!ModsConfig.BiotechActive||
                !IndependentPlayerControl.IsReady||!PlayerFootprintOrders.IsReady)return;
            var kind=DefDatabase<PawnKindDef>.GetNamedSilentFail("MSKF_TestGolem");
            var hostile=Find.FactionManager.AllFactionsListForReading.FirstOrDefault(x=>!x.Hidden&&!x.defeated&&
                x.def.humanlikeFaction&&x.def.basicMemberKind?.race?.race?.Humanlike==true&&x.HostileTo(Faction.OfPlayer));
            if(kind==null||hostile==null){Log.Warning("[MSKF] lab requires test creatures and a hostile human faction.");return;}
            var center=UI.MouseCell();
            var state=map.GetComponent<FootprintCollision>();
            var stones=center+new IntVec3(-2,0,0);
            var positions=new[]{center,center+new IntVec3(0,0,5),center+new IntVec3(10,0,0),
                center+new IntVec3(2,0,0),center+new IntVec3(5,0,1),center+new IntVec3(0,0,-3)};
            if(positions.Where((x,i)=>!state.SpaceFree(x,i<3?1:0)||x.Fogged(map)).Any()||
                !state.SpaceFree(stones,0)||map.zoneManager.ZoneAt(stones)!=null||
                stones.GetThingList(map).Any(t=>t.def.category==ThingCategory.Item))
            {Messages.Message("MSKF: clear the test area first.",MessageTypeDefOf.RejectInput,false);return;}
            Find.TickManager.Pause();
            for(int i=0;i<positions.Length;i++)
            {
                var faction=i<2||i==5?Faction.OfPlayer:i==2&&Faction.OfMechanoids!=null?Faction.OfMechanoids:hostile;
                var type=i<3?kind:i==5?PawnKindDefOf.Colonist:hostile.def.basicMemberKind;
                var pawn=PawnGenerator.GeneratePawn(type,faction);
                GenSpawn.Spawn(pawn,positions[i],map);
                if(i<2&&pawn.drafter!=null)pawn.drafter.Drafted=true;
            }
            var zone=new Zone_Stockpile(StorageSettingsPreset.DefaultStockpile,map.zoneManager);
            map.zoneManager.RegisterZone(zone);zone.AddCell(stones);
            var stack=ThingMaker.MakeThing(ThingDef.Named("BlocksGranite"));
            stack.stackCount=Math.Min(60,stack.def.stackLimit);
            GenSpawn.Spawn(stack,stones,map);
            Log.Message("[MSKF] lab center="+center+" hostile="+hostile.def.defName);
            Snapshot();
        }

        [DebugAction("MSKF","Alpha 16: snapshot",allowedGameStates=AllowedGameStates.PlayingOnMap)]
        private static void Snapshot()
        {
            var map=Find.CurrentMap;
            if(!Prefs.DevMode||map==null)return;
            var state=map.GetComponent<FootprintCollision>();
            var list=map.mapPawns.AllPawnsSpawned.OfType<ActivePawn>().ToList();
            var stock=DefDatabase<ThingDef>.GetNamedSilentFail("BlocksGranite");
            int count=stock==null?0:map.listerThings.ThingsOfDef(stock).Sum(x=>x.stackCount);
            Log.Message($"[MSKF] lab tick={ActiveOrders.Now} map={map.uniqueID} pawns={list.Count} grips={state.grips.Count} granite={count}");
            foreach(var p in list)
            {
                var timers=string.Join(",",p.until.Select(e=>e.Key+"="+ActiveMath.Remaining(e.Value,ActiveOrders.Now)));
                string parts="";
                if(PlayerFootprintOrders.TryProfile(p.def,out var profile))
                    foreach(var z in profile.hitZones)
                    {
                        var part=BodyPartMapping.Resolve(p.def,z);
                        if(part!=null)parts+=" "+z.id+"="+(p.health.hediffSet.PartIsMissing(part)?"missing":p.health.hediffSet.GetPartHealth(part).ToString("F1"));
                    }
                Log.Message($"[MSKF] lab #{p.thingIDNumber} at {p.Position} legal={state.CanOccupy(p,p.Position)} draft={p.Drafted} job={p.CurJobDef} auto={p.autoSkills} fortress={p.Anchored} ward={p.ward?.ThingID} aura={PlayerAuraState.ModeFor(p)} cooldowns={timers} hp={parts}");
            }
            Messages.Message($"MSKF: {list.Count} active creatures, {count} granite. See log.",MessageTypeDefOf.NeutralEvent,false);
        }

        [DebugAction("MSKF","Alpha 16: five effect probes on nearest hostile",allowedGameStates=AllowedGameStates.PlayingOnMap)]
        private static void Probes()
        {
            if(!Prefs.DevMode||!(Find.Selector.SingleSelectedThing is ActivePawn p)||!p.Spawned)return;
            var target=p.Map.mapPawns.AllPawnsSpawned.Where(v=>!v.Downed&&!v.Dead&&v.RaceProps.Humanlike&&v.HostileTo(p)&&v.abilities!=null)
                .OrderBy(v=>v.Position.DistanceToSquared(p.Position)).FirstOrDefault();
            if(target==null){Log.Warning("[MSKF] No hostile probe subject.");return;}
            AuraExecutionProbe.RunFor(target);
        }
    }
}
