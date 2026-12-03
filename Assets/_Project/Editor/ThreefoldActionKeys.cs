using UnityEngine;
using Bone=ArenaFighterModel.Bone;
using FilmRole=ThreefoldRaidMotion.Role;

// Fight-specific keyed poses. The silhouette, lead hand, planted foot and counterweight
// change on contact; sampling is independent of the renderer's real-time frame rate.
internal static class ThreefoldActionKeys
{
    static float E(float a,float b,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,t));
    static float Window(float t,float a,float b,float c,float d)=>E(a,b,t)*(1-E(c,d,t));

    public static float ActionClock(float t)
    {
        foreach(float hit in Marks)
        {
            float d=t-hit;
            if(d<-.38f || d>.36f)continue;
            // Four frames of contact at 30 fps. The preceding swing accelerates and the
            // follow-through recovers the lost time before the next approach.
            if(d<-.065f)return hit+Mathf.Lerp(-.38f,0,Mathf.Pow(Mathf.InverseLerp(-.38f,-.065f,d),1.34f));
            if(d<=.065f)return hit;
            return hit+Mathf.Lerp(0,.36f,Mathf.Pow(Mathf.InverseLerp(.065f,.36f,d),.82f));
        }
        return t;
    }
    static readonly float[] Marks={5.15f,7,10.9f,11.65f,14.6f,18.75f,24.55f};

    public static void Apply(FilmRole role,float t,Transform[] j)
    {
        void To(Bone b,Vector3 angles,float w)
        {var bone=j[(int)b];bone.localRotation=Quaternion.Slerp(bone.localRotation,Quaternion.Euler(angles),Mathf.Clamp01(w));}
        void Strike(float contact,float side,bool overhead)
        {
            bool right=side>0; Bone arm=right?Bone.RightArm:Bone.LeftArm,fore=right?Bone.RightForearm:Bone.LeftForearm;
            Bone other=right?Bone.LeftArm:Bone.RightArm,otherFore=right?Bone.LeftForearm:Bone.RightForearm;
            Bone lead=right?Bone.LeftThigh:Bone.RightThigh,knee=right?Bone.LeftShin:Bone.RightShin;
            float w=Window(t,contact-.84f,contact-.48f,contact-.17f,contact-.015f);
            float blow=Window(t,contact-.20f,contact,contact+.105f,contact+.43f);
            float settle=Window(t,contact+.15f,contact+.35f,contact+.49f,contact+.75f);
            To(Bone.Chest,new Vector3(-12,side*-48,side*19),w);
            To(Bone.Head,new Vector3(9,side*29,side*-13),w);
            To(arm,new Vector3(overhead?-145:21,-25*side,side*(overhead?32:78)),w);
            To(fore,new Vector3(-81,-7*side,0),w);
            To(other,new Vector3(-65,side*35,-side*17),w);
            To(lead,new Vector3(-51,side*5,-side*18),w);To(knee,new Vector3(78,0,0),w);
            To(Bone.Chest,new Vector3(24,side*50,-side*16),blow);
            To(Bone.Head,new Vector3(-15,-side*34,side*10),blow);
            To(arm,new Vector3(overhead?-55:-99,side*26,-side*23),blow);
            To(fore,new Vector3(-12,0,side*5),blow);
            To(other,new Vector3(29,-side*28,-side*58),blow);
            To(otherFore,new Vector3(-42,0,-side*10),blow);
            To(lead,new Vector3(-52,side*9,side*-16),blow);
            To(knee,new Vector3(35,0,0),blow);
            To(Bone.Tail,new Vector3(23,-side*54,side*11),blow);
            To(Bone.Chest,new Vector3(17,side*32,side*-10),settle);
            To(arm,new Vector3(-32,side*24,-side*32),settle);
        }
        if(role==FilmRole.Wolf)
        {
            float hold=Window(t,4.11f,4.53f,4.95f,5.29f);
            To(Bone.Chest,new Vector3(19,-24,12),hold);
            To(Bone.LeftArm,new Vector3(-91,20,-24),hold);To(Bone.LeftForearm,new Vector3(-75,0,15),hold);
            To(Bone.RightArm,new Vector3(-68,-19,29),hold);To(Bone.RightForearm,new Vector3(-92,-9,-10),hold);
            Strike(7,1,false);Strike(24.55f,-1,true);
        }
        if(role==FilmRole.Fox)
        {
            float tuck=Window(t,8.41f,8.6f,9.12f,9.49f);
            To(Bone.LeftThigh,new Vector3(-77,0,-19),tuck);
            To(Bone.RightThigh,new Vector3(-48,0,23),tuck);
            To(Bone.LeftShin,new Vector3(104,0,0),tuck);To(Bone.RightShin,new Vector3(80,0,0),tuck);
            To(Bone.Chest,new Vector3(22,-20,8),tuck);To(Bone.Tail,new Vector3(-8,-48,12),tuck);
            Strike(10.9f,1,false);Strike(11.65f,-1,false);Strike(24.55f,1,false);
        }
        if(role==FilmRole.Owl)
        {
            float ward=Window(t,13.08f,14.50f,15.76f,16.69f);
            To(Bone.Chest,new Vector3(-10,9,0),ward);
            To(Bone.LeftArm,new Vector3(-62,-14,-63),ward);To(Bone.RightArm,new Vector3(-64,16,69),ward);
            To(Bone.LeftForearm,new Vector3(-24,0,-11),ward);To(Bone.RightForearm,new Vector3(-29,0,14),ward);
            To(Bone.LeftWing,new Vector3(-18,37,-40),ward);To(Bone.RightWing,new Vector3(-18,-37,40),ward);
            foreach(float release in OwlShots)
            {
                float brace=Window(t,release-.76f,release-.27f,release+.18f,release+.51f);
                float recoil=Window(t,release-.01f,release+.035f,release+.07f,release+.19f);
                To(Bone.Chest,new Vector3(6-7*recoil,12,-3),brace);
                To(Bone.Head,new Vector3(4, -11,3),brace);
                // Grip and fore-end stay planted on the same stock, including recoil.
                // The paired hand targets are solved after torso movement by ThreefoldDuel.
                To(Bone.LeftArm,new Vector3(-56,-17,-13),brace);
                To(Bone.RightArm,new Vector3(-47,14,15),brace);
            }
        }
    }
    internal static readonly float[] OwlShots={18.75f,23.86f};
}
