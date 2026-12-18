package com.thoughtss.vision;

public final class FaceCrop {
    public static final int SIZE=112;
    private static final float[] REF={38.2946f,51.6963f,73.5318f,51.5014f,
        56.0252f,71.7366f,41.5493f,92.3655f,70.7299f,92.2041f};

    public static float[] fit(float[] points,int width,int height) {
        if(points==null || points.length!=10 || width<1 || height<1)return null;
        float[] p=points.clone();
        for(int i=0;i<10;i+=2){
            if(!(p[i]>=0 && p[i]<width && p[i+1]>=0 && p[i+1]<height))return null;
        }
        if(p[0]>p[2]){
            for(int i:new int[]{0,1,6,7}){float tmp=p[i];p[i]=p[i+2];p[i+2]=tmp;}
        }
        float dx=p[2]-p[0],dy=p[3]-p[1],span2=dx*dx+dy*dy;
        if(!(span2>=24*24 && dx*dx>.25f*span2))return null;
        float mx=(p[6]+p[8]-p[0]-p[2])*.5f,my=(p[7]+p[9]-p[1]-p[3])*.5f;
        if(dx*my-dy*mx<.45f*span2)return null;
        float rx=0,ry=0,x=0,y=0;
        for(int i=0;i<10;i+=2){rx+=REF[i];ry+=REF[i+1];x+=p[i];y+=p[i+1];}
        rx/=5;ry/=5;x/=5;y/=5;
        float dot=0,cross=0,norm=0;
        for(int i=0;i<10;i+=2){
            float u=REF[i]-rx,v=REF[i+1]-ry;
            dot+=u*(p[i]-x)+v*(p[i+1]-y);
            cross+=u*(p[i+1]-y)-v*(p[i]-x);
            norm+=u*u+v*v;
        }
        float a=dot/norm,b=cross/norm;
        return new float[]{a,b,x-a*rx+b*ry,y-b*rx-a*ry};
    }
    public static void texture(float[] m, int width,int height,java.nio.FloatBuffer camera,java.nio.FloatBuffer crop){
        crop.clear();
        for(int i=0;i<4;i++){
            float u=(i%2)*SIZE-.5f,v=(i/2)*SIZE-.5f;
            float x=(m[0]*u-m[1]*v+m[2])/width;
            float y=1f-(m[1]*u+m[0]*v+m[3])/height;
            for(int k=0;k<2;k++){
                float origin=camera.get(k);
                crop.put(origin+x*(camera.get(k+2)-origin)+y*(camera.get(k+4)-origin));
            }
        }
        crop.flip();
    }
}
