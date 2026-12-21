using System.Linq;
using Verse;

namespace MSKF
{
    internal static class BodyPartMapping
    {
        internal static BodyPartRecord Resolve(ThingDef race, HitZoneSpec zone)
            => zone == null ? null : Resolve(race, zone.bodyPart, zone.bodyPartIndex);

        internal static BodyPartRecord Resolve(ThingDef race,string bodyPart,int index)
        {
            if(race?.race?.body==null||index<0||string.IsNullOrWhiteSpace(bodyPart))return null;
            return race.race.body.AllParts.Where(p=>p.def.defName==bodyPart).Skip(index).FirstOrDefault();
        }
    }
}
