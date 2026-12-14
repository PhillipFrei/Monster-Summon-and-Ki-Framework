using System;
using System.Collections.Generic;

namespace MSKF
{
    // One discrete ground rectangle, in map cells; no anatomical zones.
    // North: even dimensions have the extra cell on the positive axis.
    // The pawn's anchor is always included. Rotate the offsets, not the anchor.
    public readonly struct RumpfRect
    {
        public readonly int MinX, MinZ, MaxX, MaxZ;
        public RumpfRect(int minX,int minZ,int maxX,int maxZ)
        { MinX=minX; MinZ=minZ; MaxX=maxX; MaxZ=maxZ; }
        public int Width=>MaxX-MinX+1;
        public int Length=>MaxZ-MinZ+1;
        public int Area=>Width*Length;
        public static bool ValidSize(int width,int length)=>width>=1&&width<=9&&length>=1&&length<=9;
        public static bool NeedsFacing(int width,int length)=>width!=length||(width&1)==0;
        public static int OuterRadius(int width,int length)=>Math.Max(width,length)/2;

        public static RumpfRect At(int x,int z,int width,int length,int facing)
        {
            if(!ValidSize(width,length)||facing<0||facing>3)throw new ArgumentOutOfRangeException();
            int a=-(width-1)/2,b=width/2,c=-(length-1)/2,d=length/2;
            switch(facing)
            {
                case 0:return new RumpfRect(x+a,z+c,x+b,z+d);
                case 1:return new RumpfRect(x+c,z-b,x+d,z-a);
                case 2:return new RumpfRect(x-b,z-d,x-a,z-c);
                default:return new RumpfRect(x-d,z+a,x-c,z+b);
            }
        }
        public bool Contains(int x,int z)=>x>=MinX&&x<=MaxX&&z>=MinZ&&z<=MaxZ;
        public bool Fits(int width,int height)=>MinX>=0&&MinZ>=0&&MaxX<width&&MaxZ<height;
        public RumpfRect Union(RumpfRect b)=>new RumpfRect(Math.Min(MinX,b.MinX),Math.Min(MinZ,b.MinZ),
            Math.Max(MaxX,b.MaxX),Math.Max(MaxZ,b.MaxZ));
        public RumpfRect Expand(int cells)=>new RumpfRect(MinX-cells,MinZ-cells,MaxX+cells,MaxZ+cells);
        public int Overlap(RumpfRect b)=>Math.Max(0,Math.Min(MaxX,b.MaxX)-Math.Max(MinX,b.MinX)+1)*
            Math.Max(0,Math.Min(MaxZ,b.MaxZ)-Math.Max(MinZ,b.MinZ)+1);
        public bool IncreasesOverlap(RumpfRect previous,RumpfRect other)=>Overlap(other)>previous.Overlap(other);
        public IEnumerable<(int x,int z)> Cells()
        {
            for(int x=MinX;x<=MaxX;x++)for(int z=MinZ;z<=MaxZ;z++)yield return (x,z);
        }
        public static RumpfRect AllFacings(int x,int z,int width,int length)
        {
            var r=At(x,z,width,length,0);
            for(int i=1;i<4;i++)r=r.Union(At(x,z,width,length,i));
            return r;
        }

        public bool Touching(RumpfRect b)=>Overlap(b)==0&&Expand(1).Overlap(b)>0;
        // Exact adjacent cells with two clear cardinal corners for diagonal contact.
        public bool TryContact(RumpfRect b,Func<int,int,bool> clear,out int sx,out int sz,out int tx,out int tz)
        {
            sx=sz=tx=tz=0;
            if(clear==null||!Touching(b))return false;
            for(int diag=0;diag<2;diag++)
                for(int x=MinX;x<=MaxX;x++)for(int z=MinZ;z<=MaxZ;z++)
                    for(int dx=-1;dx<=1;dx++)for(int dz=-1;dz<=1;dz++)
                    {
                        if(dx==0&&dz==0||((dx!=0&&dz!=0)?1:0)!=diag)continue;
                        int nx=x+dx,nz=z+dz;
                        if(!b.Contains(nx,nz)||!clear(x,z)||!clear(nx,nz))continue;
                        if(diag!=0&&(!clear(nx,z)||!clear(x,nz)))continue;
                        sx=x;sz=z;tx=nx;tz=nz;return true;
                    }
            return false;
        }
    }
}
