using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public sealed class ArenaFighterArtTests
{
    const string Art="Assets/_Project/Art/Characters/ArenaFigures";

    [Test]
    public void OwlsSupportHandStaysOnTheCrossbowThroughRecoil()
    {
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/GuardianArena/BlueHero.prefab");
        var actor=Object.Instantiate(prefab).GetComponent<GuardianActor>();
        try
        {
            var view=ArenaFighterVisual.Attach(actor,"owl");
            var skin=view.GetComponentInChildren<SkinnedMeshRenderer>(true);
            var joints=skin.bones;
            var bind=skin.sharedMesh.bindposes;
            var shot=view.library.motions[(int)ArenaFighterMotion.Move.OwlShot];
            Vector3 Point(ArenaFighterModel.Bone joint,Vector3 rest)=>
                joints[(int)joint].TransformPoint(bind[(int)joint].MultiplyPoint3x4(rest));
            foreach(float time in new[]{0f,.22f,.5f,.9f,1f})
            {
                shot.SampleAnimation(skin.gameObject,shot.length*time);
                var hand=Point(ArenaFighterModel.Bone.LeftForearm,new Vector3(-.342845f,.85186f,.10314f));
                var seat=Point(ArenaFighterModel.Bone.RightForearm,new Vector3(.311405f,.773282f,.235250f));
                Assert.Less(Vector3.Distance(hand,seat),.012f,"offhand misses the stock");
                var rail=Point(ArenaFighterModel.Bone.RightForearm,new Vector3(.275077f,.685065f,.379326f))
                    -Point(ArenaFighterModel.Bone.RightForearm,new Vector3(.429576f,.958182f,.106209f));
                Assert.Less(Vector3.Angle(rail,skin.transform.forward),5,"crossbow aims across the actor");
            }
        }
        finally {Object.DestroyImmediate(actor.gameObject);}
    }

    [Test]
    public void LiveHeroPrefabRebindsEachSculptAndMovesItsOwnHands()
    {
        var prefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/GuardianArena/BlueHero.prefab");
        var actor=Object.Instantiate(prefab).GetComponent<GuardianActor>();
        var posed=new Mesh();
        try
        {
            SkinnedMeshRenderer first=null;
            foreach(string key in new[]{"wolf","fox","owl","bat","moth","wolf"})
            {
                var view=ArenaFighterVisual.Attach(actor,key);
                var skin=view.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if(first)Assert.AreSame(first,skin,"character switch rebuilt the actor");
                first=skin;
                var mesh=skin.sharedMesh;
                Assert.AreSame(view.library.models[ArenaFighterModel.Index(key)],mesh,key);
                var bind=mesh.bindposes;
                var joints=skin.bones;
                for(int i=1;i<joints.Length;i++)
                {
                    int parent=ArenaFighterModel.Parents[i];
                    var center=bind[i].inverse.MultiplyPoint3x4(Vector3.zero);
                    var parentCenter=bind[parent].inverse.MultiplyPoint3x4(Vector3.zero);
                    Assert.Less(Vector3.Distance(joints[i].localPosition,center-parentCenter),.0001f,key+" "+i);
                    Assert.Less(Vector3.Distance(center,ArenaFighterModel.RigPivot(ArenaFighterModel.Index(key),i)),
                        .00015f,key+" baked pivot "+i);
                }
                var bindVertices=mesh.vertices;
                var weights=mesh.boneWeights;
                var regions=mesh.uv2;
                int right=(int)ArenaFighterModel.Bone.RightForearm;
                float belowElbow=bind[right].inverse.MultiplyPoint3x4(Vector3.zero).y-.08f;
                var hand=Enumerable.Range(0,mesh.vertexCount).Where(i=>weights[i].boneIndex0==right&&
                    weights[i].weight0>.99f&&bindVertices[i].y<belowElbow&&
                    (regions.Length==0||regions[i]==Vector2.zero)).ToArray();
                Assert.Greater(hand.Length,250,key+" lacks a discrete right hand/forearm");
                var clip=view.library.motions[(int)ArenaFighterMotion.Move.Shot];
                clip.SampleAnimation(skin.gameObject,clip.length*.22f);
                skin.BakeMesh(posed);
                var posedVertices=posed.vertices;
                float travel=hand.Average(i=>posedVertices[i].z-bindVertices[i].z);
                Assert.Greater(travel,.18f,key+" hands stayed painted on the torso during the shot");
            }
        }
        finally {Object.DestroyImmediate(posed);Object.DestroyImmediate(actor.gameObject);}
    }

    [Test]
    public void FoxRetainsTwoGroundedPawsBelowTheAnkleWraps()
    {
        var library=AssetDatabase.LoadAssetAtPath<ArenaFighterLibrary>(Art+"/ArenaFighterLibrary.asset");
        var points=library.models[ArenaFighterModel.Index("fox")].vertices;
        foreach(int side in new[]{-1,1})
        {
            var sole=points.Where(p=>p.x*side>0&&p.y<.045f).ToArray();
            Assert.Greater(sole.Length,10,"missing fox foot");
            Assert.That(sole.Min(p=>p.y),Is.LessThan(.025f),"foot height");
            Assert.That(sole.Max(p=>p.x)-sole.Min(p=>p.x),Is.GreaterThan(.045f),"toe span");
            Assert.That(sole.Max(p=>p.z)-sole.Min(p=>p.z),Is.GreaterThan(.065f),"foot length");
        }
    }

    [Test]
    public void EverySelectableFigureShipsItsCarvedTurnaroundAndIndividualPaint()
    {
        var library=AssetDatabase.LoadAssetAtPath<ArenaFighterLibrary>(Art+"/ArenaFighterLibrary.asset");
        Assert.That(library,Is.Not.Null);
        var originals=new HashSet<Texture>();
        foreach(string rosterKey in Roster.Keys)
        {
            string key=rosterKey.ToLowerInvariant();
            int model=ArenaFighterModel.Index(key);
            var mesh=library.models[model];
            uint equipmentFaces=0;
            string equipment=Art+"/Source~/Regalia/"+key+".bin";
            if(key=="wolf"||key=="fox"||key=="owl"||key=="hawk")Assert.IsTrue(File.Exists(equipment),key+" fitted equipment source");
            if(File.Exists(equipment))
            {
                using var parts=new BinaryReader(File.OpenRead(equipment));
                Assert.AreEqual("PFRG",new string(parts.ReadChars(4)),key);
                Assert.AreEqual(1u,parts.ReadUInt32(),key+" equipment version");
                int partVertices=parts.ReadInt32();
                equipmentFaces=parts.ReadUInt32();
                var region=mesh.uv2;
                Assert.AreEqual(mesh.vertexCount,region.Length,key+" equipment UV regions");
                int boundary=region.Length-partVertices;
                Assert.IsTrue(region.Take(boundary).All(v=>v==Vector2.zero),key+" body region");
                Assert.IsTrue(region.Skip(boundary).All(v=>v==Vector2.right),key+" equipment region");
                var faces=mesh.triangles;
                int firstPart=faces.Length-checked((int)equipmentFaces)*3;
                Assert.IsTrue(faces.Take(firstPart).All(v=>v<boundary),key+" body triangles");
                Assert.IsTrue(faces.Skip(firstPart).All(v=>v>=boundary),key+" equipment triangles");
                if(key=="hawk")
                {
                    var jointUsage=mesh.boneWeights.Skip(boundary)
                        .Where(w=>w.weight0>.99f).GroupBy(w=>w.boneIndex0)
                        .ToDictionary(g=>g.Key,g=>g.Count());
                    foreach(var joint in new[]{ArenaFighterModel.Bone.LeftArm,ArenaFighterModel.Bone.LeftForearm,
                        ArenaFighterModel.Bone.RightArm,ArenaFighterModel.Bone.RightForearm})
                        Assert.That(jointUsage.TryGetValue((int)joint,out int n)&&n>150,Is.True,joint+" fitted hawk sleeve");
                }
            }
            uint ruffFaces=0;
            if(key=="wolf"||key=="fox"||key=="hawk"||key=="owl")
            {
                using var ruff=new BinaryReader(File.OpenRead(Art+"/Source~/Ruffs/"+key+".bin"));
                Assert.AreEqual("PFRG",new string(ruff.ReadChars(4)),key+" fitted neck sculpt");
                Assert.AreEqual(1u,ruff.ReadUInt32(),key+" neck sculpt version");
                Assert.Greater(ruff.ReadUInt32(),1000u,key+" neck sculpt vertices");
                ruffFaces=ruff.ReadUInt32();
                Assert.Greater(ruffFaces,2000u,key+" neck sculpt faces");
            }
            using(var reader=new BinaryReader(File.OpenRead(Art+"/Source~/Sculpts/"+key+".bin")))
            {
                Assert.AreEqual("PFSC",new string(reader.ReadChars(4)),key);
                Assert.AreEqual(1u,reader.ReadUInt32(),key+" sculpt version");
                Assert.Greater(reader.ReadUInt32(),10000u,key+" carved geometry");
                Assert.AreEqual(reader.ReadUInt32()+ruffFaces+equipmentFaces,(uint)(mesh.triangles.Length/3),key+" baked triangle count");
            }
            int blended=mesh.boneWeights.Count(w=>w.weight1>.01f);
            Assert.Greater(blended,mesh.vertexCount/10,key+" joint blending");
            var material=library.MaterialFor(model,0);
            Assert.AreNotSame(library.teams[0],material,key+" default material");
            var paint=material.GetTexture("_BaseMap");
            Assert.IsTrue(paint&&paint.width>=2048&&paint.height>=2048,key+" production paint");
            Assert.IsTrue(originals.Add(paint),key+" reuses another fighter's painting");
        }
    }

    [Test]
    public void EveryWeightedMeshHasFiniteBoundsUnitNormalsAndValidPaintCoordinates()
    {
        var library=AssetDatabase.LoadAssetAtPath<ArenaFighterLibrary>(Art+"/ArenaFighterLibrary.asset");
        Assert.That(library,Is.Not.Null);
        bool Finite(float x)=>!float.IsNaN(x)&&!float.IsInfinity(x);
        bool ValidPosition(Vector3 v)=>Finite(v.x)&&Finite(v.y)&&Finite(v.z);
        foreach(var mesh in library.models)
        {
            Assert.IsTrue(ValidPosition(mesh.bounds.min)&&ValidPosition(mesh.bounds.max),mesh.name+" bounds");
            Assert.IsTrue(mesh.vertices.All(ValidPosition),mesh.name+" vertex");
            Assert.IsTrue(mesh.normals.All(n=>ValidPosition(n)&&Mathf.Abs(n.sqrMagnitude-1)<.02f),mesh.name+" normal");
            Assert.IsTrue(mesh.uv.All(uv=>uv.x>0&&uv.x<1&&uv.y>0&&uv.y<1),mesh.name+" atlas coordinates");
        }
    }

    [Test]
    public void EveryArenaActorShipsTheBakedLibraryAndEveryHeroOwnsAPortrait()
    {
        var art=AssetDatabase.LoadAssetAtPath<ArenaFighterLibrary>(Art+"/ArenaFighterLibrary.asset");
        Assert.That(art,Is.Not.Null);
        Assert.AreEqual(ArenaFighterModel.Keys.Length,art.models.Length);
        Assert.AreEqual(ArenaFighterModel.Keys.Length,art.models.Distinct().Count());
        var portraits=new HashSet<Sprite>();
        int actors=0;
        foreach(var id in AssetDatabase.FindAssets("t:Prefab",new[]{"Assets/_Project/Prefabs"}))
        {
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(id));
            var player=prefab.GetComponent<PlayerSkills>();
            if(!player&&!prefab.GetComponent<GuardianActor>())continue;
            actors++;
            Assert.AreSame(art,prefab.GetComponent<ArenaFighterVisual>().library,prefab.name);
            if(!player)continue;
            var kit=player.Kit;
            Assert.IsTrue(kit.portrait,kit.name);
            Assert.IsTrue(portraits.Add(kit.portrait),kit.name+" reuses another hero's portrait");
            Assert.AreEqual(256,kit.portrait.rect.width);
        }
        Assert.AreEqual(Roster.Keys.Length + 6,actors);
        Assert.AreEqual(Roster.Keys.Length,portraits.Count);
        for(int i=0;i<art.models.Length;i++)
        {
            var mesh=art.models[i];
            int bones=mesh.bindposes.Length;
            Assert.AreEqual(ArenaFighterModel.Pivots.Length,bones,mesh.name);
            Assert.AreEqual(mesh.vertexCount,mesh.boneWeights.Length,mesh.name);
            Assert.AreEqual(mesh.vertexCount,mesh.uv.Length,mesh.name);
            Assert.Less(mesh.vertexCount,65000,mesh.name);
            int vertices=mesh.vertexCount;
            Assert.IsTrue(mesh.triangles.All(t=>t>=0&&t<vertices),mesh.name+" triangle buffer");
            Assert.IsTrue(mesh.boneWeights.All(w=>
                Mathf.Abs(w.weight0+w.weight1+w.weight2+w.weight3-1)<.002f &&
                w.weight0>0&&w.weight1>=0&&w.weight2>=0&&w.weight3>=0 &&
                w.boneIndex0>=0&&w.boneIndex0<bones&&w.boneIndex1>=0&&w.boneIndex1<bones&&
                w.boneIndex2>=0&&w.boneIndex2<bones&&w.boneIndex3>=0&&w.boneIndex3<bones),mesh.name);
        }
    }

    [Test]
    public void ShippedJabMovesTheRightArmOnTheProductionHierarchy()
    {
        var art=AssetDatabase.LoadAssetAtPath<ArenaFighterLibrary>(Art+"/ArenaFighterLibrary.asset");
        Assert.AreEqual(ArenaFighterMotion.Duration.Length,art.motions.Distinct().Count());
        var root=new GameObject("Figure test");
        try
        {
            Transform[] joints=new Transform[ArenaFighterModel.Pivots.Length];
            for(int i=0;i<joints.Length;i++)
            {
                int parent=ArenaFighterModel.Parents[i];
                joints[i]=new GameObject(((ArenaFighterModel.Bone)i).ToString()).transform;
                joints[i].SetParent(parent<0?root.transform:joints[parent],false);
            }
            var jab=art.motions[(int)ArenaFighterMotion.Move.JabR];
            Assert.That(jab.length,Is.EqualTo(.38f).Within(.005f));
            var arm=joints[(int)ArenaFighterModel.Bone.RightArm];
            jab.SampleAnimation(root,0);
            Quaternion ready=arm.localRotation;
            jab.SampleAnimation(root,.12f);
            Assert.Greater(Quaternion.Angle(ready,arm.localRotation),45);
            var idle=art.motions[(int)ArenaFighterMotion.Move.Idle];
            idle.SampleAnimation(root,0);
            var breath=joints[0].localPosition;
            idle.SampleAnimation(root,idle.length*.25f);
            Assert.Greater((joints[0].localPosition-breath).y,.005f);
        }
        finally {Object.DestroyImmediate(root);}
    }
}

