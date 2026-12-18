package com.thoughtss.vision;

import ai.onnxruntime.*;
import java.util.Collections;
import java.nio.*;

public final class ExpressionModel implements AutoCloseable {
    private static final int N=FaceCrop.SIZE*FaceCrop.SIZE;
    private static final int[] TO_GAME={3,6,5,1,0,4,2};
    private final OrtSession session;
    private final OnnxTensor tensor;
    private final FloatBuffer input=ByteBuffer.allocateDirect(N*3*4).order(ByteOrder.nativeOrder()).asFloatBuffer();

    public ExpressionModel(byte[] bytes) throws OrtException {
        OrtEnvironment env=OrtEnvironment.getEnvironment();
        try(OrtSession.SessionOptions options=new OrtSession.SessionOptions()){
            options.setIntraOpNumThreads(2);
            options.setInterOpNumThreads(1);
            session=env.createSession(bytes,options);
        }
        try{tensor=OnnxTensor.createTensor(env,input,new long[]{1,3,112,112});}
        catch(OrtException | RuntimeException e){session.close();throw e;}
    }
    public float[] predict(byte[] rgba) throws OrtException {
        if(rgba.length!=4*N)throw new IllegalArgumentException("Expected 112x112 RGBA");
        for(int i=0;i<N;i++){
            input.put(i,(rgba[4*i]&255)/127.5f-1f);
            input.put(i+N,(rgba[4*i+1]&255)/127.5f-1f);
            input.put(i+2*N,(rgba[4*i+2]&255)/127.5f-1f);
        }
        try(OrtSession.Result result=session.run(Collections.singletonMap("data",tensor))){
            float[] logits=((float[][])result.get(0).getValue())[0];
            float max=Float.NEGATIVE_INFINITY;
            for(float l:logits)max=Math.max(max,l);
            float[] scores=new float[7];
            float sum=0;
            for(int j=0;j<7;j++){
                float score=(float)Math.exp(logits[j]-max);
                sum+=score;scores[TO_GAME[j]]=score;
            }
            if(!(sum>0))throw new IllegalStateException("Invalid expression scores");
            for(int k=0;k<7;k++)scores[k]/=sum;
            return scores;
        }
    }
    public void close() throws OrtException {tensor.close();session.close();}
}
