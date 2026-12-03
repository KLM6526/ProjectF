using FishNet.Object;
using UnityEditor;
using UnityEngine;

// Builds a persistent, editable mechanical rig in the arena scene. No visual geometry is generated per match.
public static class TempestWardenForge
{
    const string AssetsPath = "Assets/_Project/Materials/TempestWarden";
    static Mesh shell, crystal, spar, gear, drum, armour, crescent, greave;
    static Material steel, enamel, trim, hot, lens, porcelain, oxide, arc, amber, indigo;

    public static void Place(Vector3 ground)
    {
        if (!AssetDatabase.IsValidFolder(AssetsPath))
            AssetDatabase.CreateFolder("Assets/_Project/Materials", "TempestWarden");
        shell = ArachArt.Turned("Armoured shell", 32, new[]{new Vector2(.04f,-.5f),new Vector2(.72f,-.37f),new Vector2(1,0),new Vector2(.72f,.37f),new Vector2(.04f,.5f)},false);
        crystal = ArachArt.Turned("Crystal prism", 16, new[]{new Vector2(.02f,-.5f),new Vector2(.75f,-.28f),new Vector2(1,.13f),new Vector2(.58f,.36f),new Vector2(.01f,.5f)},false);
        spar = ArachArt.Turned("Tapered spar", 24, new[]{new Vector2(.23f,-.5f),new Vector2(.63f,-.4f),new Vector2(1,.22f),new Vector2(.60f,.5f)},false);
        drum = ArachArt.Turned("Bearing", 32, new[]{new Vector2(.82f,-.5f),new Vector2(1,-.35f),new Vector2(1,.35f),new Vector2(.82f,.5f)},false);
        gear = ArachArt.Turned("Escapement gear", 96, new[]{new Vector2(.9f,-.5f),new Vector2(1,-.33f),new Vector2(1,.33f),new Vector2(.9f,.5f)},true);
        armour = ArachArt.Lamina();
        crescent = ArachArt.Crescent();
        greave = ArachArt.Greave();
        steel = ArachArt.Enamel("Midnight steel",3,.14f,.24f);
        enamel = ArachArt.Enamel("Porcelain armour",0,.07f,.24f);
        trim = ArachArt.Enamel("Brass inlay",4,.24f,.29f);
        hot = Paint("Storm amber",new Color(1f,0.48f,0.07f),0.28f,0.92f);
        lens = Paint("Arc plasma",new Color(0.17f,0.88f,1f),0.25f,1.25f);
        porcelain = ArachArt.Enamel("Storm ivory",1,.05f,.21f);
        oxide = ArachArt.Enamel("Burnished oxide",2,.12f,.25f);
        indigo = ArachArt.Enamel("Dusk lacquer",5,.07f,.25f);
        arc = Luminous("Polar arc",new Color(.62f,1f,1f));
        amber = Luminous("Coil filament",new Color(1f,.83f,.27f));

        var root = new GameObject("뇌전의 아라크 · 동쪽 제단");
        root.transform.position = ground;
        root.AddComponent<NetworkObject>();
        var warden = root.AddComponent<TempestWarden>();
        var model = Empty("Six-legged storm weaver", root.transform, Vector3.zero);
        warden.model = model;
        warden.warningMaterial = Paint("Ground warning", new Color(1,0.26f,0.10f), 0,0.40f);
        warden.impactMaterial = Paint("Impact white",new Color(1,0.91f,0.4f),0,1.45f);
        var carriage = Empty("Suspended furnace",model,Vector3.up*TempestWarden.RaisedHeight);
        warden.carriage = carriage;
        model.localRotation = Quaternion.Euler(0,-105,0);

        var core = Empty("Strikeable reactor hull",carriage,new Vector3(0,1.65f,0));
        var hull = core.gameObject.AddComponent<BoxCollider>();
        hull.size = new Vector3(4.8f,2.4f,4.65f);
        core.gameObject.AddComponent<Hurtbox>();
        Piece("Reactor pressure vessel",core,shell,steel,Vector3.zero,new Vector3(2.85f,2.7f,3.35f));
        Piece("Amber underbelly",core,gear,hot,new Vector3(0,-0.92f,0),new Vector3(2.38f,0.46f,2.38f));
        Piece("Underslung flywheel",core,gear,oxide,new Vector3(0,-.67f,-.63f),new Vector3(3.15f,.72f,3.55f));
        Piece("Lower arc furnace",core,crystal,amber,new Vector3(0,-1.12f,.13f),new Vector3(1.82f,.8f,1.98f));
        Piece("Reactor guard",core,gear,steel,new Vector3(0,-1.1f,.13f),new Vector3(1.86f,.22f,2.03f));
        Piece("Broad thoracic keel",carriage,armour,steel,new Vector3(0,2.13f,-.64f),new Vector3(4.34f,3.15f,4.6f));
        for(int band=0;band<3;band++)
        {
            float z=1.14f-band*1.65f;
            var rim=Piece("Abdominal plate inlay",carriage,armour,trim,new Vector3(0,3.03f,z-.15f),new Vector3(4.48f-band*.3f,2.02f,2.05f));
            rim.localRotation=Quaternion.Euler(-7f-band*3,0,0);
            var saddle=Piece("Interlocking carapace plate",carriage,armour,band==1 ? indigo : enamel,new Vector3(0,3.28f,z),new Vector3(4.43f-band*.3f,2.34f,2.02f));
            saddle.localRotation=rim.localRotation;
        }
        Piece("Stern plate",carriage,shell,enamel,new Vector3(0,2.51f,-1.5f),new Vector3(3.2f,2.8f,3f));
        Piece("Gilded shoulder band",carriage,gear,trim,new Vector3(0,2.68f,0),new Vector3(3.1f,.36f,3.34f));
        for(int side=-1;side<=1;side+=2)
        {
            for(int fin=0;fin<3;fin++)
            {
                float z=1.84f-fin*1.72f;
                var lateral=Piece("Sloped flank armour",carriage,armour,fin==1?oxide:enamel,
                    new Vector3(side*(3.66f-fin*.11f),2.32f-fin*.08f,z),new Vector3(1.62f,2.35f,1.88f));
                lateral.localRotation=Quaternion.Euler(-8,side*(11+fin*5),side*-38);
                var edge=Piece("Flank rim",carriage,armour,trim,lateral.localPosition+new Vector3(side*.05f,-.36f,-.1f),new Vector3(1.55f,1.85f,1.80f));
                edge.localRotation=lateral.localRotation;
                var grille=Empty("Lateral exhaust",carriage,new Vector3(side*3.63f,1.91f,z-.29f));
                grille.localRotation=Quaternion.Euler(0,0,side*-67);
                Piece("Exhaust socket",grille,drum,steel,Vector3.zero,new Vector3(.83f,1.17f,.92f));
                Piece("Exhaust mouth",grille,gear,trim,Vector3.up*.61f,new Vector3(.86f,.18f,.93f));
                Piece("Exhaust fire",grille,shell,hot,Vector3.up*.68f,new Vector3(.58f,.15f,.63f));
            }
            for(int fin=0;fin<3;fin++)
            {
                var mantle=Piece("Mantle lamina",carriage,shell,enamel,new Vector3(side*(2.3f-fin*.17f),2.9f+fin*.24f,1.62f-fin*1.2f),new Vector3(1.23f,.7f,1.3f));
                mantle.localRotation=Quaternion.Euler(-12,9*side,24*side);
                Piece("Lateral arc window",carriage,crystal,lens,new Vector3(side*2.77f,2.14f,1.36f-fin*1.17f),new Vector3(.32f,.7f,.26f));
            }
            var tower=Empty("Forked lightning spire",carriage,new Vector3(side*1.62f,3.66f,-2.14f));
            tower.localRotation=Quaternion.Euler(-9,0,-10*side);
            Piece("Spire base",tower,gear,trim,Vector3.zero,new Vector3(.89f,.48f,.89f));
            Piece("Lightning chimney",tower,spar,steel,new Vector3(0,1.36f,0),new Vector3(.67f,3.15f,.67f));
            for(int n=0;n<3;n++) Piece("Insulator band",tower,drum,n==2?lens:trim,new Vector3(0,.45f+n*.78f,0),new Vector3(.60f-n*.085f,.18f,.60f-n*.085f));
            Piece("Forked crown",tower,crystal,hot,new Vector3(0,3.06f,0),new Vector3(.26f,1.15f,.26f));

            // Three tapering sails grow from the stern. Their separated tips break the skyline above the knees.
            for(int n=0;n<3;n++)
            {
                var sail=Piece("Kingfisher crown plume",carriage,crescent,n==0 ? oxide : n==1 ? enamel : trim,
                    new Vector3(side*(1.01f+.57f*n),3.83f-.18f*n,-1.55f+.40f*n),
                    new Vector3(2.2f-.32f*n,2.84f-.56f*n,2.35f-.24f*n));
                sail.localRotation=Quaternion.Euler(-9f,side*(148f-13f*n),side*(-8f-5f*n));
            }
        }
        warden.rotor=Empty("Crown turbine",carriage,new Vector3(0,3.85f,-.16f));
        Piece("Rotor hub",warden.rotor,gear,steel,Vector3.zero,new Vector3(1.9f,.35f,1.9f));
        Piece("Axle",warden.rotor,crystal,lens,Vector3.up*.54f,new Vector3(.65f,1.65f,.65f));
        for(int i=0;i<8;i++)
        {
            var blade=Empty("Swept vane",warden.rotor,Vector3.zero);
            blade.localRotation=Quaternion.Euler(0,i*45,0);
            var vane=Piece("Bronze blade",blade,spar,trim,new Vector3(.25f,.3f,1.83f),new Vector3(.33f,2.5f,.19f));
            vane.localRotation=Quaternion.Euler(64,0,-22);
        }
        warden.iris=Empty("Rangefinder",carriage,new Vector3(0,2.05f,3.86f));
        warden.iris.localRotation=Quaternion.Euler(14,0,0);
        var eyeMesh=ArachArt.Eye();
        Piece("Indigo face veil",warden.iris,armour,indigo,new Vector3(0,-.11f,.22f),new Vector3(2.25f,2.91f,1.52f));
        Piece("Gilded eye socket",warden.iris,eyeMesh,trim,new Vector3(0,.04f,1.36f),new Vector3(1.67f,1.06f,.89f));
        Piece("Dark lacquer waterline",warden.iris,eyeMesh,steel,new Vector3(0,.04f,1.49f),new Vector3(1.55f,.94f,.84f));
        Piece("Living storm eye",warden.iris,eyeMesh,ArachArt.StormEye(),new Vector3(0,.04f,1.62f),new Vector3(1.41f,.82f,.87f));
        for(int side=-1;side<=1;side+=2)
        {
            var cheek=Piece("Moon shell cheek",warden.iris,armour,porcelain,new Vector3(side*1.67f,-.13f,.10f),new Vector3(.76f,1.63f,1.83f));
            cheek.localRotation=Quaternion.Euler(14,side*-15,side*-22);
            var fang=Piece("Crescent mandible",warden.iris,crescent,trim,new Vector3(side*1.83f,-.33f,.91f),new Vector3(1.62f,1.37f,1.40f));
            fang.localRotation=Quaternion.Euler(165,side*32,side*16);
            var brow=Piece("Swept porcelain brow",warden.iris,armour,porcelain,new Vector3(side*.93f,.82f,.79f),new Vector3(.89f,.81f,1.20f));
            brow.localRotation=Quaternion.Euler(8,side*34,side*19);
            var temple=Piece("Coral temple wing",warden.iris,crescent,oxide,new Vector3(side*1.73f,.38f,-.35f),new Vector3(1.56f,1.52f,1.47f));
            temple.localRotation=Quaternion.Euler(-11,side*113,side*-17);
        }
        warden.exposedCorona=Empty("Unsealed plasma vanes",core,Vector3.zero);
        for(int i=0;i<10;i++)
        {
            var flare=Empty("Corona",warden.exposedCorona,Vector3.zero);
            flare.localRotation=Quaternion.Euler(0,i*36,0);
            var shard=Piece("Plasma filament",flare,crystal,lens,new Vector3(0,.05f,2.9f),new Vector3(.19f,.93f,.17f));
            shard.localRotation=Quaternion.Euler(57,0,0);
        }
        warden.exposedCorona.gameObject.SetActive(false);
        warden.struts=new TempestLegRig[6];
        float[] angles={34,-34,90,-90,148,-148};
        for(int i=0;i<angles.Length;i++)
        {
            var leg=Empty("Telescopic leg "+(i+1),model,Vector3.zero);
            leg.localRotation=Quaternion.Euler(0,angles[i],0);
            var rig=leg.gameObject.AddComponent<TempestLegRig>();
            warden.struts[i]=rig;
            rig.arm=Piece("Cast shoulder",leg,spar,steel,Vector3.zero,Vector3.one);
            rig.pauldron=Piece("Overlapping shoulder plates",leg,greave,oxide,Vector3.zero,Vector3.one);
            rig.shin=Piece("Deep lacquer greave",leg,spar,indigo,Vector3.zero,Vector3.one);
            rig.piston=Piece("Amber piston rod",leg,drum,trim,Vector3.zero,Vector3.one);
            rig.ceiling=Piece("Telescoping shoulder shell",leg,greave,enamel,Vector3.zero,Vector3.one);
            rig.heelPlate=Piece("Heel lamellar",leg,greave,porcelain,Vector3.zero,Vector3.one);
            rig.midBand=Piece("Brass wedge joint",leg,drum,trim,Vector3.zero,Vector3.one);
            rig.darkRail=Piece("Opposed piston",leg,drum,steel,Vector3.zero,Vector3.one);
            rig.joint=Empty("Driven hinge",leg,Vector3.zero);
            Piece("Knee outer hub",rig.joint,shell,steel,Vector3.zero,new Vector3(1.22f,1.57f,1.22f));
            var kneecap=Piece("Shouldered knee shroud",rig.joint,armour,enamel,new Vector3(0,.22f,.35f),new Vector3(1.49f,2.51f,1.56f));
            kneecap.localRotation=Quaternion.Euler(25,0,0);
            var barb=Piece("Crimson knee barb",rig.joint,crescent,oxide,new Vector3(0,.52f,.49f),new Vector3(1.48f,1.21f,1.23f));
            barb.localRotation=Quaternion.Euler(-22,0,0);
            var pin=Piece("Knee bearing",rig.joint,drum,trim,Vector3.zero,new Vector3(.77f,2.76f,.77f));
            pin.localRotation=Quaternion.Euler(0,0,90);
            for(int s=-1;s<=1;s+=2)
            {
                var cap=Piece("Raised bearing cap",rig.joint,drum,steel,Vector3.right*s*1.43f,new Vector3(.52f,.14f,.52f));
                cap.localRotation=pin.localRotation;
                var rivet=Piece("Luminous axle",rig.joint,drum,arc,Vector3.right*s*1.52f,new Vector3(.23f,.09f,.23f));
                rivet.localRotation=pin.localRotation;
            }
            rig.foot=Empty("Grounded talon",leg,Vector3.zero);
            Link(rig.foot,"Distal greave",new Vector3(0,.1f,1.5f),new Vector3(0,1.32f,0),.54f,steel);
            Piece("Talon coupler",rig.foot,shell,trim,Vector3.up*.55f,new Vector3(.52f,.55f,.68f));
            Piece("Ankle armour",rig.foot,armour,enamel,new Vector3(0,.83f,.13f),new Vector3(.81f,1.4f,.94f));
            for(int toe=-1;toe<=1;toe++)
                Link(rig.foot,"Claw",new Vector3(toe*.57f,.08f,1.54f-Mathf.Abs(toe)*.32f),
                    new Vector3(toe*.32f,.53f,.33f),.23f,steel);
            rig.Pose(TempestWarden.RaisedHeight,0,i);
        }
        for(int side=-1;side<=1;side+=2)
        {
            var coil=Empty(side<0?"Left grounding coil":"Right grounding coil",model,new Vector3(side*4.3f,1.42f,6.9f));
            var coll=coil.gameObject.AddComponent<CapsuleCollider>();
            coll.radius=.79f; coll.height=2.85f;
            coil.gameObject.AddComponent<TempestCoil>().damageMultiplier=1.25f;
            Piece("Exposed conduit",coil,crystal,amber,Vector3.zero,new Vector3(.69f,2.67f,.69f));
            for(int i=0;i<5;i++)
                Piece("Arc winding",coil,drum,i%2==0?trim:lens,new Vector3(0,-.79f+i*.38f,0),new Vector3(.78f,.105f,.78f));
            Piece("Insulator shoe",coil,shell,steel,new Vector3(0,-1.03f,0),new Vector3(.88f,.52f,.88f));
            Piece("Corona tip",coil,crystal,arc,new Vector3(0,1.2f,0),new Vector3(.38f,.68f,.38f));
            var upright = Empty("Ground cable",model,new Vector3(side*4.3f,0,6.9f));
            Link(upright,"Conductor arch",new Vector3(0,2.2f,-.1f),new Vector3(side*.58f,4.45f,-.94f),.21f,trim);
        }
    }

    static Transform Empty(string name,Transform parent,Vector3 at)
    {
        var t=new GameObject(name).transform;
        t.SetParent(parent,false); t.localPosition=at; return t;
    }

    static Transform Piece(string name,Transform parent,Mesh mesh,Material material,Vector3 at,Vector3 size)
    {
        var t=Empty(name,parent,at);
        t.localScale=size;
        t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
        t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=material;
        return t;
    }

    static void Link(Transform parent,string name,Vector3 from,Vector3 to,float radius,Material mat)
    {
        var t=Piece(name,parent,spar,mat,(from+to)*0.5f,new Vector3(radius,(to-from).magnitude,radius));
        t.localRotation=Quaternion.FromToRotation(Vector3.up,(to-from).normalized);
    }

    static Material Paint(string name,Color color,float metal,float glow=0)
    {
        string path=$"{AssetsPath}/{name}.mat";
        var existing=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(existing) return existing;
        var mat=new Material(Shader.Find("Universal Render Pipeline/Lit")) { name=name };
        mat.SetColor("_BaseColor",color); mat.SetFloat("_Metallic",metal); mat.SetFloat("_Smoothness",0.55f);
        if(glow>0){mat.EnableKeyword("_EMISSION");mat.SetColor("_EmissionColor",color*glow);}
        AssetDatabase.CreateAsset(mat,path);
        return mat;
    }

    static Material Luminous(string name, Color color)
    {
        string path = $"{AssetsPath}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat) return mat;
        mat = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = name };
        mat.SetColor("_BaseColor", color);
        AssetDatabase.CreateAsset(mat,path);
        return mat;
    }

}
