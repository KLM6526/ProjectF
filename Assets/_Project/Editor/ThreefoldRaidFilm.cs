using System;
using System.IO;
using Unity.Collections;
using UnityEditor;
using UnityEditor.Media;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

// Independent cinematic stage in the production scene. No staging is saved into a match.
public static class ThreefoldRaidFilm
{
    const string Folder="Builds/Cinematics";
    const int Width=1920,Height=1080,Fps=30,FrameCount=30*Fps,AudioRate=44100;
    static readonly int[] Stills={33,89,140,154,171,187,205,210,265,296,326,350,405,450,553,563,575,655,715,717,729,737,747,800,859};
    public static void Render() => Produce(false);
    public static void Proof() => Produce(true);

    static void Produce(bool proof)
    {
        EditorSceneManager.OpenScene(TempestFoundryBuild.ScenePath);
        var saved=AssetDatabase.LoadAssetAtPath<ArenaFighterLibrary>("Assets/_Project/Art/Characters/ArenaFigures/ArenaFighterLibrary.asset");
        var art=Object.Instantiate(saved);
        art.models=(Mesh[])saved.models.Clone();
        art.tideFigures=new Material[art.models.Length];
        foreach(var key in new[]{"wolf","fox","owl"})
        {
            int id=ArenaFighterModel.Index(key);
            art.models[id]=HeroSculptBake.Load(id,out art.tideFigures[id],out _);
            if(!art.models[id] || !art.tideFigures[id])
                throw new InvalidDataException("Missing final sculpt and unique painted material for "+key);
        }
        var boss=Object.FindAnyObjectByType<TempestWarden>(FindObjectsInactive.Include);
        var origin=boss.transform.position;
        boss.gameObject.SetActive(true);boss.model.gameObject.SetActive(true);
        boss.model.localRotation=Quaternion.identity;
        var stage=new GameObject("삼중 공명 • raid film staging");
        var team=new[]{
            new ThreefoldRaidMotion(ThreefoldRaidMotion.Role.Wolf,stage.transform,origin,art),
            new ThreefoldRaidMotion(ThreefoldRaidMotion.Role.Fox,stage.transform,origin,art),
            new ThreefoldRaidMotion(ThreefoldRaidMotion.Role.Owl,stage.transform,origin,art)};
        var celFinish=new Material[team.Length];
        var celShader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Art/Cinematics/Threefold/ThreefoldHeroInk.shader");
        for(int i=0;i<team.Length;i++)
        {
            var skin=team[i].Body.GetComponent<SkinnedMeshRenderer>();
            var pigment=skin.sharedMaterial.GetTexture("_BaseMap");
            celFinish[i]=new Material(celShader);celFinish[i].SetTexture("_BaseMap",pigment);
            skin.sharedMaterial=celFinish[i];
        }
        using var night=new ThreefoldNightStage(stage.transform,boss.transform,origin);
        using var duel=new ThreefoldDuel(stage.transform,origin,team);
        using var effects=new ThreefoldRaidEffects(stage.transform);
        using var impacts=new ThreefoldClashEffects(stage.transform);
        using var drawings=new ThreefoldDrawings();
        var camera=new GameObject("Raid cinema lens").AddComponent<Camera>();
        camera.transform.SetParent(stage.transform,false);
        camera.enabled=false;camera.clearFlags=CameraClearFlags.Skybox;camera.nearClipPlane=.12f;camera.farClipPlane=560;
        camera.allowHDR=true; camera.allowMSAA=true;
        camera.GetUniversalAdditionalCameraData().renderPostProcessing=true;
        var volume=stage.AddComponent<Volume>();volume.isGlobal=true;volume.priority=50;
        var profile=ScriptableObject.CreateInstance<VolumeProfile>();volume.sharedProfile=profile;
        var bloom=profile.Add<Bloom>();bloom.intensity.Override(.27f);bloom.threshold.Override(.97f);bloom.scatter.Override(.65f);
        var grading=profile.Add<ColorAdjustments>();grading.contrast.Override(9);grading.saturation.Override(7);
        var rim=new GameObject("Cool arc backlight").AddComponent<Light>();rim.transform.SetParent(stage.transform,false);
        rim.type=LightType.Point;rim.range=23;rim.color=new Color(.29f,.78f,1);rim.intensity=7;
        var teamFill=new GameObject("Amber bounce").AddComponent<Light>();teamFill.transform.SetParent(stage.transform,false);
        teamFill.type=LightType.Point;teamFill.range=17;teamFill.intensity=5;teamFill.color=new Color(1,.72f,.44f);
        var coilA=boss.model.Find("Left grounding coil");var coilB=boss.model.Find("Right grounding coil");
        var review=Path.Combine(Folder,"Review");Directory.CreateDirectory(review);
        var target=new RenderTexture(Width,Height,24,RenderTextureFormat.ARGB32) {antiAliasing=1};
        target.Create(); camera.targetTexture=target;
        var graded=new RenderTexture(Width,Height,0,RenderTextureFormat.ARGB32);
        graded.Create();
        var lens=new Material(AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Art/Cinematics/Threefold/ThreefoldLens.shader"));
        var texture=new Texture2D(Width,Height,TextureFormat.RGBA32,false);
        var previous=RenderTexture.active;
        bool previousAsyncShaders=ShaderUtil.allowAsyncCompilation;
        ShaderUtil.allowAsyncCompilation=false;
        var result=Path.GetFullPath(Path.Combine(Folder,"ProjectF_Threefold_Raid.mp4"));
        try
        {
            void Draw(int frame)
            {
                float t=(float)frame/Fps;
                float actionClock=ThreefoldActionKeys.ActionClock(t);
                foreach(var hero in team)hero.Sample(actionClock);
                PoseBoss(boss,actionClock);
                duel.Sample(t);
                coilA.gameObject.SetActive(t<7.10f);coilB.gameObject.SetActive(t<11.75f);
                Vector3 core=boss.iris.TransformPoint(new Vector3(0,0,.52f));
                var wolf=team[0].Position;var fox=team[1].Position;var owl=team[2].Position;
                night.Contact(wolf,fox,owl);
                effects.Sample(t,wolf,fox,owl,coilA.position,coilB.position,core,duel.OwlMuzzle);
                impacts.Sample(t,origin,duel.Contact,duel.Beat,duel.Side,duel.Active);
                rim.transform.position=origin+new Vector3(-5.5f,4.6f,3.8f);
                teamFill.transform.position=(wolf+fox+owl)/3f+new Vector3(3,3,2);
                PlaceCamera(camera,t,origin,wolf-origin,fox-origin,owl-origin,core-origin);
                if(duel.Active) FrameExchange(camera,t,duel.Contact,duel.Beat,wolf,fox,owl);
                if(t>=23.69f&&t<24.04f)
                {
                    var shoulder=owl+Vector3.up*1.40f;
                    var eye=shoulder+new Vector3(-2.57f,.43f,-1.35f);
                    var aim=Vector3.Lerp(shoulder,duel.OwlMuzzle,.44f);
                    camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye,Vector3.up));
                    camera.fieldOfView=41;
                }
                camera.Render();
                float Accent(float when,float before,float after) =>
                    S(when-before,when,t)*(1-S(when,when+after,t));
                float rush=Accent(5.15f,.39f,.16f)+Accent(7,.43f,.16f)+Accent(8.87f,.28f,.30f)
                    +Accent(10.9f,.33f,.16f)+Accent(11.65f,.37f,.18f)+Accent(19.16f,.42f,.16f)+Accent(24.55f,1.1f,.42f);
                float contact=Accent(7,.045f,.093f)*.79f+Accent(11.65f,.05f,.096f)*.8f+Accent(24.56f,.066f,.147f);
                lens.SetFloat("_Rush",rush); lens.SetFloat("_Contact",contact);lens.SetFloat("_FilmTime",t);
                lens.SetFloat("_Night",S(12.1f,14.3f,t)*(1-S(19.4f,20.8f,t))+.65f*Accent(24.25f,2,.9f));
                lens.SetColor("_Accent",t<7.65f?new Color(.18f,.90f,.95f):t<12.25f?new Color(1,.35f,.13f):
                    t<22.7f?new Color(.53f,.46f,1):new Color(1,.82f,.38f));
                if(!drawings.Sample(t,graded))Graphics.Blit(target,graded,lens);
                RenderTexture.active=graded;
                texture.ReadPixels(new Rect(0,0,Width,Height),0,0,false);texture.Apply(false);
                if(Array.IndexOf(Stills,frame)>=0)
                    File.WriteAllBytes(Path.Combine(review,$"shot-{frame:D3}.jpg"),texture.EncodeToJPG(93));
            }
            Draw(0);
            if(proof)
            {
                foreach(int frame in Stills)Draw(frame);
                Debug.Log($"[RAID FILM] {Stills.Length} staged 3D shots rendered for blocking review");
                return;
            }
            var mix=ReadMix(Path.Combine(Folder,"Threefold-clash-mix.wav"));
            int stride=AudioRate/Fps*2;
            var video=new VideoTrackAttributes {width=Width,height=Height,frameRate=new MediaRational(Fps),includeAlpha=false};
            var audio=new AudioTrackAttributes {sampleRate=new MediaRational(AudioRate),channelCount=2};
            string temporary=Path.Combine(Path.GetDirectoryName(result),"Threefold-encoding.mp4");
            using(var encoder=new MediaEncoder(temporary,video,audio))
            using(var packet=new NativeArray<float>(stride,Allocator.Persistent))
            {
                for(int frame=0;frame<FrameCount;frame++)
                {
                    Draw(frame);
                    if(!encoder.AddFrame(texture))throw new IOException("MediaEncoder rejected frame "+frame);
                    NativeArray<float>.Copy(mix,frame*stride,packet,0,stride);
                    if(!encoder.AddSamples(packet))throw new IOException("MediaEncoder rejected PCM frame "+frame);
                    if(frame%150==0) Debug.Log($"[RAID FILM] frame {frame}/{FrameCount}");
                }
            }
            File.Copy(temporary,result,true);File.Delete(temporary);
            Debug.Log($"[RAID FILM] {FrameCount} rendered 3D frames at {Width}x{Height}, {Fps} fps, stereo {AudioRate} Hz. {new FileInfo(result).Length} bytes");
        }
        finally
        {
            ShaderUtil.allowAsyncCompilation=previousAsyncShaders;
            camera.targetTexture=null;RenderTexture.active=previous; target.Release();
            graded.Release();Object.DestroyImmediate(graded);Object.DestroyImmediate(lens);
            Object.DestroyImmediate(texture);Object.DestroyImmediate(target);Object.DestroyImmediate(profile);
            Object.DestroyImmediate(stage);
            foreach(var m in celFinish)Object.DestroyImmediate(m);
            foreach(string key in new[]{"wolf","fox","owl"})Object.DestroyImmediate(art.models[ArenaFighterModel.Index(key)]);
            Object.DestroyImmediate(art);
        }
    }

    static void PoseBoss(TempestWarden boss,float t)
    {
        float raise=S(0,2.1f,t),stagger=S(16.55f,17.4f,t),defeat=S(24.65f,26.55f,t);
        float height=Mathf.Lerp(3.4f,TempestWarden.RaisedHeight,raise)+.12f*Mathf.Sin(t*2);
        height=Mathf.Lerp(height,.72f,stagger)-.60f*defeat;
        float hit=Hit(t,7)+Hit(t,10.9f)+Hit(t,11.65f)+Hit(t,19.20f)*.4f+Hit(t,24.55f)*1.4f;
        float wind=Arc(3.75f,5.23f,t), thrust=Arc(12.15f,14.05f,t);
        boss.carriage.localPosition=Vector3.up*(height-.29f*hit);
        boss.carriage.localRotation=Quaternion.Euler(-7*wind+4*hit+4*defeat,3*Mathf.Sin(t*.7f)*(1-defeat),14*defeat+4*hit);
        boss.rotor.localRotation=Quaternion.Euler(0,65*Mathf.Min(t,24.55f)+75*S(24.55f,26,t),0);
        boss.iris.localRotation=Quaternion.Euler(13+3*Mathf.Sin(t*1.6f)-7*wind,5*Mathf.Sin(t*.9f),0);
        boss.exposedCorona.gameObject.SetActive(t>=16.8f&&t<26);
        for(int i=0;i<boss.struts.Length;i++)
        {
            float attack=i==1?S(3.85f,4.78f,t)*(1-S(4.79f,5.15f,t)):0;
            float scrape=i==1?S(4.8f,5.15f,t)*(1-S(5.28f,6.1f,t)):0;
            float step=(1-stagger)*Mathf.Pow(Mathf.Max(0,Mathf.Sin(t*2.15f+i*1.63f)),4)*.29f;
            var foot=new Vector3((i%2==0?1:-1)*defeat*.6f,3.45f*attack+step,
                -.82f*attack+2.45f*scrape+1.2f*defeat);
            if(i==0||i==1)
            {
                // Arach shifts its weight off the struck coil, exposing it between the talons.
                float clear=i==1?S(5.55f,6.46f,t)*(1-S(7.5f,8.53f,t)):
                    S(9.12f,10.42f,t)*(1-S(11.91f,12.83f,t));
                var retreat=new Vector3(i==1?-3.3f:3.3f,.82f,-1.05f)*clear;
                foot+=Quaternion.Inverse(boss.struts[i].transform.localRotation)*retreat;
            }
            boss.struts[i].Pose(height,wind+.62f*thrust+.82f*hit,i,foot);
        }
    }
    static float S(float a,float b,float t)=>ThreefoldRaidMotion.S(a,b,t);
    static float Arc(float a,float b,float t)=>ThreefoldRaidMotion.Arc(a,b,t);
    static float Hit(float t,float onset)=>t<onset?0:Mathf.Exp(-(t-onset)*7.5f);

    static void FrameExchange(Camera cam,float t,Vector3 contact,float beat,Vector3 wolf,Vector3 fox,Vector3 owl)
    {
        // Two sustained tracking shots preserve the axis across each volley.
        bool wolfPass=t>=5.38f&&t<6.83f,foxPass=t>=10.07f&&t<11.78f;
        if(!wolfPass&&!foxPass)return;
        var actor=wolfPass?wolf:fox;
        float u=wolfPass?S(5.38f,6.83f,t):S(10.07f,11.78f,t);
        float side=wolfPass?1:-1;
        Vector3 eye=actor+new Vector3(side*(2.2f+.91f*u),1.70f+.35f*u,3.25f-.55f*u);
        Vector3 aim=Vector3.Lerp(actor+Vector3.up*1.42f,contact,.31f);
        float impulse=Mathf.Exp(-Mathf.Abs(beat)*19);
        eye+=new Vector3(side*.06f,-.045f,-.11f)*impulse;
        cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(aim-eye)*
            Quaternion.Euler(0,0,side*(2.8f+2.4f*impulse)));
        cam.fieldOfView=49-3*u;
    }

    static void PlaceCamera(Camera cam,float t,Vector3 origin,Vector3 wolf,Vector3 fox,Vector3 owl,Vector3 core)
    {
        Vector3 eye,aim;float fov,roll=0;
        Vector3 U(float y)=>Vector3.up*y;
        Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
        if(t<2.25f) {
            float u=S(0,2.25f,t); eye=Vector3.Lerp(V(-8.9f,1.5f,24),V(-5.8f,4.65f,23),u);
            aim=Vector3.Lerp(V(-.4f,3.3f,9),V(0,5.35f,5.1f),u); fov=57;
        } else if(t<3.8f) {
            float u=S(2.25f,3.8f,t);eye=Vector3.Lerp(V(6.6f,2.4f,11.4f),V(2,1.6f,10.6f),u);
            aim=(wolf+fox+owl)/3+U(1.25f); fov=49;
        } else if(t<4.58f && t>=4.12f) {
            float u=S(4.12f,4.58f,t);
            eye=wolf+Vector3.Lerp(V(-.93f,2.0f,-1.77f),V(-.69f,1.95f,-1.50f),u);
            aim=wolf+V(-.05f,1.90f,0);fov=33;
        } else if(t<5.55f) {
            float u=S(3.8f,5.55f,t);eye=wolf+Vector3.Lerp(V(-3.8f,1.18f,-2.65f),V(-5.7f,2.05f,1.8f),u);
            aim=wolf+V(.44f,1.28f,-.38f);fov=50+8*u;roll=-3*Arc(4.4f,5.5f,t);
        } else if(t<7.65f) {
            eye=Vector3.Lerp(V(-2.25f,2.23f,15.9f),V(-.86f,2.78f,13.7f),S(5.55f,7.65f,t));
            aim=Vector3.Lerp(wolf+U(1.06f),V(-4.3f,1.77f,6.9f),.35f);fov=46;
        } else if(t<8.25f) {
            eye=fox+Vector3.Lerp(V(1.36f,1.62f,-2.6f),V(.76f,1.66f,-2.3f),S(7.65f,8.25f,t));
            aim=fox+U(1.60f);fov=40;
        } else if(t<10.48f) {
            float u=S(8.25f,10.48f,t);eye=fox+Vector3.Lerp(V(5.0f,1.55f,-2.5f),V(4.05f,2.25f,3.25f),u);
            aim=fox+V(-.11f,1.13f,-.08f);fov=49+5*Arc(8.3f,9.6f,t);roll=3*Arc(8.38f,9.47f,t);
        } else if(t<12.25f) {
            eye=Vector3.Lerp(V(1.65f,2.85f,14.1f),V(.72f,2.36f,13.3f),S(10.48f,12.25f,t));
            aim=Vector3.Lerp(fox+U(1.09f),V(4.3f,1.72f,6.9f),.34f);fov=43;
        } else if(t<14.15f) {
            float u=S(12.25f,14.15f,t);eye=Vector3.Lerp(V(12.8f,7.8f,21),V(8.25f,5.9f,22),u);
            aim=V(0,3.1f,6.8f);fov=57;
        } else if(t<16.9f) {
            float u=S(14.15f,16.9f,t);eye=owl+Vector3.Lerp(V(4.85f,1.7f,-4.7f),V(-3.75f,2.15f,-4.9f),u);
            aim=owl+V(0,1.26f,-.35f);fov=55;
        } else if(t<18.1f) {
            eye=Vector3.Lerp(V(-8.8f,3.9f,12.65f),V(-7.5f,1.7f,11.75f),S(16.9f,18.1f,t));
            aim=Vector3.Lerp(core,V(0,1.7f,5.8f),.35f);fov=53;
        } else if(t<20.7f) {
            float u=S(18.1f,20.7f,t);eye=owl+Vector3.Lerp(V(-3.35f,1.55f,-1.35f),V(-3.0f,1.75f,3.85f),u);
            aim=Vector3.Lerp(owl+U(1.12f),core,S(18.77f,19.56f,t)*.88f);fov=45+7*u;
        } else if(t<22.7f) {
            eye=Vector3.Lerp(V(9.5f,5.65f,17.6f),V(10.7f,3.8f,16.6f),S(20.7f,22.7f,t));
            aim=V(.3f,2.4f,6.9f);fov=55;
        } else if(t<25.47f) {
            float u=S(22.7f,25.47f,t),a=Mathf.Lerp(-57,43,u)*Mathf.Deg2Rad;
            eye=V(Mathf.Sin(a)*10.1f,2.15f+2.9f*Arc(22.7f,25.47f,t),Mathf.Cos(a)*8.0f+6.6f);
            aim=Vector3.Lerp((wolf+fox)*.5f+U(1.15f),core,.48f);fov=Mathf.Lerp(58,48,u);
        } else if(t<27.7f) {
            float u=S(25.47f,27.7f,t);eye=Vector3.Lerp(V(-11.3f,1.42f,16.2f),V(-13.8f,3.9f,18.3f),u);
            aim=V(0,2.9f,3.8f);fov=57;
        } else {
            float u=S(27.7f,30,t);eye=Vector3.Lerp(V(3.6f,1.46f,17.8f),V(2.15f,1.74f,16.7f),u);
            aim=(wolf+fox+owl)/3+U(1.24f);fov=44;
        }
        float impulse=Hit(t,5.15f)+Hit(t,7)+Hit(t,11.65f)*.7f+Hit(t,16.98f)*.7f+Hit(t,24.55f)*1.65f+Hit(t,26.1f);
        eye+=new Vector3(Mathf.Sin(t*71)*.11f,Mathf.Sin(t*86)*.067f,0)*impulse;
        cam.transform.SetPositionAndRotation(origin+eye,Quaternion.LookRotation(aim-eye)*Quaternion.Euler(0,0,roll));
        cam.fieldOfView=fov;
    }

    static float[] ReadMix(string path)
    {
        using var reader=new BinaryReader(File.OpenRead(path));
        string Four()=>new string(reader.ReadChars(4));
        if(Four()!="RIFF")throw new InvalidDataException(path);
        reader.ReadUInt32();if(Four()!="WAVE")throw new InvalidDataException(path);
        while(reader.BaseStream.Position<reader.BaseStream.Length)
        {
            string chunk=Four();int length=reader.ReadInt32();long end=reader.BaseStream.Position+length+(length&1);
            if(chunk=="fmt ")
            {
                int format=reader.ReadUInt16(),channels=reader.ReadUInt16(),rate=reader.ReadInt32();
                reader.ReadInt32();reader.ReadUInt16();int bits=reader.ReadUInt16();
                if(format!=1||channels!=2||rate!=AudioRate||bits!=16)throw new InvalidDataException("Expected stereo 44.1 kHz PCM16");
            } else if(chunk=="data") {
                if(length!=30*AudioRate*4)throw new InvalidDataException("Mix must last 30 seconds");
                var samples=new float[length/2];for(int i=0;i<samples.Length;i++) samples[i]=reader.ReadInt16()/32768f;
                return samples;
            }
            reader.BaseStream.Position=end;
        }
        throw new InvalidDataException("Missing audio samples");
    }
}
