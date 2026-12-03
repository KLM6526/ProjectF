using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// These streams are an interchange for the portable model exporter. All data is
// read back from the saved production assets including the actual skin weights.
public static class ArenaModelExchange
{
    const string Folder = "Builds/FoundryQA/Painted/Exchange";
    [Serializable] sealed class Rig
    {
        public string[] names;
        public int[] parents;
        public Vector3[] pivots;
        public string[] clips;
        public int bodyVertices;
    }

    public static void Write()
    {
        var library=AssetDatabase.LoadAssetAtPath<ArenaFighterLibrary>(
            "Assets/_Project/Art/Characters/ArenaFigures/ArenaFighterLibrary.asset");
        foreach (string hero in Roster.Keys)
        {
            string key=hero.ToLowerInvariant();
            string directory=Path.Combine(Folder,key);
            Directory.CreateDirectory(directory);
            var mesh=library.models[ArenaFighterModel.Index(key)];
            WriteMesh(directory,mesh);
            int gearStart=Array.FindIndex(mesh.uv2,v=>v.x>.5f);
            var rig=new Rig {names=Enum.GetNames(typeof(ArenaFighterModel.Bone)),parents=ArenaFighterModel.Parents,
                bodyVertices=gearStart<0?mesh.vertexCount:gearStart};
            var bind=mesh.bindposes;
            rig.pivots=Array.ConvertAll(bind,m=>m.inverse.MultiplyPoint3x4(Vector3.zero));
            var clips=new List<AnimationClip>();
            foreach(var clip in library.motions)
            {
                if(clip.name.StartsWith("Moth",StringComparison.Ordinal)&&key!="moth")continue;
                if(clip.name.StartsWith("Owl",StringComparison.Ordinal)&&key!="owl")continue;
                if(clip.name.StartsWith("Hawk",StringComparison.Ordinal)&&key!="hawk")continue;
                clips.Add(clip);
            }
            rig.clips=clips.ConvertAll(clip=>clip.name).ToArray();
            File.WriteAllText(Path.Combine(directory,"rig.json"),JsonUtility.ToJson(rig,true));
            WritePoseSamples(directory,rig,clips);
        }
        Debug.Log("[MODEL EXCHANGE] read back production meshes, normalized rig and animation samples for "+Roster.Keys.Length+" heroes");
    }

    static void WriteMesh(string directory,Mesh mesh)
    {
        var positions=mesh.vertices; var normals=mesh.normals; var uv=mesh.uv;
        var tangents=mesh.tangents;
        if(tangents.Length!=positions.Length)throw new InvalidDataException(mesh.name+" has no tangent frame");
        var weights=mesh.boneWeights; var tris=mesh.triangles;
        using var writer=new BinaryWriter(File.Create(Path.Combine(directory,"mesh.bin")));
        writer.Write(positions.Length); writer.Write(tris.Length);
        for(int i=0;i<positions.Length;i++)
        {
            Write(writer,positions[i]); Write(writer,normals[i]);
            writer.Write(uv[i].x); writer.Write(uv[i].y);
            var w=weights[i];
            writer.Write((byte)w.boneIndex0); writer.Write((byte)w.boneIndex1);
            writer.Write((byte)w.boneIndex2); writer.Write((byte)w.boneIndex3);
            writer.Write(w.weight0); writer.Write(w.weight1); writer.Write(w.weight2); writer.Write(w.weight3);
        }
        foreach(int index in tris) writer.Write(index);
        using var basis=new BinaryWriter(File.Create(Path.Combine(directory,"tangents.bin")));
        foreach(var t in tangents){basis.Write(t.x);basis.Write(t.y);basis.Write(t.z);basis.Write(t.w);}
    }

    static void WritePoseSamples(string directory,Rig rig,List<AnimationClip> clips)
    {
        var studio=new GameObject("Model export sampling");
        try
        {
            var joints=new Transform[rig.names.Length];
            for(int i=0;i<joints.Length;i++)
            {
                int parent=rig.parents[i];
                var joint=joints[i]=new GameObject(rig.names[i]).transform;
                joint.SetParent(parent<0?studio.transform:joints[parent],false);
                joint.localPosition=rig.pivots[i]-(parent<0?Vector3.zero:rig.pivots[parent]);
            }
            using var writer=new BinaryWriter(File.Create(Path.Combine(directory,"motions.bin")));
            foreach(var clip in clips)
            {
                int intervals=Mathf.Max(1,Mathf.CeilToInt(clip.length*clip.frameRate));
                writer.Write(intervals+1);
                for(int frame=0;frame<=intervals;frame++)
                {
                    float sample=clip.length*frame/intervals;
                    clip.SampleAnimation(studio,sample);
                    writer.Write(sample);
                    Write(writer,joints[0].localPosition);
                    foreach(var joint in joints)
                    {
                        var q=joint.localRotation.normalized;
                        writer.Write(q.x); writer.Write(q.y); writer.Write(q.z); writer.Write(q.w);
                    }
                }
            }
        }
        finally {Object.DestroyImmediate(studio);}
    }

    static void Write(BinaryWriter file,Vector3 value)
    { file.Write(value.x); file.Write(value.y); file.Write(value.z); }
}
