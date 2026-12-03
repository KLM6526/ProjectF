using System;
using System.Collections.Generic;
using UnityEngine;

public static partial class ArenaFighterModel
{
    sealed partial class Builder
    {
        readonly List<Vector3> normals = new();
        const float Turn = 2 * Mathf.PI;

        int Point(Bone bone, Paint paint, Vector3 position, Vector3 normal, float u, float h)
        {
            int index = v.Count;
            v.Add(position);
            normals.Add(normal);
            uv.Add(AtlasPoint(row, paint, u, h));
            weights.Add(new BoneWeight { boneIndex0 = (int)bone, weight0 = 1f });
            return index;
        }

        void Triangle(int a, int b, int c)
        {
            if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), normals[a] + normals[b] + normals[c]) < 0)
                (b, c) = (c, b);
            tri.Add(a); tri.Add(b); tri.Add(c);
        }

        // A sequence of elliptical cross-sections. The duplicated UV seam samples normal
        // derivatives on both sides of the seam, so painted strokes wrap over a continuous surface.
        void Loft(Bone bone, Paint paint, int sides, int levels, Func<float,Vector3> spine,
            Func<float,float,Vector3> sample)
        {
            int first = v.Count;
            int stride = sides + 1;
            for (int j = 0; j <= levels; j++)
            {
                float h = (float)j / levels;
                for (int i = 0; i <= sides; i++)
                {
                    float u = (float)i / sides;
                    Vector3 position = sample(u,h);
                    Vector3 around = sample(u+.001f,h)-sample(u-.001f,h);
                    Vector3 along = sample(u,Mathf.Min(1,h+.001f))-sample(u,Mathf.Max(0,h-.001f));
                    Vector3 cross = Vector3.Cross(around,along);
                    Vector3 normal = cross / Mathf.Max(1e-14f,cross.magnitude);
                    Vector3 outwards = position-spine(h);
                    if (Vector3.Dot(normal,outwards)<0) normal=-normal;
                    if(normal.sqrMagnitude<.1f) normal=outwards.normalized;
                    Point(bone, paint, position, normal, u, h);
                    if (i==0 || j==0) continue;
                    int corner=first+j*stride+i;
                    Triangle(corner-stride-1,corner-stride,corner);
                    Triangle(corner-stride-1,corner,corner-1);
                }
            }
            // Caps have separate rim normals to keep the ends of a cuff, claw or weapon crisp.
            for (int end=0;end<=1;end++)
            {
                Vector3 tip=spine(end);
                Vector3 facing=(tip-spine(end==0 ? .015f : .985f)).normalized;
                int hub=Point(bone,paint,tip,facing,.5f,end);
                for(int i=0;i<=sides;i++)
                {
                    float u=(float)i/sides;
                    Point(bone,paint,sample(u,end),facing,.5f+.45f*Mathf.Cos(Turn*u),.5f+.45f*Mathf.Sin(Turn*u));
                    if(i>0) Triangle(hub,hub+i,hub+i+1);
                }
            }
        }

        // A fuller brow/shoulder and a narrower underside give each oval a directional silhouette.
        void Hull(Bone bone, Paint p, Vector3 center, Vector3 size, float tilt=0, int sides=8, float top=.7f)
        {
            Quaternion rot=Quaternion.Euler(0,0,tilt);
            bool hard=p==Paint.Iron||p==Paint.Brass;
            float rounded=hard?.63f:.96f;
            Vector3 Sample(float u,float h)
            {
                float a=(u-.5f)*Turn;
                float latitude=Mathf.Lerp(-1.48f,1.48f,h);
                float radius=Mathf.Pow(Mathf.Cos(latitude),rounded);
                float y=.5f*Mathf.Sin(latitude);
                float breadth=radius*Mathf.Lerp(.88f,.92f+.10f*top,h);
                return center+rot*Vector3.Scale(size,new Vector3(.5f*Mathf.Sin(a)*breadth,y,.5f*Mathf.Cos(a)*radius));
            }
            Vector3 Axis(float h) => center+rot*new Vector3(0,size.y*.5f*Mathf.Sin(Mathf.Lerp(-1.48f,1.48f,h)),0);
            Loft(bone,p,Mathf.Max(14,sides*2),8,Axis,Sample);
        }

        void Rod(Bone bone,Paint p,Vector3 a,Vector3 b,float radiusA,float radiusB,int sides=5)
        {
            Vector3 axis=(b-a).normalized;
            Vector3 right=Vector3.Cross(axis,Mathf.Abs(axis.y)<.86f?Vector3.up:Vector3.forward).normalized;
            Vector3 up=Vector3.Cross(axis,right);
            Vector3 Spine(float h) => Vector3.Lerp(a,b,h);
            Vector3 Sample(float u,float h)
            {
                float radius=Mathf.Lerp(radiusA,Mathf.Max(.00045f,radiusB),h);
                float round=Mathf.Sin(Mathf.PI*h);
                radius*=1f+(p==Paint.Fur||p==Paint.Shade?.17f:.035f)*round;
                return Spine(h)+(right*Mathf.Cos(Turn*u)+up*Mathf.Sin(Turn*u))*radius;
            }
            Loft(bone,p,Mathf.Max(8,sides+3),3,Spine,Sample);
        }

        // The follicles of a fur lock, a feather or a piece of cloth grow from a broad
        // curved base and end in a swept point. The center rib bows out in cross-section.
        void Fin(Bone bone,Paint p,Vector3 a,Vector3 b,Vector3 tip,float depth)
        {
            Vector3 start=(a+b)*.5f;
            Vector3 width=(b-a)*.5f;
            Vector3 tangent=tip-start;
            Vector3 normal=Vector3.Cross(width,tangent).normalized;
            Vector3 bodyCenter=Pivots[(int)bone];
            if(Vector3.Dot(normal,start-bodyCenter)<0)normal=-normal;
            Vector3 bow=normal*depth*.83f+width*.17f;
            Vector3 Spine(float h) => Vector3.Lerp(start,tip,h)+bow*Mathf.Sin(h*Mathf.PI);
            Vector3 Sample(float u,float h)
            {
                float sin=Mathf.Sin(Mathf.PI*h);
                float r=Mathf.Max(.003f,1f-h);
                float breadth=r*(1f+.81f*sin);
                float relief=depth*Mathf.Pow(r,.70f)*(.64f+.39f*sin);
                return Spine(h)+width*(Mathf.Cos(u*Turn)*breadth)+normal*(Mathf.Sin(u*Turn)*relief);
            }
            Loft(bone,p,10,5,Spine,Sample);
        }

        static Vector3 Cubic(Vector3 a,Vector3 controlA,Vector3 controlB,Vector3 b,float t)
        {
            float q=1f-t;
            return q*q*q*a+3*q*q*t*controlA+3*q*t*t*controlB+t*t*t*b;
        }

    }
}
