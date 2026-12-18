package com.thoughtss.playtest;

import android.Manifest;
import com.thoughtss.vision.ExpressionFilter;
import android.app.Activity;
import android.content.Context;
import android.content.SharedPreferences;
import android.content.pm.PackageManager;
import android.graphics.*;
import android.opengl.GLSurfaceView;
import android.os.*;
import android.util.Log;
import android.view.*;
import android.widget.FrameLayout;
import com.google.ar.core.*;
import com.thoughtss.gallery.PhotoGallery;
import java.io.*;
import java.util.*;
import java.text.SimpleDateFormat;
import org.json.*;

public final class Game extends Activity {
    static final int MENU=0, LIVE=1, DEMO=2, ACHIEVEMENTS=3, DAILY=4;
    static final int INK=0xff13111a, SURFACE=0xff252032, WHITE=0xfff8f3ff,
        MUTED=0xffc7bada, LILAC=0xffd0b7ff, LIME=0xffd9fc90;
    static final String[] LABELS={"Спокойно","Улыбка","Удивление","Злость","Грусть","Испуг","Отвращение"};
    private final String[][] phrases = new String[LABELS.length][];
    private final int[] previous = new int[LABELS.length];
    private final Random random=new Random();
    private SharedPreferences stats;
    private FrameLayout root;
    private Overlay overlay;
    private int mode=MENU;
    volatile boolean tiltEnabled;
    private boolean active, installAsked, permissionAsked, failed;
    private Session session;
    private GLSurfaceView surface;
    private Preview preview;
    private Runnable pendingPhoto;
    final ExpressionFilter.Corrections corrections=new ExpressionFilter.Corrections();
    private ExpressionFilter.Sample report;
    private String version="1.4.5-test";
    private int[] readout;
    private FaceReactions inspectionReference;
    private static final String[] METRICS={
        "Высота бровей у переносицы","Высота середины бровей","Расстояние между бровями",
        "Раскрытие глаз","Раскрытие рта","Ширина рта","Высота уголков губ",
        "Подъём верхней губы","Сокращение расстояния до носа","Разница высоты уголков губ"};
    private int demo;
    private String demoText="";
    private String status="", toast="";
    private long toastExpiry;
    private int safeTop,safeBottom,safeLeft,safeRight;

    @Override public void onCreate(Bundle b) {
        super.onCreate(b);
        try{version=getPackageManager().getPackageInfo(getPackageName(),0).versionName;}
        catch(PackageManager.NameNotFoundException ignored){}
        stats=getSharedPreferences("Thoughtss.Progress",MODE_PRIVATE);
        Arrays.fill(previous,-1);
        try (InputStream f=getAssets().open("MemePhrases.json")) {
            ByteArrayOutputStream bytes=new ByteArrayOutputStream();
            byte[] buf=new byte[4096]; int n;
            while((n=f.read(buf))!=-1) bytes.write(buf,0,n);
            JSONObject json=new JSONObject(bytes.toString("UTF-8"));
            for(Reaction r:Reaction.values()){
                JSONArray list=json.getJSONArray(r.name().toLowerCase(Locale.ROOT));
                String[] a=new String[list.length()];
                for(int k=0;k<a.length;k++) a[k]=list.getString(k);
                phrases[r.ordinal()]=a;
            }
        } catch(Exception e) { Log.e("Thoughtss","Phrases",e); }
        root=new FrameLayout(this);
        overlay=new Overlay(this);
        root.addView(overlay);
        setContentView(root);
        getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
        getWindow().getDecorView().setSystemUiVisibility(
            View.SYSTEM_UI_FLAG_LAYOUT_STABLE|View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN|View.SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION);
        root.setOnApplyWindowInsetsListener((v,i)->{
            safeTop=i.getSystemWindowInsetTop();safeBottom=i.getSystemWindowInsetBottom();
            safeLeft=i.getSystemWindowInsetLeft();safeRight=i.getSystemWindowInsetRight();
            if(Build.VERSION.SDK_INT>=28 && i.getDisplayCutout()!=null)
                safeTop=Math.max(safeTop,i.getDisplayCutout().getSafeInsetTop());
            overlay.invalidate();return i;
        });
        if(Build.VERSION.SDK_INT>=33) getOnBackInvokedDispatcher().registerOnBackInvokedCallback(
            android.window.OnBackInvokedDispatcher.PRIORITY_DEFAULT,this::back);
    }
    private void back(){
        if(readout!=null){closeReadout();return;}
        if(mode==MENU)finish();else show(MENU);
    }
    void showReadout(Preview source,ExpressionFilter.Sample sample,int reaction,boolean manual,FaceReactions reference){runOnUiThread(()->{
        if(source!=preview || mode!=LIVE || !active || pendingPhoto!=null)return;
        report=sample;readout=new int[]{reaction,sample.top,manual?1:0};
        inspectionReference=reference;
        stopCamera();overlay.invalidate();
    });}
    private void correct(int index){
        if(report==null)return;
        corrections.remember(report.scores,index);
        closeReadout();
        message(null,"Поправка до выхода в меню · "+LABELS[index]);
    }
    void showFallback(Preview source,int[] values,FaceReactions reference){runOnUiThread(()->{
        if(source!=preview || mode!=LIVE || !active || pendingPhoto!=null)return;
        readout=values;inspectionReference=reference;
        stopCamera();
        overlay.invalidate();
    });}
    private void closeReadout(){
        readout=null;report=null;toastExpiry=0;
        openCamera();overlay.invalidate();
    }
    @Override public void onBackPressed(){back();}
    @Override protected void onResume(){super.onResume();active=true;openCamera();}
    @Override protected void onPause(){active=false;inspectionReference=null;stopCamera();super.onPause();}
    @Override protected void onDestroy(){stopCamera();super.onDestroy();}
    private void show(int m) {
        if(mode==LIVE){pendingPhoto=null;stopCamera();}
        readout=null;report=null;inspectionReference=null;tiltEnabled=false;corrections.clear();
        mode=m;status="";toastExpiry=0;failed=false;permissionAsked=false;installAsked=false;
        if(mode==DEMO)select(0);
        if(mode==LIVE)openCamera();
        overlay.invalidate();
    }
    private void select(int i){demo=i;demoText=next(i);overlay.invalidate();}
    synchronized String next(int i){
        String[] list=phrases[i];
        if(list==null || list.length==0)return LABELS[i];
        if(list.length==1)return list[0];
        int prev=previous[i], k=random.nextInt(list.length-(prev<0?0:1));
        if(prev>=0 && k>=prev) k++;
        previous[i]=k;return list[k];
    }
    String day(){return new SimpleDateFormat("yyyy-MM-dd",Locale.ROOT).format(new Date());}
    void record(int i) {
        if(i==0)return;
        String today=day();boolean same=today.equals(stats.getString("day",""));
        stats.edit().putInt("total",stats.getInt("total",0)+1)
            .putInt("smiles",stats.getInt("smiles",0)+(i==1?1:0))
            .putInt("unlocked",stats.getInt("unlocked",0)|(1<<i))
            .putString("day",today).putInt("dailyCount",(same?stats.getInt("dailyCount",0):0)+1)
            .putInt("dailyReactions",(same?stats.getInt("dailyReactions",0):0)|(1<<i)).apply();
    }
    private void status(String msg){status=msg;overlay.invalidate();}
    private void openCamera() {
        if(!active || mode!=LIVE || readout!=null || failed || surface!=null)return;
        if(checkSelfPermission(Manifest.permission.CAMERA)!=PackageManager.PERMISSION_GRANTED) {
            if(!permissionAsked){
                permissionAsked=true;status("Разреши доступ к камере.");
                requestPermissions(new String[]{Manifest.permission.CAMERA},7);
            } else status("Разреши доступ к камере или открой демо.");
            return;
        }
        try {
            status("Запускаем ARCore…");
            if(ArCoreApk.getInstance().requestInstall(this,!installAsked)==ArCoreApk.InstallStatus.INSTALL_REQUESTED){
                installAsked=true;status("Установи или обнови Google Play Services for AR.");return;
            }
            session=new Session(this);
            CameraConfigFilter filter=new CameraConfigFilter(session);
            filter.setFacingDirection(CameraConfig.FacingDirection.FRONT);
            List<CameraConfig> front=session.getSupportedCameraConfigs(filter);
            if(front.isEmpty()){fail("Трекинг лица недоступен. Попробуй демо.");return;}
            session.setCameraConfig(front.get(0));
            Config config=new Config(session);
            config.setAugmentedFaceMode(Config.AugmentedFaceMode.MESH3D);
            config.setPlaneFindingMode(Config.PlaneFindingMode.DISABLED);
            config.setLightEstimationMode(Config.LightEstimationMode.DISABLED);
            config.setUpdateMode(Config.UpdateMode.BLOCKING);
            session.configure(config);
            session.resume();
            preview=new Preview(this,session,inspectionReference);inspectionReference=null;
            surface=new GLSurfaceView(this);
            surface.setEGLContextClientVersion(2);
            surface.setRenderer(preview);
            root.addView(surface,0);
            surface.onResume();
        } catch(Exception | LinkageError e) {
            Log.e("Thoughtss","Opening AR",e);
            fail("Камера ARCore недоступна. Попробуй демо.");
        }
    }
    private void stopCamera(){
        overlay.removeCallbacks(overlay.requestReadout);
        Preview old=preview;preview=null;
        if(surface!=null){surface.onPause();root.removeView(surface);surface=null;}
        if(old!=null)old.close();
        if(session!=null){
            try {session.pause();} catch(Exception ignored){}
            try {session.close();}catch(Exception e){Log.w("Thoughtss","AR close",e);}
            session=null;
        }
    }
    private void fail(String msg){failed=true;stopCamera();status(msg);}
    void failed(Preview source){runOnUiThread(()->{
        if(source==preview)fail("Не удалось запустить камеру. Открой её снова или выбери демо.");
    });}
    void redraw(){overlay.postInvalidateOnAnimation();}
    void message(Preview source,String msg){runOnUiThread(()->{
        if(mode!=LIVE || (source!=null && source!=preview))return;
        toast=msg;toastExpiry=SystemClock.elapsedRealtime()+2800;overlay.invalidate();
        overlay.postInvalidateDelayed(2850);
    });}
    private void capture(){
        if(preview==null || !preview.ready || preview.saving || pendingPhoto!=null)return;
        preview.capture=true;
    }
    void publish(Preview source,Runnable save){
        if(Build.VERSION.SDK_INT>=29 || checkSelfPermission(Manifest.permission.WRITE_EXTERNAL_STORAGE)==PackageManager.PERMISSION_GRANTED){
            save.run();
        }else runOnUiThread(()->{
            if(source!=preview || mode!=LIVE)return;
            pendingPhoto=save;
            requestPermissions(new String[]{Manifest.permission.WRITE_EXTERNAL_STORAGE},8);
        });
    }
    @Override public void onRequestPermissionsResult(int code,String[] p,int[] result){
        super.onRequestPermissionsResult(code,p,result);
        if(mode!=LIVE)return;
        if(code==7)openCamera();
        if(code==8 && pendingPhoto!=null){
            Runnable save=pendingPhoto;pendingPhoto=null;
            if(result.length>0 && result[0]==PackageManager.PERMISSION_GRANTED)
                new Thread(save,"Thoughtss photo").start();
            else{
                if(preview!=null)preview.saving=false;
                message(null,"Разреши сохранение фото в настройках.");
            }
        }
    }

    private final class Overlay extends View {
        private final Paint pen=new Paint(Paint.ANTI_ALIAS_FLAG);
        private final Typeface bold=Typeface.create("sans-serif",Typeface.BOLD);
        private final ArrayList<RectF> targets=new ArrayList<>();
        private final ArrayList<Runnable> actions=new ArrayList<>();
        private float scale,w,h;
        private int down=-1;
        private float startX,startY;
        private final Runnable requestReadout=()->{
            if(down==-1 && preview!=null && preview.ready && !preview.saving && mode==LIVE && active){
                down=-2;preview.inspect=true;
            }
        };
        Overlay(Context c){super(c);setClickable(true);}
        void rect(Canvas c,int color,float l,float t,float r,float b,float radius){
            pen.setColor(color);c.drawRoundRect(l,t,r,b,radius,radius,pen);
        }
        void text(Canvas c,String label,float x,float y,float max,float size,int color,boolean heavy,boolean center){
            pen.setTypeface(heavy?bold:Typeface.DEFAULT);pen.setTextSize(size);pen.setColor(color);
            float len=pen.measureText(label);
            if(len>max)pen.setTextSize(size*max/len);
            pen.setTextAlign(center?Paint.Align.CENTER:Paint.Align.LEFT);
            c.drawText(label,x,y-(pen.ascent()+pen.descent())/2,pen);
        }
        void button(Canvas c,String name,float l,float t,float r,float b,int bg,int fg,float size,boolean pill,Runnable fn){
            rect(c,bg,l,t,r,b,pill?(b-t)/2:0);
            text(c,name,(l+r)/2,(t+b)/2,r-l-14,size,fg,true,true);
            targets.add(new RectF(l,t,r,b));actions.add(fn);
        }
        void guideRow(Canvas c,float y,String state,String left,String right,int color,boolean bold){
            text(c,state,w*.082f,y,w*.305f,23,color,bold,false);
            text(c,left,w*.51f,y,w*.207f,23,color,bold,true);
            text(c,right,w*.775f,y,w*.316f,23,color,bold,true);
        }
        void bubble(Canvas c,int i,String phrase,float[] corners){
            c.save();PhotoGallery.drawSticker(c,LABELS[i].toUpperCase(Locale.ROOT),phrase,corners);c.restore();
        }
        void drawModel(Canvas c,int[] data,ExpressionFilter.Sample sample){
            float top=(h-1080f)/2f;
            text(c,"THOUGHTSS    /    "+version,44,top+30,w-88,22,LILAC,true,false);
            text(c,"Проверка мимики",44,top+89,w-88,48,WHITE,true,false);
            rect(c,SURFACE,32,top+145,w-32,top+273,24);
            String via=data[2]!=0?"Наклон":sample.corrected?"С поправкой":"На экране";
            text(c,via,60,top+184,w*.36f,26,MUTED,false,false);
            text(c,LABELS[data[0]],w*.7f,top+184,w*.398f,31,LIME,true,true);
            text(c,"Выбор модели",60,top+233,w*.36f,26,MUTED,false,false);
            text(c,LABELS[data[1]],w*.7f,top+233,w*.398f,28,WHITE,true,true);
            text(c,"Оценки модели",44,top+324,w-88,28,LILAC,true,false);
            for(int i=0;i<7;i++){
                float y=top+378+i*39f, l=252,r=w-138;
                int color=i==sample.top?LIME:LILAC;
                text(c,LABELS[i],46,y,193,24,WHITE,false,false);
                rect(c,SURFACE,l,y-6,r,y+6,6);
                if(sample.scores[i]>.003f)rect(c,color,l,y-6,l+(r-l)*sample.scores[i],y+6,6);
                text(c,Math.round(100*sample.scores[i])+" %",w-83,y,94,23,color,true,true);
            }
            text(c,"Ошибка? Выбери своё выражение",44,top+687,w-88,29,WHITE,true,false);
            text(c,"Поправка действует до выхода в меню. Фото не сохраняется.",44,top+731,w-88,21,MUTED,false,false);
            for(int i=0;i<8;i++){
                final int choice=i;
                float dx=(w-60)/4f,x=32+dx*(i%4),y=top+(i<4?776:868);
                if(i==7){
                    if(corrections.any())button(c,"Сбросить",x,y,x+dx-6,y+78,SURFACE,LILAC,22,false,
                        ()->{corrections.clear();closeReadout();message(null,"Поправки сброшены.");});
                }else button(c,LABELS[i],x,y,x+dx-6,y+78,SURFACE,WHITE,23,false,()->correct(choice));
            }
            button(c,"Вернуться к камере",32,top+986,w-32,top+1070,LIME,INK,30,true,Game.this::closeReadout);
        }
        void drawReadout(Canvas c,int[] data){
            if(report!=null){drawModel(c,data,report);return;}
            float top=(h-1050f)/2f;
            text(c,"РЕЗЕРВНЫЙ РЕЖИМ    /    "+version,48,top+34,w-96,22,LILAC,true,false);
            text(c,"Проверка мимики",48,top+94,w-96,49,WHITE,true,false);
            rect(c,SURFACE,36,top+151,w-36,top+318,25);
            String[] names={"На экране","После сглаживания","Наклоны"};
            String side=!tiltEnabled?"Выключены":data[2]<0?"Влево":data[2]>0?"Вправо":"Прямо";
            for(int i=0;i<3;i++){
                float y=top+188+46*i;
                text(c,names[i],62,y,w*.40f,25,MUTED,false,false);
                text(c,i==2?side:LABELS[data[i]],w*.73f,y,w*.35f,28,i==0?LIME:WHITE,true,true);
            }
            text(c,"Отклонение от покоя за последние 0,3 с",48,top+371,w-96,28,LILAC,true,false);
            rect(c,SURFACE,36,top+414,w-36,top+883,25);
            for(int i=0;i<METRICS.length;i++){
                float y=top+451+44*i;
                int v=data[i+3];
                text(c,METRICS[i],62,y,w-217,25,WHITE,false,false);
                text(c,(v>0?"+":"")+v,w-109,y,100,26,LILAC,true,true);
            }
            text(c,"Камера выключена. Фото не сохраняется.",w*.5f,top+923,w-80,22,MUTED,false,true);
            button(c,"Вернуться к камере",36,top+965,w-36,top+1046,LIME,INK,30,true,Game.this::closeReadout);
        }
        @Override protected void onDraw(Canvas c){
            super.onDraw(c);targets.clear();actions.clear();
            scale=Math.min((getWidth()-safeLeft-safeRight)/720f,(getHeight()-safeTop-safeBottom)/1110f);
            if(scale<=0)return;
            w=(getWidth()-safeLeft-safeRight)/scale;h=(getHeight()-safeTop-safeBottom)/scale;
            if(readout!=null){
                c.drawColor(INK);c.save();c.translate(safeLeft,safeTop);c.scale(scale,scale);
                drawReadout(c,readout);c.restore();return;
            }
            Preview.State state=preview==null?null:preview.state;
            if(mode!=LIVE || state==null)c.drawColor(INK);
            if(mode==LIVE && state!=null && state.quad!=null)bubble(c,state.reaction,state.phrase,state.quad);
            if(mode==DEMO){
                float x=(getWidth()-424*scale)/getWidth()/2,y=.28f-154*scale/getHeight();
                bubble(c,demo,demoText,new float[]{x,y,1-x,y,1-x,.28f,x,.28f});
            }
            c.save();c.translate(safeLeft,safeTop);c.scale(scale,scale);
            if(mode==MENU){
                rect(c,SURFACE,30,h*.07f,w-30,h*.65f,0);
                float left=30+(w-60)*.58f,top=.1222f*h,right=30+(w-60)*.93f,bottom=.3426f*h;
                c.save();c.rotate(-8,(left+right)/2,(top+bottom)/2);
                rect(c,LIME,left,top,right,bottom,0);
                text(c,"67",(left+right)/2,(top+bottom)/2,right-left,104,INK,false,true);c.restore();
                text(c,"THOUGHTSS",30+(w-60)*.07f,h*.4325f,w-120,68,WHITE,true,false);
                text(c,"Улыбнись в камеру — поймай мем.",30+(w-60)*.07f,h*.56f,w-140,30,MUTED,false,false);
                text(c,"THOUGHTSS    /    "+version,w*.5f,h*.963f,w-80,21,MUTED,true,true);
                int[] col={LIME,LILAC,SURFACE};String[] btn={"Открыть камеру","Демо без камеры","Задания и достижения"};
                for(int k=0;k<3;k++){
                    final int target=k+1;float y=(.628f+.105f*k)*h;
                    button(c,btn[k],w*.044f,y,w*.956f,y+h*.087f,col[k],k==2?WHITE:INK,30,false,()->show(target));
                }
            } else if(mode==LIVE || mode==DEMO){
                button(c,"‹ Назад",26,14,214,78,INK,WHITE,24,true,()->show(MENU));
                if(mode==DEMO){
                    for(int i=0;i<7;i++){
                        final int choice=i;float dx=(w-48)*.25f,x=24+dx*(i%4),t=h*(i<4?.69f:.7907f);
                        button(c,LABELS[i],x,t,x+.936f*dx,t+.0874f*h,SURFACE,WHITE,21,false,()->select(choice));
                    }
                } else if(preview!=null && preview.ready) {
                    button(c,"Наклоны",w-232,14,w-26,78,tiltEnabled?LIME:INK,tiltEnabled?INK:WHITE,24,true,
                        ()->{tiltEnabled=!tiltEnabled;invalidate();});
                    if(tiltEnabled){
                        rect(c,0xe613111a,.04f*w,h-332,.96f*w,h-188,28);
                        guideRow(c,h-303,"Наклон головы","Влево","Вправо",LIME,true);
                        guideRow(c,h-260,"Рот закрыт","Грусть","Злость",WHITE,false);
                        guideRow(c,h-217,"Рот открыт","Испуг","Отвращение",WHITE,false);
                    }
                    float y=h-124,x=w/2;
                    for(int k=0;k<5;k++){
                        pen.setColor(k%2==0?(preview.saving?MUTED:WHITE):INK);c.drawCircle(x,y,new int[]{47,43,40,37,33}[k],pen);
                    }
                    targets.add(new RectF(x-55,y-55,x+55,y+55));actions.add(Game.this::capture);
                }
                String msg=mode==DEMO?"Демо · выбери выражение":(state==null?status:state.msg);
                if(mode==LIVE && SystemClock.elapsedRealtime()<toastExpiry)msg=toast;
                if(!msg.isEmpty()){
                    rect(c,INK,24,h-70,w-24,h-12,29);
                    text(c,msg,w*.5f,h-41,w-76,24,WHITE,false,true);
                }
            } else {
                boolean daily=mode==DAILY;
                button(c,"‹ Назад",w*.04f,h*.04f,w*.30f,h*.11f,SURFACE,WHITE,25,false,()->show(MENU));
                text(c,daily?"Сегодня":"Твой прогресс",.06f*w,.21f*h,.88f*w,55,WHITE,true,false);
                button(c,"Достижения",w*.06f,h*.30f,w*.49f,h*.38f,daily?SURFACE:LIME,daily?WHITE:INK,30,false,()->show(ACHIEVEMENTS));
                button(c,"Сегодня",w*.51f,h*.30f,w*.94f,h*.38f,daily?LIME:SURFACE,daily?INK:WHITE,30,false,()->show(DAILY));
                rect(c,SURFACE,.06f*w,.41f*h,.94f*w,.82f*h,0);
                boolean same=day().equals(stats.getString("day",""));
                int bits=daily?(same?stats.getInt("dailyReactions",0):0):stats.getInt("unlocked",0);
                int total=stats.getInt("total",0), smiles=stats.getInt("smiles",0), count=same?stats.getInt("dailyCount",0):0;
                String[] titles=daily?new String[]{"Три момента","Улыбочку","Что за лор?"}:new String[]{"Есть контакт","Хиханьки","Два вайба"};
                String[] hints=daily?new String[]{"Поймай 3 реакции  "+Math.min(3,count)+"/3","Поймай улыбку","Поймай удивление"}:new String[]{"Поймай первую реакцию","Поймай 5 улыбок  "+Math.min(5,smiles)+"/5","Улыбнись и удивись"};
                boolean[] done=daily?new boolean[]{count>=3,(bits&2)!=0,(bits&4)!=0}:new boolean[]{total>0,smiles>=5,(bits&6)==6};
                for(int i=0;i<3;i++){
                    float y=(.49f+.11f*i)*h;
                    text(c,(done[i]?"ГОТОВО   ":"○   ")+titles[i],.12f*w,y,.77f*w,33,WHITE,false,false);
                    text(c,hints[i],.12f*w,y+37,.77f*w,27,WHITE,false,false);
                }
            }
            c.restore();
        }
        int hit(MotionEvent e){
            float x=(e.getX()-safeLeft)/scale,y=(e.getY()-safeTop)/scale;
            for(int i=0;i<targets.size();i++)if(targets.get(i).contains(x,y))return i;
            return -1;
        }
        @Override public boolean onTouchEvent(MotionEvent e){
            switch(e.getActionMasked()){
                case MotionEvent.ACTION_DOWN:
                    removeCallbacks(requestReadout);
                    startX=e.getX();startY=e.getY();down=hit(e);
                    if(down==-1 && readout==null && mode==LIVE && preview!=null && preview.ready)
                        postDelayed(requestReadout,850);
                    break;
                case MotionEvent.ACTION_MOVE:
                    if(Math.abs(e.getX()-startX)>32*scale || Math.abs(e.getY()-startY)>32*scale)
                        removeCallbacks(requestReadout);
                    break;
                case MotionEvent.ACTION_UP:
                    removeCallbacks(requestReadout);
                    int up=hit(e);
                    if(up>=0 && up==down){performClick();actions.get(up).run();}
                    down=-1;break;
                case MotionEvent.ACTION_POINTER_DOWN:
                case MotionEvent.ACTION_CANCEL:
                    removeCallbacks(requestReadout);down=-2;break;
            }
            return true;
        }
        @Override public boolean performClick(){super.performClick();return true;}
    }
}
