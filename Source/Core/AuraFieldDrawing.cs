using System;
using UnityEngine;
using Verse;

namespace MSKF
{
    // One shared translucent ground material. No spawned motes, hediffs or per-cell
    // objects. Range uses the logical cell center just like the suppression query.
    internal static class AuraFieldDrawing
    {
        private static Material fieldMaterial;
        private static bool failed;

        private static Material FieldMaterial()
        {
            if(fieldMaterial!=null)return fieldMaterial;
            const int size=256;
            var texture=new Texture2D(size,size,TextureFormat.RGBA32,false);
            texture.name="MSKF_AuraField";
            texture.wrapMode=TextureWrapMode.Clamp;
            texture.filterMode=FilterMode.Bilinear;
            var pixels=new Color[size*size];
            for(int y=0;y<size;y++)
            for(int x=0;x<size;x++)
            {
                float dx=(x+.5f)*2f/size-1f, dz=(y+.5f)*2f/size-1f;
                float r=Mathf.Sqrt(dx*dx+dz*dz);
                float edge=Mathf.Clamp01((1f-r)*size*.5f);
                float rim=Mathf.Clamp01((r-.973f)/.016f);
                pixels[y*size+x]=new Color(.57f,.20f,.90f,edge*(.16f+.28f*rim));
            }
            texture.SetPixels(pixels);
            texture.Apply(false);
            fieldMaterial=MaterialPool.MatFrom(texture,ShaderDatabase.Transparent,Color.white);
            if(fieldMaterial==null)throw new InvalidOperationException("No transparent aura material.");
            return fieldMaterial;
        }

        internal static void Draw(Map map)
        {
            if(failed||map==null)return;
            try
            {
                foreach(var source in PlayerAuraState.ActiveOn(map))
                    DrawSource(source.pawn,source.profile);
                foreach(var source in SuppressionAura.DebugActiveOn(map))
                    DrawSource(source.pawn,source.profile);
            }
            catch(Exception ex)
            {
                // Visual failure must not disable actual suppression or other overlays.
                failed=true;
                Log.ErrorOnce("[MSKF] Purple aura field rendering unavailable: "+ex,1846419033);
            }
        }

        private static void DrawSource(Pawn pawn,CreatureProfileDef profile)
        {
            if(pawn==null||pawn.Map==null||pawn.Position.Fogged(pawn.Map))return;
            float radius=profile.suppressionAura.radius;
            if(radius<=0||!float.IsFinite(radius))return;
            var center=pawn.Position.ToVector3Shifted();
            center.y=AltitudeLayer.MoteLow.AltitudeFor();
            var transform=Matrix4x4.TRS(center,Quaternion.identity,new Vector3(radius*2f,1f,radius*2f));
            Graphics.DrawMesh(MeshPool.plane10,transform,FieldMaterial(),0);
        }
    }
}
