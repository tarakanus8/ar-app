package com.thoughtss.vision;

import android.content.Context;
import android.util.Log;
import java.io.*;
import java.util.concurrent.*;
import java.util.Arrays;

public final class LocalVision implements AutoCloseable {
    private final ExecutorService worker=Executors.newSingleThreadExecutor();
    private final ExpressionFilter filter;
    private ExpressionModel model;
    private boolean closed,loaded,busy,failed;
    private int generation;
    private long submitted;
    private ExpressionFilter.Sample last;

    public LocalVision(Context context){this(context,new ExpressionFilter.Corrections());}
    public LocalVision(Context context,ExpressionFilter.Corrections corrections){
        filter=new ExpressionFilter(corrections);
        Context app=context.getApplicationContext();
        worker.execute(()->{
            try(InputStream asset=app.getAssets().open("expression.onnx")){
                byte[] bytes=new byte[4791892];
                int n=0;
                while(n<bytes.length){
                    int k=asset.read(bytes,n,bytes.length-n);
                    if(k<0)throw new EOFException("Model truncated");
                    n+=k;
                }
                model=new ExpressionModel(bytes);
                synchronized(this){loaded=true;}
            }catch(Exception|LinkageError|OutOfMemoryError e){fail(e);}
        });
    }
    private synchronized void fail(Throwable e){
        Log.e("Thoughtss","Expression model",e);failed=true;last=null;
    }
    public synchronized boolean wantsFrame(){
        return loaded && !closed && !busy && !failed && (submitted==0 || System.nanoTime()-submitted>=71000000L);
    }
    public synchronized void submit(byte[] rgba){
        if(!wantsFrame())return;
        int id=generation;
        long at=System.nanoTime();
        byte[] copy=rgba.clone();
        busy=true;submitted=at;
        worker.execute(()->{
            try {
                float[] probs=model.predict(copy);
                synchronized(this){
                    if(!closed && id==generation)last=filter.push(probs,at);
                }
            }catch(Exception|LinkageError|OutOfMemoryError e){fail(e);}
            finally{Arrays.fill(copy,(byte)0);synchronized(this){busy=false;}}
        });
    }
    public synchronized void reset(){
        generation++;last=null;submitted=0;filter.reset();
    }
    public synchronized ExpressionFilter.Sample sample(){
        return last!=null && System.nanoTime()-last.at<650000000L ? last : null;
    }
    public synchronized int label(){
        if(failed)return -2;
        ExpressionFilter.Sample s=sample();
        return s==null?-1:s.current;
    }
    public static float[] fit(float[] points,int width,int height){return FaceCrop.fit(points,width,height);}
    public synchronized void close(){
        if(closed)return;
        closed=true;reset();
        worker.execute(()->{
            if(model!=null)try{model.close();}catch(Exception|LinkageError e){Log.w("Thoughtss","Model close",e);}
            model=null;
        });
        worker.shutdown();
    }
}
