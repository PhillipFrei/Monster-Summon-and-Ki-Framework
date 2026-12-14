using System;
using System.Collections.Generic;
using System.Linq;
using MSKF;

internal static class StabilityTests
{
    internal static void Run()
    {
        int count=0;
        void Check(bool v){if(!v)throw new Exception("AP39 stability check "+(count+1));count++;}
        foreach(var stage in new[]{AbilityStage.Accepted,AbilityStage.WarmingUp,AbilityStage.Executing,
            AbilityStage.Succeeded,AbilityStage.Failed,AbilityStage.Cancelled,AbilityStage.Untracked})
        {
            var ledger=new AbilityLifecycle();
            ledger.Restore(5,"MSKF_Repair",stage,"saved");
            Check(ledger.JobId==5&&ledger.Ability=="MSKF_Repair"&&ledger.Stage==stage&&ledger.Reason=="saved");
            ledger.CancelLoaded(5,"MSKF_Repair");
            var expected=stage==AbilityStage.Succeeded||stage==AbilityStage.Failed||stage==AbilityStage.Cancelled?stage:AbilityStage.Cancelled;
            Check(ledger.Stage==expected&&!ledger.Advance(5,AbilityStage.Executing));
        }
        var a=new AbilityLifecycle();
        a.Restore(-1,"bad",AbilityStage.Executing,null);Check(a.Stage==AbilityStage.None&&a.JobId==-1);
        a.Restore(4,"bad",(AbilityStage)999,null);Check(a.Stage==AbilityStage.None);
        a.Restore(4,null,AbilityStage.Accepted,null);Check(a.Stage==AbilityStage.None);
        a.Accept(8,"Move");a.CloseOutstanding("native result unknown");
        Check(a.Stage==AbilityStage.Untracked&&!a.Advance(8,AbilityStage.Succeeded));
        a.CancelLoaded(9,"Melee");Check(a.Stage==AbilityStage.Cancelled&&a.JobId==9&&!a.Advance(8,AbilityStage.Failed));
        var admission=new PathAdmission();
        Check(admission.TryAcquire(0)&&!admission.TryAcquire(0));
        for(int i=1;i<8;i++)Check(admission.TryAcquire(i));
        Check(!admission.TryAcquire(8)&&!admission.TryAcquire(59)&&admission.TryAcquire(60));
        Check(admission.TryAcquire(1)&&!admission.TryAcquire(1)); // game tick rewind
        var another=new PathAdmission();Check(another.TryAcquire(1)); // isolated maps
        for(int i=-100;i<=100;i++)Check(PathAdmission.Delay(i)>=15&&PathAdmission.Delay(i)<=29);

        // Synthetic deterministic workload. This measures only pure C# route/admission,
        // never reports game TPS/FPS or promises equivalent M3 runtime performance.
        foreach(int n in new[]{1,5,10,25,50})
        {
            var timer=System.Diagnostics.Stopwatch.StartNew();
            var gate=new PathAdmission();
            var waiting=Enumerable.Range(0,n).ToDictionary(id=>id,id=>0);
            int attempts=0,deferrals=0,tick=0;
            for(;tick<1200&&waiting.Count>0;tick++)
            {
                int admitted=0;
                foreach(int id in waiting.Keys.ToArray())
                {
                    if(waiting[id]>tick)continue;
                    if(!gate.TryAcquire(tick)){deferrals++;waiting[id]=tick+PathAdmission.Delay(id);continue;}
                    admitted++;attempts++;
                    const int W=33;
                    int r=id%4+1,gap=2*r+1;
                    bool Clear(int from,int to)=>ActiveMath.Sweep(from%W,from/W,to%W-from%W,to/W-from/W,r)
                        .All(c=>c.x>=0&&c.z>=0&&c.x<W&&c.z<W&&(c.x!=16||Math.Abs(c.z-16)<=gap/2));
                    var status=FootprintPathSearch.Find(W,W,16*W+6,16*W+26,Clear,12000,out var route);
                    Check(status==FootprintPathSearch.Status.Found&&route.Count==20);
                    waiting.Remove(id);
                }
                Check(admitted<=1);
            }
            Check(waiting.Count==0&&attempts==n);
            Console.WriteLine($"AP39 synthetic cohort {n}: admitted={attempts} deferred={deferrals} simulatedTicks={tick} elapsedMs={timer.ElapsedMilliseconds} (pure functions, not game TPS/FPS)");
        }
        Console.WriteLine($"AP39 save ledger, no-replay policy, admission and synthetic cohorts: {count}/{count} checks passed.");
    }
}
