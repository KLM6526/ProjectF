using UnityEngine;

internal static class FoundryLandscape
{
    public static void Build(GameObject root,FoundryGeometry rock,FoundryGeometry sandstone,FoundryGeometry strata,
        FoundryGeometry steel,FoundryGeometry copper,FoundryGeometry ion,FoundryGeometry amber,FoundryGeometry cloth,
        Material metal,Material brass,Material glow,Material gold,Material mosaic)
    {
        var rng=new System.Random(7193);
        float R(float min,float max)=>Mathf.Lerp(min,max,(float)rng.NextDouble());
        var road=new FoundryGeometry(); var banks=new FoundryGeometry(); var glass=new FoundryGeometry();
        var gates=new FoundryGeometry(); var flame=new FoundryGeometry();
        // Broad overlapping folds make up the distant canyon. Buttresses sit in
        // families: a dominant wind-carved mesa with smaller splinter ridges.
        for(int i=0;i<36;i++)
        {
            float a=2*Mathf.PI*i/36+R(-.05f,.05f),r=R(216,267);
            float h=55+28*Mathf.Sin(a*3+.73f)+R(0,40);
            float width=R(22,38),depth=R(13,28);
            var pos=new Vector3(Mathf.Sin(a)*r,-20,Mathf.Cos(a)*r);
            var side=new Vector3(Mathf.Cos(a),0,-Mathf.Sin(a));
            var body=i%3==0?sandstone:rock;
            body.Mesa(pos,width,depth,h,a,i,R(.40f,.98f));
            sandstone.Mesa(pos+side*R(14,25),width*.7f,depth*.78f,h*R(.46f,.82f),a+.4f,i+41,.59f);
            if(i%3==0)
                strata.Mesa(pos-side*R(9,21),width*.38f,depth*.52f,h*R(.46f,.88f),a-.18f,i+83,.29f);
        }
        // The playing surface caps the uppermost rock terrace. These shoulders
        // and a lower shelf carry its load down into the canyon behind the rails.
        var rim=FoundryGeometry.Corners(0,0,GuardianArenaMap.FoundryWidth,GuardianArenaMap.FoundryDepth,25);
        for(int i=0;i<rim.Length;i++)
        {
            Vector3 a=rim[i],b=rim[(i+1)%rim.Length];
            var outward=Vector3.Cross(Vector3.up,b-a).normalized;
            if(Vector3.Dot(outward,(a+b)*.5f)<0) outward=-outward;
            int pieces=Mathf.CeilToInt(Vector3.Distance(a,b)/21);
            for(int k=0;k<pieces;k++)
            {
                Vector3 c=Vector3.Lerp(a,b,(k+.5f)/pieces);
                int seed=i*47+k;
                float height=R(19,32);
                rock.Mesa(c+outward*3-Vector3.up*(height*1.13f+1),R(18,23),R(18,24),height,.7f,seed,1.12f);
                if(k%3!=0) continue;
                sandstone.Mesa(c+outward*R(20,30)-Vector3.up*26,R(12,19),R(14,20),R(16,27),.2f,seed+150,.84f);
            }
        }

        // Enamel-edged service roads and pairs of recessed ion conduits carry
        // the eye between spawn, upper lanes and the eastern raid precinct.
        foreach(int s in new[]{-1,1})
        {
            road.Plate(0,s*78,22,68,.004f,.012f,5);
            for(int side=-1;side<=1;side+=2)
            {
                Vector3[] route={new(side*12,.021f,s*96),new(side*18,.021f,s*81),
                    new(side*18,.021f,s*63),new(side*47,.021f,s*39),new(side*47,.021f,s*13)};
                for(int i=1;i<route.Length;i++)
                {
                    banks.Beam(route[i-1],route[i],1.22f,.024f);
                    glass.Beam(route[i-1]+Vector3.up*.026f,route[i]+Vector3.up*.026f,.35f,.018f);
                }
            }
            // A freight gantry is built to hero scale. Deck, braces, ladders,
            // lamps and handrails give the giant a familiar reference beside it.
            float z=42*s;
            Vector3 a=new(128,0,z), b=new(143,0,z);
            foreach(var p in new[]{a,b})
            {
                steel.Plate(p.x,p.z,4.2f,4.2f,0,1.1f,.5f);
                steel.Beam(p+Vector3.up*.9f,p+new Vector3(-1,17,0),1.5f,1.65f);
                copper.Beam(p+new Vector3(-1,17,0),p+new Vector3(-2,20,0),1.63f,1.8f);
                for(int j=0;j<10;j++)
                    copper.Beam(p+new Vector3(-1.1f,1.6f+j*1.1f,-.8f),p+new Vector3(.2f,1.6f+j*1.1f,-.8f),.12f,.14f);
            }
            steel.Beam(a+new Vector3(-14,18,0),b+new Vector3(1,18,0),2,1.15f);
            copper.Beam(a+new Vector3(-14,18,0),a+new Vector3(0,21.4f,0),.42f,.48f);
            copper.Beam(a+new Vector3(0,21.4f,0),b+new Vector3(1,18,0),.42f,.48f);
            for(int j=0;j<6;j++)
            {
                Vector3 p=a+new Vector3(-12+j*4.6f,18,0);
                copper.Beam(p,p+new Vector3(2.7f,1.75f,0),.22f,.26f);
            }
            gates.Beam(a+new Vector3(-12,18,0),a+new Vector3(-12,10,0),.09f,.09f);
            amber.Drum(a+new Vector3(-12,9.4f,0),.6f,.3f,.65f,7);
            // Swept-back shoulders continue the copper crown into the hoist.
            foreach(float off in new[]{-.85f,.85f})
            {
                var shift=Vector3.forward*off;
                copper.Sweep(a+new Vector3(-14,18.1f,0)+shift,a+new Vector3(-4,19.5f,0)+shift,
                    a+new Vector3(7,28,0)+shift,b+new Vector3(2,15,0)+shift,Vector3.forward,
                    new Vector3(.08f,1.08f,.23f),.24f,17);
            }
            // Pillared entry into the eastern district, outside every attack footprint.
            foreach(int x in new[]{78,123})
            {
                var p=new Vector3(x,0,s*25);
                steel.Drum(p,1.3f,1.08f,3.15f,8);
                copper.Ring(p+Vector3.up*2.68f,1.25f,1.04f,.28f,8);
                flame.Drum(p+Vector3.up*3.1f,.8f,.43f,2.25f,6);
                copper.Drum(p+Vector3.up*5.35f,.56f,.05f,.72f,6);
            }
            for(int x=0;x<3;x++)
            {
                float px=88+x*12;
                steel.Plate(px,38.8f*s,1.1f,1.3f,6,7.35f,.12f);
                amber.Drum(new Vector3(px,7.35f,s*38.8f),.36f,.26f,.5f,6);
            }
            // Bronze pipes carry power back toward the outer reservoirs.
            for(int i=0;i<3;i++)
            {
                float x=-117-i*3;
                var one=new Vector3(x,2,s*61); var two=new Vector3(x,2,s*89);
                copper.Beam(one,two,1.04f,1); steel.Beam(two,two+new Vector3(14,0,0),1.1f,.98f);
            }
            for(int x=-1;x<=1;x+=2)
                cloth.Sail(new Vector3(136+x*7,18.64f,z),x);
            road.Plate(101,0+s*34,57,15,.003f,.012f,3);
        }
        // Alternating radial pieces turn a broad slab into a dedicated forge floor.
        var altar=GuardianArenaMap.WardenAltar;
        for(int i=0;i<24;i++)
        {
            float angle=15*i;
            road.Ring(altar+Vector3.up*.005f,25,18.1f,.012f,4,angle+.4f,14.2f);
            banks.Ring(altar+Vector3.up*.01f,15.8f,14.9f,.012f,4,angle+1,12);
            glass.Ring(altar+Vector3.up*.027f,15.56f,15.37f,.009f,4,angle+1,11);
        }
        road.Save(root,"Steel concourses",mosaic); banks.Save(root,"Trench frames",brass);
        glass.Save(root,"Reactor channels",glow); gates.Save(root,"Gantry cables",metal);
        flame.Save(root,"Beacon lenses",gold);
    }
}
