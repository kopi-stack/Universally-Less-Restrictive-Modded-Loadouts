// Translation-only Unity substitutes. Compile with the two production geometry files.
using System;
using System.Collections.Generic;
using UnityEngine;
using ULRML.Fit;
using V=System.Numerics.Vector3;
namespace UnityEngine {
 public struct Vector3 {
    V p;
    public float x=>p.X; public float y=>p.Y; public float z=>p.Z;
    public Vector3(float x,float y,float z){p=new V(x,y,z);}
    public float this[int i]=>i==0?x:i==1?y:z;
    public float sqrMagnitude=>p.LengthSquared();
    public static implicit operator Vector3(V v)=>new Vector3{p=v};
    public static float Dot(Vector3 a,Vector3 b)=>V.Dot(a.p,b.p);
    public static Vector3 Min(Vector3 a,Vector3 b)=>V.Min(a.p,b.p);
    public static Vector3 Max(Vector3 a,Vector3 b)=>V.Max(a.p,b.p);
    public static Vector3 operator +(Vector3 a,Vector3 b)=>a.p+b.p;
    public static Vector3 operator -(Vector3 a,Vector3 b)=>a.p-b.p;
    public static Vector3 operator *(Vector3 a,float f)=>a.p*f;
    public static Vector3 operator /(Vector3 a,float f)=>a.p/f;
 }
 public struct Matrix4x4 {
    Vector3 pos;
    public static Matrix4x4 Translate(Vector3 p)=>new Matrix4x4{pos=p};
    public float this[int i,int j]=>i==j?1:0;
    public Matrix4x4 inverse=>Translate(pos*(-1));
    public Vector3 MultiplyPoint3x4(Vector3 p)=>p+pos;
    public static Matrix4x4 operator *(Matrix4x4 a,Matrix4x4 b)=>Translate(a.pos+b.pos);
 }
 public struct Vector3Int {
    public int x,y,z;
    public static Vector3Int FloorToInt(Vector3 p)=>new Vector3Int{x=(int)Math.Floor(p.x),y=(int)Math.Floor(p.y),z=(int)Math.Floor(p.z)};
 }
 public static class Mathf {
    public static float Min(float a,float b)=>Math.Min(a,b);
    public static int Max(int a,int b)=>Math.Max(a,b);
    public static float Abs(float a)=>Math.Abs(a);
    public static int CeilToInt(float a)=>(int)Math.Ceiling(a);
    public static float Sqrt(float a)=>(float)Math.Sqrt(a);
 }
}
public static class GeometryChecks {
    public static int Run(){
        int tests=0;
        void Check(bool ok,string msg){if(!ok)throw new Exception(msg);tests++;}
        Vector3 P(float x,float y,float z)=>new Vector3(x,y,z);
        var a=P(-1,-1,0);var b=P(1,-1,0);var c=P(1,1,0);var d=P(-1,1,0);
        var plate=new Shape(new[]{a,b,c,c,d,a},a,c);
        var found=new HashSet<Vector3Int>();
        plate.Grid.Crossings(P(.4f,0,-1),P(.4f,0,1),found);
        Check(found.Count==1,"crossing through plate");
        plate.Grid.Crossings(P(2,2,-1),P(2,2,1),found);
        Check(found.Count==1,"outside plate");
        Check(Math.Abs(plate.Grid.Distance(P(.4f,0,.06f),.2f)-.06f)<.001,"clearance to plate");
        var t=new Shape(new[]{P(-.6f,.1f,-1),P(.6f,.1f,-1),P(0,.1f,1)},P(-.6f,.1f,-1),P(.6f,.1f,1));
        Check(t.Clash(plate,new Matrix4x4())>1,"intersecting mounts");
        Check(t.Clash(plate,Matrix4x4.Translate(P(0,0,2)))==0,"separate mounts");
        Check(plate.Clash(t,new Matrix4x4())>1,"reverse contact");
        Check(!Boxes.Touch(Matrix4x4.Translate(P(3,0,0)),a,c,a,c),"translated bounds");
        Check(new TriangleGrid(Array.Empty<Vector3[]>(),a,c).Empty,"empty geometry");
        bool refused=false;
        try{new TriangleGrid(Array.Empty<Vector3[]>(),a,P(100,100,100));}catch(InvalidOperationException){refused=true;}
        Check(refused,"oversized grid rejected");
        return tests;
    }
}
