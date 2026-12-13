using System;
using System.Linq;
using MSKF;

internal static class IntegratedScenarios
{
    internal static void Run()
    {
        int scenarios=0;
        var timer=System.Diagnostics.Stopwatch.StartNew();
        // Alternate narrow and wide gaps, then add a blocker exactly at the entrance.
        for(int r=1;r<=4;r++)
        for(int gap=1;gap<=2*r+2;gap++)
        foreach(bool blocked in new[]{false,true})
        {
            const int w=33;
            int edge=16-gap/2;
            bool Clear(int from,int to)
            {
                return ActiveMath.Sweep(from%w,from/w,to%w-from%w,to/w-from/w,r).All(pt=>
                    pt.x>=0&&pt.z>=0&&pt.x<w&&pt.z<w&&
                    (pt.x!=16||(pt.z>=edge&&pt.z<edge+gap&&(!blocked||pt.z!=16))));
            }
            var status=FootprintPathSearch.Find(w,w,16*w+6,16*w+26,Clear,12000,out var path);
            bool passable=gap>=2*r+1&&!blocked;
            if((status==FootprintPathSearch.Status.Found)!=passable||status==FootprintPathSearch.Status.BudgetExceeded)
                throw new Exception($"Corridor radius={r}, gap={gap}, blocked={blocked} => {status}");
            if(passable&&(path.Count!=20||path.Last()!=16*w+26))throw new Exception("Path drift");
            scenarios++;
        }

        foreach(var mode in Enum.GetValues<SuppressionMode>())
        foreach(var category in new[]{"Psychic","Magic","Technology","Biological","NativeSpecial","NormalWeapon","NormalMovement"})
        foreach(var cells in new[]{29,30,31})
        {
            bool effect=SuppressionMath.InRange(0,0,cells,0,30)&&SuppressionMath.Blocks(mode,category);
            bool expected=cells<=30 && category!="NormalWeapon" && category!="NormalMovement" &&
                (mode==SuppressionMode.AllSupported||(mode==SuppressionMode.PsychicAndMagic&&(category=="Magic"||category=="Psychic"))||
                 (mode==SuppressionMode.PsychicOnly&&category=="Psychic"));
            if(effect!=expected)throw new Exception($"Mode matrix {mode}/{category}/{cells}");
            scenarios++;
        }
        float hp=20;
        if(PartAbilityMath.Usable(hp,100,.25))throw new Exception("Part should be blocked");
        hp+=ActiveMath.Repair(30,80,10);
        if(!PartAbilityMath.Usable(hp,100,.25)||ActiveMath.DamageStage(false,hp,100)!=1)
            throw new Exception("Repaired part gate mismatch");
        Console.WriteLine($"Integrated corridor, aura and repair cases PASS {scenarios+1}, {timer.ElapsedMilliseconds} ms (pure functions only)");
    }
}
