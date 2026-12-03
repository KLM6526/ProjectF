using System;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

// The layout follows the matching actor movement on either side of each insert.
internal sealed class ThreefoldDrawings : IDisposable
{
    readonly Material lens;
    readonly Texture2D[] cels=new Texture2D[3];
    public ThreefoldDrawings()
    {
        const string directory="Assets/_Project/Art/Cinematics/Threefold/";
        lens=new Material(AssetDatabase.LoadAssetAtPath<Shader>(directory+"ThreefoldCel.shader"));
        string[] names={"Wolf","Fox","Owl"};
        for(int i=0;i<cels.Length;i++)
            cels[i]=AssetDatabase.LoadAssetAtPath<Texture2D>(directory+names[i]+" closeup.png");
    }
    public bool Sample(float time,RenderTexture output)
    {
        if(time>=4.42f && time<5.38f)return Cut(0,time,4.42f,4.79f,5.12f,5.24f,5.38f,output);
        if(time>=9.45f && time<10.07f)return Cut(1,time,9.45f,9.64f,9.86f,9.98f,10.07f,output);
        if(time>=17.79f && time<19.07f)return Cut(2,time,17.79f,18.18f,18.75f,18.90f,19.07f,output);
        return false;
    }
    bool Cut(int actor,float t,float start,float lift,float hit,float follow,float end,RenderTexture output)
    {
        if(!cels[actor])throw new InvalidOperationException("Missing expression sheet "+actor);
        int pose=t<lift?0:t<hit?1:t<follow?2:3;
        float progress=Mathf.InverseLerp(start,end,t);
        lens.SetVector("_Framing",new Vector4(pose%2,1-pose/2,progress,actor==1?-1:1));
        lens.SetFloat("_Strike",Mathf.Exp(-Mathf.Abs(t-hit)*27));
        Graphics.Blit(cels[actor],output,lens);
        return true;
    }
    public void Dispose()=>Object.DestroyImmediate(lens);
}
