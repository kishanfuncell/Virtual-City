using System.Collections.Generic;
using UnityEngine;

namespace VirtualCity
{
    // Taxi customers. One stands at the kerb and waves, walks round to the passenger's door,
    // gets in with the same motion as Jack (mirrored, see Boarder), rides along and gets out.
    public sealed partial class TownWorld
    {
        enum Trip {Waits,Comes,Rides,Goes,Leaves}
        sealed class Passenger
        {
            public int id;
            public Boarder who;
            public Trip at;
            public Coupe car;
            public CapsuleCollider shape;
            public Vector3 stand,eye;           // by the kerb; camera, in the car's space
            public float since,wave,walked,glance;
            public Quaternion neck,head;
            public Quaternion[] before;
        }
        Passenger fare,former;                  // former: paid, and walking away
        const float Hurry=1.9f,Amble=1.55f;     // to the car, and home
        // Somebody is getting in or out: the car stands and the camera watches.
        internal bool Serving=>fare!=null&&(fare.at==Trip.Comes||fare.at==Trip.Goes);
        internal bool Aboard=>fare!=null&&fare.at==Trip.Rides;
        Coupe FareCar=>fare!=null&&fare.at!=Trip.Waits&&fare.at!=Trip.Leaves?fare.car:null;
        internal bool Astray=>Aboard&&driven!=fare.car;
        internal Vector3? FareSpot=>Aboard?fare.car.body.position-origin:null;

        // Where people stand for a stop in the road: on the pavement beside it.
        internal static Vector2 Kerbside(Vector2 stop)
        {
            float sx=Mathf.Round((stop.x+14)/28)*28-14,sz=Mathf.Round((stop.y+14)/28)*28-14;
            float dx=stop.x-sx,dz=stop.y-sz;
            return Mathf.Abs(dx)<Mathf.Abs(dz)?new Vector2(sx+Mathf.Sign(dx)*5.85f,stop.y):new Vector2(stop.x,sz+Mathf.Sign(dz)*5.85f);
        }
        Vector3 Pavement(Vector2 stop)
        {
            var p=Kerbside(stop);var at=origin+new Vector3(p.x,.15f,p.y);
            if(physics.Raycast(at+Vector3.up*2,Vector3.down,out var ground,4,1<<Ground))at.y=ground.point.y+.012f;
            return at;
        }
        internal void Expect(int id,Vector2 stop)
        {
            if(fare!=null&&fare.at==Trip.Leaves){Remove(former);former=fare;fare=null;}
            Remove(fare);
            var role=Resources.Load<TownActor>(TownActor.Key(id));
            var p=fare=new Passenger{id=id,stand=Pavement(stop)};
            var place=Node("Passenger",transform,p.stand-origin);
            place.gameObject.layer=Pedestrian;
            place.rotation=Quaternion.LookRotation(origin+new Vector3(stop.x,p.stand.y-origin.y,stop.y)-p.stand);
            var f=Person(id,1,id);f.root.SetParent(place,false);
            p.who=Enlist(f,place,role.idle,role.walk,true);
            p.before=new Quaternion[p.who.b.joints.Length];
            p.shape=place.gameObject.AddComponent<CapsuleCollider>();
            p.shape.radius=.29f;p.shape.height=1.75f;p.shape.center=Vector3.up*.9f;
            Sample(f);
        }
        void Remove(Passenger p)
        {
            if(p==null)return;
            if(p.car!=null&&p.car.body&&p.who.boarding!=null){p.car.body.isKinematic=false;p.car.side.localRotation=Quaternion.identity;}
            mouths.Remove(p.id);
            p.who.place.gameObject.SetActive(false);Destroy(p.who.place.gameObject);
        }
        internal void NoFares(){Remove(fare);Remove(former);fare=former=null;}

        // Null when the customer is on the way to the door, or why it cannot be done here.
        internal string Fetch()
        {
            if(fare==null||!Driving||InTransit||driven.side==null)return null;
            now=fare.who;
            var trouble=MakeRoom(driven,false,fare.who.place.position);
            if(trouble==null)approach=wayLength/Hurry;
            now=me;
            if(trouble!=null)return "Pull forward a little, the door needs room";
            fare.car=driven;fare.shape.enabled=false;
            Begin(fare,Trip.Comes);
            return null;
        }
        internal string SetDown(Vector2 stop)
        {
            if(!Aboard||driven!=fare.car||InTransit)return null;
            now=fare.who;
            var trouble=MakeRoom(driven,true,Vector3.zero);
            now=me;
            if(trouble!=null)return "Pull forward a little, the door needs room";
            fare.stand=Pavement(stop);fare.who.approach=0;
            fare.who.place.SetParent(transform,true);
            Begin(fare,Trip.Goes);
            return null;
        }
        void Begin(Passenger p,Trip what)
        {
            p.at=what;p.since=0;p.eye=Vantage(p.car);shotTime=1;
        }
        // The first place with a free view of the passenger's door.
        static readonly Vector3[] Vantages={new(3.4f,1.38f,3.25f),new(3.05f,1.32f,2.75f),new(2.2f,1.45f,3.9f),new(3.3f,1.5f,-2.4f),new(.6f,1.7f,4.7f)};
        Vector3 Vantage(Coupe car)
        {
            var t=car.body.transform;var door=t.TransformPoint(1.2f,.75f,.1f);
            foreach(var v in Vantages){
                var to=t.TransformPoint(v)-door;
                if(!physics.SphereCast(door,.22f,to.normalized,out _,to.magnitude,(1<<Solid)|(1<<MovingCar),QueryTriggerInteraction.Ignore))return v;
            }
            return Vantages[^1];
        }
        // Hands on the thighs, for whoever has no wheel to hold.
        static void Rest(Limbs body,Coupe car,int h,float weight)
        {
            var t=car.body.transform;float side=h==0?-1:1;
            var foot=h==0?body.left:body.right;var knee=foot.parent.position;var hip=foot.parent.parent.position;
            var ahead=(knee-hip).normalized;var up=Vector3.ProjectOnPlane(t.up,ahead).normalized;var inner=-t.right*side;
            Take(body,h,new Hold{
                wrist=Vector3.Lerp(hip,knee,.50f)+up*.118f+inner*.012f,along=(ahead-up*.16f+inner*.16f).normalized,index=inner,
                pole=-t.up*.55f-inner*.7f-t.forward*.25f,
                near=ahead-up*.24f,middle=ahead-up*.42f,tip=ahead-up*.6f,
                thumbNear=ahead*.6f+inner*.75f-up*.2f,thumbMiddle=ahead*.85f+inner*.4f-up*.3f,thumbTip=ahead-up*.35f},weight,weight);
        }
        void FareCamera()
        {
            var t=fare.car.body.transform;
            var who=fare.who.b.f.hips.position+Vector3.up*.28f;
            var eye=view.transform;
            eye.position=t.TransformPoint(fare.eye);
            var aim=Vector3.Lerp(t.TransformPoint(.95f,.62f,.05f),who,.55f);
            // Behind the pillar of the open door there is little to see: a slow push in.
            eye.position=Vector3.Lerp(eye.position,aim,.10f*Mathf.SmoothStep(0,1,fare.since/6));
            view.fieldOfView=50;eye.LookAt(aim);sky.position=eye.position;
        }

        void Fares(float dt)
        {
            if(former!=null&&!Attend(former,dt)){Remove(former);former=null;}
            if(fare!=null&&!Attend(fare,dt)){Remove(fare);fare=null;}
        }
        // Eases from the last pose into the next clip, so that nobody snaps from idle to walk.
        void Ease(Passenger p,AnimationClip clip,float rate,float dt)
        {
            var b=p.who.b;
            for(int i=0;i<p.before.Length;i++)p.before[i]=b.joints[i].localRotation;
            b.f.clip=clip;b.f.stepRate=rate;Sample(b.f);
            float w=1-Mathf.Exp(-dt*13);
            for(int i=0;i<p.before.Length;i++)if(b.joints[i]!=b.f.hips)b.joints[i].localRotation=Quaternion.Slerp(p.before[i],b.joints[i].localRotation,w);
        }
        void Wave(Passenger p,bool on,float dt)
        {
            p.wave=Mathf.MoveTowards(p.wave,on?1:0,dt*2.4f);
            if(p.wave<=0)return;
            var b=p.who.b;var r=b.f.root;var hand=b.arms[1,2];
            var up=r.TransformPoint(.34f+.11f*Mathf.Sin(clock*7.5f),b.f.crown+.10f,.16f);
            Bend(b.arms[1,0],b.arms[1,1],hand,Vector3.Lerp(hand.position,up,Mathf.SmoothStep(0,1,p.wave)),r.right*.9f-r.up*.35f-r.forward*.1f);
        }
        void Turn(Transform t,Vector3 to,float dt)
        {
            to.y=0;
            if(to.sqrMagnitude>.01f)t.rotation=Quaternion.RotateTowards(t.rotation,Quaternion.LookRotation(to),dt*260);
        }
        bool Attend(Passenger p,float dt)
        {
            p.since+=dt;
            var place=p.who.place;var b=p.who.b;
            var jackAt=Driving?driven.body.position:walker.transform.position;
            float gap=(jackAt-place.position).magnitude;
            switch(p.at){
                case Trip.Waits:
                    if(gap<30)Turn(place,jackAt-place.position,dt);
                    Ease(p,p.who.idle,1,dt);
                    Wave(p,gap<48&&(gap>7||Kph>5),dt);
                    return true;
                case Trip.Rides:
                    // Looks out of the window, and at whoever drives when one of them speaks.
                    float to=Speaker==p.id||Speaker==JackVoice?-34:Mathf.Lerp(-16,42,Mathf.PerlinNoise(clock*.21f,p.id));
                    p.glance=Mathf.Lerp(p.glance,to,1-Mathf.Exp(-dt*3));
                    b.neck.localRotation=p.neck;b.head.localRotation=p.head;
                    var up=p.car.body.transform.up;
                    Rotate(b.neck,up,p.glance*.45f);Rotate(b.head,up,p.glance*.55f);
                    return true;
                case Trip.Leaves:
                    if(p.walked<p.who.wayLength){
                        p.walked+=dt*Amble;
                        now=p.who;place.position=Along(p.walked,out var ahead);now=me;
                        Turn(place,ahead,dt);
                        Ease(p,p.who.walk,Amble/1.36f,dt);
                    }else{
                        if(gap<30)Turn(place,jackAt-place.position,dt);
                        Ease(p,p.who.idle,1,dt);Wave(p,p.since<p.who.wayLength/Amble+3.2f,dt);
                    }
                    return !(gap>70||gap>34&&!InView(place.position+Vector3.up));
            }
            now=p.who;
            Threshold(p,dt);
            now=me;
            return true;
        }
        // In and out. `now` is the passenger.
        void Threshold(Passenger p,float dt)
        {
            var place=now.place;var t=boarding.body.transform;
            elapsed+=dt;
            float s=(elapsed-approach)*Quick;
            if(s<0){
                place.position=Along(elapsed*Hurry,out var ahead);
                if(elapsed>approach-.3f)place.rotation=Quaternion.RotateTowards(place.rotation,t.rotation*Quaternion.Euler(0,-42,0),dt*420);
                else Turn(place,ahead,dt*2);
                Ease(p,now.walk,Hurry/1.36f,dt);
                return;
            }
            if(!planned){
                if(!leaving)Cross();
                PlanSteps();planned=true;lastOuter=-dt;
            }
            Doorway(Mathf.Min(s,TransferTime),dt*Quick);Cross();
            if(s<TransferTime)return;
            var car=boarding;
            if(leaving){
                RestoreShadow();
                place.SetPositionAndRotation(Mirrored(t,waiting),Quaternion.Euler(0,t.eulerAngles.y-42,0));
                now.b.f.root.localPosition=Vector3.zero;now.b.f.root.localRotation=Quaternion.identity;
                // Back to the pavement the way he would have come, in the other direction.
                if(FindDoor(car,p.stand))way.Reverse();
                else{way.Clear();way.Add(place.position);way.Add(p.stand);wayLength=(p.stand-place.position).magnitude;}
                p.shape.enabled=true;p.walked=0;p.at=Trip.Leaves;
            }else{
                SeatedPose(car,0);Cross();
                place.SetParent(t,true);
                p.neck=now.b.neck.localRotation;p.head=now.b.head.localRotation;p.glance=0;
                p.at=Trip.Rides;
            }
            p.since=0;car.side.localRotation=Quaternion.identity;
            car.body.isKinematic=false;boarding=null;shotTime=1;
        }
    }
}
