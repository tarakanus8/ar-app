package com.thoughtss.vision;
import java.nio.*;
import java.util.*;
import java.nio.file.*;
import java.security.*;

public final class Replay {
    private static int play(ExpressionFilter.Corrections prefs,float[] p){
        ExpressionFilter f=new ExpressionFilter(prefs);
        ExpressionFilter.Sample sample=null;
        for(int i=1;i<=8;i++)sample=f.push(p,i*80000000L);
        return sample.current;
    }
    public static void main(String[] args)throws Exception{
        int[][] counts=new int[7][7];
        int total=0,agree=0,changed=0,same=0,matched=0,mistakes=0,repeated=0,wrongcount=0;
        Set<String> seen=new HashSet<>();
        ArrayList<float[]> neutral=new ArrayList<>();
        List<ExpressionFilter.Corrections> rules=new ArrayList<>();
        try(ExpressionModel model=new ExpressionModel(Files.readAllBytes(Paths.get(args[0])))){
          for(int set=1;set<args.length;set++){
            Path dir=Paths.get(args[set]);
            for(int i=0;i<7;i++)for(int k=0;k<8;k++){
                String name=i+"_"+k;
                byte[] raw=Files.readAllBytes(dir.resolve(name+".buf"));
                if(!seen.add(Arrays.toString(MessageDigest.getInstance("SHA-256").digest(raw))))continue;
                float[] p=new float[10];
                ByteBuffer.wrap(Files.readAllBytes(dir.resolve(name+".points"))).order(ByteOrder.LITTLE_ENDIAN).asFloatBuffer().get(p);
                float[] m=FaceCrop.fit(p,320,320);
                if(m==null)continue;
                float[] scores=model.predict(PhotoTest.warp(raw,320,320,m));
                ExpressionFilter.Corrections prefs=new ExpressionFilter.Corrections();
                int shown=play(prefs,scores);total++;counts[i][shown]++;
                if(i==shown){agree++;if(i==0)neutral.add(scores);}
                else{mistakes++;prefs.remember(scores,i);if(i!=0)rules.add(prefs);}
                m[2]+=m[0];m[3]-=.6f*m[0];
                float[] moved=model.predict(PhotoTest.warp(raw,320,320,m));
                if(play(new ExpressionFilter.Corrections(),moved)==shown)same++;
                if(shown!=i && play(prefs,moved)==i)matched++;
            }
          }
        }
        for(ExpressionFilter.Corrections c:rules)for(float[] s:neutral){
            repeated++;if(play(c,s)!=0)wrongcount++;
        }
        System.out.printf("Fixed images through game filter %d/%d; same result after small crop shift %d/%d%n",agree,total,same,total);
        for(int[] row:counts)System.out.println(Arrays.toString(row));
        System.out.printf("After incorrect detection, correction and crop shift %d/%d intended. Cross-check unrelated neutral %d/%d false overrides%n",matched,mistakes,wrongcount,repeated);
    }
}
