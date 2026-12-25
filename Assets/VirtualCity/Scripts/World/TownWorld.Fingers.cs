using System;
using UnityEngine;

namespace VirtualCity
{
    // The last centimetres of a grip. Fingers are not posed by eye: each joint closes until
    // the finger meets the thing it holds, and a pencil lies where thumb, index and middle
    // finger really meet. Measured on the characters: wrist to knuckles 0.112 m, a finger is
    // 0.0072 m thick to its middle line, the skin of the palm lies 0.0146 m under the bones.
    public sealed partial class TownWorld
    {
        const float Finger=.0072f,Thumb=.0086f,Skin=.0146f,Reached=.1122f;
        static readonly float[] LastPhalanx={1.02f,1f,.93f,.92f,.60f};
        // A round bar, a ball or a flat side, in world space.
        readonly struct Shape
        {
            readonly int kind;readonly Vector3 at,axis,face;readonly float size,wide;
            Shape(int kind,Vector3 at,Vector3 axis,float size,Vector3 face=default,float wide=0){this.kind=kind;this.at=at;this.axis=axis;this.size=size;this.face=face;this.wide=wide;}
            internal static Shape Bar(Vector3 at,Vector3 axis,float radius)=>new(0,at,axis.normalized,radius);
            internal static Shape Ball(Vector3 at,float radius)=>new(1,at,default,radius);
            // The normal looks to the hand.
            internal static Shape Flat(Vector3 at,Vector3 normal)=>new(2,at,normal.normalized,0);
            // A long flat thing: which way it runs, where it looks, half its thickness and half its width.
            internal static Shape Slab(Vector3 at,Vector3 axis,Vector3 face,float thick,float wide)=>new(3,at,axis.normalized,thick,Vector3.ProjectOnPlane(face,axis).normalized,wide);
            // A round tube bent into a ring.
            internal static Shape Ring(Vector3 at,Vector3 axis,float radius,float tube)=>new(4,at,axis.normalized,tube,default,radius);
            internal bool Level=>kind==2;
            internal bool Rim=>kind==4;
            // Fingers and thumb meet on a thin bar; on a thick one the thumb goes straight round.
            internal float Thin=>kind>1?1:Mathf.Clamp01((.030f-size)/.012f);
            // How far the piece from a to b stays clear of the surface.
            internal float Gap(Vector3 a,Vector3 b)
            {
                a-=at;b-=at;
                if(kind==2)return Vector3.Dot(b,axis);
                if(kind==3){
                    var side=Vector3.Cross(axis,face);float least=9;
                    for(int i=0;i<=6;i++){
                        var q=Vector3.Lerp(a,b,i/6f);float x=Mathf.Abs(Vector3.Dot(q,side))-wide,y=Mathf.Abs(Vector3.Dot(q,face))-size;
                        least=Mathf.Min(least,x<0&&y<0?Mathf.Max(x,y):new Vector2(Mathf.Max(x,0),Mathf.Max(y,0)).magnitude);
                    }
                    return least;
                }
                if(kind==4){
                    float least=9;
                    for(int i=0;i<=6;i++){
                        var q=Vector3.Lerp(a,b,i/6f);float y=Vector3.Dot(q,axis);
                        least=Mathf.Min(least,new Vector2((q-axis*y).magnitude-wide,y).magnitude);
                    }
                    return least-size;
                }
                if(kind==0){a-=axis*Vector3.Dot(a,axis);b-=axis*Vector3.Dot(b,axis);}
                var v=b-a;float t=v.sqrMagnitude>1e-10f?Mathf.Clamp01(-Vector3.Dot(a,v)/v.sqrMagnitude):0;
                return (a+v*t).magnitude-size;
            }
        }
        // The hand as it stands now: lengthwise, towards the thumb side, out of the palm.
        static void Hand(Limbs b,int h,out Vector3 along,out Vector3 index,out Vector3 palm,out float scale)
        {
            var d=b.digits;var wrist=b.arms[h,2].position;var v=(d[h,0,0].position+d[h,3,0].position)*.5f-wrist;
            scale=v.magnitude/Reached;along=v.normalized;
            index=Vector3.ProjectOnPlane(d[h,0,0].position-d[h,3,0].position,along).normalized;
            palm=h==1?Vector3.Cross(along,index):Vector3.Cross(index,along);
        }
        static Vector3 Point(Transform joint)=>joint.TransformDirection(joint.localPosition).normalized;
        static void Lay(Limbs b,int h,int f,Vector3 near,Vector3 middle,Vector3 tip)
        {
            var d=b.digits;
            AimJoint(d[h,f,0],d[h,f,1].position-d[h,f,0].position,near);
            AimJoint(d[h,f,1],d[h,f,2].position-d[h,f,1].position,middle);
            AimJoint(d[h,f,2],Point(d[h,f,2]),tip);
        }
        // One finger: starts straight along u and bends towards v, joint after joint, until it touches.
        static void Wrap(Limbs b,int h,int f,in Shape s,Vector3 u,Vector3 v,float thick,Vector3 bend,Vector3 most)
        {
            var d=b.digits;Vector3 p=d[h,f,0].position;
            if(!d[h,f,1]||!d[h,f,2])return;
            float l0=Vector3.Distance(p,d[h,f,1].position),l1=Vector3.Distance(d[h,f,1].position,d[h,f,2].position),l2=l1*LastPhalanx[f];
            Vector3 Way(float degrees)=>u*Mathf.Cos(degrees*Mathf.Deg2Rad)+v*Mathf.Sin(degrees*Mathf.Deg2Rad);
            int free=0;
            for(int guard=0;guard<4&&free<3;guard++){
                var goal=most;for(int j=0;j<free;j++)goal[j]=bend[j];
                float low=0,high=-1;int hit=-1;
                for(int k=0;k<=24;k++){
                    int at=Touch(Vector3.Lerp(bend,goal,k/24f),s,free);
                    if(at>=0){high=k/24f;hit=at;break;}
                    low=k/24f;
                }
                if(high<0){bend=goal;break;}
                for(int k=0;k<5&&high>0;k++){float m=(low+high)*.5f;if(Touch(Vector3.Lerp(bend,goal,m),s,free)>=0)high=m;else low=m;}
                bend=Vector3.Lerp(bend,goal,low);free=hit+1;
            }
            Lay(b,h,f,Way(bend.x),Way(bend.x+bend.y),Way(bend.x+bend.y+bend.z));
            // The furthest piece that touches; pieces before `from` have found their place already.
            int Touch(Vector3 q,in Shape shape,int from)
            {
                Vector3 a=p+Way(q.x)*l0,c=a+Way(q.x+q.y)*l1,e=c+Way(q.x+q.y+q.z)*l2;
                if(shape.Gap(c,e)<thick)return 2;
                if(from<2&&shape.Gap(a,c)<thick)return 1;
                return from<1&&shape.Gap(p,a)<thick?0:-1;
            }
        }
        // All five on one thing. aside: the thumb lies beside it instead of going round.
        static readonly Quaternion[] open=new Quaternion[15];
        static void Close(Guest g,int h,in Shape s,bool aside=false,float amount=1)=>Close(g.b,h,s,aside,amount);
        static void Close(Limbs b,int h,in Shape s,bool aside=false,float amount=1)
        {
            if(amount<=0||!b.digits[h,0,0]||!b.digits[h,3,0])return;
            for(int i=0;i<15&&amount<1;i++)open[i]=b.digits[h,i/3,i%3].localRotation;
            Hand(b,h,out var along,out var index,out var palm,out float k);
            for(int f=0;f<4;f++){
                // Fingers of an open hand spread a little, in a fist they lie side by side.
                float fan=s.Level?(1.4f-f)*.075f:(1.4f-f)*.012f;
                var u=(along+index*fan).normalized;
                Wrap(b,h,f,s,u,palm,Finger*k,s.Level?new Vector3(1,2,1):new Vector3(6,8,5),s.Level?new Vector3(28,26,16):new Vector3(88,104,66));
            }
            if(!b.digits[h,4,0])return;
            if(s.Level||aside)Wrap(b,h,4,s,(along*.80f+index*.60f).normalized,palm,Thumb*k,new Vector3(4,-4,0),new Vector3(34,18,20));
            else{
                Vector3 off=(palm*.86f+index*Mathf.Lerp(.10f,.50f,s.Thin)).normalized,over=(along*.92f-index*.38f).normalized;
                // Exact on a steering wheel. The grips in the rooms were set by eye without this line.
                if(s.Rim)over=Vector3.ProjectOnPlane(over,off).normalized;
                Wrap(b,h,4,s,off,over,Thumb*k,new Vector3(6,-6,4),new Vector3(26,64,62));
            }
            for(int i=0;i<15&&amount<1;i++){var d=b.digits[h,i/3,i%3];d.localRotation=Quaternion.Slerp(open[i],d.localRotation,amount);}
        }
        // Paper or a board: the fingers lie flat under it, the thumb presses from above.
        // edge: from the middle of the palm to where the paper begins.
        static void Sheet(Guest g,int h,Vector3 at,Vector3 above,float thick,float edge)
        {
            var b=g.b;if(!b.digits[h,0,0]||!b.digits[h,3,0]||!b.digits[h,4,0])return;
            Hand(b,h,out var along,out var index,out var palm,out float k);
            var under=Shape.Flat(at-above*thick,-above);
            for(int f=0;f<4;f++)Wrap(b,h,f,under,(along+index*(1.4f-f)*.075f).normalized,palm,Finger*k,new Vector3(-16,1,1),new Vector3(28,26,16));
            Reach(b,h,4,at+((along*(edge+.022f)+index*.032f)+above*(Thumb-.0008f))*k,above);
        }
        // Brings the pad of a finger to a place, both outer joints bent alike, the knuckles towards bulge.
        static void Reach(Limbs b,int h,int f,Vector3 pad,Vector3 bulge)
        {
            var d=b.digits;Vector3 p=d[h,f,0].position,v=pad-p;const float outer=.65f;
            float l0=Vector3.Distance(p,d[h,f,1].position),l1=Vector3.Distance(d[h,f,1].position,d[h,f,2].position),l2=l1*LastPhalanx[f]*.8f;
            float low=0,high=1.92f,x=0,y=0;
            for(int i=0;i<18;i++){
                float m=(low+high)*.5f;
                x=l0+l1*Mathf.Cos(m)+l2*Mathf.Cos(m*(1+outer));y=l1*Mathf.Sin(m)+l2*Mathf.Sin(m*(1+outer));
                if(x*x+y*y>v.sqrMagnitude)low=m;else high=m;
            }
            float chord=Mathf.Atan2(y,x);var ahead=v.normalized;var side=-Vector3.ProjectOnPlane(bulge,ahead).normalized;
            Vector3 Way(float a)=>ahead*Mathf.Cos(a-chord)+side*Mathf.Sin(a-chord);
            Lay(b,h,f,Way(0),Way(low),Way(low*(1+outer)));
        }
        // The pencil in the axes of the right hand (lengthwise, thumb side, out of the palm):
        // where the three fingers meet, and where it rests on the root of the index finger.
        static readonly Vector3 PenHeld=new(.153f,.027f,.045f),PenRest=new(.098f,.060f,.003f);
        const float PenAhead=.036f,PenRadius=.0041f;
        // A pencil in the right hand with its point at a place. lead: from the hand to the point.
        void Pencil(Guest g,Vector3 point,Vector3 lead,Vector3 thumbSide)
        {
            var b=g.b;var r=g.f.root;
            Vector3 own=(PenHeld-PenRest).normalized,toward=r.TransformDirection(lead).normalized,side=Vector3.ProjectOnPlane(r.TransformDirection(thumbSide),toward).normalized;
            // The turn that takes the pencil of the grip to the pencil on the paper, applied to the hand.
            Vector3 s=Vector3.ProjectOnPlane(Vector3.up,own).normalized,third=Vector3.Cross(own,s),third2=Vector3.Cross(toward,side);
            Vector3 Laid(Vector3 q)=>toward*Vector3.Dot(q,own)+side*Vector3.Dot(q,s)+third2*Vector3.Dot(q,third);
            Vector3 along=Laid(Vector3.right),index=Laid(Vector3.up),palm=Laid(Vector3.forward);
            float k=Vector3.Distance((b.digits[1,0,0].position+b.digits[1,3,0].position)*.5f,b.arms[1,2].position)/Reached;
            var tip=PenHeld+own*PenAhead;
            Take(b,1,new Hold{wrist=r.TransformPoint(point)-Laid(tip)*k,along=along,index=index,pole=r.TransformDirection(new Vector3(.70f,-.62f,-.35f)),
                near=along,middle=along,tip=along,thumbNear=along,thumbMiddle=along,thumbTip=along},1,1);
            var wrist=b.arms[1,2].position;
            Vector3 In(Vector3 q)=>wrist+Laid(q)*k;
            Vector3 Beside(float a,float i,float p)=>Vector3.ProjectOnPlane(new Vector3(a,i,p),own).normalized;
            Reach(b,1,0,In(PenHeld+own*.002f+Beside(.45f,-.35f,-.75f)*(PenRadius+.0062f)),Laid(new Vector3(.2f,0,-1)));
            Reach(b,1,4,In(PenHeld-own*.004f+Beside(-.35f,.75f,.35f)*(PenRadius+.0072f)),Laid(new Vector3(-.2f,.8f,-.5f)));
            var under=PenHeld+own*.010f+Beside(.25f,-.75f,.55f)*(PenRadius+.0066f);
            Reach(b,1,1,In(under),Laid(new Vector3(.6f,0,-1)));
            Reach(b,1,2,In(under+new Vector3(-.010f,-.017f,.004f)),Laid(new Vector3(.6f,0,-1)));
            Reach(b,1,3,In(under+new Vector3(-.026f,-.033f,.001f)),Laid(new Vector3(.6f,0,-1)));
            if(g.right)g.right.SetPositionAndRotation(In(tip)-toward*.045f,Quaternion.LookRotation(toward,side));
        }
        // A small thing between thumb and index finger of the right hand. Returns its middle.
        static readonly Vector3 Pinched=new(.160f,.024f,.050f);
        Vector3 Pinch(Guest g,float half)
        {
            var b=g.b;Hand(b,1,out var along,out var index,out var palm,out float k);var wrist=b.arms[1,2].position;
            Vector3 On(Vector3 q)=>along*q.x+index*q.y+palm*q.z;
            var across=new Vector3(.62f,-.42f,-.66f).normalized;
            Reach(b,1,0,wrist+On(Pinched+across*(half+.0062f))*k,On(new Vector3(.3f,0,-1)));
            Reach(b,1,4,wrist+On(Pinched-across*(half+.0072f))*k,On(new Vector3(-.2f,.8f,-.5f)));
            Reach(b,1,1,wrist+On(Pinched+across*(half+.0062f)+new Vector3(-.002f,-.017f,.002f))*k,On(new Vector3(.4f,0,-1)));
            Reach(b,1,2,wrist+On(new Vector3(.142f,-.010f,.052f))*k,On(new Vector3(.6f,0,-1)));
            Reach(b,1,3,wrist+On(new Vector3(.128f,-.028f,.048f))*k,On(new Vector3(.6f,0,-1)));
            return wrist+On(Pinched)*k;
        }
    }
}
