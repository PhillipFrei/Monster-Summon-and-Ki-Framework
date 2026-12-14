using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Xml.Linq;
using MSKF;

internal static class AbilityIntegrationTests
{
    internal static void Run(string root)
    {
        int count=0;
        void Check(bool v){if(!v)throw new Exception("AP37/38 check "+(count+1));count++;}
        var a=new AbilityLifecycle();var b=new AbilityLifecycle();
        Check(a.Stage==AbilityStage.None&&a.JobId==-1);
        a.Accept(7,"repair");b.Accept(8,"roll");
        Check(!a.Advance(8,AbilityStage.Executing)&&!a.Advance(7,AbilityStage.Executing));
        Check(a.Advance(7,AbilityStage.WarmingUp)&&!a.Advance(7,AbilityStage.Succeeded));
        Check(a.Advance(7,AbilityStage.Executing)&&a.Advance(7,AbilityStage.Succeeded,"paid"));
        Check(!a.Advance(7,AbilityStage.Failed)&&a.Reason=="paid"&&b.Stage==AbilityStage.Accepted);
        a.Accept(9,"hurl");
        Check(!a.Advance(7,AbilityStage.Cancelled)&&a.Advance(9,AbilityStage.Cancelled,"user"));
        Check(!a.Advance(9,AbilityStage.WarmingUp)&&a.JobId==9);
        b.Advance(8,AbilityStage.Failed,"native rejected");
        Check(b.Terminal&&b.Reason=="native rejected");
        Check(ActiveMath.RepairSucceeded(4,0,true)&&ActiveMath.RepairSucceeded(4,1,false));
        Check(!ActiveMath.RepairSucceeded(4,4,false)&&!ActiveMath.RepairSucceeded(4,5,false));
        Check(!ActiveMath.RepairSucceeded(float.NaN,0,true)&&!ActiveMath.RepairSucceeded(0,0,true));
        bool claim=false;Check(ActiveMath.Claim(ref claim)&&!ActiveMath.Claim(ref claim));
        foreach(var (w,l) in new[]{(2,2),(2,3),(3,3),(3,5),(9,9)})
        for(int face=0;face<4;face++)
        {
            var start=RumpfRect.At(10,10,w,l,face);
            var dest=RumpfRect.At(11,11,w,l,face);
            var sweep=start.Union(dest);
            Check(sweep.Area==(start.Width+1)*(start.Length+1));
            Check(sweep.Overlap(start)==w*l&&sweep.Overlap(dest)==w*l);
            Check(sweep.Overlap(RumpfRect.At(10,11,w,l,face))==w*l);
            Check(sweep.Overlap(RumpfRect.At(11,10,w,l,face))==w*l);
        }
        var body=RumpfRect.At(10,10,2,3,0);
        bool Promote(int x,int z,bool hit=false,bool shield=false,bool clear=true,bool native=true)=>
            ProjectileHitMath.CanPromote(true,shield,hit,true,true,clear,native,body.Contains(x,z));
        Check(Promote(11,11)&&!Promote(12,11)&&!Promote(11,11,true)&&!Promote(11,11,false,true)&&
            !Promote(11,11,false,false,false)&&!Promote(11,11,false,false,true,false));
        var damaged=new List<int>();var ignored=new List<int>{3};
        var explosion=new AreaHitClaims<int>();
        Check(explosion.TryClaim(1,true,true,true,damaged,ignored));
        Check(!explosion.TryClaim(1,true,true,true,damaged,ignored));
        damaged.Add(2);
        Check(!explosion.TryClaim(2,true,true,true,damaged,ignored)&&!explosion.TryClaim(3,true,true,true,damaged,ignored));
        Check(new AreaHitClaims<int>().TryClaim(1,true,true,true,new List<int>(),ignored));
        var profiles=new[]{"CreatureProfiles.xml","RumpfTestCreatures.xml"}.SelectMany(n=>
            XDocument.Load(Path.Combine(root,n)).Root.Elements("MSKF.CreatureProfileDef")).Where(p=>p.Element("race")!=null);
        foreach(var p in profiles)
        {
            Check((bool)p.Element("rumpfCombatContact"));
            Check(new[]{"experimentalMeleeHitZones","experimentalProjectileHitZones","experimentalExplosionHitZones","experimentalAnatomyEffects","partVisuals"}
                .All(k=>!((bool?)p.Element(k)??false)));
        }
        Console.WriteLine("AP37/38 job ledger, repair settlement, rectangle sweep, native contact policy and profile regression: "+count+"/"+count+" checks passed.");
    }
}
