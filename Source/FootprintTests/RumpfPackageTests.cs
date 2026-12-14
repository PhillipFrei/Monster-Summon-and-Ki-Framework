using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using MSKF;

internal static class RumpfPackageTests
{
    internal static void Run(string root)
    {
        int count=0;
        void Check(bool v){if(!v)throw new Exception("AP32 test variant XML "+(count+1));count++;}
        var xml=XDocument.Load(Path.Combine(root,"RumpfTestCreatures.xml")).Root;
        var profiles=xml.Elements("MSKF.CreatureProfileDef").ToArray();
        var races=xml.Elements("ThingDef").ToArray();
        var kinds=xml.Elements("PawnKindDef").ToArray();
        Check(profiles.Length==8&&races.Length==8&&kinds.Length==8);
        var sizes=new[]{(1,1),(2,2),(2,3),(3,4),(3,5),(5,5),(7,7),(9,9)};
        foreach(var (w,l) in sizes)
        {
            string id="MSKF_RumpfTest"+w+"x"+l;
            var p=profiles.Single(x=>(string)x.Element("race")==id);
            var race=races.Single(x=>(string)x.Element("defName")==id);
            var kind=kinds.Single(x=>(string)x.Element("defName")==id);
            Check((int)p.Element("collisionWidth")==w&&(int)p.Element("collisionLength")==l&&RumpfRect.ValidSize(w,l));
            Check((bool)p.Element("independentPlayerControl")&&(bool)p.Element("experimentalGroundCollision"));
            Check(!((bool?)p.Element("experimentalAnatomyEffects")??false)&&p.Element("activeSkills")==null&&
                new[]{"experimentalMeleeHitZones","experimentalProjectileHitZones","experimentalExplosionHitZones","partVisuals"}
                .All(k=>!((bool?)p.Element(k)??false)));
            Check((string)race.Attribute("ParentName")=="BasePawn"&&(string)race.Element("thingClass")=="MSKF.ActivePawn");
            Check((string)race.Element("race").Element("fleshType")=="MSKF_StoneConstruct"&&
                (string)race.Element("race").Element("body")=="MSKF_GolemBody");
            Check((string)kind.Element("race")==id&&kind.Descendants("texPath").All(t=>t.Value=="MSKF/Creatures/GolemNativeMirror/Golem"));
            Check((float)p.Element("drawWidth")==3&&(float)p.Element("drawHeight")==3);
        }
        Console.WriteLine("AP32 stable-size native test definitions: "+count+"/"+count+" checks passed.");
    }
}
