using System;
namespace Unity.Collections {
    public struct NativeArray<T> {
        private T[] data;
        public NativeArray(int size) { data = new T[size]; }
        public bool IsCreated { get {return data!=null;} }
        public int Length { get {return data.Length;} }
        public T this[int index] { get {return data[index];} set {data[index]=value;} }
    }
}
namespace UnityEngine {
    public struct Vector3 {
        public float x,y,z;
        public Vector3(float x, float y, float z=0f) {this.x=x;this.y=y;this.z=z;}
        public static Vector3 operator -(Vector3 a,Vector3 b) {return new Vector3(a.x-b.x,a.y-b.y,a.z-b.z);}
        public static Vector3 operator /(Vector3 a,float d) {return new Vector3(a.x/d,a.y/d,a.z/d);}
        public static Vector3 operator *(Vector3 a,float d) {return new Vector3(a.x*d,a.y*d,a.z*d);}
        public static float Dot(Vector3 a,Vector3 b){return a.x*b.x+a.y*b.y+a.z*b.z;}
        public float magnitude {get{return (float)Math.Sqrt(x*x+y*y+z*z);}}
        public static float Distance(Vector3 a,Vector3 b) {
            var x=a.x-b.x;var y=a.y-b.y;var z=a.z-b.z;
            return (float)Math.Sqrt(x*x+y*y+z*z);
        }
    }
    public static class Mathf {
        public static float Min(float a,float b){return Math.Min(a,b);}
        public static float Clamp01(float a){return Math.Min(1f,Math.Max(0f,a));}
        public static float Abs(float x) { return Math.Abs(x); }
        public static float Lerp(float a,float b,float t) { return a+(b-a)*Math.Max(0f,Math.Min(1f,t)); }
    }
}
