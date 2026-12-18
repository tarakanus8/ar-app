package com.thoughtss.playtest;

import android.graphics.Bitmap;
import com.thoughtss.vision.*;
import java.util.Arrays;
import android.opengl.GLES11Ext;
import android.opengl.GLSurfaceView;
import android.opengl.Matrix;
import android.util.Log;
import com.google.ar.core.*;
import com.thoughtss.gallery.PhotoGallery;
import java.io.ByteArrayOutputStream;
import java.nio.*;
import java.util.Locale;
import javax.microedition.khronos.opengles.GL10;
import javax.microedition.khronos.egl.EGLConfig;
import static android.opengl.GLES20.*;

final class Preview implements GLSurfaceView.Renderer {
    static final class State {
        final String msg,phrase;
        final int reaction;
        final float[] quad;
        State(String status){this(status,0,"",null);}
        State(String status,int index,String text,float[] points){
            msg=status;reaction=index;phrase=text;quad=points;
        }
    }

    volatile State state;
    volatile boolean ready,capture,saving,inspect;
    private final Game game;
    private final LocalVision vision;
    private final FloatBuffer cropUV=buffer();
    private final ByteBuffer pixels=ByteBuffer.allocateDirect(112*112*4);
    private final byte[] rgba=new byte[112*112*4];
    private final float[] points=new float[10],faceMatrix=new float[16];
    private int faceBuffer;
    private boolean renderError,invalidCrop;
    private ExpressionFilter.Sample shownSample;
    private boolean manual;
    private String delay="Запускаем модель…";
    private long waitStart;
    private final Session session;
    private boolean failed,needsUv=true;
    private int width,height,rotation=-1,texture,program,vertex,uv;
    private final FloatBuffer positions=buffer(),texCoords=buffer();
    private final FaceReactions classifier;
    private final float[] faceUp=new float[3];
    private long cameraTimestamp;
    private int displayed=-1;
    private String phrase="";
    private long lastTime,lastSeen;
    private AugmentedFace current;
    private Pose pose;
    private boolean flip;
    private final float[] proj=new float[16],view=new float[16],model=new float[16],
        pv=new float[16],mvp=new float[16];
    private static FloatBuffer buffer(){
        return ByteBuffer.allocateDirect(8*4).order(ByteOrder.nativeOrder()).asFloatBuffer();
    }
    Preview(Game game, Session session,FaceReactions reference) {
        this.classifier=reference!=null?reference:new FaceReactions();
        this.game=game;
        vision=new LocalVision(game.getApplicationContext(),game.corrections);
        this.session=session;
        positions.put(new float[]{-1,-1, 1,-1, -1,1, 1,1});
        positions.rewind();
    }
    private void error(Throwable e){
        Log.e("Thoughtss","AR camera",e);
        if(!failed){failed=true;game.failed(this);}
    }
    private static int shader(int type,String source){
        int shader=glCreateShader(type);
        glShaderSource(shader,source);
        glCompileShader(shader);
        int[] ok=new int[1];
        glGetShaderiv(shader,GL_COMPILE_STATUS,ok,0);
        if(ok[0]!=GL_TRUE)throw new IllegalStateException(glGetShaderInfoLog(shader));
        return shader;
    }
    @Override public void onSurfaceCreated(GL10 unused,EGLConfig config){
        try {
            int[] names=new int[1];
            glGenTextures(1,names,0);texture=names[0];
            int target=GLES11Ext.GL_TEXTURE_EXTERNAL_OES;
            glActiveTexture(GL_TEXTURE0);
            glBindTexture(target,texture);
            glTexParameteri(target,GL_TEXTURE_MIN_FILTER,GL_LINEAR);
            glTexParameteri(target,GL_TEXTURE_MAG_FILTER,GL_LINEAR);
            glTexParameteri(target,GL_TEXTURE_WRAP_S,GL_CLAMP_TO_EDGE);
            glTexParameteri(target,GL_TEXTURE_WRAP_T,GL_CLAMP_TO_EDGE);
            program=glCreateProgram();
            int v=shader(GL_VERTEX_SHADER,"attribute vec2 pos; attribute vec2 uv; varying mediump vec2 tex; void main(){gl_Position=vec4(pos,0.0,1.0);tex=uv;}");
            int f=shader(GL_FRAGMENT_SHADER,"#extension GL_OES_EGL_image_external : require\nprecision mediump float; varying mediump vec2 tex; uniform samplerExternalOES cameraImage; void main(){gl_FragColor=texture2D(cameraImage,tex);}");
            glAttachShader(program,v);glAttachShader(program,f);glLinkProgram(program);
            glDeleteShader(v);glDeleteShader(f);
            glGetProgramiv(program,GL_LINK_STATUS,names,0);
            if(names[0]!=GL_TRUE)throw new IllegalStateException(glGetProgramInfoLog(program));
            glUseProgram(program);
            glUniform1i(glGetUniformLocation(program,"cameraImage"),0);
            vertex=glGetAttribLocation(program,"pos");uv=glGetAttribLocation(program,"uv");
            session.setCameraTextureName(texture);
            faceBuffer=0;renderError=false;
            needsUv=true;
        }catch(Exception|LinkageError e){error(e);}
    }
    @Override public void onSurfaceChanged(GL10 unused,int w,int h){
        width=w;height=h;
        rotation=-1;needsUv=true;
        glViewport(0,0,w,h);
    }
    @Override public void onDrawFrame(GL10 unused){
        if(failed || width==0 || height==0)return;
        try {
            int r=game.getWindowManager().getDefaultDisplay().getRotation();
            if(r!=rotation){
                session.setDisplayGeometry(r,width,height);rotation=r;needsUv=true;
            }
            Frame frame=session.update();
            if(frame.getTimestamp()==0){glClear(GL_COLOR_BUFFER_BIT);return;}
            if(needsUv || frame.hasDisplayGeometryChanged()){
                positions.rewind();texCoords.rewind();
                frame.transformCoordinates2d(Coordinates2d.OPENGL_NORMALIZED_DEVICE_COORDINATES,
                    positions,Coordinates2d.TEXTURE_NORMALIZED,texCoords);
                needsUv=false;
            }
            glUseProgram(program);
            glActiveTexture(GL_TEXTURE0);
            glBindTexture(GLES11Ext.GL_TEXTURE_EXTERNAL_OES,texture);
            glDisable(GL_DEPTH_TEST);
            positions.rewind();texCoords.rewind();
            glVertexAttribPointer(vertex,2,GL_FLOAT,false,0,positions);
            glVertexAttribPointer(uv,2,GL_FLOAT,false,0,texCoords);
            glEnableVertexAttribArray(vertex);glEnableVertexAttribArray(uv);
            glDrawArrays(GL_TRIANGLE_STRIP,0,4);
            glDisableVertexAttribArray(vertex);glDisableVertexAttribArray(uv);
            if(frame.getTimestamp()!=cameraTimestamp){
                cameraTimestamp=frame.getTimestamp();
                state=observe(frame);ready=true;
            }
            State fresh=state;
            if(fresh==null)return;
            if(inspect){
                inspect=false;
                if(fresh.quad!=null && !capture && !saving){
                    if(shownSample!=null){
                        game.showReadout(this,shownSample,fresh.reaction,manual,classifier.ready()?classifier.neutralReference():null);
                    }else if(classifier.canInspect())game.showFallback(this,classifier.readout(),classifier.neutralReference());
                    else game.message(this,"Подержи голову ровно и повтори нажатие.");
                }
                else game.message(this,"Подожди, пока над лицом появится реплика.");
            }
            if(capture && !saving){
                saving=true;capture=false;
                save(fresh,width,height);
            }
            game.redraw();
        }catch(Exception|LinkageError e){error(e);}
    }
    private void reset(AugmentedFace face){
        current=face;classifier.Reset();pose=null;displayed=-1;vision.reset();
        shownSample=null;waitStart=0;manual=false;invalidCrop=false;
    }
    private State observe(Frame frame){
        long now=System.nanoTime();
        float dt=lastTime==0?1f/30f:(now-lastTime)*1e-9f;
        lastTime=now;
        AugmentedFace face=null;
        for(AugmentedFace a:session.getAllTrackables(AugmentedFace.class)){
            if(a.getTrackingState()==TrackingState.TRACKING){
                face=a;
                if(a.equals(current))break;
            }
        }
        if(face==null){
            shownSample=null;
            if(current!=null && now-lastSeen>600000000L)reset(null);
            return new State("Помести лицо в кадр.");
        }
        if(current==null)current=face;
        else if(!face.equals(current) || now-lastSeen>600000000L)reset(face);
        lastSeen=now;
        FloatBuffer mesh=face.getMeshVertices();
        if(mesh==null || mesh.limit()!=468*3)return new State("Получаем сетку лица…");
        int n=FaceReactions.Forehead*3;
        Pose center=face.getCenterPose();
        Pose target=center.compose(Pose.makeTranslation(mesh.get(n),mesh.get(n+1),mesh.get(n+2)));
        float[] quad=project(frame.getCamera(),target,dt);
        float slope=0;
        if(game.tiltEnabled && quad!=null){
            float dx=(quad[4]-quad[6])*width;
            if(dx>1f)slope=(quad[5]-quad[7])*height/dx;
        }
        center.getTransformedAxis(1,1f,faceUp,0);
        float pitch=view[2]*faceUp[0]+view[6]*faceUp[1]+view[10]*faceUp[2];
        classifier.Observe(mesh,Math.min(.05f,dt),slope,pitch);
        if(vision.wantsFrame() && !renderError){
            center.toMatrix(model,0);
            Matrix.multiplyMM(faceMatrix,0,pv,0,model,0);
            float[] transform=fit(mesh);
            invalidCrop=transform==null;
            if(!invalidCrop){
                try{sampleTexture(transform);}
                catch(RuntimeException e){
                    Log.e("Thoughtss","Face sampling",e);renderError=true;
                }
            }
        }
        boolean fallback=renderError || vision.label()==-2;
        shownSample=fallback?null:vision.sample();
        manual=game.tiltEnabled && classifier.ready() && classifier.activeTilt();
        if(quad==null)return new State("Помести лицо в кадр.");
        if(!fallback && !manual && shownSample==null){
            if(waitStart==0)waitStart=now;
            if(invalidCrop)return new State("Держи лицо в центре кадра.");
            return new State(now-waitStart>2200000000L?"Ждём ответ модели…":delay);
        }
        waitStart=0;
        if(fallback && !classifier.ready())return new State("Резервный режим · посмотри прямо.");
        int i=manual || fallback ? classifier.Current.ordinal() : shownSample.current;
        if(i!=displayed){
            if(displayed>=0)game.record(i);
            phrase=game.next(i);displayed=i;
        }
        String info=fallback?"Резервный режим · по точкам лица":manual?"Управление наклоном":
            shownSample.corrected?"Модель · с поправкой":"Модель · удерживай кадр для проверки";
        return new State(info,i,phrase,quad);
    }
    void close(){vision.close();}

    private static final int[][] MARKS={{33,133,159,145},{263,362,386,374},{1},{61},{291}};
    private float[] fit(FloatBuffer mesh){
        float[] m=faceMatrix;
        for(int i=0;i<MARKS.length;i++){
            float u=0,v=0;
            for(int mark:MARKS[i]){
                int k=mark*3;
                float x=mesh.get(k),y=mesh.get(k+1),z=mesh.get(k+2);
                float w=m[3]*x+m[7]*y+m[11]*z+m[15];
                if(!(w>.05f))return null;
                u+=(m[0]*x+m[4]*y+m[8]*z+m[12])/w;
                v+=(m[1]*x+m[5]*y+m[9]*z+m[13])/w;
            }
            points[i*2]=width*.5f*(1+u/MARKS[i].length);
            points[i*2+1]=height*.5f*(1-v/MARKS[i].length);
        }
        return FaceCrop.fit(points,width,height);
    }
    private void sampleTexture(float[] transform){
        FaceCrop.texture(transform,width,height,texCoords,cropUV);
        int[] previous=new int[1];
        glGetIntegerv(GL_FRAMEBUFFER_BINDING,previous,0);
        try{
            if(faceBuffer==0){
                int[] id=new int[1];
                glGenTextures(1,id,0);
                int crop=id[0];
                glBindTexture(GL_TEXTURE_2D,crop);
                glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MIN_FILTER,GL_LINEAR);
                glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MAG_FILTER,GL_LINEAR);
                glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_S,GL_CLAMP_TO_EDGE);
                glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_T,GL_CLAMP_TO_EDGE);
                glTexImage2D(GL_TEXTURE_2D,0,GL_RGBA,112,112,0,GL_RGBA,GL_UNSIGNED_BYTE,null);
                glBindTexture(GL_TEXTURE_2D,0);
                glGenFramebuffers(1,id,0);faceBuffer=id[0];
                glBindFramebuffer(GL_FRAMEBUFFER,faceBuffer);
                glFramebufferTexture2D(GL_FRAMEBUFFER,GL_COLOR_ATTACHMENT0,GL_TEXTURE_2D,crop,0);
                if(glCheckFramebufferStatus(GL_FRAMEBUFFER)!=GL_FRAMEBUFFER_COMPLETE)
                    throw new IllegalStateException("Cannot allocate expression framebuffer");
            }else glBindFramebuffer(GL_FRAMEBUFFER,faceBuffer);
            glViewport(0,0,112,112);
            positions.rewind();
            glVertexAttribPointer(vertex,2,GL_FLOAT,false,0,positions);
            glVertexAttribPointer(uv,2,GL_FLOAT,false,0,cropUV);
            glEnableVertexAttribArray(vertex);glEnableVertexAttribArray(uv);
            glDrawArrays(GL_TRIANGLE_STRIP,0,4);
            pixels.clear();
            glReadPixels(0,0,112,112,GL_RGBA,GL_UNSIGNED_BYTE,pixels);
            if(glGetError()!=GL_NO_ERROR)throw new IllegalStateException("Cannot sample face");
            pixels.rewind();pixels.get(rgba);
            vision.submit(rgba);
            Arrays.fill(rgba,(byte)0);
        }finally{
            glDisableVertexAttribArray(vertex);glDisableVertexAttribArray(uv);
            glBindFramebuffer(GL_FRAMEBUFFER,previous[0]);
            glViewport(0,0,width,height);
        }
    }
    private float[] project(Camera camera,Pose target,float dt){
        boolean first=pose==null;
        Pose next=first?target:Pose.makeInterpolated(pose,target,1f-(float)Math.exp(-24f*dt));
        camera.getProjectionMatrix(proj,0,.05f,30f);
        camera.getViewMatrix(view,0);
        Matrix.multiplyMM(pv,0,proj,0,view,0);
        next.toMatrix(model,0);
        Matrix.multiplyMM(mvp,0,pv,0,model,0);
        float[] q=new float[8];
        for(int i=0;i<4;i++){
            float x=(i==0 || i==3)?-.08f:.08f;
            float y=.025f+(i<2?.16f*154f/424f:0f);
            float depth=mvp[3]*x+mvp[7]*y+mvp[15];
            if(!(depth>.05f))return null;
            q[i*2]=.5f+.5f*(mvp[0]*x+mvp[4]*y+mvp[12])/depth;
            q[i*2+1]=.5f-.5f*(mvp[1]*x+mvp[5]*y+mvp[13])/depth;
        }
        float area=(q[4]-q[6])*(q[7]-q[1])-(q[5]-q[7])*(q[6]-q[0]);
        if(first)flip=area<0;
        if(!((flip?-area:area)>.0001f))return null;
        pose=next;
        if(flip)return new float[]{q[2],q[3],q[0],q[1],q[6],q[7],q[4],q[5]};
        return q;
    }
    private void save(State shot,int w,int h){
        try{
            ByteBuffer rgba=ByteBuffer.allocateDirect(w*h*4).order(ByteOrder.LITTLE_ENDIAN);
            glReadPixels(0,0,w,h,GL_RGBA,GL_UNSIGNED_BYTE,rgba);
            if(glGetError()!=GL_NO_ERROR)throw new IllegalStateException("Frame unavailable");
            new Thread(()->{
                try{
                    int tw=Math.min(720,w),th=Math.max(1,Math.round(tw*(float)h/w));
                    IntBuffer source=rgba.asIntBuffer();
                    int[] rgb=new int[tw*th];
                    for(int y=0;y<th;y++){
                        int row=(h-1-Math.min(h-1,(int)((y+.5f)*h/th)))*w;
                        for(int x=0;x<tw;x++){
                            int p=source.get(row+Math.min(w-1,(int)((x+.5f)*w/tw)));
                            rgb[y*tw+x]=0xff000000|((p&255)<<16)|(p&0xff00)|((p>>>16)&255);
                        }
                    }
                    Bitmap pic=Bitmap.createBitmap(rgb,tw,th,Bitmap.Config.ARGB_8888);
                    ByteArrayOutputStream png=new ByteArrayOutputStream();
                    try { pic.compress(Bitmap.CompressFormat.PNG,100,png); } finally {pic.recycle();}
                    String label=shot.quad==null?"":Game.LABELS[shot.reaction].toUpperCase(Locale.ROOT);
                    byte[] data=png.toByteArray();
                    game.publish(this,()->{
                        try{
                            PhotoGallery.save(game.getApplicationContext(),data,
                                "Thoughtss_"+System.currentTimeMillis()+".jpg",label,shot.phrase,
                                shot.quad==null?new float[0]:shot.quad);
                            game.message(null,"Снимок сохранён в альбом Thoughtss.");
                        }catch(Exception|OutOfMemoryError e){saveError(e);}
                        finally{saving=false;game.redraw();}
                    });
                }catch(Exception|OutOfMemoryError e){saving=false;saveError(e);}
            },"Thoughtss photo").start();
        }catch(Exception|OutOfMemoryError e){saving=false;saveError(e);}
    }
    private void saveError(Throwable e){
        Log.e("Thoughtss","Save error",e);game.message(null,"Не удалось сохранить фото.");
    }
}
