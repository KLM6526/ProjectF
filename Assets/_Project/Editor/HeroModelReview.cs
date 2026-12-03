using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;

// The same saved mesh, skin, brushwork and action clips used in a live match.
public static class HeroModelReview
{
    public static void Before()=>Capture("Before");
    public static void After()=>Capture("After");

    public static void BakeAndInspect()
    {
        ArenaFighterArtBake.Bake();
        After();
    }

    static void Capture(string revision)
    {
        var directory="Builds/CharacterReview/"+revision;
        Directory.CreateDirectory(directory);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var library=AssetDatabase.LoadAssetAtPath<ArenaFighterLibrary>(
            "Assets/_Project/Art/Characters/ArenaFigures/ArenaFighterLibrary.asset");
        var sun=new GameObject("Studio key").AddComponent<Light>();
        sun.type=LightType.Directional;sun.intensity=1.15f;
        sun.color=new Color(1,.95f,.87f);sun.transform.rotation=Quaternion.Euler(42,-138,0);
        RenderSettings.sun=sun;
        var camera=new GameObject("Studio camera").AddComponent<Camera>();
        camera.enabled=false;camera.orthographic=true;camera.nearClipPlane=.1f;
        camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.24f,.27f,.30f);
        var rt=RenderTexture.GetTemporary(560,680,24,RenderTextureFormat.ARGB32);
        var image=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        var prev=RenderTexture.active;camera.targetTexture=rt;
        bool asyncShaders=ShaderUtil.allowAsyncCompilation;ShaderUtil.allowAsyncCompilation=false;
        try
        {
            foreach(var key in new[]{"wolf","fox","owl","hawk"})
            {
                int id=ArenaFighterModel.Index(key);var mesh=library.models[id];
                var subject=new GameObject(key);var joints=new Transform[mesh.bindposes.Length];
                try
                {
                    var bind=mesh.bindposes;
                    for(int i=0;i<bind.Length;i++)
                    {
                        int parent=ArenaFighterModel.Parents[i];var j=joints[i]=new GameObject(((ArenaFighterModel.Bone)i).ToString()).transform;
                        j.SetParent(parent<0?subject.transform:joints[parent],false);
                        var pivot=bind[i].inverse.MultiplyPoint3x4(Vector3.zero);
                        j.localPosition=parent<0?pivot:pivot-bind[parent].inverse.MultiplyPoint3x4(Vector3.zero);
                    }
                    var skin=subject.AddComponent<SkinnedMeshRenderer>();skin.sharedMesh=mesh;
                    skin.sharedMaterial=library.MaterialFor(id,0);skin.rootBone=joints[0];skin.bones=joints;
                    skin.quality=SkinQuality.Bone4;skin.updateWhenOffscreen=true;
                    var center=mesh.bounds.center;
                    void Shot(string name,Vector3 ray,Vector3 focus,float size)
                    {
                        camera.transform.SetPositionAndRotation(focus+ray.normalized*5,Quaternion.LookRotation(-ray.normalized));
                        camera.orthographicSize=size;camera.Render();RenderTexture.active=rt;
                        image.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);image.Apply();
                        bool textureProof=name.StartsWith("texture-")||name.StartsWith("finish-");
                        string file=key+"-"+name+(textureProof?".png":".jpg");
                        File.WriteAllBytes(Path.Combine(directory,file),textureProof?image.EncodeToPNG():image.EncodeToJPG(95));
                    }
                    Shot("front",new Vector3(.40f,.12f,1),center,1.23f);
                    Shot("profile",new Vector3(-1,.07f,.40f),center,1.23f);
                    Shot("face",new Vector3(-.61f,.08f,1),new Vector3(0,mesh.bounds.max.y-.31f,.035f),.46f);
                    if(revision=="After")Shot("straight-face",Vector3.forward,new Vector3(0,mesh.bounds.max.y-.31f,.035f),.46f);
                    if(revision=="After"&&skin.sharedMaterial.GetTexture("_BumpMap"))
                    {
                        var originalLight=sun.transform.rotation;
                        var chest=joints[(int)ArenaFighterModel.Bone.Chest].position;
                        var shoulder=joints[(int)ArenaFighterModel.Bone.RightArm].position;
                        var focus=Vector3.Lerp(shoulder,chest,.19f)+new Vector3(-.015f,.058f,.07f);
                        var eye=new Vector3(.61f,.10f,1);
                        var block=new MaterialPropertyBlock();
                        try
                        {
                            sun.transform.rotation=Quaternion.LookRotation(new Vector3(-.94f,-.23f,-.34f));
                            Shot("texture-right",eye,focus,.26f);
                            block.SetFloat("_BumpScale",0);skin.SetPropertyBlock(block);
                            Shot("texture-flat",eye,focus,.26f);
                            skin.SetPropertyBlock(null);
                            sun.transform.rotation=Quaternion.LookRotation(new Vector3(.94f,-.23f,-.34f));
                            Shot("texture-left",eye,focus,.26f);
                            var cuff=joints[(int)ArenaFighterModel.Bone.RightForearm].position+new Vector3(.045f,-.17f,.042f);
                            var cuffView=new Vector3(.79f,.13f,1);
                            Shot("finish-left",cuffView,cuff,.15f);
                            sun.transform.rotation=Quaternion.LookRotation(new Vector3(-.94f,-.23f,-.34f));
                            Shot("finish-right",cuffView,cuff,.15f);
                        }
                        finally {skin.SetPropertyBlock(null);sun.transform.rotation=originalLight;}
                    }
                    var move=key=="owl"?(revision=="Before"?ArenaFighterMotion.Move.Shot:ArenaFighterMotion.Move.OwlShot):
                        key=="hawk"&&revision=="After"?ArenaFighterMotion.Move.HawkShot:ArenaFighterMotion.Move.HookL;
                    var clip=library.motions[(int)move];
                    clip.SampleAnimation(subject,.31f*clip.length);
                    var posed=new Mesh();
                    try
                    {
                        skin.BakeMesh(posed);
                        var posedObject=new GameObject("Sampled battle posture");
                        posedObject.transform.SetParent(subject.transform,false);
                        posedObject.AddComponent<MeshFilter>().sharedMesh=posed;
                        posedObject.AddComponent<MeshRenderer>().sharedMaterial=skin.sharedMaterial;
                        skin.enabled=false;
                        Shot("action",new Vector3(.62f,.22f,1),center,1.32f);
                        Shot("back",new Vector3(-.50f,.11f,-1),center,1.32f);
                        if(revision=="After")
                        {
                            if(key=="owl")Shot("firing-profile",new Vector3(-1,.16f,.43f),
                                new Vector3(0,1.22f,.10f),.68f);
                            var region=mesh.uv2;
                            var weights=mesh.boneWeights;
                            var points=posed.vertices;
                            Bounds detail=default;bool started=false;
                            for(int i=0;i<region.Length;i++)
                            {
                                if(region[i].x<.5f||weights[i].boneIndex0!=(int)ArenaFighterModel.Bone.RightForearm)continue;
                                if(started) detail.Encapsulate(points[i]);
                                else {detail=new Bounds(points[i],Vector3.zero);started=true;}
                            }
                            if(!started)throw new InvalidDataException(key+" is missing its right-hand equipment");
                            var palm=detail.center;
                            var lamp=new GameObject("Equipment studio fill").AddComponent<Light>();
                            try
                            {
                                lamp.type=LightType.Point;lamp.color=new Color(.82f,.92f,1);
                                lamp.range=3;lamp.intensity=2;
                                lamp.transform.position=palm+new Vector3(-.64f,.38f,.82f);
                                Shot("equipment",new Vector3(.72f,.20f,1),palm,Mathf.Max(.22f,detail.extents.magnitude*1.38f));
                            }
                            finally {Object.DestroyImmediate(lamp.gameObject);}
                        }
                    }
                    finally { Object.DestroyImmediate(posed); }
                }
                finally { Object.DestroyImmediate(subject); }
            }
        }
        finally
        {
            ShaderUtil.allowAsyncCompilation=asyncShaders;camera.targetTexture=null;RenderTexture.active=prev;
            RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(image);
        }
        Debug.Log("[HERO REVIEW] Rendered game models and sampled poses to "+directory);
    }
}
