using System;
using UnityEngine;

namespace VirtualCity
{
    // What people in a room are busy with. The idle clip breathes and shifts the weight;
    // on top of it the body leans to the work and the hands go to the thing itself. All
    // places are in the space of the guest: x right, y up, z ahead, metres from the floor
    // under him. The things are modelled in Tools/Township/handy.py.
    public sealed partial class TownWorld
    {
        // Pairs of time and value, slow in and slow out of each.
        static float Key(float t,ReadOnlySpan<float> k)
        {
            if(t<=k[0])return k[1];
            for(int i=2;i<k.Length;i+=2)if(t<k[i])return Mathf.Lerp(k[i-1],k[i+1],Mathf.SmoothStep(0,1,(t-k[i-2])/(k[i]-k[i-2])));
            return k[k.Length-1];
        }
        float Turn(Guest g,float seconds)=>Mathf.Repeat(clock+g.beat*9.1f,seconds);
        int Round(Guest g,float seconds)=>Mathf.FloorToInt((clock+g.beat*9.1f)/seconds);
        // A steady stroke with a slow working half and a quick way back, 0 to 1.
        static float Stroke(float t,float period,int count,float slow=.6f)
        {
            if(t<0||t>=period*count)return 0;
            float u=Mathf.Repeat(t/period,1);
            return u<slow?Mathf.SmoothStep(0,1,u/slow):1-Mathf.SmoothStep(0,1,(u-slow)/(1-slow));
        }
        // A number from 0 to 1 that belongs to a round of the work.
        static float Pick(int n)=>Mathf.Repeat(Mathf.Sin(n*12.9898f)*43758.547f,1);

        // Hips, back and head. The feet stay where the clip has them.
        void Bow(Guest g,float lean,float twist,Vector3 shift,Vector3 look,float attention=1)
        {
            var b=g.b;var r=g.f.root;
            var face=b.head.rotation;
            Vector3 left=b.left.position,right=b.right.position;Quaternion turnL=b.left.rotation,turnR=b.right.rotation;
            // A deep bend comes from the hips: they tilt and go back, and the knees give a little.
            float all=lean+g.stretch,tilt=Mathf.Max(0,all-8)*.8f;shift.z*=.35f;
            b.f.hips.position+=r.TransformDirection(shift+new Vector3(0,-.0035f*g.stretch,-.0022f*tilt));
            Rotate(b.f.hips,r.right,tilt);lean=all-tilt;
            Bend(b.left.parent.parent,b.left.parent,b.left,left,r.forward-r.right*.22f);b.left.rotation=turnL;
            Bend(b.right.parent.parent,b.right.parent,b.right,right,r.forward+r.right*.22f);b.right.rotation=turnR;
            var bow=Quaternion.AngleAxis(twist,r.up)*Quaternion.AngleAxis(all,r.right);
            Rotate(b.spine,r.right,lean*.6f);Rotate(b.chest,r.right,lean*.4f);
            Rotate(b.spine,r.up,twist*.45f);Rotate(b.chest,r.up,twist*.55f);
            Face(g,face,bow,look,attention);
        }
        // Turns neck and head to a point, the eyes do the last part of it. face: the head before the back moved by bow.
        void Face(Guest g,Quaternion face,Quaternion bow,Vector3 look,float attention)
        {
            var b=g.b;var r=g.f.root;
            var eyes=r.InverseTransformPoint(b.head.position)+Vector3.up*.085f;
            var to=look-eyes;
            float yaw=Mathf.Clamp(Mathf.Atan2(to.x,to.z)*Mathf.Rad2Deg,-62,62);
            float pitch=Mathf.Clamp(-Mathf.Atan2(to.y,new Vector2(to.x,to.z).magnitude)*Mathf.Rad2Deg*.82f,-46,46);
            var wanted=r.rotation*Quaternion.Euler(pitch,yaw,0)*Quaternion.Inverse(r.rotation)*face;
            wanted=Quaternion.Slerp(bow*face,wanted,attention);
            var now=b.head.rotation;
            var turn=wanted*Quaternion.Inverse(now);
            b.neck.rotation=Quaternion.Slerp(Quaternion.identity,turn,.42f)*b.neck.rotation;
            b.head.rotation=wanted;
        }
        // Brings the shoulder forward for a far reach and notes what is still missing. Busy
        // then bends the body as much deeper as it takes.
        void Extend(Guest g,int h,Vector3 wrist)
        {
            var a=g.b.arms;var top=a[h,0];var collar=top.parent;
            float arm=Vector3.Distance(top.position,a[h,1].position)+Vector3.Distance(a[h,1].position,a[h,2].position);
            var to=wrist-top.position;float far=to.magnitude-arm*.92f;
            if(far>0&&collar&&collar.name.StartsWith("shoulder")){
                var bone=top.position-collar.position;
                AimJoint(collar,bone,bone+to.normalized*Mathf.Min(far,.05f));
            }
            g.lack=Mathf.Max(g.lack,(wrist-top.position).magnitude-arm*.992f);
        }
        // The way a palm looks when the fingers point along and the thumb side towards index.
        static Vector3 Inward(int h,Vector3 along,Vector3 index)=>h==1?Vector3.Cross(along,index):Vector3.Cross(index,along);
        // Closes a hand at a place. Returns where the middle of the palm really is, because
        // an arm can be too short for a wish.
        Vector3 Palm(Guest g,int h,Vector3 at,Vector3 along,Vector3 palm,float closed,float lift=.032f,Vector3 pole=default)
        {
            var r=g.f.root;
            if(pole==default)pole=new Vector3(h==1?.62f:-.62f,-.75f,-.22f);
            along=r.TransformDirection(along).normalized;
            palm=Vector3.ProjectOnPlane(r.TransformDirection(palm),along).normalized;
            var index=h==1?Vector3.Cross(palm,along):Vector3.Cross(along,palm);
            Extend(g,h,r.TransformPoint(at)-along*.088f-palm*lift);
            Vector3 Curl(float degrees)=>along*Mathf.Cos(degrees*Mathf.Deg2Rad)+palm*Mathf.Sin(degrees*Mathf.Deg2Rad);
            Take(g.b,h,new Hold{
                wrist=r.TransformPoint(at)-along*.088f-palm*lift,along=along,index=index,pole=r.TransformDirection(pole),
                near=Curl(8+64*closed),middle=Curl(16+140*closed),tip=Curl(22+196*closed),
                thumbNear=along*.55f+index*.6f+palm*(.35f+.35f*closed),
                thumbMiddle=along*(.72f-.2f*closed)+palm*(.22f+.65f*closed)+index*(.4f-.5f*closed),
                thumbTip=along*(.78f-.35f*closed)+palm*(.15f+.65f*closed)+index*(.2f-.7f*closed)
            },1,1);
            return g.b.arms[h,2].position+along*.088f+palm*lift;
        }
        // Flat hand on a surface: at is a place on it.
        void Rest(Guest g,int h,Vector3 at,Vector3 along,Vector3 normal)
        {
            Palm(g,h,at,along,-normal,.10f,Skin+.0012f);
            var q=g.f.root;Close(g,h,Shape.Flat(q.TransformPoint(at),q.TransformDirection(normal)));
        }
        // A hand round a bar of this thickness, its middle at a place. Returns the real middle.
        Vector3 Fist(Guest g,int h,Vector3 at,Vector3 along,Vector3 palm,Vector3 bar,float radius,Vector3 pole=default)
        {
            // A thick thing lies nearer to the fingers, clear of the ball of the thumb.
            float full=Mathf.Clamp01((radius-.018f)/.012f);var ahead=along.normalized*(.010f*full);
            var spot=Palm(g,h,at-ahead,along,palm,.9f,Skin+radius+.008f*full,pole)+g.f.root.TransformDirection(ahead);
            Close(g,h,Shape.Bar(spot,g.f.root.TransformDirection(bar),radius));return spot;
        }
        // Which way the hand points when a bar crosses it at an angle, its front end on the thumb side.
        static Vector3 Across(int h,Vector3 bar,Vector3 palm,float degrees)
        {
            bar.Normalize();palm=Vector3.ProjectOnPlane(palm,bar).normalized;
            return bar*Mathf.Cos(degrees*Mathf.Deg2Rad)+Vector3.Cross(bar,palm)*(Mathf.Sin(degrees*Mathf.Deg2Rad)*(h==1?1:-1));
        }
        static void Set(Guest g,Transform thing,Vector3 at,Vector3 ahead,Vector3 up)
        {
            if(thing)thing.SetPositionAndRotation(at,g.f.root.rotation*Quaternion.LookRotation(ahead,up));
        }
        // What somebody brings along, and what lies in front of him.
        void Equip(Guest g)
        {
            Transform Thing(string key){
                var t=Part(key,room,Vector3.zero);t.GetComponent<Renderer>().sharedMaterial=plaster;return t;
            }
            void Lay(string key,Vector3 at,float yaw){
                var r=g.f.root;Thing(key).SetPositionAndRotation(r.TransformPoint(at),r.rotation*Quaternion.Euler(0,yaw,0));
            }
            switch(g.act){
                case Act.Engine:g.right=Thing("Ratchet");break;
                case Act.Overhead:g.right=Thing("Ratchet");g.left=Thing("WorkLamp");break;
                case Act.Wipe:g.left=Thing("Spanner");g.right=Thing("Rag");break;
                case Act.Bench:g.right=Thing("Spanner");Lay("Carburettor",CarbAt,-14);Lay("Bolts",new Vector3(-.30f,BenchTop,.53f),0);break;
                case Act.Sweep:g.right=Thing("Broom");break;
                case Act.Note:g.left=Thing("Clipboard");g.right=Thing("Pencil");break;
                case Act.Desk:g.right=Thing("Pencil");Lay("Clipboard",new Vector3(.19f,DeskTop+.004f,.35f),-8);break;
                case Act.Fruit:g.left=Thing("Basket");g.right=Thing("Orange");break;
                case Act.Label:g.right=Thing("Tin");break;
                case Act.Bottle:g.right=Thing("Milk");g.left=Thing("Basket");break;
                case Act.Counter:g.right=Thing("Duster");break;
                case Act.Phone:g.right=Thing("Mobile");break;
                case Act.Proof:g.right=Thing("Proof");break;
                case Act.Read:g.right=Thing("Programme");break;
                case Act.Roller:g.right=Thing("Brayer");break;
                case Act.Stack:g.right=Thing("Ream");break;
                case Act.Type:g.left=Thing("TypeStick");g.right=Thing("TypeSort");break;
                case Act.Shaker:g.right=Thing("Shaker");break;
                case Act.Drink:g.right=Thing(Woman(g.f.id)||g.f.id%2==0?"Lagoon":"Amber");break;
            }
        }
        const float BenchTop=.93f,DeskTop=.770f;
        static readonly Vector3 CarbAt=new(.03f,BenchTop,.51f);

        void Busy(Guest g)
        {
            g.lack=-1;Work(g);
            float dt=Mathf.Clamp(Time.deltaTime,0,.05f),pace=80*dt;
            g.stretch=Mathf.Clamp(g.stretch+Mathf.Clamp(g.lack*2100*dt,-pace,pace),0,34);
        }
        void Work(Guest g)
        {
            var b=g.b;
            switch(g.act){
                // Six pulls on the ratchet, then a look at how the bolt sits.
                case Act.Engine:{
                    float t=Turn(g,11),pull=Stroke(t,1.35f,6),stop=Key(t,stackalloc float[]{8.1f,0,8.9f,1,10.2f,1,11,0});
                    var bolt=new Vector3(.02f,1.165f,.575f);
                    Bow(g,20+4*stop-3*pull,-4+5*pull,new Vector3(.015f*pull,-.02f,-.05f),bolt+new Vector3(-.06f*stop,-.05f*stop,0));
                    float a=Mathf.Lerp(-14,34,pull)*Mathf.Deg2Rad;
                    var arm=new Vector3(Mathf.Cos(a),.10f,-Mathf.Sin(a)).normalized;
                    var along=new Vector3(Mathf.Sin(a)-.12f,-.12f,Mathf.Cos(a));
                    var at=Fist(g,1,bolt+Vector3.up*.062f+arm*.165f,along,Vector3.down,arm,.0148f,new Vector3(.8f,-.45f,-.3f));
                    Set(g,g.right,at,-arm,Vector3.up);
                    // The other hand holds on to the ridge of the valve cover.
                    Palm(g,0,new Vector3(-.17f,1.1636f,.606f),new Vector3(.16f,-.04f,.98f),Vector3.down,.2f,Skin+.001f);
                    Close(g,0,Shape.Slab(g.f.root.TransformPoint(-.17f,1.1436f,.628f),g.f.root.right,g.f.root.up,.020f,.044f),true);
                    break;
                }
                // Under the car: lamp in one hand, ratchet in the other.
                case Act.Overhead:{
                    float t=Turn(g,10),pull=Stroke(t,1.15f,6),stop=Key(t,stackalloc float[]{6.9f,0,7.7f,1,9.2f,1,10,0});
                    var bolt=new Vector3(.27f,1.885f,.33f);
                    Bow(g,-7,6+4*pull,new Vector3(0,.0f,.03f),bolt+new Vector3(-.05f-.18f*stop,.17f,.12f*stop));
                    float a=Mathf.Lerp(-26,22,pull)*Mathf.Deg2Rad;
                    var arm=new Vector3(-Mathf.Cos(a),0,-Mathf.Sin(a));
                    var along=new Vector3(-Mathf.Sin(a),.18f,Mathf.Cos(a));
                    var at=Fist(g,1,bolt-Vector3.up*.062f+arm*.165f,along,Vector3.up,arm,.0148f,new Vector3(.75f,-.6f,.25f));
                    Set(g,g.right,at,-arm,Vector3.down);
                    float sway=Mathf.Sin(clock*.7f+g.beat);
                    var shine=new Vector3(.12f+.05f*sway-.06f*stop,.86f,.42f).normalized;
                    var grip=new Vector3(.75f,.15f,.62f);
                    at=Fist(g,0,new Vector3(-.27f+.02f*sway,1.47f+.05f*stop,.33f),grip,Inward(0,grip,shine),shine,.0155f);
                    Set(g,g.left,at,shine,new Vector3(.95f,.1f,-.25f));
                    break;
                }
                // A spanner comes clean: strokes along the shaft, then it is held to the light.
                case Act.Wipe:{
                    float t=Turn(g,9.5f),show=Key(t,stackalloc float[]{5.6f,0,6.5f,1,8.4f,1,9.4f,0});
                    float rub=(.5f-.5f*Mathf.Cos(t*5.6f))*(1-show);
                    Bow(g,7-4*show,-5*show,new Vector3(.01f*Mathf.Sin(clock*.6f),0,0),Vector3.Lerp(new Vector3(.02f,1.18f,.34f),new Vector3(-.06f,1.52f,.42f),show));
                    var shaft=Vector3.Slerp(new Vector3(.62f,.74f,.16f),new Vector3(.12f,.98f,.10f),show).normalized;
                    var grip=new Vector3(.62f,-.25f,.74f);
                    var hold=Vector3.Lerp(new Vector3(-.10f,1.115f,.315f),new Vector3(-.13f,1.30f,.36f),show);
                    var at=Fist(g,0,hold,grip,Inward(0,grip,shaft),shaft,.0062f);
                    var turned=Quaternion.AngleAxis(75*show*Mathf.Sin(t*2.2f),shaft)*Vector3.Cross(shaft,Vector3.forward);
                    Set(g,g.left,at+g.f.root.TransformDirection(shaft)*.035f,shaft,turned);
                    var cloth=Vector3.Lerp(hold+shaft*(.085f+.075f*rub),new Vector3(.20f,1.02f,.30f),show);
                    var over=new Vector3(-.80f,.10f,.55f);
                    at=Fist(g,1,cloth,over,Inward(1,over,shaft),shaft,.0135f);
                    Set(g,g.right,at,over,Vector3.Slerp(shaft,Vector3.up,.5f));
                    break;
                }
                // The carburettor on the bench: a few turns on one stud, then the next.
                case Act.Bench:{
                    float t=Turn(g,12),next=Key(t,stackalloc float[]{4.6f,0,5.8f,1,10.6f,1,11.8f,0});
                    float turn=t<5?Stroke(t,1.1f,4):Stroke(t-6,1.1f,4);
                    float lift=Key(t,stackalloc float[]{4.5f,0,5.1f,1,5.8f,0,10.5f,0,11.1f,1,11.8f,0});
                    var bolt=CarbAt+new Vector3(Mathf.Lerp(.056f,-.080f,next),.024f+.075f*lift,Mathf.Lerp(-.062f,-.028f,next));
                    Bow(g,30-3*lift,3-5*next+3*turn,new Vector3(.02f,-.035f,-.07f),bolt);
                    float a=Mathf.Lerp(-6,40,turn)*Mathf.Deg2Rad;
                    var arm=new Vector3(Mathf.Cos(a),.16f,-Mathf.Sin(a)).normalized;
                    var along=new Vector3(Mathf.Sin(a)-.10f,-.16f,Mathf.Cos(a));
                    var at=Fist(g,1,bolt+arm*.115f,along,Vector3.down,arm,.0062f,new Vector3(.85f,-.3f,-.3f));
                    Set(g,g.right,at,-arm,Vector3.up);
                    Rest(g,0,CarbAt+new Vector3(-.185f,0,-.035f),new Vector3(.62f,0,.78f),Vector3.up);
                    break;
                }
                // Long strokes with the broom, the bristles off the floor on the way back.
                case Act.Sweep:{
                    float t=Turn(g,1.9f)/1.9f,go=t<.58f?Mathf.SmoothStep(0,1,t/.58f):1-Mathf.SmoothStep(0,1,(t-.58f)/.42f);
                    float up=t<.58f?0:Mathf.Sin((t-.58f)/.42f*Mathf.PI);
                    var floor=new Vector3(Mathf.Lerp(.46f,-.34f,go),.012f+.07f*up,.80f+.10f*Mathf.Sin(go*Mathf.PI));
                    Bow(g,13+2*go,Mathf.Lerp(14,-15,go),new Vector3(Mathf.Lerp(.035f,-.035f,go),-.025f,-.02f),floor*.9f+Vector3.forward*.25f);
                    var top=new Vector3(Mathf.Lerp(.17f,.05f,go),1.20f,.25f);
                    var pole=(floor-top).normalized;top=floor-pole*Broom;
                    var grip=new Vector3(-.78f,-.10f,.62f);
                    Fist(g,1,top+pole*.05f,grip,Inward(1,grip,-pole),pole,.0130f);
                    grip=new Vector3(.80f,-.10f,.60f);
                    Fist(g,0,top+pole*.36f,grip,Inward(0,grip,-pole),pole,.0125f);
                    Set(g,g.right,g.f.root.TransformPoint(top),pole,Vector3.Cross(pole,Vector3.right));
                    break;
                }
                // Ticks lines on a list and looks up at what he counts.
                case Act.Note:{
                    float t=Turn(g,9),up=Key(t,stackalloc float[]{5.4f,0,6.2f,1,8.2f,1,8.9f,0});
                    var board=new Vector3(-.115f+.01f*Mathf.Sin(clock*.8f),1.09f,.275f);
                    var ahead=new Vector3(.10f,.46f,.88f).normalized;var above=Vector3.Cross(ahead,new Vector3(1,.04f,-.12f)).normalized;
                    Bow(g,3-2*up,6*up,Vector3.zero,Vector3.Lerp(board+new Vector3(.10f,.05f,.06f),new Vector3(1.1f,1.75f,2.2f),up));
                    var under=new Vector3(.93f,.10f,.36f);
                    var across=Vector3.Cross(above,ahead);
                    // Its edge lies in front of the ball of the thumb.
                    var at=Palm(g,0,board-across*.030f,under,above,.22f,Skin+.0045f);Sheet(g,0,at,g.f.root.TransformDirection(above),.0045f,.006f);
                    Set(g,g.left,at+g.f.root.TransformDirection(across)*.030f,ahead,above);
                    Vector3 On(float x,float y)=>board+across*x+ahead*y+above*.004f;
                    Write(g,Mathf.Min(t,5.4f),On,across,ahead,above,up,.030f,.150f,.125f);
                    break;
                }
                case Act.Desk:{
                    float t=Turn(g,10),up=Key(t,stackalloc float[]{6.4f,0,7.2f,1,9.0f,1,9.8f,0});
                    var ahead=new Vector3(-.139f,0,.990f);var across=new Vector3(.990f,0,.139f);
                    var foot=new Vector3(.19f,DeskTop+.0065f,.35f);
                    Vector3 On(float x,float y)=>foot+across*x+ahead*y;
                    Bow(g,30-7*up,4,new Vector3(.02f,-.03f,-.09f),Vector3.Lerp(On(.08f,.05f),new Vector3(-.5f,1.2f,2.6f),up*.8f));
                    Rest(g,0,new Vector3(-.34f,DeskTop,.36f),new Vector3(.22f,0,.97f),Vector3.up);
                    Write(g,Mathf.Min(t,6.4f),On,across,ahead,Vector3.up,up,.020f,.160f,.10f);
                    break;
                }
                // Takes one from the pile, turns it in the light and puts it in the basket.
                case Act.Fruit:{
                    const float round=8.5f;
                    float t=Turn(g,round);int n=Round(g,round);
                    float down=Key(t,stackalloc float[]{0,0,1.3f,1,1.9f,1,3.1f,0}),look=Key(t,stackalloc float[]{1.9f,0,3.1f,1,5.2f,1,6.2f,0}),drop=Key(t,stackalloc float[]{5.2f,0,6.3f,1,6.8f,1,8.1f,0});
                    var fruit=new Vector3(-.04f+.22f*Pick(n+g.f.id),.60f,.46f+.05f*Pick(n+7));
                    var rest=new Vector3(.20f,.98f,.24f);var seen=new Vector3(.09f,1.24f+.01f*Mathf.Sin(t*3),.33f);var basketTop=new Vector3(-.245f,.70f,.20f);
                    var at=rest+(fruit-rest)*down+(seen-rest)*look+(basketTop-rest)*drop;
                    Bow(g,6+35*down+15*drop,8*down-16*drop,new Vector3(0,-.05f*down,-.11f*down),
                        Vector3.Lerp(Vector3.Lerp(new Vector3(.1f,.75f,.8f),seen,look),basketTop,drop));
                    bool has=t>1.6f&&t<6.6f;
                    var along=Vector3.Slerp(new Vector3(-.22f,-.62f,.72f),new Vector3(-.62f,.18f,.76f),look);
                    var palm=Vector3.Slerp(new Vector3(-.15f,-.70f,-.45f),new Vector3(-.50f,.62f,-.55f),look);
                    var spot=Palm(g,1,at,along,palm,Mathf.Lerp(.30f,.12f,down),Skin+.040f);
                    Close(g,1,Shape.Ball(spot,.040f),false,Key(t,stackalloc float[]{1.25f,0,1.6f,1,6.55f,1,6.95f,0}));
                    if(g.right.gameObject.activeSelf!=has)g.right.gameObject.SetActive(has);
                    var spin=Quaternion.Euler(0,60*look*Mathf.Sin(t*1.9f),25*look*Mathf.Sin(t*1.3f));
                    if(has)Set(g,g.right,spot,spin*Vector3.forward,spin*Vector3.up);
                    Hang(g);
                    break;
                }
                // Reads what is in the tin, puts it back, and takes it again to be sure.
                case Act.Label:{
                    float t=Turn(g,10),shelf=Key(t,stackalloc float[]{0,1,.5f,1,1.8f,0,7.6f,0,8.9f,1,10,1});
                    var read=new Vector3(.055f,1.33f+.008f*Mathf.Sin(t*1.7f),.345f);var place=new Vector3(.19f,1.245f,.60f);
                    var at=Vector3.Lerp(read,place,shelf)+Vector3.up*(.05f*Mathf.Sin(shelf*Mathf.PI));
                    Bow(g,3+7*shelf,6*shelf,new Vector3(0,0,.03f*shelf),Vector3.Lerp(read+Vector3.up*.02f,place+new Vector3(-.12f,.05f,.1f),shelf));
                    var along=Vector3.Slerp(new Vector3(-.80f,.02f,.60f),new Vector3(-.35f,.0f,.94f),shelf);
                    var tilt0=g.f.root.rotation*(Quaternion.Euler(24*(1-shelf),0,0)*Vector3.up);
                    var spot=Palm(g,1,at+Vector3.down*.008f,along,Inward(1,along,Vector3.up),.52f,Skin+.0367f+.007f);Close(g,1,Shape.Bar(spot,tilt0,.0367f));
                    float yaw=Key(t,stackalloc float[]{2,0,3.6f,35,4.4f,35,6.2f,-40,7.4f,0});
                    var tilt=Quaternion.Euler(24*(1-shelf),yaw,0);
                    Set(g,g.right,spot+tilt0*.008f,tilt*Vector3.forward,tilt*Vector3.up);
                    break;
                }
                case Act.Bottle:{
                    float t=Turn(g,8.5f),up=Key(t,stackalloc float[]{3.6f,0,4.4f,1,6.6f,1,7.4f,0});
                    var read=new Vector3(.07f,1.30f+.01f*Mathf.Sin(t*1.5f),.345f);
                    Bow(g,3,5*up,Vector3.zero,Vector3.Lerp(read+Vector3.up*.02f,new Vector3(.15f,1.35f,1.2f),up));
                    var along=new Vector3(-.76f,.05f,.64f);
                    var tilt=Quaternion.Euler(20,24*Mathf.Sin(t*.9f),0);
                    var spot=Fist(g,1,read,along,Inward(1,along,Vector3.up),tilt*Vector3.up,.0372f);
                    Set(g,g.right,spot,tilt*Vector3.forward,tilt*Vector3.up);
                    Hang(g);
                    break;
                }
                // Circles over the counter, wandering from one side to the other.
                case Act.Counter:{
                    float t=Turn(g,16),far=Key(t,stackalloc float[]{0,0,6.5f,1,8,1,14.5f,0}),a=clock*4.4f+g.beat;
                    var at=new Vector3(Mathf.Lerp(.27f,.02f,far)+.060f*Mathf.Cos(a),CounterTop+.0125f,.550f+.040f*Mathf.Sin(a));
                    Bow(g,20,-6*far+4*Mathf.Cos(a),new Vector3(.012f*Mathf.Cos(a),-.015f,-.05f),at+Vector3.forward*.05f);
                    Rest(g,1,at,new Vector3(-.22f,0,.97f),Vector3.up);var spot=g.f.root.TransformPoint(at);
                    Set(g,g.right,spot-Vector3.up*.0125f,new Vector3(-.22f,0,.97f),Vector3.up);
                    Rest(g,0,new Vector3(-.25f,CounterTop,.50f),new Vector3(.12f,0,.97f),Vector3.up);
                    break;
                }
                // On the telephone: listens, answers with the free hand, turns a little.
                case Act.Phone:{
                    float t=Turn(g,13),talk=Key(t,stackalloc float[]{3,0,3.8f,1,8.6f,1,9.6f,0}),slow=Mathf.Sin(clock*.55f+g.beat);
                    var away=new Vector3(.9f*slow,1.35f-.35f*talk,2.2f);
                    Bow(g,2+2*talk,9*slow,new Vector3(.03f*slow,0,0),away,.8f);
                    var r=g.f.root;
                    var ear=r.InverseTransformPoint(b.head.position)+r.InverseTransformDirection(b.head.rotation*HeadSide(g))*.098f+new Vector3(0,.055f,.028f);
                    var outward=r.InverseTransformDirection(b.head.rotation*HeadSide(g)).normalized;
                    // It lies across the fingers: they close round its front edge, the thumb on the other one.
                    var top=Vector3.ProjectOnPlane(new Vector3(0,.90f,-.42f),outward).normalized;var along=Vector3.ProjectOnPlane(new Vector3(0,.80f,.56f),outward).normalized;
                    var spot=Palm(g,1,ear+outward*.010f-along*.030f,along,-outward,.42f,Skin+.0042f,new Vector3(.75f,-.6f,.35f))+r.TransformDirection(along)*.030f;
                    Close(g,1,Shape.Slab(spot,r.TransformDirection(top),r.TransformDirection(outward),.0042f,.037f),true);
                    Set(g,g.right,spot,top,-outward);
                    float say=Mathf.Sin(t*3.1f)*.6f+Mathf.Sin(t*5.3f)*.4f;
                    var free=Vector3.Lerp(new Vector3(-.255f,.86f,.08f),new Vector3(-.23f-.03f*say,1.10f+.05f*say,.31f),talk);
                    var open=Vector3.Slerp(new Vector3(.05f,-.95f,.25f),new Vector3(.35f,.12f+.15f*say,.92f),talk);
                    Palm(g,0,free,open,Vector3.Slerp(Vector3.right,new Vector3(.35f,.9f,-.1f),talk),.28f);
                    break;
                }
                // Lifts the fresh sheet off the board, holds it to the light, lays it back.
                case Act.Proof:{
                    float t=Turn(g,11),up=Key(t,stackalloc float[]{1,0,2.8f,1,7.6f,1,9.6f,0});
                    var at=Vector3.Lerp(new Vector3(0,.755f,.53f),new Vector3(0,1.29f+.006f*Mathf.Sin(t*2),.43f),up);
                    float tilt=Mathf.Lerp(4,58,up);
                    Bow(g,36-31*up,4*up*Mathf.Sin(t*.8f),new Vector3(0,-.05f*(1-up),-.10f*(1-up)),at+Vector3.up*(.05f*up*Mathf.Sin(t*1.4f)));
                    Spread(g,at,tilt,.210f,4*up*Mathf.Sin(t*.9f),.0013f,.154f);
                    break;
                }
                case Act.Read:{
                    float t=Turn(g,12),up=Key(t,stackalloc float[]{8,0,8.8f,1,10.6f,1,11.5f,0});
                    var at=new Vector3(0,1.25f+.006f*Mathf.Sin(t*1.6f),.36f);
                    Bow(g,4-3*up,-8*up,Vector3.zero,Vector3.Lerp(at+new Vector3(.05f*Mathf.Sin(t*1.1f),0,0),new Vector3(-1.2f,1.7f,2.2f),up));
                    Spread(g,at,48-10*up,.142f,0,.0214f,.062f);
                    break;
                }
                // Ink on the slab: to and fro, the elbow goes with it.
                case Act.Roller:{
                    float t=Turn(g,9),work=1-Key(t,stackalloc float[]{6.6f,0,7.2f,1,8.3f,1,8.9f,0}),go=.5f-.5f*Mathf.Cos(t*4.2f);
                    float z=Mathf.Lerp(.60f,Mathf.Lerp(.50f,.76f,go),work),side=.17f+.05f*Mathf.Sin(t*.7f);
                    Bow(g,19+7*(z-.5f)/.26f*.8f,3,new Vector3(0,-.02f,-.05f+.03f*go*work),new Vector3(side,.95f,z+.06f));
                    var at=new Vector3(side,CuttingTable+.090f+.05f*(1-work),z-.150f);
                    var handle=new Vector3(0,-.02f,1).normalized;
                    var inside=new Vector3(-.92f,-.38f,0);
                    var spot=Fist(g,1,at,Across(1,handle,inside,52),inside,handle,.0140f,new Vector3(.80f,-.50f,-.35f));
                    Set(g,g.right,spot,handle,Vector3.up);
                    Rest(g,0,new Vector3(-.09f,.9025f,.47f),new Vector3(.18f,0,.98f),Vector3.up);
                    break;
                }
                // Knocks a stack square on the table: three taps, a turn, three taps.
                case Act.Stack:{
                    float t=Turn(g,6),tap=0;
                    if(t<2.4f){float u=Mathf.Repeat(t/.8f,1);tap=u<.7f?Mathf.SmoothStep(0,1,u/.7f):1-(u-.7f)/.3f*(u-.7f)/.3f;}
                    float look=Key(t,stackalloc float[]{2.5f,0,3.5f,1,5.0f,1,5.9f,0});
                    var at=new Vector3(0,Mathf.Lerp(CuttingTable+.118f+.075f*tap,1.16f,look),Mathf.Lerp(.52f,.38f,look));
                    float tilt=Mathf.Lerp(90,50,look);
                    Bow(g,17-10*look,3*Mathf.Sin(t),new Vector3(0,-.01f,-.05f),at);
                    var ahead=new Vector3(0,Mathf.Sin(tilt*Mathf.Deg2Rad),Mathf.Cos(tilt*Mathf.Deg2Rad));var up=new Vector3(0,ahead.z,-ahead.y);
                    // A hand round each side: fingers behind the stack, thumbs in front.
                    var l=Palm(g,0,at+new Vector3(-.152f,0,0),-up,Vector3.right,.20f,Skin);
                    var r=Palm(g,1,at+new Vector3(.152f,0,0),-up,Vector3.left,.20f,Skin);
                    var paper=Shape.Slab((l+r)*.5f,g.f.root.TransformDirection(ahead),g.f.root.TransformDirection(up),.030f,.150f);
                    Close(g,0,paper);Close(g,1,paper);
                    Set(g,g.right,(l+r)*.5f,ahead,up);
                    break;
                }
                // Letters out of the case, one after the other, into the stick.
                case Act.Type:{
                    const float each=1.25f;
                    float t=Turn(g,each)/each;int n=Round(g,each);
                    float go=Key(t,stackalloc float[]{0,0,.40f,1,.52f,1,1,0});
                    float x=-.12f+.40f*Pick(n+3),z=.59f+.09f*Pick(n+11);
                    var cell=new Vector3(x,.965f+.36f*(z-.58f)+.030f,z);var line=new Vector3(.035f,1.225f,.375f);
                    var at=Vector3.Lerp(line,cell,go)+Vector3.up*(.055f*Mathf.Sin(go*Mathf.PI));
                    Bow(g,12+4*go,3,new Vector3(0,0,-.02f),Vector3.Lerp(line+Vector3.left*.06f,cell+Vector3.down*.08f,.35f+.65f*go));
                    var along=new Vector3(-.30f,-.62f,.72f).normalized;var palm=Vector3.ProjectOnPlane(new Vector3(-.66f,-.20f,-.72f),along).normalized;var index=Vector3.Cross(palm,along);
                    Palm(g,1,at-along*(Pinched.x-.088f)-index*Pinched.y-palm*(Pinched.z-Skin),along,palm,.5f,Skin);
                    bool has=t>.46f;
                    var spot=Pinch(g,Key(t,stackalloc float[]{0,.0045f,.10f,.012f,.38f,.012f,.46f,.0045f}));
                    if(g.right.gameObject.activeSelf!=has)g.right.gameObject.SetActive(has);
                    if(has)Set(g,g.right,spot,new Vector3(0,.3f,.95f),new Vector3(0,.95f,-.3f));
                    // The stick lies across the left hand: fingers up its front edge, the thumb on the letters.
                    var above=new Vector3(0,.933f,-.360f);var front=new Vector3(0,.360f,.933f);var q=g.f.root;
                    spot=Palm(g,0,new Vector3(-.10f,1.165f,.345f),front+Vector3.right*.18f,above,.25f,Skin+.0045f)+q.TransformDirection(front)*.018f;
                    Close(g,0,Shape.Slab(spot+q.TransformDirection(above)*.005f,q.right,q.TransformDirection(above),.0095f,.031f),true);
                    if(b.digits[0,4,0])Reach(b,0,4,spot+q.TransformDirection(above*(.0165f+Thumb)-Vector3.right*.026f),q.TransformDirection(above-Vector3.right*.6f));
                    Set(g,g.left,spot+q.TransformDirection(new Vector3(.055f,0,0)),front,above);
                    break;
                }
                // Shakes at the shoulder, sets it down and looks who is next.
                case Act.Shaker:{
                    float t=Turn(g,8),down=Key(t,stackalloc float[]{3.4f,0,4.3f,1,6.6f,1,7.6f,0});
                    float shake=Mathf.Sin(t*21)*(1-Mathf.Clamp01(down*3));
                    var axis=Vector3.Slerp(new Vector3(.55f,.62f,.30f),Vector3.up,down).normalized;
                    var at=Vector3.Lerp(new Vector3(.12f,1.40f,.30f),new Vector3(.02f,BarTop+.118f,.47f),down)+axis*(.045f*shake);
                    Bow(g,1+9*down,8*(1-down)+1.5f*shake,Vector3.zero,Vector3.Lerp(new Vector3(-.9f,1.45f,2.5f),new Vector3(.8f*Mathf.Sin(t),1.5f,2.5f),down));
                    var along=new Vector3(.80f,.05f,.58f);
                    var l=Fist(g,0,at-axis*.060f,along,Inward(0,along,axis),axis,.0382f,new Vector3(-.8f,-.6f,.1f));
                    along=new Vector3(-.80f,.05f,.58f);
                    var r=Fist(g,1,at+axis*.055f,along,Inward(1,along,axis),axis,.0330f,new Vector3(.8f,-.6f,.1f));
                    Set(g,g.right,(l+r)*.5f+g.f.root.TransformDirection(axis)*.0025f,Vector3.Cross(Vector3.right,axis),axis);
                    break;
                }
                // Seated. The glass rests on the thigh and now and then goes up.
                case Act.Drink:{
                    var r=g.f.root;
                    float t=Turn(g,14),up=Key(t,stackalloc float[]{8,0,9.2f,1,10.7f,1,12,0}),tip=Key(t,stackalloc float[]{8.9f,0,9.6f,1,10.3f,1,10.9f,0});
                    var hip=b.right.parent.parent.position;var knee=b.right.parent.position;
                    var rest=r.InverseTransformPoint(Vector3.Lerp(hip,knee,.62f))+new Vector3(.01f,.128f,0);
                    var mouth=r.InverseTransformPoint(b.head.position)+new Vector3(.012f,-.018f,.162f);
                    var at=Vector3.Lerp(rest,mouth,up)+new Vector3(.03f,0,.09f)*Mathf.Sin(up*Mathf.PI);
                    var axis=new Vector3(0,Mathf.Cos(tip*1.05f),-Mathf.Sin(tip*1.05f));
                    var along=Vector3.Slerp(new Vector3(-.55f,.05f,.83f),new Vector3(-.86f,.12f,.50f),up);
                    var clear=r.TransformDirection(axis)*.012f;   // the rim stands clear of the hand
                    var spot=Fist(g,1,at-axis*.012f*up,along,Inward(1,along,axis),axis,.0345f,new Vector3(.7f,-.7f,-.1f));
                    Set(g,g.right,spot+clear,Vector3.Cross(Vector3.right,axis),axis);
                    Rotate(b.head,r.right,-9*tip);
                    break;
                }
                // Lounge piano: chords in the left hand, a tune in the right.
                case Act.Piano:{
                    var r=g.f.root;
                    float beat=clock*104f/60;var face=b.head.rotation;float sway=Mathf.Sin(beat*Mathf.PI/4);
                    Rotate(b.spine,r.right,7);Rotate(b.spine,r.forward,-2.5f*sway);Rotate(b.chest,r.right,3+1.2f*Mathf.Cos(beat*Mathf.PI));
                    Face(g,face,Quaternion.AngleAxis(10,r.right),new Vector3(.16f+.16f*sway,.74f,.50f),.85f);
                    Rotate(b.head,r.right,2.5f*Mathf.Cos(beat*Mathf.PI));
                    for(int h=0;h<2;h++){
                        float pace=h==0?beat/2:beat*2;int n=Mathf.FloorToInt(pace);float u=pace-n;
                        float From(int k)=>h==0?-.36f+.17f*Pick(k+5):.10f+.13f*Pick(k/4+9)+.05f*(k%4);
                        float x=Mathf.Lerp(From(n-1),From(n),Mathf.SmoothStep(0,1,u*(h==0?3:2.2f)));
                        float hop=h==0?.030f*Mathf.Sin(Mathf.Clamp01(u*3)*Mathf.PI):.010f*Mathf.Sin(u*Mathf.PI);
                        Palm(g,h,new Vector3(x,KeyTop+.052f+hop,PianoReach),new Vector3(h==0?.12f:-.12f,-.05f,.99f),Vector3.down,.30f,.022f,new Vector3(h==0?-.6f:.6f,-.8f,-.35f));
                        float press=Mathf.Clamp01(1-u*1.4f);Hand(b,h,out var along,out var index,out var palm,out float k);
                        var keys=Shape.Flat(r.TransformPoint(new Vector3(0,KeyTop,0)),r.up);
                        // Round fingers. The ones that play stand on the keys, the others wait just above.
                        for(int f=0;f<4;f++){bool plays=h==0?f!=1:f==(n*3+n/4)%4;Wrap(b,h,f,keys,(along+index*(1.4f-f)*.06f).normalized,palm,(Finger+(plays?.012f*(1-press):.012f))*k,new Vector3(6,20,14),new Vector3(66,60,40));}
                    }
                    break;
                }
            }
        }
        const float CounterTop=.97f,CuttingTable=.90f,BarTop=1.09f,Broom=1.42f,KeyTop=.722f,PianoReach=.362f;
        // A sheet or a booklet between two hands: thumbs above, fingers below. rise and slope say
        // how high its edges stand over the middle and how they lean, because paper sags. half: half its width.
        void Spread(Guest g,Vector3 at,float tilt,float half,float roll,float rise,float slope)
        {
            tilt*=Mathf.Deg2Rad;
            var ahead=new Vector3(0,Mathf.Sin(tilt),Mathf.Cos(tilt));var up=new Vector3(0,ahead.z,-ahead.y);
            var across=Quaternion.AngleAxis(roll,ahead)*Vector3.right;up=Vector3.Cross(ahead,across);
            var middle=Vector3.zero;
            for(int h=0;h<2;h++){
                var inside=h==0?across:-across;var normal=(up+inside*slope).normalized;
                var spot=Palm(g,h,at-inside*(half+.013f)-ahead*.045f+up*rise,inside*.86f+ahead*.50f,normal,.20f,Skin+.0052f);
                Sheet(g,h,spot,g.f.root.TransformDirection(normal),.0052f,.015f);middle+=spot*.5f;
            }
            Set(g,g.right,middle+g.f.root.TransformDirection(ahead*.045f-up*rise),ahead,up);
        }
        // A pencil over a page. On turns places on the paper into places in the guest's space;
        // away takes the hand off it.
        void Write(Guest g,float t,Func<float,float,Vector3> On,Vector3 across,Vector3 ahead,Vector3 above,float away,float left,float right,float top)
        {
            const float line=1.6f;
            int n=Mathf.FloorToInt(t/line);float u=t/line-n;
            float pen=u<.78f?u/.78f:1-Mathf.SmoothStep(0,1,(u-.78f)/.22f),lifted=u<.78f?0:Mathf.Sin((u-.78f)/.22f*Mathf.PI);
            var point=On(Mathf.Lerp(left,right,pen)+.0025f*Mathf.Sin(t*23)*(1-lifted),top-.026f*(n%4)-(u>.78f?.026f*(u-.78f)/.22f:0)+.0055f*Mathf.Sin(t*31)*(1-lifted))+above*(.014f*lifted+.045f*away);
            Pencil(g,point,across*-.36f+ahead*.30f-above*.88f,across*-.62f+ahead*.10f+above*.78f);
        }
        // A basket at the end of a hanging arm.
        void Hang(Guest g)
        {
            float swing=.012f*Mathf.Sin(clock*1.3f+g.beat*4),lack=g.lack;
            var a=g.b.arms;var hold=g.f.root.InverseTransformPoint(a[0,0].position);
            float arm=(Vector3.Distance(a[0,0].position,a[0,1].position)+Vector3.Distance(a[0,1].position,a[0,2].position))*.975f,wide=.36f+hold.x;
            float drop=Mathf.Sqrt(Mathf.Max(.09f,arm*arm-wide*wide))+.075f;
            var at=Fist(g,0,new Vector3(-.375f,hold.y-drop,Mathf.Max(.045f,hold.z+.02f)+swing),new Vector3(-.10f,-.98f,.08f),new Vector3(1,0,.05f),Vector3.forward,.0125f);
            Set(g,g.left,at,new Vector3(0,-swing*2,1),Vector3.up);g.lack=lack;
        }
        // The side of the head where the right ear is, in the head's own axes.
        static Vector3 HeadSide(Guest g)
        {
            if(g.ear==default)g.ear=Quaternion.Inverse(g.b.head.rotation)*g.f.root.right;
            return g.ear;
        }
    }
}
