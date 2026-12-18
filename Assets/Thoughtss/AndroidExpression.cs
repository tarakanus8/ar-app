using UnityEngine;
using Unity.Collections;

namespace Thoughtss
{
    internal sealed class AndroidExpression
    {
        public const int Loading = -1;
        public const int Unavailable = -2;
        public const int Outside = -3;
#if UNITY_ANDROID && !UNITY_EDITOR
        private const string Bridge = "com.thoughtss.vision.LocalVision";
        private AndroidJavaObject engine;
        private AndroidJavaClass bridge;
        private readonly float[] points = new float[10];
        private readonly sbyte[] rgba = new sbyte[112 * 112 * 4];
        private int frame;
        private bool outside;
#endif
        public void Start()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            Stop();
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var context = activity.Call<AndroidJavaObject>("getApplicationContext"))
                {
                    bridge = new AndroidJavaClass(Bridge);
                    engine = new AndroidJavaObject(Bridge, context);
                }
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Thoughtss model unavailable: " + e.Message);
                Stop();
            }
#endif
        }

        public void Reset()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            frame = -1;
            outside = false;
            if (engine == null) return;
            try { engine.Call("reset"); }
            catch (System.Exception e) { Debug.LogWarning(e.Message); Stop(); }
#endif
        }

        public void Stop()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (engine != null)
            {
                try { engine.Call("close"); }
                catch (System.Exception e) { Debug.LogWarning(e.Message); }
                engine.Dispose();
                engine = null;
            }
            bridge?.Dispose();
            bridge = null;
            System.Array.Clear(rgba, 0, rgba.Length);
            frame = -1;
            outside = false;
#endif
        }

        public int Read(Camera camera, CameraPreview preview, Transform face, NativeArray<Vector3> mesh)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (engine == null) return Unavailable;
            if (!preview.HasFrame) return Loading;
            try
            {
                if (frame != preview.FrameNumber && engine.Call<bool>("wantsFrame"))
                {
                    frame = preview.FrameNumber;
                    int width = Screen.width, height = Screen.height;
                    Project(camera, face, (mesh[33] + mesh[133] + mesh[159] + mesh[145]) * .25f, 0);
                    Project(camera, face, (mesh[263] + mesh[362] + mesh[386] + mesh[374]) * .25f, 2);
                    Project(camera, face, mesh[1], 4);
                    Project(camera, face, mesh[61], 6);
                    Project(camera, face, mesh[291], 8);
                    float[] m = bridge.CallStatic<float[]>("fit", points, width, height);
                    outside = m == null || m.Length != 4;
                    if (!outside)
                    {
                        preview.CopyFace(m, width, height, rgba);
                        engine.Call("submit", rgba);
                    }
                }
                int label = engine.Call<int>("label");
                return outside && label == Loading ? Outside : label;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Thoughtss model error: " + e.Message);
                Stop();
                return Unavailable;
            }
#else
            return Unavailable;
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private void Project(Camera camera, Transform face, Vector3 vertex, int pos)
        {
            Vector3 p = camera.WorldToViewportPoint(face.TransformPoint(vertex));
            points[pos] = p.z > camera.nearClipPlane ? p.x * Screen.width : -1f;
            points[pos + 1] = (1f - p.y) * Screen.height;
        }
#endif
    }
}
