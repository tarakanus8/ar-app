package com.thoughtss.playtest;
import java.nio.FloatBuffer;
import java.util.Arrays;

public final class ReadoutTest {
    private static FloatBuffer face(int brow, int squeeze) {
        FloatBuffer a=FloatBuffer.allocate(468*3);
        a.put(10*3+1,.068f);a.put(168*3+1,.004f);
        a.put(33*3,-.05f);a.put(263*3,.05f);
        a.put(107*3,-(.31f+squeeze*.001f)*.05f);
        a.put(336*3,(.31f+squeeze*.001f)*.05f);
        for(int i:new int[]{107,336})a.put(3*i+1,.018f+brow*.0001f);
        return a;
    }
    private static void send(FaceReactions f,int fps,int brow,int squeeze,int frames){
        FloatBuffer a=face(brow,squeeze);
        for(int i=0;i<frames;i++)f.Observe(a,1f/fps,0f,0f);
    }
    private static void check(boolean ok,String name){if(!ok)throw new AssertionError(name);}
    public static void main(String[] args) {
        int[] readings={-1,-5,3,8};
        for(int fps:new int[]{20,30,60}){
            FaceReactions f=new FaceReactions();
            send(f,fps,0,0,fps);
            int min=1000,max=-1000;
            for(int i=0;i<fps*3;i++){
                send(f,fps,readings[i%4],0,1);
                int[] values=f.readout();
                if(f.canInspect()){
                    min=Math.min(min,values[3]);max=Math.max(max,values[3]);
                    check(values[0]==0&&values[1]==0,"noisy brow should be neutral");
                }
            }
            System.out.println(fps+" fps, repeated -1,-5,3,8 => "+min+".."+max);
            check(max-min<=3 && min>=-3 && max<=3 && min<=max,"jitter bounds");
            FaceReactions resumed=f.neutralReference();
            check(!resumed.canInspect()&&resumed.ready(),"carry only rest");
            send(resumed,fps,-23,-15,fps);
            int[] a=resumed.readout();
            check(a[0]==3 && a[3]<=-21 && a[5]<=-14,"intentional frown "+Arrays.toString(a));
            check(resumed.canInspect(),"enough stationary frames");
            resumed=resumed.neutralReference();
            send(resumed,fps,0,0,fps);
            check(resumed.Current==Reaction.Neutral,"release after inspection");
            check(Math.abs(resumed.readout()[3])<=2,"reference corruption");
            resumed.Observe(face(-15,-12),1f/fps,0,.2f);
            check(!resumed.canInspect(),"stale samples after rapid pitch change");
            send(resumed,fps,0,0,2*fps);
            check(resumed.canInspect()&&resumed.Current==Reaction.Neutral,"settled after nod");
            resumed.Reset();
            check(!resumed.ready()&&!resumed.canInspect(),"reset");
        }
    }
}
