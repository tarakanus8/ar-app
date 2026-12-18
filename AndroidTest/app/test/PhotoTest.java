package com.thoughtss.vision;
import java.nio.*;
import java.nio.file.*;
import java.util.*;

public class PhotoTest {
    static byte[] warp(byte[] pixels,int w,int h,float[] m) {
        byte[] out=new byte[112*112*4];
        for(int y=0;y<112;y++)for(int x=0;x<112;x++){
            float u=m[0]*x-m[1]*y+m[2],v=m[1]*x+m[0]*y+m[3];
            int i=(int)Math.floor(u),j=(int)Math.floor(v);
            float a=u-i,b=v-j;
            for(int k=0;k<4;k++){
                float value=0;
                for(int p=0;p<2;p++)for(int q=0;q<2;q++){
                    int xx=Math.min(w-1,Math.max(0,i+p)),yy=Math.min(h-1,Math.max(0,j+q));
                    value+=(pixels[(yy*w+xx)*4+k]&255)*(p==1?a:1-a)*(q==1?b:1-b);
                }
                out[(y*112+x)*4+k]=(byte)Math.round(value);
            }
        }
        return out;
    }
    public static void main(String[] args)throws Exception{
        int[][] counts=new int[7][7];int tested=0,correct=0;
        try(ExpressionModel model=new ExpressionModel(Files.readAllBytes(Paths.get(args[0])))){
          for(int i=0;i<7;i++)for(int k=0;k<8;k++){
            String name=i+"_"+k;
            Path dir=Paths.get(args[1]);
            byte[] raw=Files.readAllBytes(dir.resolve(name+".buf"));
            float[] p=new float[10];
            ByteBuffer.wrap(Files.readAllBytes(dir.resolve(name+".points"))).order(ByteOrder.LITTLE_ENDIAN).asFloatBuffer().get(p);
            float[] m=FaceCrop.fit(p,320,320);
            if(m==null){System.out.println("bad pose "+name);continue;}
            byte[] im=warp(raw,320,320,m);
            float[] scores=model.predict(im);
            int best=0;
            for(int j=1;j<7;j++)if(scores[j]>scores[best])best=j;
            System.out.printf("%s -> %d %s%n",name,best,Arrays.toString(scores));
            counts[i][best]++;tested++;if(i==best)correct++;
          }
        }
        System.out.println("Rows = public labels, columns = predictions. Neutral, smile, surprise, anger, sadness, fear, disgust");
        for(int[] row:counts)System.out.println(Arrays.toString(row));
        System.out.printf("%d / %d%n",correct,tested);
    }
}
