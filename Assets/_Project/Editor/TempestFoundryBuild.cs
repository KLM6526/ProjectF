using System.Collections.Generic;
using System.IO;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

public static class TempestFoundryBuild
{
    public const string Art = "Assets/_Project/Art/Maps/TempestFoundry";
    public const string ScenePath = "Assets/_Project/Scenes/TempestFoundry.unity";
    const string NavPath = "Assets/_Project/Scenes/TempestFoundryNavigation.asset";

    public static void CreateFromRuins()
    {
        Directory.CreateDirectory(Art);
        shared.Clear();
        pigments.Clear();
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(),ScenePath,true);
        EditorSceneManager.OpenScene(ScenePath);
        var previous = GameObject.Find("Three Gate Ruins — 120 x 104m");
        if (!previous) throw new System.Exception("Source map geometry missing");
        Object.DestroyImmediate(previous);
        var root = new GameObject("폭풍 주조소");
        var deck = new FoundryGeometry(); var inset = new FoundryGeometry();
        var iron = new FoundryGeometry(); var copper = new FoundryGeometry();
        var light = new FoundryGeometry(); var yellow = new FoundryGeometry();
        var cloth = new FoundryGeometry(); var basalt = new FoundryGeometry();
        var snow = new FoundryGeometry(); var nearRock = new FoundryGeometry();
        var blue = new FoundryGeometry(); var red = new FoundryGeometry();
        Material floor = Mat("Slate", "#68918C", .09f);
        Material metal = Mat("Midnight enamel", "#386370", .38f);
        Material bronze = Mat("Hammered copper", "#D38358", .50f);
        Material aqua = Mat("Ion glass", "#58E4CF", .24f, glow:.46f);
        Material gold = Mat("Amber enamel", "#F1B34E", .42f,glow:.15f);
        Material coral = Mat("Vermilion", "#E65F54", .08f);
        Material darkStone = Mat("Basalt", "#688A9A", .04f);
        Material sandstone = Mat("Sandstone", "#CC967D", .05f);
        Material pale = Mat("Pale strata", "#E3A589", .06f);
        var rim = FoundryGeometry.Corners(0,0,GuardianArenaMap.FoundryWidth,GuardianArenaMap.FoundryDepth,25);
        deck.Plate(0,0,GuardianArenaMap.FoundryWidth,GuardianArenaMap.FoundryDepth,-4,0,25);
        for (int i=0;i<rim.Length;i++)
        {
            var a=rim[i]; var b=rim[(i+1)%rim.Length];
            iron.Beam(a+Vector3.up*1.55f,b+Vector3.up*1.55f,1.4f,3.1f);
            copper.Beam(a+Vector3.up*3.13f,b+Vector3.up*3.13f,1.48f,.12f);
        }
        // The outer service road and both faction plazas are level. Objective
        // platforms, crossbridges, ramps and the four lifts form the upper route.
        deck.Plate(0,0,24,21,-.2f,8,3);
        foreach(int side in new[]{-1,1})
        {
            deck.Plate(58*side,0,22,28,-.2f,7,3.5f);
            for(int approach=-1;approach<=1;approach+=2)
            {
                Ramp(deck,copper,58*side,45*approach,14*approach,7,9);
                var pad = new Vector3(15*side,0,19*approach);
                Vent(root, pad,new Vector3(6*side,8,5*approach),metal,bronze,aqua);
                Vent(root,new Vector3(10*side,0,88*approach),
                    new Vector3(37*side,0,44*approach),metal,bronze,aqua);
                iron.Plate(25*side,34*approach,5,7,0,2.5f,1);
                copper.Plate(25*side,34*approach,5.1f,7.1f,2.5f,2.7f,1);
                // Faction-colored lines lead from spawn toward the three ramps.
                var faction = approach==-1 ? blue:red;
                var start = new Vector3(11*side,.023f,85*approach);
                var end = new Vector3(52*side,.023f,46*approach);
                faction.Beam(start,end,.35f,.035f);
                for(int j=0;j<4;j++)
                {
                    float x=side*(51+j*2.5f);
                    inset.Beam(new Vector3(x,.035f,47*approach),new Vector3(x+side*2,.035f,48*approach),.24f,.05f);
                }
            }
            var inner = new Vector3(11.85f*side,8,0);
            var outer = new Vector3(47.2f*side,7,0);
            // Suspended bridge with open ground passage beneath.
            iron.Beam(inner-Vector3.up*.38f,outer-Vector3.up*.38f,6.6f,.72f);
            // Two open arch spans straddle the service lane under each skybridge.
            for(int pier=0;pier<2;pier++)
                foreach(int edge in new[]{-1,1})
                {
                    float x=side*(20+pier*18);
                    iron.Drum(new Vector3(x,0,edge*2.9f),.92f,.68f,7.05f,8);
                    copper.Beam(new Vector3(x,3.8f,edge*2.9f),new Vector3(x+side*3.3f,7.15f,edge*2.9f),.46f,.6f);
                }
            for(int z=-1;z<=1;z+=2)
            {
                Vector3 rail = Vector3.forward*z*3.3f;
                copper.Beam(inner+rail+Vector3.up*.5f,outer+rail+Vector3.up*.5f,.20f,.18f);
                light.Beam(inner+rail+Vector3.up*.61f,outer+rail+Vector3.up*.61f,.12f,.045f);
                for(int arch=0;arch<3;arch++)
                {
                    var start=Vector3.Lerp(inner,outer,arch/3f)+rail-Vector3.up*.5f;
                    var end=Vector3.Lerp(inner,outer,(arch+1)/3f)+rail-Vector3.up*.5f;
                    copper.Sweep(start,start+new Vector3(side*2,-2.65f,0),end+new Vector3(-side*2,-2.65f,0),end,
                        Vector3.forward,new Vector3(.21f,.32f,.21f),.19f);
                }
            }
            Tower(iron,copper,light,cloth,new Vector3(side*72,0,side*49),16,side);
            Tower(iron,copper,light,cloth,new Vector3(side*72,0,-side*49),16,-side);
            var point = new Vector3(side*58,7.018f,0);
            copper.Ring(point,5.6f,4.75f,.08f,32);
            for(int k=0;k<8;k++) yellow.Ring(point+Vector3.up*.085f,5.43f,5.12f,.04f,4,k*45,22);
        }
        for(int s=-1;s<=1;s+=2)
        {
            Ramp(deck,copper,0,37*s,10.5f*s,8,9.5f);
            var faction=s<0?blue:red;
            var basePos=new Vector3(0,0,106*s);
            inset.Ring(basePos+Vector3.up*.02f,11,9.9f,.035f,48);
            faction.Ring(basePos+Vector3.up*.075f,10.7f,10.21f,.05f,48);
            for(int i=0;i<3;i++)
                faction.Beam(new Vector3(-4,.025f,s*(88+i*1.1f)),new Vector3(4,.025f,s*(88+i*1.1f)),.22f,.02f);
            foreach(int x in new[]{-1,1})
            {
                var column = new Vector3(x*13,0,s*107);
                Tower(iron,copper,faction,cloth,column,9,x);
                Turbine(root,new Vector3(80*x,19,s*78),x*24,metal,bronze,aqua,iron,copper);
            }
            // Raid catwalks are low enough to watch a coil collapse; both have
            // a full-width approach on foot and a faster launching station.
            deck.Plate(101,33*s,33,12,-.1f,6,2.4f);
            Ramp(deck,copper,101,63*s,39*s,6,10);
            Vent(root,new Vector3(71,0,29*s),new Vector3(94,6,33*s),metal,bronze,aqua);
            foreach(int x in new[]{88,110})
                copper.Beam(new Vector3(x,4,27.45f*s),new Vector3(x+4,6,27.45f*s),.45f,.45f);
            for(int i=0;i<5;i++)
            {
                float x=-17+i*8.5f;
                inset.Beam(new Vector3(x,.02f,97*s),new Vector3(x,.02f,69*s),.22f,.035f);
            }
            // Boiler houses and relay gates split the broad approach into paths.
            foreach(int flank in new[]{-1,1})
            {
                var yard=new Vector3(flank*36,0,s*72);
                iron.Plate(yard.x,yard.z,18,14,-.05f,4.2f,2.4f);
                copper.Plate(yard.x,yard.z,18.4f,14.4f,4.2f,4.6f,2.4f);
                // Four copper ribs curve over each kiln and meet along its spine.
                for(int rib=-3;rib<=3;rib+=2)
                {
                    var e=yard+new Vector3(rib*2.08f,4.58f,-6.8f);
                    copper.Sweep(e,e+new Vector3(0,3.6f,2.3f),e+new Vector3(0,3.6f,10.9f),
                        e+new Vector3(0,0,13.6f),Vector3.right,new Vector3(.13f,.71f,.13f),.22f);
                }
                for(int i=0;i<3;i++)
                {
                    var stack=yard+new Vector3((i-1)*4.8f,4.5f,0);
                    iron.Drum(stack,1.5f,1.12f,3.5f+i,8);
                    copper.Ring(stack+Vector3.up*(3.25f+i),1.38f,1.04f,.4f,8);
                }
                var gate=flank*20;
                iron.Beam(new Vector3(gate,0,56*s),new Vector3(gate,8,56*s),1.1f,1.4f);
                var g=new Vector3(gate,0,56*s);
                // The two halves of the city gate open towards the central
                // objective, leaving a gap in the crest for sightlines.
                copper.Sweep(g+Vector3.up*1.15f,g+new Vector3(flank*2,8,0),
                    g+new Vector3(-flank*3,14,0),g+new Vector3(-flank*12,15.25f,0),Vector3.forward,
                    new Vector3(.42f,1.50f,.12f),.72f,19);
                light.Sweep(g+new Vector3(-flank*.45f,6.1f,-s*.64f),g+new Vector3(-flank*.62f,10,-s*.65f),
                    g+new Vector3(-flank*5.8f,13.7f,-s*.65f),g+new Vector3(-flank*10.8f,14.8f,-s*.55f),Vector3.forward,
                    new Vector3(.07f,.11f,.035f),.09f);
                copper.Ring(g+Vector3.up*.42f,1.25f,.90f,.26f,22);
                cloth.Sail(g+new Vector3(-flank*6.5f,14.1f,.27f),-flank);
            }
            // A terraced western battery and its chimneys silhouette the third lane.
            deck.Plate(-104,47*s,27,18,-.1f,5,3);
            Ramp(deck,copper,-104,76*s,56*s,5,10);
            Tower(iron,copper,light,cloth,new Vector3(-116,5,47*s),15,1);
            Turbine(root,new Vector3(-131,24,s*15),s*16,metal,bronze,aqua,iron,copper);
        }
        copper.Ring(Vector3.up*8.014f,6.3f,5.5f,.06f,48);
        light.Ring(Vector3.up*8.08f,5.96f,5.81f,.035f,48);
        // A brass orrery marks the neutral boss ring on the eastern ground route.
        Vector3 altar = GuardianArenaMap.WardenAltar;
        inset.Ring(altar+Vector3.up*.012f,26.8f,24.85f,.055f,80);
        for(int i=0;i<12;i++)
        {
            yellow.Ring(altar+Vector3.up*.07f,26.65f,26.05f,.055f,6,30*i+2,20);
            copper.Ring(altar+Vector3.up*.04f,17.4f,17.06f,.04f,5,30*i,24);
            var radial=Quaternion.Euler(0,i*30,0)*Vector3.forward;
            inset.Beam(altar+radial*13+Vector3.up*.025f,altar+radial*24+Vector3.up*.025f,.25f,.045f);
        }
        Tower(iron,copper,yellow,cloth,new Vector3(136,0,0),19,1);
        // Layered, tapering rock needles beyond the playable perimeter give a
        // horizon from every angle, including the elevated crown.
        FoundryLandscape.Build(root,basalt,nearRock,snow,iron,copper,light,yellow,cloth,metal,bronze,aqua,gold,
            Mat("Glazed city mosaic","#537C82",.13f));
        var estuary=new FoundryGeometry();
        estuary.Plate(0,0,690,690,-54,-52,55);
        estuary.Save(root,"Deep canyon estuary",Mat("Glacier estuary","#3F8C95",.20f));
        deck.Save(root,"Masonry",floor,true); inset.Save(root,"Inlaid steel",metal);
        iron.Save(root,"Structural steel",metal,true); copper.Save(root,"Copperwork",bronze);
        light.Save(root,"Luminous conduits",aqua); yellow.Save(root,"Gold inscriptions",gold);
        cloth.Save(root,"Signal pennants",coral);
        blue.Save(root,"Azure faction",Mat("Azure", "#4CCAE8",.18f,glow:.25f));
        red.Save(root,"Ember faction",Mat("Ember", "#FB745E",.18f,glow:.21f));
        basalt.Save(root,"Far basalt",darkStone); nearRock.Save(root,"Canyon pillars",sandstone);
        snow.Save(root,"Strata and summits",pale);
        GuardianMapBuild.ConfigureCameraCollision(root);
        Lights();
        FoundryGrove.Install(root);
        FoundryAqueduct.Build(root);
        var surface=root.AddComponent<NavMeshSurface>();
        surface.collectObjects=CollectObjects.Children;
        surface.useGeometry=NavMeshCollectGeometry.PhysicsColliders;
        surface.overrideVoxelSize=true; surface.voxelSize=.17f;
        surface.BuildNavMesh();
        var prev=AssetDatabase.LoadAssetAtPath<NavMeshData>(NavPath);
        if(prev)
        {
            EditorUtility.CopySerialized(surface.navMeshData,prev); surface.RemoveData();
            Object.DestroyImmediate(surface.navMeshData); surface.navMeshData=prev;
            surface.AddData(); EditorUtility.SetDirty(prev);
        }
        else AssetDatabase.CreateAsset(surface.navMeshData,NavPath);
        GuardianMapBuild.ValidateRoutes();
        for(int team=0;team<2;team++)
        {
            var path=new NavMeshPath();
            if(!NavMesh.CalculatePath(GuardianArenaMap.Base(team),altar,NavMesh.AllAreas,path) ||
                path.status!=NavMeshPathStatus.PathComplete) throw new System.Exception("Unreachable Warden altar");
        }
        TempestWardenForge.Place(altar);
        FoundryIntroBuild.Install(root);
        var heroCamera=GameObject.Find("PlayerCamera");
        heroCamera.GetComponent<Unity.Cinemachine.CinemachineCamera>().Lens.FieldOfView=54f;
        heroCamera.AddComponent<FoundryRaidCamera>();
        GuardianPresentationSetup.ApplyFoundryCover();
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
    }

    static void Ramp(FoundryGeometry deck,FoundryGeometry edge,float x,float start,float end,float height,float width)
    {
        var a=new Vector3(x,.01f,start); var b=new Vector3(x,height,end);
        deck.Ramp(a,b,width);
        foreach(int side in new[]{-1,1})
        {
            Vector3 offset = Vector3.right*side*(width*.5f-.16f)+Vector3.up*.035f;
            edge.Beam(a+offset,b+offset,.28f,.07f);
        }
    }

    static void Tower(FoundryGeometry iron,FoundryGeometry copper,FoundryGeometry glow,FoundryGeometry cloth,Vector3 c,float h,int sign)
    {
        iron.Drum(c,2.15f,1.65f,1.8f,8); iron.Drum(c+Vector3.up*1.8f,1.65f,.82f,h-2,8);
        copper.Drum(c+Vector3.up*(h-.8f),1,1.55f,.85f,8);
        glow.Drum(c+Vector3.up*h,1.15f,.6f,1.6f,8);
        copper.Drum(c+Vector3.up*(h+1.6f),.7f,.07f,1.35f,8);
        cloth.Sail(c+Vector3.up*(h-.9f),sign);
        for(int i=0;i<3;i++) copper.Ring(c+Vector3.up*(2+i*1.52f),1.77f-i*.15f,1.51f-i*.15f,.2f,8);
        // A three-petal copper crown brackets the lantern; the middle of
        // each rib sweeps clear, exposing the bright glass between the leaves.
        for(int i=0;i<3;i++)
        {
            var r=Quaternion.Euler(0,120*i+sign*18,0)*Vector3.forward;
            var side=Vector3.Cross(Vector3.up,r);
            copper.Sweep(c+r*.85f+Vector3.up*(h*.48f),c+r*1.0f+Vector3.up*(h*.88f),
                c+r*3.3f+Vector3.up*(h+.7f),c+r*.45f+Vector3.up*(h+3.2f),side,
                new Vector3(.11f,1.04f,.035f),.26f,15);
        }
    }

    static void Turbine(GameObject root,Vector3 c,float yaw,Material ironMat,Material copperMat,Material glowMat,
        FoundryGeometry frame,FoundryGeometry pipe)
    {
        frame.Drum(new Vector3(c.x,0,c.z),2.6f,1.3f,c.y,8);
        pipe.Ring(new Vector3(c.x,2,c.z),2.7f,2.35f,.38f,8);
        var mast=new GameObject("Wind engine"); mast.transform.SetParent(root.transform);
        mast.transform.position=c; mast.transform.rotation=Quaternion.Euler(-7,yaw,0);
        var axle=new GameObject("Turbine rotor"); axle.transform.SetParent(mast.transform,false);
        axle.AddComponent<FoundryTurbine>().speed=yaw<0?-19:19;
        var blades=new FoundryGeometry(); var tip=new FoundryGeometry();
        for(int i=0;i<7;i++)
        {
            var q=Quaternion.AngleAxis(i*360f/7f,Vector3.forward);
            Vector3 a=q*new Vector3(.22f,.68f,0), b=q*new Vector3(-.34f,3.15f,.16f);
            Vector3 d=q*new Vector3(2.38f,6.42f,.85f);
            blades.Sweep(a,b,q*new Vector3(1.22f,5.83f,.64f),d,Vector3.forward,new Vector3(.25f,1.12f,.12f),.19f,15);
            tip.Sweep(q*new Vector3(.89f,4.47f,.77f),q*new Vector3(1.5f,5.1f,.81f),
                q*new Vector3(2.06f,5.94f,.91f),d+Vector3.forward*.11f,Vector3.forward,new Vector3(.12f,.18f,.035f),.08f,10);
        }
        MeshInstance(axle,blades,"Rotor vanes",copperMat);
        MeshInstance(axle,tip,"Rotor tips",glowMat);
        var hub=new FoundryGeometry(); hub.Drum(Vector3.zero,1.15f,.67f,1.26f,12);
        var center=MeshInstance(axle,hub,"Rotor hub",ironMat);
        center.transform.localRotation=Quaternion.Euler(90,0,0);
    }

    static void Vent(GameObject root,Vector3 at,Vector3 landing,Material iron,Material copper,Material glow)
    {
        var obj=new GameObject("바람 분출구"); obj.transform.SetParent(root.transform); obj.transform.position=at;
        obj.transform.rotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(landing-at,Vector3.up));
        var pad=obj.AddComponent<FoundryWindVent>(); pad.landing=landing;
        var bed=new FoundryGeometry(); bed.Drum(Vector3.up*.02f,2.65f,2.4f,.12f,12);
        MeshInstance(obj,bed,"Vent bed",iron);
        var bezel=new FoundryGeometry(); bezel.Ring(Vector3.up*.14f,2.43f,2.19f,.10f,36);
        MeshInstance(obj,bezel,"Vent bezel",copper);
        var fan=new FoundryGeometry(); var arrow=new FoundryGeometry();
        for(int i=0;i<8;i++) fan.Ring(Vector3.up*.16f,2.06f,.32f,.075f,3,i*45,16);
        pad.impeller=MeshInstance(obj,fan,"Vent fan",glow).transform;
        for(int i=0;i<2;i++)
        {
            var end=new Vector3(0,.055f,3.65f+i*1.25f);
            arrow.Beam(end-new Vector3(1,0,1),end,.29f,.05f);
            arrow.Beam(end-new Vector3(-1,0,1),end,.29f,.05f);
        }
        MeshInstance(obj,arrow,"Lift arrows",glow);
        var current=new FoundryGeometry();
        for(int i=0;i<3;i++) current.Ring(Vector3.zero,1.80f,1.71f,.04f,8,i*120,66);
        pad.currents=new Transform[3];
        for(int i=0;i<pad.currents.Length;i++)
        {
            var band=MeshInstance(obj,current,"Wind ribbons",glow).transform;
            band.localPosition=Vector3.up*(.3f+i*.9f);
            pad.currents[i]=band;
        }
    }

    // Repeated machines share the exact same saved mesh.
    static readonly HashSet<string> shared = new();
    static GameObject MeshInstance(GameObject parent,FoundryGeometry geom,string key,Material mat)
    {
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Art+"/"+key+".asset");
        if(shared.Add(key) || !mesh) return geom.Save(parent,key,mat);
        var go=new GameObject(key); go.transform.SetParent(parent.transform,false);
        go.AddComponent<MeshFilter>().sharedMesh=mesh; go.AddComponent<MeshRenderer>().sharedMaterial=mat;
        return go;
    }

    static readonly Dictionary<FoundryPigment.Surface,Texture2D> pigments = new();

    static Material Mat(string name,string hex,float metallic,float glow=0)
    {
        string path=Art+"/"+name+".mat";
        var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        var shader=AssetDatabase.LoadAssetAtPath<Shader>(Art+"/PaintedFoundry.shader");
        if(!shader) throw new System.IO.FileNotFoundException("Foundry painted surface shader");
        if(!m) { m=new Material(shader); AssetDatabase.CreateAsset(m,path); }
        m.shader=shader;
        var palette=name switch
        {
            "Slate" => ("#375863","#A3BA9F",FoundryPigment.Surface.Paving,.68f,0f),
            "Basalt" => ("#393B67","#A7B7B1",FoundryPigment.Surface.Canyon,.31f,1f),
            "Sandstone" => ("#584D73","#F4BB91",FoundryPigment.Surface.Canyon,.31f,1f),
            "Pale strata" => ("#806785","#F7D19B",FoundryPigment.Surface.Canyon,.35f,1f),
            "Glacier estuary" => ("#283D69","#9FD7BD",FoundryPigment.Surface.Enamel,.24f,3f),
            "Glazed city mosaic" => ("#30475E","#CBB799",FoundryPigment.Surface.Paving,.83f,5f),
            "Midnight enamel" => ("#26364F","#79A69C",FoundryPigment.Surface.Enamel,1.12f,2f),
            "Hammered copper" => ("#704761","#F5C278",FoundryPigment.Surface.Enamel,1.44f,2f),
            "Vermilion" => ("#823A5B","#FFD47E",FoundryPigment.Surface.Enamel,1.22f,4f),
            "Ember" => ("#823A5B","#FFD47E",FoundryPigment.Surface.Enamel,1.22f,2f),
            "Amber enamel" => ("#A46950","#FFE4A0",FoundryPigment.Surface.Enamel,1.44f,2f),
            _ => ("#288594","#B6FAE5",FoundryPigment.Surface.Enamel,1.4f,2f),
        };
        if(!pigments.TryGetValue(palette.Item3,out var texture))
        {
            texture=FoundryPigment.Bake(palette.Item3);
            pigments.Add(palette.Item3,texture);
        }
        Color Ink(string value){ColorUtility.TryParseHtmlString(value,out var result);return result;}
        m.SetTexture("_BaseMap",texture); m.SetTextureScale("_BaseMap",Vector2.one*palette.Item4);
        m.SetColor("_BaseColor",Ink(hex)); m.SetColor("_CoolInk",Ink(palette.Item1)); m.SetColor("_DryInk",Ink(palette.Item2));
        m.SetFloat("_PaintKind",palette.Item5); m.SetFloat("_Lustre",metallic); m.SetFloat("_Glow",glow);
        if(palette.Item5<1.5f || palette.Item5>4.5f) FoundryPigment.BindMinerals(m,false);
        EditorUtility.SetDirty(m);
        return m;
    }

    static void Lights()
    {
        var sun=GameObject.Find("Directional Light").GetComponent<Light>();
        sun.transform.rotation=Quaternion.Euler(47,-39,0);
        sun.color=new Color(1,.86f,.72f); sun.intensity=1.65f; sun.shadows=LightShadows.Soft;
        var sky=AssetDatabase.LoadAssetAtPath<Material>(Art+"/Foundry sky.mat");
        if(!sky) { sky=new Material(Shader.Find("ProjectF/Foundry sky")); AssetDatabase.CreateAsset(sky,Art+"/Foundry sky.mat"); }
        RenderSettings.skybox=sky; RenderSettings.sun=sun;
        RenderSettings.ambientMode=AmbientMode.Trilight;
        RenderSettings.ambientSkyColor=new Color(.69f,.79f,.90f);
        RenderSettings.ambientEquatorColor=new Color(.49f,.52f,.60f);
        RenderSettings.ambientGroundColor=new Color(.38f,.31f,.33f);
        RenderSettings.fog=true; RenderSettings.fogMode=FogMode.Linear;
        RenderSettings.fogStartDistance=130; RenderSettings.fogEndDistance=485;
        RenderSettings.fogColor=new Color(.65f,.62f,.72f);
    }
}
