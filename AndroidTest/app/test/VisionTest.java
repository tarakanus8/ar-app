package com.thoughtss.vision;

import java.nio.*;
import static java.lang.Math.*;
import java.util.Arrays;

public final class VisionTest {
    static int checks;
    static void ok(boolean b){if(!b)throw new AssertionError("case "+checks);checks++;}
    static void near(float a,float b){ok(abs(a-b)<.00015f);}
    static float[] values(int i){
        float[] p=new float[7];
        Arrays.fill(p,.01f);p[i]=.94f;return p;
    }
    static void checkOrientation(){
        float[] ref={38.2946f,51.6963f,73.5318f,51.5014f,56.0252f,71.7366f,41.5493f,92.3655f,70.7299f,92.2041f};
        int w=720,h=1280;
        for(int swap=0;swap<2;swap++)for(int degree=-40;degree<=40;degree+=10){
            float a=3f*(float)cos(toRadians(degree)),b=3f*(float)sin(toRadians(degree));
            float[] key=new float[10];
            for(int i=0;i<10;i+=2){
                int j=swap==1?new int[]{2,0,4,8,6}[i/2]:i;
                key[j]=a*ref[i]-b*ref[i+1]+233;
                key[j+1]=b*ref[i]+a*ref[i+1]+430;
            }
            float[] m=FaceCrop.fit(key,w,h);
            ok(m!=null);near(a,m[0]);near(b,m[1]);near(233,m[2]);near(430,m[3]);
            for(int rotation=0;rotation<4;rotation++)for(int mirror=0;mirror<2;mirror++){
                FloatBuffer original=FloatBuffer.allocate(8),crop=FloatBuffer.allocate(8);
                for(int i=0;i<4;i++){
                    float x=i%2,y=i/2;
                    if(mirror==1)x=1-x;
                    for(int t=0;t<rotation;t++){float old=x;x=1-y;y=old;}
                    original.put(x);original.put(y);
                }
                original.flip();
                FaceCrop.texture(m,w,h,original,crop);
                for(int i=0;i<4;i++){
                    float x=crop.get(),y=crop.get();
                    for(int t=0;t<rotation;t++){float old=x;x=y;y=1-old;}
                    if(mirror==1)x=1-x;
                    float u=(i%2)*112-.5f,v=(i/2)*112-.5f;
                    near(x,(a*u-b*v+233)/w);near(1-y,(b*u+a*v+430)/h);
                }
            }
        }
        ok(FaceCrop.fit(new float[10],w,h)==null);
        ref[5]=Float.NaN;ok(FaceCrop.fit(ref,w,h)==null);
    }
    public static void main(String[] args) {
        checkOrientation();
        for(long step:new long[]{75000000L,100000000L,200000000L}){
            ExpressionFilter.Corrections c=new ExpressionFilter.Corrections();
            ExpressionFilter f=new ExpressionFilter(c);
            long now=2000000000L;
            for(int i=0;i<7;i++){
                for(int j=0;j<7;j++){
                    for(int n=0;n<6;n++)f.push(values(i),now+=step);
                    ok(f.push(values(j),now+=step).current==i);
                    for(int n=0;n<8;n++)f.push(values(j),now+=step);
                    ok(f.push(values(j),now+=step).current==j);
                    for(int n=0;n<7;n++)f.push(values(0),now+=step);
                    ok(f.push(values(0),now+=step).current==0);
                }
            }
            c.remember(values(3),6);ok(c.any());
            for(int n=0;n<9;n++)f.push(values(3),now+=step);
            ok(f.push(values(3),now+=step).current==6);
            ok(f.push(values(3),now+=step).corrected);
            for(int n=0;n<9;n++)f.push(values(0),now+=step);
            ok(f.push(values(0),now+=step).current==0);
            c.clear();ok(!c.any());
            for(int n=0;n<9;n++)f.push(values(3),now+=step);
            ok(f.push(values(3),now+=step).current==3);
            ok(f.push(values(3),now+=1000000000L).current==0);
            f.reset();ok(f.push(values(1),now+=step).current==0);
        }
        System.out.println("Orientation + timing + correction checks passed: "+checks);
    }
}
