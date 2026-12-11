using System.Linq;
using Verse;

namespace MSKF
{
    internal static class BodyPartMapping
    {
        internal static BodyPartRecord Resolve(ThingDef race, HitZoneSpec zone)
        {
            if (race?.race?.body == null || zone == null || zone.bodyPartIndex < 0 ||
                string.IsNullOrWhiteSpace(zone.bodyPart)) return null;
            return race.race.body.AllParts.Where(p => p.def.defName == zone.bodyPart)
                .Skip(zone.bodyPartIndex).FirstOrDefault();
        }
    }
}
