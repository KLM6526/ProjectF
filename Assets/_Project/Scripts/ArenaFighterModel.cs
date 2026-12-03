using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Sculpted geometry, painted costume atlas and bind poses for the arena cast. Meshes are baked by ArenaFighterArtBake.</summary>
public static partial class ArenaFighterModel
{
    public static readonly string[] Keys = {
        "wolf", "bear", "hawk", "deer", "rhino", "fox", "rabbit", "turtle", "tiger", "owl",
        "dragon", "shark", "panda", "bat", "lion", "guardian", "collector", "sentry", "emberguard", "moth"
    };
    public enum Bone { Pelvis, Chest, Head, LeftArm, LeftForearm, RightArm, RightForearm, LeftThigh, LeftShin, RightThigh, RightShin, Tail, LeftWing, RightWing }
    public static readonly int[] Parents = { -1, 0, 1, 1, 3, 1, 5, 0, 7, 0, 9, 0, 1, 1 };
    public static readonly Vector3[] Pivots = {
        new(0,.85f,0),new(0,1.05f,0),new(0,1.53f,.01f),
        new(-.3f,1.42f,0),new(-.39f,1.12f,.035f),new(.3f,1.42f,0),new(.39f,1.12f,.035f),
        new(-.16f,.84f,0),new(-.17f,.43f,.035f),new(.16f,.84f,0),new(.17f,.43f,.035f),
        new(0,.83f,-.15f),new(-.19f,1.42f,-.1f),new(.19f,1.42f,-.1f)
    };
    // Width, upper-body height and depth of each performer. Neutral coordinates and
    // animation bind poses undergo the same transform around the shared hip height.
    static readonly Vector3[] Builds={
        new(1,1,1),new(1.14f,1.035f,1.12f),new(.94f,.97f,.95f),new(.90f,1.096f,.92f),
        new(1.12f,1.005f,1.09f),new(.89f,.925f,.91f),new(.85f,.855f,.92f),new(1.035f,.88f,1.12f),
        new(1.07f,1.025f,.98f),new(.985f,.935f,1.035f),new(1.055f,1.078f,1.055f),new(1.05f,1.04f,1.105f),
        new(1.105f,.91f,1.12f),new(.91f,.90f,.875f),new(1.105f,1.055f,1.04f),
        Vector3.one,Vector3.one,Vector3.one,Vector3.one,Vector3.one
    };
    static Vector3 Fit(Vector3 rest,int index)
    {
        Vector3 size=Builds[index];
        float hip=Pivots[0].y;
        return new Vector3(rest.x*size.x,rest.y<=hip?rest.y:hip+(rest.y-hip)*size.y,rest.z*size.z);
    }
    public static Vector3 RigPivot(int index,int bone)
    {
        bool shoulder=bone==(int)Bone.LeftArm||bone==(int)Bone.RightArm;
        bool elbow=bone==(int)Bone.LeftForearm||bone==(int)Bone.RightForearm;
        if(shoulder||elbow)
        {
            // Neutral art-space centers measured on the character's independent arm.
            Vector3 pivot=index switch
            {
                0=>shoulder?new(.26637f,1.56812f,-.01106f):new(.37857f,1.32655f,.02199f),
                5=>shoulder?new(.13857f,1.48194f,-.00139f):new(.20180f,1.24252f,.02794f),
                9=>shoulder?new(.18590f,1.41519f,-.00681f):new(.27854f,1.15862f,.02280f),
                13=>shoulder?new(.12834f,1.35450f,-.00351f):new(.19165f,1.17765f,.02101f),
                19=>shoulder?new(.15243f,1.66180f,-.00479f):new(.20487f,1.40215f,.01996f),
                _=>Vector3.zero
            };
            if(pivot!=Vector3.zero)
            {
                if(bone==(int)Bone.LeftArm||bone==(int)Bone.LeftForearm)pivot.x=-pivot.x;
                return pivot;
            }
        }
        return Fit(Pivots[bone],index);
    }
    static readonly string[] Skin = { "647e91","80604e","b27b4c","b99566","889399","d46b37","e0d8c6","73947b","d88d45","8c7566","ae544a","628696","e6d9bc","766487","c59758","77868a","548482","98665e","8c655e","9b92bb" };
    static readonly string[] Trim = { "e2ece9","dfa985","eae1c5","dfceb0","d5d9cc","ffdeae","f0bcaf","cbd2a1","f7d6a0","f3d9a6","ebbb79","d9e4dd","efe2c3","d6b0bb","f2d19d","d6c4a1","d0c392","dcb196","e8c3a2","e6efd3" };
    static readonly string[] Light = { "7affeb","ffc477","f4ea95","b2ff87","a3edff","ffb362","9dffcb","bbec8f","ffcf72","b9ffff","ff9a50","93edff","e8e783","e6a8ff","ffe891","fff6b3","a2fff0","ffce8b","ffaa68","b9ffde" };
    enum Paint { Fur, Shade, Cream, Iron, Cloth, Brass, Light, Ink, Forewing, Hindwing, Linen, Leather }

    public static int Index(string key) => Mathf.Max(0, Array.IndexOf(Keys, key));
    public static Color Parse(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out var c); return c; }
    public static Color Highlight(int index) => Parse(Light[index]);
    public static Mesh Make(int index)
    {
        var b = new Builder(index);
        if (Keys[index] == "guardian" || Keys[index] == "emberguard") b.Warden(Keys[index] == "emberguard");
        else if (Keys[index] == "collector" || Keys[index] == "sentry") b.Construct(Keys[index] == "sentry");
        else b.Fighter(Keys[index]);
        return b.Mesh();
    }

    sealed partial class Builder
    {
        readonly int row;
        readonly List<Vector3> v = new();
        readonly List<int> tri = new();
        readonly List<Vector2> uv = new();
        readonly List<BoneWeight> weights = new();
        public Builder(int row) { this.row = row; }
        public Mesh Mesh()
        {
            var mesh = new Mesh { name = "Arena " + Keys[row] };
            for(int i=0;i<v.Count;i++)
            {
                float sy=v[i].y>Pivots[0].y?Builds[row].y:1;
                normals[i]=new Vector3(normals[i].x/Builds[row].x,normals[i].y/sy,normals[i].z/Builds[row].z).normalized;
                v[i]=Fit(v[i],row);
            }
            mesh.SetVertices(v);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(tri,0);
            mesh.boneWeights = weights.ToArray();
            var bind = new Matrix4x4[Pivots.Length];
            // This generator builds geometry around the original pattern pivots. Carved
            // production meshes receive their individually measured pivots in HeroSculptBake.
            for (int i=0;i<bind.Length;i++) bind[i]=Matrix4x4.Translate(-Fit(Pivots[i],row));
            mesh.bindposes=bind;
            mesh.SetNormals(normals);
            mesh.RecalculateBounds();
            return mesh;
        }

        public void Fighter(string k)
        {
            if(k=="moth") { Moonweaver(); return; }
            bool tank=k=="turtle"||k=="rhino"||k=="bear"||k=="lion"||k=="dragon";
            float bulk=tank?1.19f:k=="panda"?1.14f:k=="rabbit"||k=="bat"?.89f:1;
            if(k=="wolf"||k=="fox") CanidHead(k=="fox");
            else SpeciesHead(k,bulk);
            FieldUniform(k,bulk);
            for(int s=-1;s<=1;s+=2)
            {
                FieldLimbs(k,s,bulk);
                if(k=="dragon"||k=="bat"||k=="hawk"||k=="owl") Wing(s,k);
                if(k!="wolf") Weapon(s,k,s<0?Bone.LeftForearm:Bone.RightForearm);
            }
            if(k=="turtle")
            {
                Hull(Bone.Chest,Paint.Brass,new(0,1.19f,-.19f),new(.70f,.74f,.29f));
                Hull(Bone.Chest,Paint.Shade,new(0,1.21f,-.245f),new(.676f,.72f,.35f));
                for(int r=-1;r<=1;r++)
                    Hull(Bone.Chest,Paint.Fur,new(r*.171f,1.21f,-.411f+Mathf.Abs(r)*.045f),new(.202f,.36f,.052f),r*17f);
            }
            if(k=="shark") Fin(Bone.Chest,Paint.Fur,new(0,1.40f,-.18f),new(0,1.01f,-.19f),new(0,1.47f,-.54f),.058f);
            if(k=="dragon"||k=="wolf"||k=="fox"||k=="tiger"||k=="lion"||k=="shark") Tail(k);
            else if(k=="rabbit") Hull(Bone.Tail,Paint.Cream,new(0,.87f,-.208f),new(.172f,.170f,.167f));
        }
        // A stationary shrine colossus. Slab pauldrons, hanging greaves and a floating sigil mark its attackable axis.
        public void Warden(bool ember)
        {
            const Bone chest=Bone.Chest,head=Bone.Head,hips=Bone.Pelvis;
            Hull(hips,Paint.Iron,new(0,.77f,-.02f),new(.73f,.38f,.54f),sides:8);
            Hull(chest,Paint.Shade,new(0,1.15f,0),new(.97f,.66f,.64f),sides:8,top:.83f);
            Hull(chest,Paint.Iron,new(0,1.38f,.012f),new(1.06f,.32f,.67f),sides:8);
            Hull(chest,Paint.Brass,new(0,1.41f,.012f),new(1.063f,.085f,.675f),sides:8);
            Hull(head,Paint.Iron,new(0,1.72f,-.022f),new(.54f,.44f,.53f),sides:7,top:.54f);
            Hull(head,Paint.Shade,new(0,1.68f,.168f),new(.412f,.262f,.205f),sides:6,top:.78f);
            Hull(head,Paint.Cream,new(0,1.538f,.170f),new(.32f,.13f,.202f),sides:6,top:.61f);
            Fin(head,Paint.Brass,new(-.085f,1.866f,.12f),new(.085f,1.866f,.12f),new(0,1.64f,.32f),.044f);
            for(int i=0;i<8;i++)
            {
                float a=i*Mathf.PI/4,b=(i+1)*Mathf.PI/4;
                var start=new Vector3(.24f*Mathf.Sin(a),1.19f+.235f*Mathf.Cos(a),.324f);
                var end=new Vector3(.24f*Mathf.Sin(b),1.19f+.235f*Mathf.Cos(b),.324f);
                Rod(chest,Paint.Brass,start,end,.038f,.039f,5);
            }
            Hull(chest,Paint.Light,new(0,1.195f,.34f),new(.282f,.35f,.194f),sides:6,top:.19f);
            for(int s=-1;s<=1;s+=2)
            {
                Bone arm=s<0?Bone.LeftArm:Bone.RightArm,hand=s<0?Bone.LeftForearm:Bone.RightForearm;
                Bone leg=s<0?Bone.LeftThigh:Bone.RightThigh,shin=s<0?Bone.LeftShin:Bone.RightShin;
                Hull(leg,Paint.Iron,new(.251f*s,.64f,0),new(.355f,.49f,.415f),-s*5,7);
                Hull(shin,Paint.Cream,new(.28f*s,.30f,.02f),new(.386f,.48f,.429f),s*5,7);
                Hull(shin,Paint.Iron,new(.28f*s,.30f,.13f),new(.40f,.40f,.354f),s*5,7);
                Hull(shin,Paint.Brass,new(.282f*s,.41f,.103f),new(.411f,.074f,.389f),s*5,7);
                Hull(shin,Paint.Shade,new(.285f*s,.104f,.108f),new(.446f,.205f,.55f),sides:8);
                Hull(arm,Paint.Cloth,new(.475f*s,1.422f,0),new(.53f,.39f,.56f),-s*12,6);
                Hull(arm,Paint.Iron,new(.489f*s,1.485f,-.01f),new(.56f,.29f,.589f),-s*12,6);
                Hull(arm,Paint.Brass,new(.494f*s,1.454f,-.012f),new(.575f,.062f,.592f),-s*12,6);
                Rod(arm,Paint.Fur,new(.479f*s,1.40f,-.035f),new(.582f*s,1.02f,0),.164f,.15f,7);
                Hull(hand,Paint.Iron,new(.608f*s,.906f,.03f),new(.385f,.43f,.42f),s*8,7);
                Hull(hand,Paint.Brass,new(.603f*s,.958f,.029f),new(.391f,.083f,.423f),s*8,7);
                Hull(hand,Paint.Fur,new(.625f*s,.688f,.079f),new(.359f,.287f,.354f),s*8,6);
                for(int claw=0;claw<3;claw++)
                    Rod(hand,Paint.Cream,new(.625f*s+(claw-1)*.079f,.66f,.168f),new(.625f*s+(claw-1)*.084f,.532f,.235f),.039f,.01f,5);
                Rod(head,Paint.Light,new(.041f*s,1.733f,.271f),new(.192f*s,1.771f,.19f),.022f,.037f,5);
                Fin(head,Paint.Brass,new(.035f*s,1.763f,.269f),new(.197f*s,1.741f,.215f),new(.297f*s,1.91f,-.025f),.051f);
                Fin(hips,Paint.Cloth,new(.029f*s,.89f,.27f),new(.324f*s,.86f,.15f),new(.243f*s,.46f,.301f),.036f);
                if(ember)
                {
                    Rod(head,Paint.Cream,new(.148f*s,1.565f,.22f),new(.27f*s,1.79f,.363f),.07f,.005f,7);
                    Rod(arm,Paint.Cream,new(.525f*s,1.54f,-.041f),new(.779f*s,1.87f,-.11f),.114f,.003f,6);
                    Fin(chest,Paint.Cloth,new(.21f*s,1.48f,-.22f),new(.50f*s,1.35f,-.20f),new(.57f*s,.59f,-.38f),.05f);
                    Rod(head,Paint.Brass,new(.185f*s,1.86f,-.059f),new(.382f*s,2.07f,-.13f),.067f,.002f,5);
                }
                else
                {
                    Vector3 a=new(.22f*s,1.68f,-.21f),b=new(.402f*s,1.89f,-.22f),c=new(.344f*s,2.096f,-.22f);
                    Rod(head,Paint.Brass,a,b,.052f,.061f,5); Rod(head,Paint.Cream,b,c,.061f,.047f,5);
                    Rod(head,Paint.Brass,c,new(.073f*s,2.181f,-.22f),.047f,.031f,5);
                    Hull(arm,Paint.Cream,new(.53f*s,1.673f,-.059f),new(.283f,.24f,.30f),-s*22,6);
                    Fin(head,Paint.Cream,new(.15f*s,1.68f,.15f),new(.25f*s,1.77f,.085f),new(.29f*s,1.486f,.125f),.038f);
                }
            }
        }
        void Tail(string k)
        {
            bool bushy=k=="fox"||k=="wolf";
            float x=k=="fox"?.13f:0f;
            Vector3 a=new(0,.84f,-.12f),b=new(x*.5f,.70f,-.40f),c=new(x,k=="fox"?.96f:.67f,-.65f);
            Vector3 end=new(x*1.13f,c.y+(bushy?.26f:.11f),bushy?-.89f:-.81f);
            Vector3 Spine(float h) => Cubic(a,b+Vector3.down*.16f,c+Vector3.back*.11f,end,h);
            Vector3 Sample(float u,float h)
            {
                float radius=bushy
                    ? Mathf.Lerp(.065f,.006f,h)+(k=="fox"?.196f:.167f)*Mathf.Pow(Mathf.Max(0,Mathf.Sin(Mathf.PI*h)),1.16f)
                    : Mathf.Lerp(.071f,.004f,h);
                Vector3 forward=(Spine(Mathf.Min(1,h+.001f))-Spine(Mathf.Max(0,h-.001f))).normalized;
                Vector3 horizontal=Vector3.Cross(forward,Vector3.up).normalized;
                Vector3 vertical=Vector3.Cross(horizontal,forward);
                return Spine(h)+radius*(horizontal*Mathf.Cos(u*Turn)+vertical*Mathf.Sin(u*Turn)*1.16f);
            }
            for(int band=0;band<2;band++)
            {
                float start=band==0?0f:.72f,stop=band==0?.72f:1f;
                Loft(Bone.Tail,band==0?Paint.Fur:k=="shark"?Paint.Shade:Paint.Cream,16,band==0?10:5,
                    h=>Spine(Mathf.Lerp(start,stop,h)),(u,h)=>Sample(u,Mathf.Lerp(start,stop,h)));
            }
            if(k=="shark") Fin(Bone.Tail,Paint.Shade,c,new(0,.89f,-.88f),new(0,.5f,-.80f),.039f);
        }
        void Wing(int s,string k)
        {
            var w=s<0?Bone.LeftWing:Bone.RightWing;
            Vector3 a=new(.18f*s,1.45f,-.13f),b=new(.43f*s,1.54f,-.22f);
            Rod(w,Paint.Iron,a,b,.065f,.045f);
            bool feather=k=="hawk"||k=="owl"; int count=feather?5:3;
            for(int i=0;i<count;i++) {
                Vector3 edge=new((.43f+i*.049f)*s,1.58f-.046f*i,-.23f-i*.036f);
                Vector3 tip=new((.36f+i*(k=="hawk"?.125f:.079f))*s,.90f+i*.068f,-.39f-i*.055f);
                if(feather) Fin(w,i%2==0?Paint.Cream:Paint.Shade,a,edge,tip,.027f);
                else {
                    Vector3 finger=new((.57f+i*.085f)*s,1.56f-i*.055f,-.31f-i*.065f);
                    Rod(w,Paint.Iron,b,finger,.032f,.012f);
                    Fin(w,Paint.Shade,b,finger,tip,.023f);
                }
            }
        }
        void Weapon(int s,string k,Bone hand)
        {
            Vector3 grip=new(.41f*s,.89f,.14f);
            if(k=="wolf"||k=="bear"||k=="rhino"||k=="dragon") {
                Hull(hand,Paint.Iron,grip+new Vector3(.022f*s,0,.061f),new(.255f,.245f,.274f),s*8,7);
                for(int i=0;i<3;i++) {
                    Vector3 start=grip+new Vector3((i-1)*.065f,.027f,.155f);
                    Rod(hand,i==1?Paint.Light:Paint.Brass,start,start+new Vector3((i-1)*.014f,-.026f,k=="wolf"?.23f:.095f),.029f,.002f);
                }
                if(k=="bear"&&s<0) Shield(hand,s);
                return;
            }
            if(k=="tiger"||k=="shark"||k=="lion") {
                if(s<0 && k=="lion") { Shield(hand,s);return; }
                if(s<0 && k!="tiger") return;
                var basePt=grip+Vector3.forward*.135f;
                Rod(hand,Paint.Brass,basePt+Vector3.left*.143f,basePt+Vector3.right*.143f,.029f,.041f);
                Fin(hand,Paint.Cream,basePt+Vector3.left*.067f,basePt+Vector3.right*.078f,basePt+new Vector3(.09f*s,.095f,.65f),.039f);
                return;
            }
            if(k=="turtle"&&s<0) { Shield(hand,s);return; }
            if(s<0)return;
            if(k=="hawk"||k=="owl") {
                Hull(hand,Paint.Iron,grip+new Vector3(0,.095f,.21f),new(.13f,.17f,.63f));
                Rod(hand,Paint.Brass,grip+new Vector3(0,.13f,.42f),grip+new Vector3(0,.13f,.68f),.058f,.052f,8);
                Hull(hand,Paint.Light,grip+new Vector3(0,.19f,.21f),new(.055f,.068f,.18f));
                if(k=="owl") Rod(hand,Paint.Iron,grip+new Vector3(-.235f,.1f,.36f),grip+new Vector3(.235f,.1f,.36f),.031f,.031f);
            } else if(k=="deer"||k=="panda"||k=="turtle") {
                var a=grip+new Vector3(0,-.58f,-.16f);var b=grip+new Vector3(0,.75f,.20f);
                Rod(hand,Paint.Brass,a,b,.031f,.028f,7);
                Rod(hand,Paint.Cream,b+Vector3.down*.13f,b+new Vector3(.094f,.08f,0),.042f,.012f);
                Hull(hand,Paint.Light,b+Vector3.up*.079f,new(.102f,.18f,.10f),sides:5,top:.19f);
            } else {
                var focus=grip+new Vector3(0,0,.09f);
                Hull(hand,Paint.Brass,focus,new(.20f,.105f,.20f));
                Hull(hand,Paint.Light,focus+Vector3.up*.075f,new(.139f,.18f,.139f),sides:6,top:.42f);
            }
        }
        void Shield(Bone hand,int s)
        {
            Vector3 c=new(s*.48f,1.045f,.19f);
            Hull(hand,Paint.Brass,c,new(.14f,.57f,.44f),s*9,8);
            Hull(hand,Paint.Cloth,c+new Vector3(s*.06f,.01f,0),new(.115f,.5f,.38f),s*9,8);
            Hull(hand,Paint.Light,c+new Vector3(s*.10f,.03f,0),new(.074f,.16f,.14f),s*9,6);
        }
        public void Construct(bool sentry)
        {
            var body=Bone.Chest;
            Hull(body,Paint.Brass,new(0,1.06f,0),new(.68f,.52f,.64f),sides:8);
            Hull(body,Paint.Iron,new(0,1.14f,0),new(.71f,.39f,.65f),sides:8);
            Hull(body,Paint.Cloth,new(0,1.25f,0),new(.62f,.17f,.59f),sides:8);
            Hull(Bone.Head,Paint.Light,new(0,1.39f,0),new(.31f,.41f,.31f),sides:6,top:.14f);
            for(int s=-1;s<=1;s+=2) for(int d=-1;d<=1;d+=2) {
                Bone leg=s<0?Bone.LeftThigh:Bone.RightThigh;
                Vector3 root=new(s*.23f,1.03f,d*.16f), elbow=new(s*.42f,.91f,d*.33f),toe=new(s*.44f,.65f,d*.38f);
                Rod(leg,Paint.Brass,root,elbow,.071f,.048f);
                Rod(leg,Paint.Iron,elbow,toe,.065f,.013f);
                if(!sentry) Fin(body,Paint.Cream,root,root+new Vector3(s*.16f,.25f,0),new(s*.22f,1.65f,d*.16f),.034f);
            }
            if(sentry) for(int s=-1;s<=1;s+=2) {
                Vector3 a=new(s*.205f,1.20f,.16f),b=new(s*.205f,1.22f,.51f);
                Rod(body,Paint.Brass,a,b,.092f,.08f,8); Rod(body,Paint.Light,b,b+Vector3.forward*.01f,.05f,.048f,6);
            }
        }
    }
}




