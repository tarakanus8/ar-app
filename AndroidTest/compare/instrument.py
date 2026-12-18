from pathlib import Path
import sys
src=Path(sys.argv[1])/'Assets/Thoughtss/FaceReactions.cs'
cs=src.read_text().replace('public void Reset()\n        {','''private static readonly System.IO.BinaryWriter Trace = new System.IO.BinaryWriter(System.IO.File.Create("mesh.bin"));
        public FaceReactions(){Reset();}
        public void Reset()
        {
            Trace.Write(-2);''').replace('public void Observe(','''public void Observe(NativeArray<Vector3> m, float elapsed, float tiltSlope = 0f, float pitch = 0f)
        {
            ObserveRaw(m,elapsed,tiltSlope,pitch);
            Trace.Write(m.IsCreated?m.Length:-1);
            Trace.Write(elapsed);Trace.Write(tiltSlope); Trace.Write(pitch);
            if(m.IsCreated)
            {
                for(int i=0;i<m.Length;i++)
                {
                    Trace.Write(m[i].x);
                    Trace.Write(m[i].y);
                    Trace.Write(m[i].z);
                }
            }
            Trace.Write(Ready?1:0);
            Trace.Write((int)Current);
            Trace.Flush();
        }
        private void ObserveRaw(''')
Path('FaceReactions_trace.cs').write_text(cs)
