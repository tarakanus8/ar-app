package com.thoughtss.vision;

public final class ExpressionFilter {
    public static final class Sample {
        public final float[] scores;
        public final int top,current;
        public final boolean corrected;
        public final long at;
        Sample(float[] p,int raw,int shown,boolean adjusted,long now){
            scores=p.clone();top=raw;current=shown;corrected=adjusted;at=now;
        }
    }

    public static final class Corrections {
        private final float[][] examples=new float[7][];
        private static float distance(float[] p,float[] q){
            float overlap=0,sum=0,squares=0;
            for(int i=0;i<7;i++){
                overlap+=(float)Math.sqrt(p[i]*q[i]);
                float d=(float)Math.log((.0001f+p[i])/(.0001f+q[i]));
                sum+=d;squares+=d*d;
            }
            return Math.max(0,1-overlap)+.012f*Math.max(0,squares/7-sum*sum/49);
        }
        public synchronized void remember(float[] scores,int intended){
            if(intended<0 || intended>=7 || scores.length!=7)throw new IllegalArgumentException();
            for(int i=0;i<7;i++)if(examples[i]!=null && distance(scores,examples[i])<.007f)examples[i]=null;
            examples[intended]=scores.clone();
        }
        public synchronized void clear(){java.util.Arrays.fill(examples,null);}
        public synchronized boolean any(){for(float[] a:examples)if(a!=null)return true;return false;}
        synchronized int match(float[] p){
            int best=-1;
            float closest=2f,second=2f;
            for(int i=0;i<7;i++)if(examples[i]!=null){
                float d=distance(p,examples[i]);
                if(d<closest){second=closest;closest=d;best=i;}
                else if(d<second)second=d;
            }
            if(closest>.062f || closest+.009f>second)return -1;
            return best;
        }
    }

    private final Corrections corrections;
    private final float[] mean=new float[7];
    private long last,first;
    private int current,pending=-1,n;
    public ExpressionFilter(Corrections c){corrections=c;}
    public void reset(){last=first=0;current=n=0;pending=-1;}
    public Sample push(float[] scores,long now){
        if(last!=0 && now-last>550000000L)reset();
        boolean fresh=last==0;
        float weight=fresh?1f:1f-(float)Math.exp(-(now-last)/105000000.0);
        last=now;
        int top=0;
        for(int i=0;i<7;i++){
            mean[i]+=weight*(scores[i]-mean[i]);
            if(mean[i]>mean[top])top=i;
        }
        float runner=0;
        for(int i=0;i<7;i++)if(i!=top)runner=Math.max(runner,mean[i]);
        int observed=mean[top]<.34f || mean[top]-runner<.025f ? 0 : top;
        int preferred=corrections.match(mean);
        boolean adjusted=preferred>=0 && preferred!=observed;
        if(preferred>=0)observed=preferred;
        if(observed!=pending){pending=observed;first=now;n=1;}
        else n++;
        if(n>=2 && now-first>=100000000L)current=observed;
        return new Sample(mean,top,current,adjusted,now);
    }
}
