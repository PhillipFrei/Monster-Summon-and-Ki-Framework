using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Xml.Linq;
using System.Globalization;
using MSKF;

internal static class PartAbilityTests
{
    public static void Run(string root)
    {
        int n=0;
        void Check(bool v){if(!v)throw new Exception("Part ability check "+(n+1));n++;}
        Check(PartAbilityMath.Usable(25,100,.25));
        Check(!PartAbilityMath.Usable(24.99,100,.25));
        Check(PartAbilityMath.Usable(1,100,0));
        Check(!PartAbilityMath.Usable(0,100,0));
        Check(!PartAbilityMath.Usable(-1,100,0));
        Check(!PartAbilityMath.Usable(1,0,0));
        Check(!PartAbilityMath.Usable(double.NaN,100,.25));
        Check(!PartAbilityMath.Usable(100,double.PositiveInfinity,.25));
        Check(!PartAbilityMath.Usable(100,100,1.1));
        Check(!PartAbilityMath.Usable(100,100,-.1));
        Check(!PartAbilityMath.Usable(100,100,double.NaN));
        var active=new HashSet<string>{"left","core"};
        bool Has(string p)=>active.Contains(p);
        Check(PartAbilityMath.Satisfies(new[]{"left","right"},1,Has));
        Check(!PartAbilityMath.Satisfies(new[]{"left","right"},2,Has));
        Check(!PartAbilityMath.Satisfies(new[]{"left","left"},2,Has));
        Check(!PartAbilityMath.Satisfies(new[]{"right"},1,Has));
        Check(!PartAbilityMath.Satisfies(Array.Empty<string>(),1,Has));
        Check(!PartAbilityMath.Satisfies(new[]{"left"},0,Has));
        Check(!PartAbilityMath.Satisfies(new string[]{null},1,_=>true));
        Check(PartAbilityMath.AllGroups(new[]{true,true}));
        Check(!PartAbilityMath.AllGroups(new[]{true,false}));
        Check(!PartAbilityMath.AllGroups(Array.Empty<bool>()));
        active.Add("right");
        Check(PartAbilityMath.Satisfies(new[]{"left","right"},2,Has));
        active.Remove("core");
        Check(!PartAbilityMath.AllGroups(new[]{
            PartAbilityMath.Satisfies(new[]{"left","right"},1,Has),
            PartAbilityMath.Satisfies(new[]{"core"},1,Has)}));
        active.Add("core");
        Check(PartAbilityMath.AllGroups(new[]{
            PartAbilityMath.Satisfies(new[]{"left","right"},1,Has),
            PartAbilityMath.Satisfies(new[]{"core"},1,Has)}));
        var profiles=XDocument.Load(Path.Combine(root,"CreatureProfiles.xml")).Root.Elements("MSKF.CreatureProfileDef").ToArray();
        var golem=profiles.Single(p=>(string)p.Element("defName")=="MSKF_TestGolemProfile");
        // Archived definitions remain available but no shipped profile activates custom anatomy.
        foreach(var p in profiles)
            foreach(var key in new[]{"experimentalAnatomyEffects","experimentalMeleeHitZones","experimentalProjectileHitZones","experimentalExplosionHitZones","partVisuals"})
                Check(((bool?)p.Element(key)??false)==false);
        Check((bool)golem.Element("experimentalGroundCollision")&&(bool)golem.Element("independentPlayerControl"));
        Console.WriteLine("Alpha 17.2 simplified profile flags and independent collision PASS");
        var rules=golem.Element("partAbilityRules").Elements("li").ToDictionary(r=>(string)r.Element("id"),StringComparer.Ordinal);
        Check(rules.Count==6);
        var body=XDocument.Load(Path.Combine(root,"GolemBody.xml")).Root.Element("BodyDef").Element("corePart");
        var records=body.DescendantsAndSelf().Where(e=>e.Name=="corePart"||(e.Name=="li"&&e.Parent?.Name=="parts")).ToArray();
        foreach(var rule in rules.Values)
        {
            var groups=rule.Element("groups").Elements("li").ToArray();
            Check(groups.Length>0);
            foreach(var group in groups)
            {
                var parts=group.Element("parts").Elements("li").ToArray();
                int minimum=(int)group.Element("minimumAvailable");
                Check(minimum>=1&&minimum<=parts.Length);
                var seen=new HashSet<(string,int)>();
                foreach(var part in parts)
                {
                    string name=(string)part.Element("bodyPart");
                    int index=(int?)part.Element("bodyPartIndex")??0;
                    double fraction=double.Parse((string)part.Element("minimumHealthFraction"),CultureInfo.InvariantCulture);
                    Check(index>=0&&records.Count(r=>(string)r.Element("def")==name)>index&&
                        seen.Add((name,index))&&fraction>=0&&fraction<=1);
                }
            }
        }
        Check(rules.ContainsKey("groundMove")&&rules.ContainsKey("melee")&&rules.ContainsKey("leftArmStrike")&&
            rules.ContainsKey("rightArmStrike")&&rules.ContainsKey("suppressionAura")&&rules.ContainsKey("twoArmStrike"));
        Check(profiles.Where(p=>p!=golem).All(p=>p.Element("partAbilityRules")==null));
        Console.WriteLine("Part ability policy and XML: "+n+"/"+n+" checks passed.");
    }
}
