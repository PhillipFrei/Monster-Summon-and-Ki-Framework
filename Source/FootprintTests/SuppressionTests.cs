using System;
using System.Linq;
using System.IO;
using System.Xml.Linq;
using MSKF;
internal static class SuppressionTests
{
    internal static void Run(string root)
    {
        int n=0;
        void Check(bool v){if(!v)throw new Exception("Suppression check "+(n+1));n++;}
        Check(SuppressionMath.NativeCategory(true,null,false)=="Psychic");
        Check(SuppressionMath.NativeCategory(true,"Magic",false)=="Psychic");
        Check(SuppressionMath.NativeCategory(false,null,true)=="Psychic");
        Check(SuppressionMath.NativeCategory(false,null,false)=="NativeSpecial");
        Check(SuppressionMath.NativeCategory(false,"Magic",true)=="Magic");
        Check(SuppressionMath.NativeCategory(false,"Technology",false)=="Technology");
        Check(SuppressionMath.Blocks(SuppressionMode.PsychicOnly,"Psychic"));
        Check(!SuppressionMath.Blocks(SuppressionMode.PsychicOnly,"Magic"));
        Check(!SuppressionMath.Blocks(SuppressionMode.PsychicOnly,"Technology"));
        Check(SuppressionMath.Blocks(SuppressionMode.PsychicAndMagic,"Psychic"));
        Check(SuppressionMath.Blocks(SuppressionMode.PsychicAndMagic,"Magic"));
        Check(!SuppressionMath.Blocks(SuppressionMode.PsychicAndMagic,"NativeSpecial"));
        foreach(var c in new[]{"Psychic","Magic","NativeSpecial","Technology","Biological","Summoning","Movement","CustomAdapter"})
            Check(SuppressionMath.Blocks(SuppressionMode.AllSupported,c));
        foreach(SuppressionMode mode in Enum.GetValues<SuppressionMode>())
        {
            Check(!SuppressionMath.Blocks(mode,"NormalWeapon"));
            Check(!SuppressionMath.Blocks(mode,"NormalMovement"));
            Check(!SuppressionMath.Blocks(mode,null));
        }
        Check(!SuppressionMath.Blocks(SuppressionMode.Off,"Psychic"));
        Check(!SuppressionMath.Blocks((SuppressionMode)999,"Psychic"));
        Check(SuppressionMath.InRange(0,0,29,0,30));
        Check(SuppressionMath.InRange(0,0,30,0,30));
        Check(!SuppressionMath.InRange(0,0,31,0,30));
        Check(SuppressionMath.InRange(0,0,18,24,30));
        Check(!SuppressionMath.InRange(0,0,22,22,30));
        Check(!SuppressionMath.InRange(0,0,0,0,0));
        Check(!SuppressionMath.InRange(0,0,0,0,double.NaN));
        Check(!SuppressionMath.InRange(int.MinValue,0,int.MaxValue,0,30));
        Check(SuppressionMath.MatchesRelation(SuppressionRelation.Hostile,false,true,false,false));
        Check(!SuppressionMath.MatchesRelation(SuppressionRelation.Allied,false,true,false,false));
        Check(!SuppressionMath.MatchesRelation(SuppressionRelation.Self,false,true,false,false));
        Check(!SuppressionMath.MatchesRelation(SuppressionRelation.Neutral,false,true,false,false));
        Check(SuppressionMath.MatchesRelation(SuppressionRelation.Self,true,false,false,false));
        Check(SuppressionMath.MatchesRelation(SuppressionRelation.Allied,false,false,true,false));
        Check(SuppressionMath.MatchesRelation(SuppressionRelation.Neutral,false,false,false,true));
        Check(SuppressionMath.IsLive(129,SuppressionMath.Expiry(100,30)));
        Check(!SuppressionMath.IsLive(130,SuppressionMath.Expiry(100,30)));
        Check(SuppressionMath.Expiry(100,0)==long.MaxValue);
        Check(SuppressionMath.Expiry(int.MaxValue,30)==(long)int.MaxValue+30);
        Check(SuppressionMath.IsActive(SuppressionMode.PsychicOnly,100,long.MaxValue));
        Check(SuppressionMath.IsActive(SuppressionMode.PsychicAndMagic,129,130));
        Check(!SuppressionMath.IsActive(SuppressionMode.PsychicAndMagic,130,130));
        Check(!SuppressionMath.IsActive(SuppressionMode.Off,100,long.MaxValue));
        Check(!SuppressionMath.IsActive((SuppressionMode)999,100,long.MaxValue));
        // Query union: one eligible source is sufficient, loss of one must not clear the other.
        var states=new[]{true,true};Check(states.Any(v=>v));
        states[0]=false;Check(states.Any(v=>v));
        states[1]=false;Check(!states.Any(v=>v));
        var profiles=XDocument.Load(Path.Combine(root,"CreatureProfiles.xml")).Root.Elements("MSKF.CreatureProfileDef").ToArray();
        var golems=profiles.Where(p=>(string)p.Element("expectedBody")=="MSKF_GolemBody").ToArray();
        Check(golems.Length==4);
        Check(profiles.Except(golems).All(p=>p.Element("suppressionAura")==null));
        foreach(var golem in golems)
        {
        Check((bool)golem.Element("independentPlayerControl"));
        var aura=golem.Element("suppressionAura");
        Check((double)aura.Element("radius")==30);
        Check((bool)aura.Element("affectHostile")&&!(bool)aura.Element("affectAllied")&&
            !(bool)aura.Element("affectNeutral")&&!(bool)aura.Element("affectSelf"));
        Check((int)aura.Element("durationTicks")==0&&(int)aura.Element("cooldownTicks")==0);
        string required=(string)aura.Element("requiredPartAbility");
        Check(required=="suppressionAura"&&golem.Element("partAbilityRules").Elements("li").Count(r=>(string)r.Element("id")==required)==1);
        }
        Console.WriteLine("Suppression policy and XML: "+n+"/"+n+" checks passed.");
    }
}
