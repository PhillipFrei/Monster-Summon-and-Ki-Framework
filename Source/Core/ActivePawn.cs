using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace MSKF
{
    // Only races explicitly opting into this pawn class replace their own draw phases.
    public class ActivePawn : Pawn
    {
        internal Pawn ward;
        internal int guardAt,guardMisses,guardJob=-1;
        internal bool autoSkills,anchored;
        internal int autoMeleeJob=-1,autoRetryAt;
        internal bool OwnAutoMelee=>autoMeleeJob>=0&&CurJob?.loadID==autoMeleeJob;
        internal void ToggleAuto()
        {
            autoSkills=!autoSkills;
            if(!autoSkills&&OwnAutoMelee)jobs.EndCurrentJob(Verse.AI.JobCondition.InterruptForced);
            if(!autoSkills)autoMeleeJob=-1;
        }
        internal bool Anchored=>anchored&&Spawned&&!Dead&&!Downed&&Drafted&&Faction==RimWorld.Faction.OfPlayer;
        public override void PreApplyDamage(ref DamageInfo dinfo,out bool absorbed)
        {
            if(Anchored&&dinfo.Def.ExternalViolenceFor(this)&&CreatureGizmos.TryProfile(this,out var profile))
            {
                float before=dinfo.Amount;
                dinfo.SetAmount(before*profile.fortressFactor);
                Log.Message($"[MSKF] fortress #{thingIDNumber} {dinfo.Def.defName} input={before:F2} reduced={dinfo.Amount:F2} before native armor");
            }
            base.PreApplyDamage(ref dinfo,out absorbed);
        }

        internal void ToggleFortress()
        {
            if(anchored){anchored=false;return;}
            if(!Drafted||!IndependentPlayerControl.CanIssueOrders(this)||jobs.curDriver is ActiveJob)return;
            if(jobs.jobQueue.Count!=0)return;
            if(CurJob!=null&&pather.Moving)jobs.EndCurrentJob(Verse.AI.JobCondition.InterruptForced);
            pather.StopDead();
            GuardDuty.Clear(this);
            anchored=true;
        }
        protected override void Tick()
        {
            if(anchored&&!Anchored)anchored=false;
            if(Anchored&&pather.Moving)pather.StopDead();
            base.Tick();
            if(Spawned&&reconcileLoaded)
            {
                reconcileLoaded=false;
                // The native job driver cancels loaded custom orders itself.
                // A stale ledger must not imply that a non-current job succeeded.
                if(!(jobs?.curDriver is ActiveJob))abilityLifecycle.CloseOutstanding("load: no tracked active job");
                if(!(jobs?.curDriver is FootprintPathJob)&&!(jobs?.curDriver is FootprintMeleeJob))
                    motionLifecycle.CloseOutstanding("load: native or no tracked motion");
                if(ward!=null&&(!ward.Spawned||ward.Map!=Map||ward.Dead))GuardDuty.Clear(this);
            }
            if(Spawned&&guardJob>=0&&ward==null)GuardDuty.Clear(this);
            if(Spawned&&autoMeleeJob>=0&&!OwnAutoMelee)autoMeleeJob=-1;
            if(OwnAutoMelee&&(!autoSkills||!IndependentPlayerControl.CanIssueOrders(this)||!Drafted||Anchored))
            {jobs.EndCurrentJob(Verse.AI.JobCondition.InterruptForced);autoMeleeJob=-1;}
            if(Spawned&&AutomationReady&&ward!=null&&this.IsHashIntervalTick(45))GuardDuty.Think(this);
            if(Spawned&&AutomationReady&&autoSkills&&ward==null&&this.IsHashIntervalTick(90))CreatureTactics.Think(this);
        }

        internal readonly AbilityLifecycle abilityLifecycle=new AbilityLifecycle();
        internal readonly AbilityLifecycle motionLifecycle=new AbilityLifecycle();
        internal int resumeAutomationAt;
        private bool reconcileLoaded;
        internal bool AutomationReady=>Find.TickManager.TicksGame>=resumeAutomationAt;
        internal Dictionary<string,long> until=new Dictionary<string,long>();
        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_References.Look(ref ward,"mskfWard");
            Scribe_Values.Look(ref guardJob,"mskfGuardJob",-1);
            Scribe_Values.Look(ref anchored,"mskfFortress");
            Scribe_Values.Look(ref autoSkills,"mskfAuto");
            Scribe_Values.Look(ref autoMeleeJob,"mskfAutoMeleeJob",-1);
            Scribe_Collections.Look(ref until,"mskfCooldownV1",LookMode.Value,LookMode.Value);
            if(until==null)until=new Dictionary<string,long>();
            AbilitySaveState.Expose(abilityLifecycle,"mskfAbilityV1");
            AbilitySaveState.Expose(motionLifecycle,"mskfMotionV1");
            if(Scribe.mode==LoadSaveMode.LoadingVars)reconcileLoaded=true;
        }

        public override void SpawnSetup(Map map,bool respawningAfterLoad)
        {
            base.SpawnSetup(map,respawningAfterLoad);
            map.GetComponent<FootprintCollision>()?.InvalidateRegistry();
            if(respawningAfterLoad){reconcileLoaded=true;resumeAutomationAt=(Find.TickManager?.TicksGame??0)+120;}
        }

        public override void DeSpawn(DestroyMode mode=DestroyMode.Vanish)
        {
            abilityLifecycle.CloseOutstanding("despawn: result untracked");
            motionLifecycle.CloseOutstanding("despawn: result untracked");
            anchored=false;ward=null;guardJob=-1;autoMeleeJob=-1;
            Map?.GetComponent<FootprintCollision>()?.InvalidateRegistry();
            base.DeSpawn(mode);
        }

        private PartVisuals visuals;
        private bool checkedVisuals;
        private static Material sphere;
        private static Material Sphere()
        {
            if(sphere!=null)return sphere;
            const int n=256;
            var tex=new Texture2D(n,n,TextureFormat.RGBA32,false);
            var pixels=new Color[n*n];
            for(int y=0;y<n;y++)
            for(int x=0;x<n;x++)
            {
                float u=(x+.5f)/128-1,v=(y+.5f)/128-1,r=Mathf.Sqrt(u*u+v*v);
                if(r>.99f)continue;
                float a=Mathf.Atan2(v,u),s=Mathf.Sqrt(1-r*r);
                float bevel=Mathf.Min(Mathf.Abs(r-.43f),Mathf.Abs(r-.79f));
                if(r>.43f)bevel=Mathf.Min(bevel,Mathf.Abs(Mathf.Sin(a*4+(r>.79f?1.57f:0)))*.16f);
                float light=.25f+.5f*s+.24f*(v-u)+.06f*Mathf.Cos(Mathf.Floor(a*4/Mathf.PI)*13);
                Color stone=new Color(.49f,.45f,.59f)*light;
                if(bevel<.022f||r>.94f)stone=new Color(.09f,.06f,.15f);
                else if(bevel<.043f)stone*=1.35f;
                float rune=Mathf.Abs(Mathf.Abs(u)+Mathf.Abs(v)-.28f);
                if(rune<.035f||r<.094f||(r>.51f&&r<.71f&&Mathf.Abs(Mathf.Cos(4*a))<.17f))
                    stone=new Color(.85f,.47f,1);
                stone.a=Mathf.Clamp01((.99f-r)*128);
                pixels[y*n+x]=stone;
            }
            tex.SetPixels(pixels);tex.Apply(false);
            return sphere=MaterialPool.MatFrom(tex,ShaderDatabase.Transparent,Color.white);
        }

        public override void DynamicDrawPhaseAt(DrawPhase phase,Vector3 drawLoc,bool flip=false)
        {
            if(!(jobs?.curDriver is ActiveJob driver)||!driver.rolling||Dead||Downed)
            {
                base.DynamicDrawPhaseAt(phase,drawLoc,flip);
                if(phase==DrawPhase.Draw&&Spawned)
                {
                    if(!checkedVisuals)
                    {
                        checkedVisuals=true;
                        if(PlayerFootprintOrders.TryProfile(def,out var profile)&&profile.partVisuals)
                            visuals=new PartVisuals(this,profile);
                    }
                    visuals?.Draw(this,drawLoc);
                }
                return;
            }
            if(phase==DrawPhase.Draw)
                Graphics.DrawMesh(MeshPool.plane10,Matrix4x4.TRS(drawLoc,Quaternion.AngleAxis(driver.angle,Vector3.up),
                    new Vector3(PlayerFootprintOrders.TryProfile(def,out var rollProfile)?rollProfile.drawWidth:3,1,
                        rollProfile!=null?rollProfile.drawHeight:3)),Sphere(),0);
        }
    }
}
