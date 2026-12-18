using System;
using UnityEngine;
using Unity.Collections;
using Thoughtss;
using Mesh = Unity.Collections.NativeArray<UnityEngine.Vector3>;
static class Check {
  static int passes, fails;
  static Mesh Frame(float open=0,float wide=0,float corners=0,float brow=0,float gap=0,float eyes=0,float lift=0,float size=.10f, float skew=0, float middle=0, float nose=0) {
    var m=new Mesh(468);
    m[33]=new Vector3(-size/2,0); m[263]=new Vector3(size/2,0);
    m[10]=new Vector3(0,.68f*size);m[168]=new Vector3(0,.04f*size);
    float mouth=-.60f;
    m[13]=new Vector3(0,(mouth+(.008f+open)/2)*size);
    m[14]=new Vector3(0,(mouth-(.008f+open)/2)*size);
    m[61]=new Vector3(-(.46f+wide)*size/2,(mouth+corners+skew/2)*size);
    m[291]=new Vector3((.46f+wide)*size/2,(mouth+corners-skew/2)*size);
    m[2]=new Vector3(0,(-.35f+nose)*size);
    m[0]=new Vector3(0,(-.53f+lift)*size);
    m[105]=new Vector3(-.25f*size,(.23f+middle)*size);
    m[334]=new Vector3(.25f*size,(.23f+middle)*size);
    m[107]=new Vector3(-(.31f+gap)*size/2,(.18f+brow)*size);
    m[336]=new Vector3((.31f+gap)*size/2,(.18f+brow)*size);
    m[133]=new Vector3(-.14f*size,0); m[362]=new Vector3(.14f*size,0);
    float h=(.10f+eyes)*size/2;
    m[159]=new Vector3(-.30f*size,h); m[145]=new Vector3(-.30f*size,-h);
    m[386]=new Vector3(.30f*size,h); m[374]=new Vector3(.30f*size,-h);
    return m;
  }
  static FaceReactions Fresh(int fps=30) {
    var f=new FaceReactions(); Run(f,Frame(),fps,fps);
    if(!f.Ready || f.Current!=Reaction.Neutral)throw new Exception("calibration");
    return f;
  }
  static void Expect(string test,bool ok) {
    if(ok) passes++; else {fails++;Console.WriteLine("FAIL "+test);}
  }
  static void Run(FaceReactions f, Mesh m,int frames,int fps=30) {
    for(int i=0;i<frames;i++) f.Observe(m,1f/fps);
  }
  static void Case(string name, Reaction expected,Mesh m) {
    foreach(int fps in new[]{20,30,60}) {
       var f=Fresh(fps);
       Run(f,m,fps/2,fps);
       Expect(name+" "+fps+"fps actual="+f.Current,f.Current==expected);
       Run(f,Frame(),fps/2,fps);
       Expect("return to neutral: "+name,f.Current==Reaction.Neutral);
    }
  }
  static void AssistedControls() {
    foreach(int fps in new[]{20,30,60}) {
      var f=Fresh(fps);
      var closed=Frame();
      var opened=Frame(open:.14f);
      Action<Mesh,float,Reaction> tilt=(m,slope,expected)=>{
        for(int i=0;i<fps/2;i++)f.Observe(m,1f/fps,slope);
        Expect("tilt "+slope+" @"+fps+" "+expected+" got "+f.Current, f.Current==expected);
      };
      tilt(closed,.18f,Reaction.Neutral);
      tilt(closed,-.27f,Reaction.Sadness);
      tilt(closed,-.21f,Reaction.Sadness);
      tilt(closed,-.16f,Reaction.Neutral);
      tilt(opened,-.28f,Reaction.Fear);
      tilt(Frame(open:.051f),-.22f,Reaction.Fear);
      tilt(opened,.28f,Reaction.Disgust);
      tilt(closed,.28f,Reaction.Anger);
      tilt(closed,0,Reaction.Neutral);
      tilt(opened,0,Reaction.Surprise);
      tilt(Frame(wide:.06f,corners:.04f),0,Reaction.Smile);
      tilt(closed,0,Reaction.Neutral);
      for(int i=0;i<fps/6;i++)f.Observe(opened,.0f+1f/fps,.3f);
      Expect("ignore brief tip",f.Current==Reaction.Neutral);
      tilt(closed,0,Reaction.Neutral);
      for(int i=0;i<fps;i++)f.Observe(closed,1f/fps,i%2==0?.33f:-.33f);
      Expect("no accidental tilt on rapid switching",f.Current==Reaction.Neutral);
      f.Reset();Run(f,closed,fps,fps);
      tilt(closed,.165f,Reaction.Neutral);
    }
  }
  static void MoreCases(){
    Case("smaller frown and squint",Reaction.Neutral,Frame(brow:-.0065f,eyes:-.009f));
    Case("knit briefly lower",Reaction.Neutral,Frame(gap:-.010f));
    Case("middle brow movement",Reaction.Neutral,Frame(middle:-.012f,eyes:-.007f));
    Case("clenched teeth",Reaction.Anger,Frame(wide:.041f,eyes:-.013f));
    Case("smaller lip lift",Reaction.Neutral,Frame(lift:.012f));
    Case("nose and lip move together",Reaction.Neutral,Frame(lift:.013f,nose:.014f,eyes:-.01f));
    Case("crooked mouth",Reaction.Neutral,Frame(skew:.032f));
    Case("crooked mouth other side",Reaction.Neutral,Frame(skew:-.030f));
    Case("open grimace",Reaction.Disgust,Frame(open:.063f,wide:.040f,eyes:-.012f));
    Case("slight sad mouth",Reaction.Sadness,Frame(corners:-.012f));
    Case("pout with corners still",Reaction.Sadness,Frame(wide:-.04f));
    Case("slightly open wide eyes",Reaction.Fear,Frame(open:.042f,eyes:.008f));
    Case("slightly open wide lips",Reaction.Fear,Frame(open:.058f,wide:.03f));
    Case("slightly open raised brows",Reaction.Fear,Frame(open:.044f,brow:.014f));
    Case("round mouth with raised brows",Reaction.Surprise,Frame(open:.18f,wide:-.05f,brow:.012f));
    Case("relaxed closed eyes",Reaction.Neutral,Frame(eyes:-.094f));
    Case("small eye and lip change",Reaction.Neutral,Frame(skew:.007f,lift:.003f,wide:.004f));
    Case("narrow smile",Reaction.Smile,Frame(wide:-.035f,corners:.030f));
    foreach(int fps in new[]{20,30,60}){
      var f=Fresh(fps);
      for(int i=0;i<fps;i++) f.Observe(i%4==3?Frame():Frame(lift:.022f,skew:.032f),1f/fps);
      Expect("one outlier every four frames",f.Current==Reaction.Disgust);
      Run(f,Frame(),fps/2,fps);
      for(int i=0;i<fps;i++)f.Observe(i%2==0?Frame(lift:.022f,skew:.032f):Frame(brow:-.030f),1f/fps);
      Expect("reject conflicting expressions",f.Current==Reaction.Neutral);
      var g=Fresh(fps);
      var rng=new Random(412);
      Func<float> noise=()=>.004f*(2*(float)rng.NextDouble()-1);
      int accidental=0;
      for(int i=0;i<fps*10;i++){
        g.Observe(Frame(open:.005f+noise(),wide:noise(),corners:noise(),brow:noise(),gap:noise(),
          eyes:i%fps<fps/8?-.09f:noise(),lift:noise(),skew:noise(),middle:noise()),1f/fps);
        if(g.Current!=Reaction.Neutral)accidental++;
      }
      Expect("neutral jitter "+fps,accidental==0);
    }
  }
  static void AngerRegression(){
    Case("partial clench",Reaction.Neutral,Frame(wide:.032f,eyes:-.013f));
    Case("partial clench with sagging brow",Reaction.Neutral,Frame(wide:.018f,eyes:-.009f,brow:-.010f));
    Case("nearly closed eyelids, relaxed brow gap",Reaction.Neutral,Frame(eyes:-.06f,brow:-.018f));
    Case("partial squint after scowl",Reaction.Neutral,Frame(eyes:-.012f,brow:-.008f));
    Case("slight brow shift",Reaction.Neutral,Frame(brow:-.013f));
    Case("mild tension with normal eye movement",Reaction.Neutral,Frame(brow:-.008f,eyes:-.010f,gap:-.005f));
    Case("resting brow gap",Reaction.Neutral,Frame(gap:-.012f));
    Case("lids and middle drift",Reaction.Neutral,Frame(middle:-.012f,brow:-.006f,eyes:-.008f));
    Case("small lip stretch while watching screen",Reaction.Neutral,Frame(wide:.019f,eyes:-.009f));
    Case("mild brow with pout",Reaction.Sadness,Frame(brow:-.012f,wide:-.05f));
    Case("slight brow and round opening",Reaction.Surprise,Frame(brow:-.012f,open:.11f));
    Case("brow shift during smile",Reaction.Smile,Frame(brow:-.012f,wide:.045f));
    Case("lowered brow plus clear squint",Reaction.Anger,Frame(brow:-.018f,eyes:-.014f));
    Case("intentional scowl",Reaction.Anger,Frame(brow:-.018f,gap:-.015f));
    Case("strong expression despite resting variation",Reaction.Anger,Frame(middle:-.019f,gap:-.015f,eyes:-.014f));
    foreach(int fps in new[]{20,30,60}) {
      var angry=Frame(brow:-.025f,gap:-.017f,eyes:-.012f);
      var f=Fresh(fps);
      Run(f,angry,fps*2,fps);
      Expect("sustained scowl",f.Current==Reaction.Anger);
      Run(f,Frame(brow:-.009f,gap:-.007f,eyes:-.008f),fps/2,fps);
      Expect("release even with residual brow tension "+fps,f.Current==Reaction.Neutral);
      Run(f,angry,fps,fps);
      for(int i=0;i<fps;i++) f.Observe(i%2==0?Frame():Frame(corners:-.017f),1f/fps);
      Expect("leave anger even if neutral and slight pout alternate "+fps,f.Current==Reaction.Neutral);
      Run(f,angry,fps,fps);
      Run(f,Frame(),(int)Math.Ceiling(.19f*fps),fps);
      Expect("fast release "+fps,f.Current==Reaction.Neutral);
      var start=new FaceReactions();
      Run(start,Frame(brow:.034f,gap:.019f,middle:.020f,eyes:.018f),fps/2,fps);
      Run(start,Frame(),2*fps,fps);
      Expect("rest after initially raised brows "+fps,start.Current==Reaction.Neutral);
      var g=Fresh(fps);
      int accidental=0;
      for(int i=0;i<fps*10;i++){
        float t=Math.Min(1f,(float)i/(4*fps));
        float n=(float)Math.Sin(i*2.7)*.0018f;
        g.Observe(Frame(brow:-.018f*t+n,gap:-.012f*t-n,eyes:i%fps<fps/9?-.09f:-.008f*t+n,
          middle:-.012f*t+n,wide:.009f*t),1f/fps);
        if(g.Current==Reaction.Anger)accidental++;
      }
      Expect("no anger on slow drift + blink "+fps+" got "+accidental,accidental==0);
      Run(g,Frame(brow:-.041f,gap:-.030f,eyes:-.021f),fps,fps);
      Expect("can still scowl after neutral drift "+fps,g.Current==Reaction.Anger);
      Run(g,Frame(brow:-.018f,gap:-.012f,eyes:-.008f),fps/2,fps);
      Expect("recovers after neutral drift "+fps,g.Current==Reaction.Neutral);
      var uncertain=Fresh(fps);
      Run(uncertain,angry,fps,fps);
      for(int i=0;i<fps*2;i++)
         uncertain.Observe(i%3==0?angry:(i%3==1?Frame():Frame(corners:-.015f)),1f/fps);
      Expect("sporadic scowls among conflicting guesses "+fps,uncertain.Current==Reaction.Neutral);
      var lift=Fresh(fps);
      Run(lift,Frame(brow:.033f,middle:.020f,gap:.014f),fps*3,fps);
      Run(lift,Frame(),fps,fps);
      Expect("return from raised and spread brows "+fps,lift.Current==Reaction.Neutral);
      var hold=Fresh(fps);
      Run(hold,angry,fps,fps);
      for(int i=0;i<fps*2;i++) hold.Observe(i%4==0?Frame():angry,1f/fps);
      Expect("occasional bad frames do not lose an intentional scowl "+fps,hold.Current==Reaction.Anger);
      var h=Fresh(fps);
      for(int i=0;i<fps/2;i++)h.Observe(Frame(),1f/fps,.35f);
      Expect("deliberate right tilt",h.Current==Reaction.Anger);
      for(int i=0;i<fps/2;i++)h.Observe(Frame(gap:-.011f),1f/fps,0f);
      Expect("tilt disabled with relaxed brows "+fps,h.Current==Reaction.Neutral);
      var u=Fresh(fps);
      for(int i=0;i<fps/2;i++)u.Observe(Frame(),1f/fps,.35f);
      for(int i=0;i<fps/2;i++)u.Observe(Frame(),1f/fps,.17f);
      Expect("release tilt when nearly upright "+fps,u.Current==Reaction.Neutral);
    }
  }
  static void DisgustRegression(){
    Case("slight nose drift",Reaction.Neutral,Frame(nose:-.015f));
    Case("mild resting squint and small lip shift",Reaction.Neutral,Frame(eyes:-.009f,lift:.007f));
    Case("resting asymmetry with little lip shift",Reaction.Neutral,Frame(skew:.030f,lift:.005f));
    Case("lowered eyelids, nose and lip moving together",Reaction.Neutral,Frame(lift:.011f,nose:.011f,eyes:-.013f));
    Case("moderate change in upper lip alone",Reaction.Neutral,Frame(lift:.018f));
    Case("blink with shifted lip",Reaction.Neutral,Frame(lift:.016f,eyes:-.085f));
    Case("relaxed face after camera movement",Reaction.Neutral,Frame(lift:.012f,nose:-.004f,eyes:-.007f,skew:.019f));
    Case("frown with upper lip movement",Reaction.Anger,Frame(brow:-.016f,gap:-.012f,lift:.016f,eyes:-.015f));
    Case("frown with skewed lip",Reaction.Anger,Frame(brow:-.019f,gap:-.011f,skew:.026f));
    Case("frown with mild squint and lip movement",Reaction.Anger,Frame(brow:-.017f,eyes:-.013f,lift:.011f));
    Case("coordinated small brow movement",Reaction.Anger,Frame(brow:-.009f,gap:-.007f,middle:-.009f,lift:.012f));
    Case("clear lip lift with strong squint",Reaction.Disgust,Frame(lift:.026f,eyes:-.016f));
    Case("lift and twist left",Reaction.Disgust,Frame(lift:.017f,skew:.033f));
    Case("lift and twist right",Reaction.Disgust,Frame(lift:.017f,skew:-.033f));
    Case("crooked grimace with open lips",Reaction.Disgust,Frame(skew:.034f,open:.042f));
    Case("lip raise and parted lips",Reaction.Disgust,Frame(lift:.021f,open:.040f));
    Case("smile with natural skew",Reaction.Smile,Frame(wide:.042f,corners:.016f,skew:.029f));
    foreach(int fps in new[]{20,30,60}){
      var neutral=Frame(lift:.013f,eyes:-.008f,skew:.009f);
      var disgust=Frame(lift:.030f,eyes:-.018f,skew:.030f);
      var anger=Frame(lift:.016f,brow:-.022f,gap:-.012f,eyes:-.012f);
      var f=Fresh(fps);
      int errors=0;
      for(int k=0;k<fps*10;k++){
        float t=Math.Min(1f,(float)k/(fps*4)), d=.002f*(float)Math.Sin(k*.358f);
        f.Observe(Frame(lift:.016f*t+d,eyes:k%fps<fps/9?-.09f:-.009f*t+d,skew:.026f*t+d,nose:-.003f*t),1f/fps);
        if(f.Current!=Reaction.Neutral)errors++;
      }
      Expect("slow mouth drift stays neutral "+fps+" errors="+errors,errors==0);
      Run(f,anger,fps/2,fps);Expect("recognize frown on shifted face "+fps,f.Current==Reaction.Anger);
      Run(f,neutral,fps/2,fps);Expect("release anger on shifted face "+fps,f.Current==Reaction.Neutral);
      Run(f,Frame(lift:.044f,eyes:-.024f,skew:.061f),fps,fps);
      Expect("disgust still available on shifted face "+fps,f.Current==Reaction.Disgust);
      f=Fresh(fps);
      Run(f,disgust,fps,fps);
      Expect("hold intentional grimace "+fps,f.Current==Reaction.Disgust);
      Run(f,neutral,(int)Math.Ceiling(.19f*fps),fps);
      Expect("disgust releases quickly "+fps,f.Current==Reaction.Neutral);
      Run(f,disgust,fps/2,fps);
      Run(f,anger,fps/2,fps);Expect("disgust to anger "+fps,f.Current==Reaction.Anger);
      Run(f,disgust,fps/2,fps);Expect("anger to disgust "+fps,f.Current==Reaction.Disgust);
      for(int i=0;i<fps*2;i++)
        f.Observe(i%3==0?disgust:(i%3==1?Frame():Frame(corners:-.018f)),1f/fps);
      Expect("uncertain input releases stale disgust "+fps,f.Current==Reaction.Neutral);
      f=Fresh(fps);
      for(int i=0;i<fps;i++)f.Observe(Frame(open:.14f),1f/fps,.35f);
      Expect("right tilt plus mouth open "+fps,f.Current==Reaction.Disgust);
      for(int i=0;i<fps;i++)f.Observe(neutral,1f/fps,.35f);
      Expect("right tilt plus closed mouth "+fps,f.Current==Reaction.Anger);
      Run(f,neutral,fps/2,fps);
      Expect("upright no lingering grimace "+fps,f.Current==Reaction.Neutral);
    }
  }
  static Mesh Spatial(float pitch, float roll, float yaw, float scale=1, float expression=0, float lip=0){
    var m=Frame(brow:-.021f*expression,gap:-.012f*expression, lift:lip,skew:lip*1.6f);
    m[10]=new Vector3(0,.07f,.006f);
    m[168]=new Vector3(0,.004f,.006f);
    foreach(int i in new int[]{107,336,105,334}){var p=m[i];p.z=.009f;m[i]=p;}
    foreach(int i in new int[]{0,13,14}){var p=m[i];p.z=.013f;m[i]=p;}
    foreach(int i in new int[]{61,291}){var p=m[i];p.z=.002f;m[i]=p;}
    m[2]=new Vector3(0,-.035f,.023f);
    for(int i=0;i<468;i++){
      double x=m[i].x, y=m[i].y*Math.Cos(pitch)-m[i].z*Math.Sin(pitch), z=m[i].y*Math.Sin(pitch)+m[i].z*Math.Cos(pitch);
      double rx=x*Math.Cos(yaw)+z*Math.Sin(yaw), rz=z*Math.Cos(yaw)-x*Math.Sin(yaw);
      m[i]=new Vector3((float)(rx*Math.Cos(roll)-y*Math.Sin(roll))*scale+.011f,
        (float)(rx*Math.Sin(roll)+y*Math.Cos(roll))*scale-.017f,(float)rz*scale+.035f);
    }
    return m;
  }
  static void RigidMotion(){
    foreach(int fps in new[]{20,30,60}){
      var f=new FaceReactions();
      Run(f,Spatial(0,0,0),fps,fps);
      int drift=0;
      foreach(float pitch in new[]{.07f,-.08f,.18f,-.22f,.13f,.26f,0f}){
        var m=Spatial(pitch, .21f, -.19f,1.08f);
        for(int i=0;i<fps;i++){
           f.Observe(m,1f/fps);
           if(f.Current!=Reaction.Neutral)drift++;
        }
      }
      Expect("rotation + scale + translation at "+fps+"fps, wrong frames="+drift,drift==0);
      Run(f,Spatial(.25f,.31f,-.16f,1.01f,1f),fps,fps);
      Expect("frown after rotation "+fps, f.Current==Reaction.Anger);
      Run(f,Spatial(-.22f,-.17f,.22f,1.05f,0f,.026f),fps,fps);
      Expect("grimace after rotation "+fps,f.Current==Reaction.Disgust);
      Run(f,Spatial(.15f,.12f,.25f),fps/2,fps);
      Expect("return to rest while rotated "+fps,f.Current==Reaction.Neutral);
    }
  }
  static void MotionRegression(){
    int[] noise={-1,-5,3,8};
    foreach(int fps in new[]{20,30,60}){
      var f=Fresh(fps);
      int events=0;
      for(int k=0;k<fps*3;k++){
        float x=.001f*noise[k%4];
        f.Observe(Frame(brow:x,middle:x,gap:x),1f/fps);
        if(f.Current!=Reaction.Neutral)events++;
      }
      Expect("reported -1 -5 3 8 fluctuations "+fps,events==0);
      var drift=Frame(brow:-.012f,middle:-.012f,gap:-.010f);
      var g=Fresh(fps);
      for(int k=0;k<fps*3;k++){
        float pitch=(float)Math.Sin(k*6.28/fps)*.13f;
        g.Observe(drift,1f/fps,0,pitch);
        if(g.Current!=Reaction.Neutral)events++;
      }
      Expect("nod with distorted brow cannot trigger anger "+fps,events==0);
      for(int k=0;k<fps;k++)g.Observe(Frame(),1f/fps,0,0);
      Expect("steady after movement "+fps,g.Current==Reaction.Neutral);
      for(int k=0;k<fps;k++)g.Observe(Frame(brow:-.024f,gap:-.016f),1f/fps,0,.15f);
      Expect("frown after nod "+fps,g.Current==Reaction.Anger);
      for(int k=0;k<fps;k++)g.Observe(Frame(lift:.022f,skew:.036f),1f/fps,0,.15f);
      Expect("disgust after nod "+fps,g.Current==Reaction.Disgust);
      for(int k=0;k<fps;k++)g.Observe(Frame(),1f/fps,0,0);
      Expect("neutral after nod "+fps,g.Current==Reaction.Neutral);
      var h=Fresh(fps);
      for(int k=0;k<fps*2;k++)h.Observe(drift,1f/fps,0,.19f);
      Expect("small offset held at new angle "+fps,h.Current==Reaction.Neutral);
      Run(h,Frame(),fps,fps);
      Run(h,Frame(brow:-.018f,gap:-.014f),fps,fps);
      Expect("deliberate frown after return "+fps,h.Current==Reaction.Anger);
      var mixed=Fresh(fps);
      Run(mixed,Frame(wide:.07f,corners:.04f),fps/6,fps);
      mixed.Observe(Frame(),1f/fps,0,.21f);
      Run(mixed,Frame(wide:.07f,corners:.04f),fps/6,fps);
      Expect("do not combine two partial holds "+fps,mixed.Current==Reaction.Neutral);
      var start=new FaceReactions();
      for(int k=0;k<fps;k++)start.Observe(Frame(),1f/fps,0,k%2==0?.2f:-.2f);
      Expect("unstable startup "+fps,!start.Ready);
      Run(start,Frame(),2*fps,fps);
      Expect("settled startup "+fps,start.Ready && start.Current==Reaction.Neutral);
      var invalid=Frame();
      invalid[10]=invalid[168];
      var unstable=new FaceReactions();
      Run(unstable,invalid,fps*2,fps);
      Expect("reject degenerate up axis "+fps,!unstable.Ready);
      f.Reset();Run(f,Frame(),fps,fps);
      Expect("reset filter and pitch "+fps,f.Ready && f.Current==Reaction.Neutral);
    }
  }
  static void Main(){
    MotionRegression();
    RigidMotion();
    DisgustRegression();
    AngerRegression();
    Case("slight frown",Reaction.Anger,Frame(brow:-.012f,gap:-.009f));
    Case("brow and squint",Reaction.Neutral,Frame(brow:-.013f,eyes:-.008f));
    Case("brow down only",Reaction.Neutral,Frame(brow:-.021f));
    Case("knit only",Reaction.Neutral,Frame(gap:-.016f));
    Case("strong anger",Reaction.Anger,Frame(brow:-.035f,gap:-.019f,eyes:-.018f));
    Case("widened mouth and frown",Reaction.Anger,Frame(brow:-.017f,gap:-.010f,wide:.05f));
    Case("raised lip only",Reaction.Neutral,Frame(lift:.020f));
    Case("lip plus squint",Reaction.Neutral,Frame(lift:.013f,eyes:-.009f));
    Case("wrinkled nose plus lowered brows",Reaction.Disgust,Frame(lift:.026f,eyes:-.012f,brow:-.030f));
    Case("grimace also widening mouth",Reaction.Disgust,Frame(wide:.05f,lift:.019f,eyes:-.02f));
    Case("strong disgust",Reaction.Disgust,Frame(lift:.033f,eyes:-.015f));
    Case("smile with raised lip",Reaction.Smile,Frame(corners:.032f,wide:.06f,lift:.023f,eyes:-.009f));
    Case("slight smile",Reaction.Smile,Frame(corners:.027f));
    Case("wide smile",Reaction.Smile,Frame(wide:.038f));
    Case("smile with raised cheeks",Reaction.Smile,Frame(corners:.05f,wide:.047f,eyes:-.013f));
    Case("surprise",Reaction.Surprise,Frame(open:.11f,brow:.025f));
    Case("surprise wide open",Reaction.Surprise,Frame(open:.18f,eyes:.025f,brow:.039f));
    Case("fear with eyes",Reaction.Fear,Frame(open:.06f,wide:.024f,eyes:.014f));
    Case("fear with brows",Reaction.Fear,Frame(open:.06f,wide:.027f,brow:.025f));
    Case("strong fear",Reaction.Fear,Frame(open:.16f,wide:.05f,brow:.03f,eyes:.015f,corners:.010f));
    Case("subtle sadness",Reaction.Sadness,Frame(corners:-.021f));
    Case("sadness",Reaction.Sadness,Frame(corners:-.04f,brow:.012f));
    Case("blink",Reaction.Neutral,Frame(eyes:-.098f));
    Case("squint only",Reaction.Neutral,Frame(eyes:-.018f));
    Case("raised brow alone",Reaction.Neutral,Frame(brow:.038f));
    Case("slight natural variation",Reaction.Neutral,Frame(open:.019f,wide:.007f,corners:-.007f,brow:-.004f,gap:-.004f,eyes:-.003f,lift:.005f));
    Case("scale invariant",Reaction.Neutral,Frame(size:.14f));
    Case("open smile",Reaction.Smile,Frame(open:.123f,wide:.067f,corners:.040f));
    Case("open jaw without widening",Reaction.Surprise,Frame(open:.135f,corners:.038f));
    Case("slight brow jitter alone",Reaction.Neutral,Frame(brow:-.009f));
    Case("minor lip movement",Reaction.Neutral,Frame(lift:.008f,eyes:-.004f));
    Case("sustained grimace vs surprise",Reaction.Disgust,Frame(lift:.020f,eyes:-.015f,open:.110f));
    Case("angry face vs surprise",Reaction.Anger,Frame(brow:-.025f,gap:-.010f,open:.107f));
    var f=Fresh();
    Run(f,Frame(brow:-.029f,gap:-.020f),6);
    Expect("200ms pose ignored",f.Current==Reaction.Neutral);
    Run(f,Frame(brow:-.029f,gap:-.020f),2);
    Expect("267ms pose accepted",f.Current==Reaction.Anger);
    Run(f,Frame(lift:.022f,skew:.032f),10);
    Expect("direct anger -> disgust",f.Current==Reaction.Disgust);
    Run(f,Frame(wide:.055f,corners:.03f,lift:.018f),10);
    Expect("direct disgust -> smile",f.Current==Reaction.Smile);
    f.Reset();
    Expect("reset",!f.Ready && f.Current==Reaction.Neutral);
    Run(f,new Mesh(457),60);Run(f,new Mesh(468),60);Run(f,default(Mesh),60);
    Expect("invalid meshes ignored",!f.Ready);
    Run(f,Frame(),25);Expect("not ready too soon",!f.Ready);
    Run(f,Frame(),1);Expect("ready after auto calibration",f.Ready);
    f=Fresh();
    for(int i=0;i<18;i++) f.Observe(Frame(lift:i%2==0?.019f:.016f,eyes:-.014f),1f/30);
    Expect("small movement during hold",f.Current==Reaction.Disgust);
    f=Fresh();
    int falsePos=0;
    for(int i=0;i<900;i++){
        float x=(float)Math.Sin(i*.73)*.004f;
        f.Observe(Frame(open:.01f,wide:x,corners:-x,brow:x,gap:x,eyes:i%90<5?-.090f:-x,lift:x),1f/30);
        if(f.Current!=Reaction.Neutral) falsePos++;
    }
    Expect("30s simulated neutral + blinks",falsePos==0);
    f=Fresh();
    for(int i=0;i<24;i++)f.Observe(Frame(gap:-.017f,brow:i%2==0?.002f:-.002f),1f/30);
    Expect("knit alone with small height noise",f.Current==Reaction.Neutral);
    MoreCases();AssistedControls();
    Console.WriteLine("passed "+passes+" failed "+fails);Environment.ExitCode=fails>0?1:0;
  }
}
