using System;
using System.Linq;
using System.Collections.Generic;
using MSKF;

static class ActiveTests
{
    static void Check(bool ok){if(!ok)throw new Exception("Active skill invariant failed");}
    public static void Run()
    {
        for(int x=-25;x<=25;x++)
        for(int z=-25;z<=25;z++)
        {
            if(!ActiveMath.Within(x,z,25))continue;
            int a=0,b=0;
            foreach(var step in ActiveMath.Line(x,z))
            {
                int dx=step.x-a,dz=step.z-b;
                Check(Math.Max(Math.Abs(dx),Math.Abs(dz))==1);
                var sweep=ActiveMath.Sweep(a,b,dx,dz,1).ToHashSet();
                Check(sweep.Count==(dx*dz==0?12:16));
                Check(sweep.Contains((a+dx,b))&&sweep.Contains((a,b+dz)));
                a=step.x;b=step.z;
            }
            Check((a,b)==(x,z));
        }
        Check(ActiveMath.Sweep(1,1,-1,0,1).Any(c=>c.x<0));
        Check(!ActiveMath.Within(25,1,25));
        Check(ActiveMath.Within(0,6,6)&&ActiveMath.Within(3,5,6)&&!ActiveMath.Within(1,6,6));
        Check(ActiveMath.Within(-3,0,3)&&!ActiveMath.Within(-3,1,3));
        Check(!ActiveMath.Enough(1,2)&&ActiveMath.Enough(2,2)&&!ActiveMath.Enough(10,0));
        Check(ActiveMath.Repair(8,3,10)==3&&ActiveMath.Repair(12,14,10)==10);
        Check(ActiveMath.Repair(0,3,10)==0&&ActiveMath.Repair(8,0,10)==0&&ActiveMath.Repair(float.NaN,2,10)==0);
        bool spent=false;
        Check(ActiveMath.Claim(ref spent)&&!ActiveMath.Claim(ref spent));
        for(int r=1;r<=4;r++)
        {
            Check(FootprintMath.BlocksOverlap(r+1,0,r,0,0,0,0,r));
            Check(!FootprintMath.BlocksOverlap(r,0,r+1,0,0,0,0,r));
            Check(FootprintMath.BlocksOverlap(2*r+1,1,2*r,1,r,0,0,r));
        }
        Check(ActiveMath.Score(40,1,2)==0&&ActiveMath.Score(0,5,1)==0);
        Check(ActiveMath.Score(40,2,2)>ActiveMath.Score(20,1,1));
        Check(ActiveMath.DamageStage(true,0,10)==3&&ActiveMath.DamageStage(false,10,10)==0);
        Check(ActiveMath.DamageStage(false,25,100)==2&&ActiveMath.DamageStage(false,26,100)==1);
        Check(AbilityBindings.Lookup("dombiethezombie.xenotypes.uig","UI_Nanite_Shield")=="Technology");
        Check(AbilityBindings.Lookup("unknown","UI_Nanite_Shield")==null);
        Check(AbilityBindings.Lookup("SuperheroGenesBase.Mod","SHG_TestMagic")==null);
        Check(!SuppressionMath.Blocks(SuppressionMode.PsychicAndMagic,"Biological"));
        Check(SuppressionMath.Blocks(SuppressionMode.AllSupported,"Biological"));
        // Policy used by the real roll sweep; ordinary navigation is unchanged.
        Check(!ActiveMath.RollSolid(true,false,false,true,true));
        Check(!ActiveMath.RollSolid(false,true,true,true,true));
        Check(ActiveMath.RollSolid(false,true,false,false,false));
        Check(ActiveMath.RollSolid(false,false,false,true,false));
        Check(ActiveMath.RollSolid(false,false,false,false,true));
        Check(!ActiveMath.RollSolid(false,false,false,false,false));
        Check(ActiveMath.RollPawnDamage(true,false,false));
        Check(ActiveMath.RollPawnDamage(false,true,false));
        Check(!ActiveMath.RollPawnDamage(false,false,false));
        Check(ActiveMath.RollPawnDamage(false,false,true));
        // Manual neutral/factionless, hostile, own/allied/hosted and explicit friendly fire.
        Check(ActiveMath.PawnDamage(false,false,false,true,false));
        Check(ActiveMath.PawnDamage(true,false,false,true,false));
        Check(!ActiveMath.PawnDamage(false,false,false,true,true));
        Check(!ActiveMath.PawnDamage(true,false,false,true,true));
        Check(ActiveMath.PawnDamage(false,false,true,true,true));
        Check(!ActiveMath.PawnDamage(false,false,false,false,false));
        Check(ActiveMath.PawnDamage(true,false,false,false,false));
        Check(ActiveMath.PawnDamage(false,true,false,false,false));
        Check(ActiveMath.PawnDamage(false,false,true,false,true));
        var ids=new HashSet<int>();
        Check(ActiveMath.First(ids,3)&&!ActiveMath.First(ids,3)&&ActiveMath.First(ids,4));
        Check(ActiveMath.Remaining(1300,1299)==1&&ActiveMath.Remaining(1300,1300)==0);
        Check(SuppressionMath.Blocks(SuppressionMode.AllSupported,"Movement"));
        Console.WriteLine("Active sweep, bounds, ledger, suppression and tick checks PASS");
    }
}
