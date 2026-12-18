package com.thoughtss.playtest;
import java.nio.*;
import java.nio.channels.FileChannel;
import java.nio.file.*;
import java.util.Arrays;
public final class Compare {
    public static void main(String[] args) throws Exception {
        try(FileChannel file=FileChannel.open(Paths.get(args[0]),StandardOpenOption.READ)){
            ByteBuffer data=file.map(FileChannel.MapMode.READ_ONLY,0,file.size()).order(ByteOrder.LITTLE_ENDIAN);
            FaceReactions f=new FaceReactions();
            int[] counted=new int[7];
            int resets=0,frames=0;
            boolean foundFrown=false,foundGrimace=false,foundTilt=false;
            while(data.hasRemaining()){
                int size=data.getInt();
                if(size==-2){f.Reset();resets++;continue;}
                float dt=data.getFloat(), slope=data.getFloat(), pitch=data.getFloat();
                FloatBuffer mesh=null;
                if(size>=0){
                    mesh=data.asFloatBuffer();
                    mesh.limit(size*3);
                    data.position(data.position()+size*12);
                }
                f.Observe(mesh,dt,slope,pitch);
                boolean ready=data.getInt()!=0;
                int expected=data.getInt();
                frames++;
                if(ready!=f.ready() || expected!=f.Current.ordinal())
                    throw new AssertionError("frame "+frames+" got "+f.Current+" ready="+f.ready()+" expected "+Reaction.values()[expected]+" ready="+ready);
                if(ready && mesh!=null && size==468){
                    int[] values=f.readout();
                    if(values.length!=13 || values[0]!=expected || values[1]<0 || values[1]>6 ||
                            values[2]<-1 || values[2]>1)throw new AssertionError("readout "+frames);
                    if(Arrays.equals(values,new int[]{3,3,0,-16,0,-12,-15,0,0,0,16,16,0}))foundFrown=true;
                    if(Arrays.equals(values,new int[]{6,6,0,0,0,0,0,0,1,0,17,17,-33}))foundGrimace=true;
                    if(values[0]==6 && values[1]==6 && values[2]==1 && values[7]==140)foundTilt=true;
                }
                counted[expected]++;
            }
            if(!foundFrown || !foundGrimace || !foundTilt)
                throw new AssertionError("readout fixtures "+foundFrown+" "+foundGrimace+" "+foundTilt);
            System.out.println("Readout: face, lip and tilt checks passed");
            if(frames<1000 || Arrays.stream(counted).min().getAsInt()<=0)throw new AssertionError();
            System.out.println("C# == Java, frames: "+frames+", resets: "+resets);
            System.out.println(Arrays.toString(Reaction.values())+" "+Arrays.toString(counted));
        }
    }
}
