using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

internal static class ThreeGateScenery
{
    const string Art="Assets/_Project/Art/Maps/Arena";
    const string Geometry=Art+"/ThreeGateScenery";
    public static void Dress(GameObject root, Material floor,Material upper,Material wall)
    {
        if(!AssetDatabase.IsValidFolder(Geometry)) AssetDatabase.CreateFolder(Art,"ThreeGateScenery");
        var batches=new Dictionary<Material,FoundryGeometry>();
        foreach(var m in new[]{floor,upper,wall}) batches.Add(m,new FoundryGeometry());
        foreach(var r in root.GetComponentsInChildren<MeshRenderer>())
        {
            if(!batches.TryGetValue(r.sharedMaterial,out var batch)) continue;
            batch.AddSurface(r.GetComponent<MeshFilter>().sharedMesh,r.transform);
            r.enabled=false;
        }
        var slate=Stone("Paved limestone","TEX_ArenaFloor_01",new Color(.79f,.81f,.71f));
        var marble=Stone("Altar sandstone","TEX_ArenaWall_01",new Color(.92f,.77f,.44f));
        var pillar=Stone("Carved basalt","TEX_ArenaPillar_01",new Color(.54f,.65f,.57f));
        batches[floor].Save(root,"Ruined courtyard",slate,false,Geometry);
        batches[upper].Save(root,"Sanctuary stone",marble,false,Geometry);
        batches[wall].Save(root,"Carved walls",pillar,false,Geometry);
        var roots=new FoundryGeometry(); var grove=new FoundryGeometry();
        var crowns=new FoundryGeometry(); var ruin=new FoundryGeometry(); var gilt=new FoundryGeometry();
        foreach(int side in new[]{-1,1})
        {
            foreach(int z in new[]{-1,1})
            {
                // Ruined arches stand just beyond the arena parapet.
                for(int i=0;i<5;i++)
                {
                    float x=side*(14+i*8), depth=z*(55+(i%2)*2);
                    float h=8+(i*7%5);
                    var c=new Vector3(x,0,depth);
                    ruin.Drum(c,2.1f,1.55f,1.4f,8);
                    ruin.Drum(c+Vector3.up*1.4f,1.5f,1.18f,h-1.4f,8);
                    gilt.Drum(c+Vector3.up*(h-.4f),1.32f,1.6f,.65f,8);
                    if(i%2==0) ruin.Beam(c+Vector3.up*h,c+new Vector3(6*side,h,.0f),1.7f,.9f);
                }
                for(int i=0;i<7;i++)
                {
                    float x=side*(67+(i*11)%18), depth=z*(5+i*10);
                    float h=5+(i*7%8);
                    var c=new Vector3(x,0,depth);
                    roots.Drum(c,1.1f,.52f,h*.79f,7);
                    grove.Drum(c+Vector3.up*h*.48f,3.4f,.22f,h*.66f,7,.35f*i);
                    crowns.Drum(c+Vector3.up*h*.77f,2.36f,.05f,h*.53f,7,.35f*i);
                }
            }
            foreach(float x in new[]{-30f,0,30f})
            {
                var y=x==0?6f:3f;
                gilt.Ring(new Vector3(x,y+.065f,0),5.05f,4.83f,.055f,32,side<0?0:180,165);
            }
        }
        roots.Save(root,"Juniper trunks",pillar,false,Geometry);
        grove.Save(root,"Juniper boughs",Stone("Evergreen",null,new Color(.16f,.36f,.31f)),false,Geometry);
        crowns.Save(root,"Young needles",Stone("Laurel",null,new Color(.32f,.49f,.35f)),false,Geometry);
        ruin.Save(root,"Broken colonnade",pillar,false,Geometry);
        gilt.Save(root,"Sanctuary cornices",marble,false,Geometry);
    }

    static Material Stone(string name,string texture,Color tint)
    {
        string path=Geometry+"/"+name+".mat";
        var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m){m=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(m,path);}
        m.SetColor("_BaseColor",tint);
        if(texture!=null)
        {
            m.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Art+"/"+texture+".png"));
            FoundryPigment.BindMinerals(m,true);
        }
        m.SetFloat("_Smoothness",.22f);
        EditorUtility.SetDirty(m);
        return m;
    }
}
