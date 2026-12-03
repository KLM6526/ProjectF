using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

internal static class HeroEquipmentBake
{
    const string Art="Assets/_Project/Art/Characters/ArenaFigures/";
    internal const string Source=Art+"Source~/Regalia/";
    internal const string Pigment=Art+"PortraitSculpts/Equipment_Pigment.png";
    internal const string Surface=Art+"PortraitSculpts/Equipment_Surface.png";
    internal const string Normal=Art+"PortraitSculpts/Equipment_Normal.png";

    internal static void ImportMaps()
    {
        if(!Directory.Exists(Source) || !File.Exists(Source+"pigment.png"))return;
        CopyTexture("pigment.png",Pigment,true);
        CopyTexture("surface.png",Surface,false);
        CopyTexture("normal.png",Normal,false,true);
    }

    static void CopyTexture(string input,string output,bool srgb,bool normal=false)
    {
        byte[] bytes=File.ReadAllBytes(Source+input);
        if(!File.Exists(output)||!bytes.SequenceEqual(File.ReadAllBytes(output)))
        {
            File.WriteAllBytes(output,bytes);
            AssetDatabase.ImportAsset(output,ImportAssetOptions.ForceSynchronousImport);
        }
        HeroTextureImport.Prepare(output,srgb,normal);
    }

    internal static void Append(string key,ref Vector3[] pos,ref Vector3[] normals,ref Vector2[] uv,
        ref BoneWeight[] weights,ref int[] triangles,out Vector2[] region)
    {
        if(key=="hawk") BindFoldedMantle(pos,weights);
        // The fitted ruff reuses the hero's own colour, normal and surface UVs.
        string fur=Art+"Source~/Ruffs/"+key+".bin";
        if(File.Exists(fur)) AppendPart(fur,ref pos,ref normals,ref uv,ref weights,ref triangles);
        region=null;
        string equipment=Source+key+".bin";
        if(!File.Exists(equipment))return;
        int boundary=pos.Length;
        AppendPart(equipment,ref pos,ref normals,ref uv,ref weights,ref triangles);
        region=new Vector2[pos.Length];
        for(int i=boundary;i<region.Length;i++)region[i]=Vector2.right;
    }

    static void BindFoldedMantle(Vector3[] positions,BoneWeight[] skin)
    {
        // The original folded feathers extend from the shoulder to the skirt
        // in one surface. The new sleeves articulate independently underneath.
        var sums=new float[ArenaFighterModel.Pivots.Length];
        var order=new int[4];
        for(int i=0;i<skin.Length;i++)
        {
            var w=skin[i];
            // Draw the painted, front-facing sleeve of the old solid into the
            // torso lining. The posterior layers retain the folded wing contour.
            var p=positions[i];
            float Ramp(float lo,float hi,float value)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(lo,hi,value));
            float tuck=Ramp(.161f,.26f,Mathf.Abs(p.x))*Ramp(-.195f,-.13f,p.z)*
                Ramp(.65f,.76f,p.y)*(1-Ramp(1.39f,1.52f,p.y));
            p.x=Mathf.Lerp(p.x,Mathf.Sign(p.x)*.105f,tuck*.84f);
            p.z=Mathf.Lerp(p.z,-.075f,tuck*.80f);
            positions[i]=p;
            bool Arm(int j)=>j>=3&&j<=6;
            if(!Arm(w.boneIndex0)&&!Arm(w.boneIndex1)&&!Arm(w.boneIndex2)&&!Arm(w.boneIndex3))continue;
            Array.Clear(sums,0,sums.Length);
            float chest=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.86f,1.42f,positions[i].y));
            void Add(int joint,float weight)
            {
                if(Arm(joint)){sums[0]+=weight*(1-chest);sums[1]+=weight*chest;}
                else sums[joint]+=weight;
            }
            Add(w.boneIndex0,w.weight0);Add(w.boneIndex1,w.weight1);
            Add(w.boneIndex2,w.weight2);Add(w.boneIndex3,w.weight3);
            float total=0;
            for(int k=0;k<4;k++)
            {
                int best=0;
                for(int j=1;j<sums.Length;j++)if(sums[j]>sums[best])best=j;
                order[k]=best;total+=sums[best];
                if(k==0)w.weight0=sums[best];
                else if(k==1)w.weight1=sums[best];
                else if(k==2)w.weight2=sums[best];
                else w.weight3=sums[best];
                sums[best]=0;
            }
            w.boneIndex0=order[0];w.boneIndex1=order[1];w.boneIndex2=order[2];w.boneIndex3=order[3];
            w.weight0/=total;w.weight1/=total;w.weight2/=total;w.weight3/=total;
            skin[i]=w;
        }
    }

    static void AppendPart(string path,ref Vector3[] pos,ref Vector3[] normals,ref Vector2[] uv,
        ref BoneWeight[] weights,ref int[] triangles)
    {
        using var r=new BinaryReader(File.OpenRead(path));
        if(r.ReadUInt32()!=0x47524650 || r.ReadInt32()!=1)throw new InvalidDataException(path);
        int n=r.ReadInt32(), faces=r.ReadInt32(), old=pos.Length, first=triangles.Length;
        if(n<3||faces<1||16L+52L*n+12L*faces!=r.BaseStream.Length)throw new InvalidDataException(path+" length");
        Array.Resize(ref pos,old+n);Array.Resize(ref normals,old+n);Array.Resize(ref uv,old+n);
        Array.Resize(ref weights,old+n);Array.Resize(ref triangles,first+faces*3);
        Vector3 Read3()=>new(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
        for(int i=old;i<pos.Length;i++)
        {
            pos[i]=Read3();normals[i]=Read3().normalized;uv[i]=new Vector2(r.ReadSingle(),r.ReadSingle());
            weights[i]=new BoneWeight {boneIndex0=r.ReadByte(),boneIndex1=r.ReadByte(),boneIndex2=r.ReadByte(),boneIndex3=r.ReadByte(),
                weight0=r.ReadSingle(),weight1=r.ReadSingle(),weight2=r.ReadSingle(),weight3=r.ReadSingle()};
        }
        for(int i=first;i<triangles.Length;i++)
        {
            int v=r.ReadInt32();
            if((uint)v>=n)throw new InvalidDataException(path+" index");
            triangles[i]=old+v;
        }
    }
}
