from pathlib import Path
import re,sys,shutil
src=Path(__file__).resolve().parents[2]/'Assets/Thoughtss'
out=Path(sys.argv[1]).resolve()
(out/'src').mkdir(exist_ok=True,parents=True)
(out/'assets').mkdir(exist_ok=True,parents=True)
cs=(src/'FaceReactions.cs').read_text()
s=cs[cs.index('    internal enum Reaction'):cs.rindex('}')]
s='package com.thoughtss.playtest;\nimport java.nio.FloatBuffer;\n\n'+s
s=s.replace('internal enum','enum').replace('internal sealed class','final class').replace('const ','static final ').replace('private struct','private static final class').replace('public float Mouth','float Mouth')
s=s.replace('Mathf.Lerp','lerp').replace('private Features baseline;', '''private final Features baseline=new Features();
        private final Features features=new Features();
        private float upX,upY,upZ;
        private float height(FloatBuffer m,int i){
            return m.get(i*3)*upX + m.get(i*3+1)*upY + m.get(i*3+2)*upZ;
        }
        private boolean vertical(FloatBuffer m,float width){
            float x=(m.get(263*3)-m.get(33*3))/width;
            float y=(m.get(263*3+1)-m.get(33*3+1))/width;
            float z=(m.get(263*3+2)-m.get(33*3+2))/width;
            upX=m.get(Forehead*3)-m.get(168*3);
            upY=m.get(Forehead*3+1)-m.get(168*3+1);
            upZ=m.get(Forehead*3+2)-m.get(168*3+2);
            float dot=x*upX+y*upY+z*upZ;
            upX-=x*dot;upY-=y*dot;upZ-=z*dot;
            float length=(float)Math.sqrt(upX*upX+upY*upY+upZ*upZ);
            if(!(length>.2f*width))return false;
            upX/=length;upY/=length;upZ/=length;
            return true;
        }
        private static float clamp01(float x){return Math.min(1f,Math.max(0f,x));}
        private static float lerp(float a,float b,float w){return a+(b-a)*w;}
        private static float distance(FloatBuffer mesh,int a,int b){
            float x=mesh.get(a*3)-mesh.get(b*3), y=mesh.get(a*3+1)-mesh.get(b*3+1), z=mesh.get(a*3+2)-mesh.get(b*3+2);
            return (float)Math.sqrt(x*x+y*y+z*z);
        }
        FaceReactions(){Reset();}''')
s=s.replace('private Features filtered;', 'private final Features filtered=new Features();')
s=s.replace('filtered = default;', 'filtered.AddSample(new Features(),1f); clearReadout();')
s=s.replace('float pitch = 0f','float pitch').replace('Mathf.Min','Math.min').replace('Mathf.Clamp01','clamp01')
a=s.index('            Vector3 across =')
b=s.index('            if (!Steady',a)
s=s[:a]+'            if (!vertical(mesh,eyeWidth))return;\n\n'+s[b:]
s=re.sub(r'Vector3\.Dot\(mesh\[(\d+)\], up\)',r'height(mesh,\1)',s)
s=s.replace('public bool ActiveTilt => tiltDirection != 0;', 'public boolean activeTilt(){return tiltDirection!=0;}')
s=s.replace('public bool Ready => calibration >= CalibrationTime;', 'public boolean ready(){return calibration>=CalibrationTime;}').replace('public Reaction Current { get; private set; }','public Reaction Current;')
s=s.replace('baseline = default;','baseline.AddSample(new Features(),1f);').replace('NativeArray<Vector3> mesh','FloatBuffer mesh').replace('!mesh.IsCreated || mesh.Length != 468','mesh==null || mesh.limit()!=468*3').replace('if (!Ready)','if (!ready())')
s=s.replace('float tiltSlope = 0f','float tiltSlope').replace('Mathf.Abs','Math.abs')
s=re.sub(r'\(int\)Reaction\.(Anger|Neutral|Disgust)(?! \+ 1)',r'Reaction.\1.ordinal()',s)
s=s.replace('(int)Reaction.Disgust + 1','Reaction.values().length').replace('(int)observed','observed.ordinal()').replace('(int)reaction','reaction.ordinal()').replace('evidence.Length','evidence.length')
s=re.sub(r'Vector3.Distance\(mesh\[(\d+)\], mesh\[(\d+)\]\)',r'distance(mesh,\1,\2)',s)
s=re.sub(r'mesh\[(\d+)\]\.y',lambda m:'mesh.get('+str(3*int(m[1])+1)+')',s)
a=s.index('            var features =');b=s.index('            if (!ready())')
init=s[s.index('{',a)+1:s.index('};',a)].strip()
s=s[:a]+''.join('            features.'+v.strip()+';\n' for v in re.split(r',\s*\n\s*(?=\w+ = )',init))+'\n'+s[b:]
s=s.replace('bool ','boolean ').replace('private readonly ', 'private final ')
assert '=>' not in s and '.Distance' not in s and 'NativeArray' not in s and '0.24f' in s
s=s.replace('            Confirm(observed, elapsed);','            addReadout(elapsed, observed);\n            Confirm(observed, elapsed);')
s=s.replace('                settling = .085f;', '                settling = .085f; clearReadout();')
a=s.rindex('    }')
s=s[:a]+"""
        private static final int CAPACITY=64;
        private final float[][] data=new float[CAPACITY][10];
        private final float[] durations=new float[CAPACITY];
        private int head,count;
        private float span;
        private Reaction lastObserved=Reaction.Neutral;
        private void clearReadout(){
            span=0;head=0;count=0;lastObserved=Reaction.Neutral;
        }
        private void addReadout(float dt,Reaction observed){
            lastObserved=observed;
            if(count==CAPACITY)pop();
            int idx=(head+count)%CAPACITY;
            float[] v=data[idx];
            v[0]=filtered.BrowHeight-baseline.BrowHeight;
            v[1]=filtered.BrowMiddle-baseline.BrowMiddle;
            v[2]=filtered.BrowDistance-baseline.BrowDistance;
            v[3]=filtered.EyeOpening-baseline.EyeOpening;
            v[4]=filtered.MouthOpening-baseline.MouthOpening;
            v[5]=filtered.MouthWidth-baseline.MouthWidth;
            v[6]=filtered.MouthCorners-baseline.MouthCorners;
            v[7]=filtered.UpperLip-baseline.UpperLip;
            v[8]=baseline.NoseToLip-filtered.NoseToLip;
            v[9]=filtered.CornerDifference-baseline.CornerDifference;
            durations[idx]=dt;span+=dt;count++;
            while(count>1 && span-durations[head]>=.30f)pop();
        }
        private void pop(){
            span-=durations[head];head=(head+1)%CAPACITY;count--;
        }
        boolean canInspect(){return span>=.299f && settling<=0f;}
        int[] readout(){
            int[] result=new int[13];
            result[0]=Current.ordinal();result[1]=lastObserved.ordinal();result[2]=tiltDirection;
            if(count==0)return result;
            float total=Math.min(.30f,span);
            for(int j=0;j<10;j++){
                float sum=0;
                for(int i=0;i<count;i++){
                    int k=(head+i)%CAPACITY;
                    float duration=durations[k]-(i==0?span-total:0f);
                    sum+=duration*data[k][j];
                }
                result[3+j]=Math.round(1000f*sum/total);
            }
            return result;
        }
        FaceReactions neutralReference(){
            FaceReactions next=new FaceReactions();
            next.baseline.AddSample(baseline,1f);
            next.filtered.AddSample(baseline,1f);
            next.restPitch=restPitch;
            next.calibration=CalibrationTime;
            return next;
        }
"""+s[a:]
(out/'src/FaceReactions.java').write_text(s)
shutil.copyfile(src/'MemePhrases.json',out/'assets/MemePhrases.json')
g=(src/'Gallery.androidlib/src/main/java/com/thoughtss/gallery/PhotoGallery.java').read_text()
g=g.replace('drawSticker(photo, label, phrase, stickerCorners);','drawSticker(new Canvas(photo), label, phrase, stickerCorners);').replace('private static void drawSticker(Bitmap photo,','public static void drawSticker(Canvas canvas,').replace('        Canvas canvas = new Canvas(photo);','').replace('target[i] = corners[i] * photo.getWidth();','target[i] = corners[i] * canvas.getWidth();').replace('target[i + 1] = corners[i + 1] * photo.getHeight();','target[i + 1] = corners[i + 1] * canvas.getHeight();')
(out/'src/PhotoGallery.java').write_text(g)
