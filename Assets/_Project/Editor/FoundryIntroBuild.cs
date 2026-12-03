using UnityEditor;
using UnityEngine;

public static class FoundryIntroBuild
{
    public static void Install(GameObject venue)
    {
        var sequence=venue.AddComponent<FoundryIntro>();
        var altar=GuardianArenaMap.WardenAltar;
        sequence.shots=new[]{
            Shot("Approach the crown",2.45f,
                new Vector3(-44,25,-78),new Vector3(-32,19,-64),new Vector3(-19,15,-52),
                new Vector3(11,4,8),new Vector3(17,5,6),new Vector3(28,6,5)),
            Shot("Coil ignition",2.05f,
                altar+new Vector3(-17,1.9f,-6),altar+new Vector3(-15,2.4f,-4.5f),altar+new Vector3(-13.3f,3,-3),
                altar+new Vector3(-5,2.2f,-2),altar+new Vector3(-3.3f,3.5f,-1),altar+new Vector3(-1,5.6f,0)),
            Shot("Awaken the furnace",2.9f,
                altar+new Vector3(-24,3.7f,-14),altar+new Vector3(-24,4.8f,-10),altar+new Vector3(-24,5.2f,-6.5f),
                altar+new Vector3(0,5.6f,0),altar+new Vector3(0,6.3f,0),altar+new Vector3(0,6.6f,0))
        };
        sequence.titleFont=AssetDatabase.LoadAssetAtPath<Font>("Assets/_Project/Art/UI/Fonts/DoHyeon-Regular.ttf");
        sequence.overture=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Art/Audio/GuardianArena/BGM_Foundry_Overture.wav");
        if(!sequence.overture || !sequence.titleFont) throw new System.Exception("Intro audio or typeface missing");
    }

    static AnimationClip Shot(string name,float duration,Vector3 p0,Vector3 p1,Vector3 p2,Vector3 t0,Vector3 t1,Vector3 t2)
    {
        string path=TempestFoundryBuild.Art+"/"+name+".anim";
        var clip=AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        bool create=!clip;
        if(create) clip=new AnimationClip {name=name,frameRate=30};
        else clip.ClearCurves();
        Quaternion q0=Quaternion.LookRotation(t0-p0),q1=Quaternion.LookRotation(t1-p1),q2=Quaternion.LookRotation(t2-p2);
        void Curve(string field,float a,float b,float c)
        {
            float m=(b-a)/(duration*.5f), n=(c-b)/(duration*.5f);
            var curve=new AnimationCurve(new Keyframe(0,a,m,m),new Keyframe(duration*.5f,b,(m+n)*.5f,(m+n)*.5f),
                new Keyframe(duration,c,n,n));
            AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve("",typeof(Transform),field),curve);
        }
        Curve("m_LocalPosition.x",p0.x,p1.x,p2.x); Curve("m_LocalPosition.y",p0.y,p1.y,p2.y);
        Curve("m_LocalPosition.z",p0.z,p1.z,p2.z);
        Curve("m_LocalRotation.x",q0.x,q1.x,q2.x); Curve("m_LocalRotation.y",q0.y,q1.y,q2.y);
        Curve("m_LocalRotation.z",q0.z,q1.z,q2.z); Curve("m_LocalRotation.w",q0.w,q1.w,q2.w);
        clip.EnsureQuaternionContinuity();
        if(create) AssetDatabase.CreateAsset(clip,path); else EditorUtility.SetDirty(clip);
        return clip;
    }
}
