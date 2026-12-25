using System.Collections.Generic;
using UnityEngine;

namespace VirtualCity
{
    public sealed partial class TownWorld
    {
        // Lane circuits round the street grid, driving on the right. Clockwise ones keep to
        // the inside of their streets, the others to the outside. Straight and quarter-circle
        // pieces are parameterised by distance, so wheel speed is continuous at turns.
        const float Side=2.55f;
        sealed class Lane
        {
            readonly float x,z,xSpan,zSpan,R,Arc;
            readonly bool back;
            public float Length=>2*(xSpan+zSpan)+4*Arc;
            public Lane(float left,float top,float right,float bottom,bool anticlockwise=false){
                back=anticlockwise;float k=back?Side:-Side;R=back?9.4f:5.2f;Arc=R*Mathf.PI*.5f;
                left-=k;right+=k;top+=k;bottom-=k;
                x=left+R;z=top-R;xSpan=right-left-2*R;zSpan=top-bottom-2*R;
            }
            public Vector3 At(float metres)=>back?Round(Length-Mathf.Repeat(metres,Length)):Round(metres);
            // Nearest point of the circuit, to a metre.
            public float Near(Vector3 p,out float gap)
            {
                float best=0;gap=float.MaxValue;
                for(float s=0;s<Length;s+=1){float d=(At(s)-p).sqrMagnitude;if(d<gap){gap=d;best=s;}}
                gap=Mathf.Sqrt(gap);return best;
            }
            Vector3 Round(float metres)
            {
                float s=Mathf.Repeat(metres,Length);
                if(s<xSpan)return new Vector3(x+s,.35f,z+R);
                s-=xSpan;
                if(s<Arc)return Bend(x+xSpan,z,s);
                s-=Arc;
                if(s<zSpan)return new Vector3(x+xSpan+R,.35f,z-s);
                s-=zSpan;
                if(s<Arc)return Bend(x+xSpan,z-zSpan,s+Arc);
                s-=Arc;
                if(s<xSpan)return new Vector3(x+xSpan-s,.35f,z-zSpan-R);
                s-=xSpan;
                if(s<Arc)return Bend(x,z-zSpan,s+2*Arc);
                s-=Arc;
                if(s<zSpan)return new Vector3(x-R,.35f,z-zSpan+s);
                return Bend(x,z,s-zSpan+3*Arc);
            }
            Vector3 Bend(float x,float z,float d)=>new(x+R*Mathf.Sin(d/R),.35f,z+R*Mathf.Cos(d/R));
        }
        sealed class Driver
        {
            public Lane route;
            public float distance,cruise,speed,roll,stuck;
            public Coupe car;
            public Rider rider;
            public bool held;
            // Two noses in one junction: one of the two reverses a little and lets the rest go.
            public Driver before;
            public float back,rest;
            public bool asked,gave;
        }
        sealed class Walker
        {
            public Figure f;
            public Vector3 start,end;
            public float s,pace,delay,stood;
            public AnimationClip idle,walk;
            public CapsuleCollider shape;
            public bool hidden;
        }
        readonly List<Driver> drivers=new();
        readonly List<Walker> locals=new();
        const int MovingCar=26;
        const int Vehicles=(1<<Layer)|(1<<MovingCar);
        readonly RaycastHit[] roadHits=new RaycastHit[12];

        void Populate()
        {
            circuits=new Lane[]{
                new(-42,-14,42,-42),new(-14,70,14,-70),new(-42,42,42,-14),new(-70,70,70,-70),
                new(-42,14,70,-70,true),new(-70,42,14,-42,true)
            };
            int[] counts={3,3,4,4,4,3};
            // A Mercer GT is always out there somewhere, and so are two vans and two taxis.
            int[] order={0,2,MercerCar,1,4,6,3,7,5,0,2,1,4,3,6,VanCar,5,2,0,3,4};
            for(int l=0;l<circuits.Length;l++)for(int j=0;j<counts[l];j++)
                Join(order[drivers.Count%order.Length],circuits[l],(j+.23f+.11f*l)*circuits[l].Length/counts[l]);
            // At each crossing the kerb ramps are entirely clear of lamps and planters.
            int[] cast={11,17,28,20,31,22,13,27,24,32,10,23};
            void Route(float x,float z,float endX,float endZ,float phase){
                int i=locals.Count;
                int id=TownLedger.Extra(cast[i%cast.Length]);
                var role=Resources.Load<TownActor>(TownActor.Key(id));
                var f=Person(id,1,i+4,true);
                f.root.gameObject.layer=Pedestrian;
                var cap=f.root.gameObject.AddComponent<CapsuleCollider>();
                cap.radius=.31f;cap.height=1.8f;cap.center=Vector3.up*.9f;
                var w=new Walker{f=f,start=new Vector3(x,0,z),end=new Vector3(endX,0,endZ),
                    pace=1.13f+.096f*(i%4),idle=role.idle,walk=role.walk,shape=cap};
                w.s=phase*Vector3.Distance(w.start,w.end);
                f.root.localPosition=Vector3.Lerp(w.start,w.end,phase);
                f.root.forward=w.end-w.start;
                locals.Add(w);
            }
            Route(8.42f,-8.57f,8.42f,-19.56f,.7f);
            Route(-19.58f,-8.39f,-8.44f,-8.39f,.28f);
            Route(19.62f,-8.38f,35.31f,-8.38f,.56f);
            Route(-35.55f,-8.33f,-20.5f,-8.33f,.86f);
            Route(36.42f,-8.47f,36.42f,-19.51f,.07f);
            Route(-7.55f,8.41f,7.06f,8.41f,.12f);
            Route(8.42f,19.54f,8.42f,8.44f,.31f);
            Route(-19.59f,19.62f,-8.42f,19.62f,.72f);
            Route(20.62f,19.63f,34.32f,19.63f,.34f);
            Route(-19.58f,-19.54f,-19.58f,-8.56f,.68f);
            Route(-7.62f,-19.65f,6.95f,-19.65f,.91f);
            Route(19.64f,-19.61f,34.85f,-19.61f,.61f);
        }
        Lane[] circuits;
        Driver Join(int kind,Lane lane,float at)
        {
            int id=joined++;
            ColorUtility.TryParseHtmlString("#"+Lacquer[(id*3+id/10)%Lacquer.Length],out var tint);
            var here=lane.At(at);
            var car=NewCar(Fleetlist[kind],here,Quaternion.LookRotation(lane.At(at+.1f)-here),tint);
            car.body.isKinematic=true;car.body.gameObject.layer=MovingCar;
            var d=new Driver{route=lane,distance=at,cruise=5.6f+id%4*.52f,car=car};
            drivers.Add(d);return d;
        }
        int joined;
        // True when somebody stands between the camera and Jack, or right in front of the lens.
        bool Covers(Vector3 p,bool already)
        {
            var eye=view.transform.position;
            if(Driving&&!InTransit)return false;
            if((p-eye).sqrMagnitude<2.6f)return true;
            if(InTransit)return false;
            Vector2 a=new(eye.x,eye.z),b=new(walker.transform.position.x-eye.x,walker.transform.position.z-eye.z),q=new Vector2(p.x,p.z)-a;
            float long2=b.sqrMagnitude,along=Vector2.Dot(q,b);
            if(long2<.01f||along<0||along>long2*.82f)return false;
            float side=(q-b*(along/long2)).magnitude;
            return side<(already?.62f:.48f);
        }
        static void TurnBack(Walker w)
        {
            w.s=Vector3.Distance(w.start,w.end)-w.s;(w.start,w.end)=(w.end,w.start);w.delay=.35f;w.stood=0;
        }
        static bool AtDoor(Transform car,Vector3 point)
        {
            var p=car.InverseTransformPoint(point);
            return p.x>-3.2f && p.x<-.7f && Mathf.Abs(p.z)<1.55f;
        }
        Walker Passer(Collider c){foreach(var w in locals)if(w.shape==c)return w;return null;}
        void Pedestrians(float dt)
        {
            foreach(var w in locals){
                var t=w.f.root;
                var dir=(w.end-w.start).normalized;
                var p=w.start+dir*w.s;
                var point=origin+p+Vector3.up*.92f;
                bool wait=w.delay>0;
                // Nobody walks through the camera while Jack gets in or out.
                bool near=Covers(point,w.hidden);
                if(near!=w.hidden){w.hidden=near;foreach(var r in t.GetComponentsInChildren<Renderer>(true))r.enabled=!near;}
                if(InTransit){
                    var car=boarding.body.transform;var spot=car.InverseTransformPoint(point+dir*.58f);
                    bool coming=Vector3.Dot(car.TransformPoint(-1.5f,0,-.1f)-point,dir)>0;
                    // Those on their way to the door wait, the one who stands at it turns back, those past it walk on.
                    if(coming && AtDoor(car,point)){TurnBack(w);dir=-dir;wait=true;}
                    else if(coming && spot.x> -3.85f && spot.x<-.88f && Mathf.Abs(spot.z)<2.3f)wait=true;
                }
                w.delay-=dt;
                // A short look-ahead prevents walking into a parked car or another person.
                int count=physics.SphereCast(point,.32f,dir,roadHits,.64f,Vehicles|(1<<Pedestrian),QueryTriggerInteraction.Ignore);
                bool shut=false;for(int i=0;i<count;i++)if(roadHits[i].collider!=w.shape)shut=true;
                // A car left across the pavement: he does not stand before it for good, he goes back.
                w.stood=shut&&w.delay<=0?w.stood+dt:0;
                if(shut)wait=true;
                if(w.stood>2.2f){TurnBack(w);dir=-dir;}
                float kerb=Mathf.Max(Mathf.Abs(Mathf.Repeat(p.x+14,28)-14),Mathf.Abs(Mathf.Repeat(p.z+14,28)-14));
                if(!wait && kerb<9 && kerb>8.35f){
                    foreach(var car in drivers){
                        var ahead=car.route.At(car.distance+car.speed*1.1f);
                        if((ahead-p-dir*1.4f).sqrMagnitude<8){wait=true;break;}
                    }
                }
                if(!wait){
                    w.s=Mathf.Min(w.s+dt*w.pace,Vector3.Distance(w.start,w.end));
                    p=w.start+dir*w.s;
                    if((p-w.end).sqrMagnitude<.001f){
                        (w.start,w.end)=(w.end,w.start);w.s=0;w.delay=.75f;
                    }
                }
                if(physics.Raycast(origin+p+Vector3.up,Vector3.down,out var ground,1.5f,1<<Ground))
                    p.y=Mathf.MoveTowards(t.localPosition.y,ground.point.y+.009f,dt*1.28f);
                t.localPosition=p;
                t.rotation=Quaternion.RotateTowards(t.rotation,Quaternion.LookRotation(dir),dt*295);
                w.f.clip=wait?w.idle:w.walk;
                w.f.stepRate=wait?1:w.pace/1.36f;Sample(w.f);
            }
        }
        // True while the car reverses out of a knot.
        bool GiveWay(Driver d,Vector3 here,Vector3 forward,Rigidbody first,bool walker,float dt)
        {
            d.before=null;d.rest-=dt;
            if(first!=null)foreach(var o in drivers)if(o.car.body==first){d.before=o;break;}
            if(d.speed>2)d.gave=false;
            if(d.held){d.back=0;d.asked=false;return false;}
            if(d.back<=0){
                // Jack across the road counts as well, once, and so do his empty car and somebody on foot who waits for the car.
                bool jack=!d.gave && d.stuck>3 && (walker || Vacant(first) || Driving && first==driven.body && Mathf.Abs(Vector3.Dot(forward,first.transform.forward))<.8f);
                if(!d.asked && !jack && !(d.stuck>2.5f && Knotted(d)))return false;
                d.asked=false;
                if(Behind(d,here,forward,1.2f,out var close)){d.back=5.5f;d.gave=true;}
                else{if(close!=null&&!close.held&&close.back<=0)close.asked=true;return false;}
            }
            float move=1.9f*dt;
            if(!Behind(d,here,forward,.35f,out _))d.back=0;
            else{d.back-=move;d.distance=Mathf.Repeat(d.distance-move,d.route.Length);}
            if(d.back<=0){d.back=0;d.rest=2.8f;d.stuck=0;}
            d.speed=0;d.before=null;if(d.car.brake)d.car.brake.gameObject.SetActive(false);
            var next=d.route.At(d.distance);
            d.car.body.MovePosition(origin+next);d.car.body.MoveRotation(Quaternion.LookRotation(d.route.At(d.distance+.1f)-next));
            d.roll=Mathf.Repeat(d.roll-move*Mathf.Rad2Deg/.351f,360);
            for(int i=0;i<4;i++)d.car.wheels[i].localRotation=Quaternion.Euler(0,i<2?d.car.steer:0,0)*Quaternion.Euler(d.roll,0,0);
            return true;
        }
        bool Vacant(Rigidbody body)
        {
            if(body==null || Driving && body==driven.body)return false;
            foreach(var c in cars)if(c.body==body)return true;
            return false;
        }
        // Everybody in the ring stands and waits for the next one, and nobody has given way yet.
        static bool Knotted(Driver d)
        {
            var o=d.before;
            for(int i=0;i<8&&o!=null;i++,o=o.before){
                if(o==d)return true;
                if(o.stuck<1||o.back>0||o.rest>0||o.held)return false;
            }
            return false;
        }
        bool Behind(Driver d,Vector3 here,Vector3 forward,float room,out Driver close)
        {
            close=null;
            int n=physics.BoxCast(here+origin+Vector3.up*.43f+forward*(d.car.tail+.48f),new Vector3(.98f,.5f,.25f),-forward,roadHits,Quaternion.LookRotation(forward),room+.3f,
                Vehicles|(1<<Pedestrian)|(1<<Solid),QueryTriggerInteraction.Ignore);
            bool free=true;
            for(int i=0;i<n;i++){
                if(roadHits[i].rigidbody==d.car.body)continue;
                free=false;
                foreach(var o in drivers)if(o.car.body==roadHits[i].rigidbody)close=o;
            }
            return free;
        }
        void TrafficStep(float dt)
        {
            for(int k=0;k<drivers.Count;k++){
                var d=drivers[k];var body=d.car.body;
                Vector3 here=d.route.At(d.distance);
                var forward=(d.route.At(d.distance+.15f)-here).normalized;
                var turn=(d.route.At(d.distance+5)-here).normalized;
                float goal=Vector3.Dot(turn,forward)<.978f?3.8f:d.cruise;
                float range=1.55f+d.speed*d.speed/10f;
                var start=here+origin+Vector3.up*.43f+forward*(d.car.front-.48f);
                int n=physics.BoxCast(start,new Vector3(1.045f,.56f,.25f),turn,roadHits,Quaternion.LookRotation(forward),range+1,
                    Vehicles|(1<<Pedestrian)|(1<<Solid),QueryTriggerInteraction.Ignore);
                float room=100;Rigidbody first=null;bool walker=false;
                for(int i=0;i<n;i++){
                    if(roadHits[i].rigidbody==body||roadHits[i].distance-.49f>=room)continue;
                    room=roadHits[i].distance-.49f;first=roadHits[i].rigidbody;
                    walker=roadHits[i].collider.gameObject.layer==Pedestrian;
                }
                if(GiveWay(d,here,forward,room<1.6f?first:null,walker,dt))continue;
                // The door of a car that Jack has left stays free, and so does the camera behind the one he drives.
                if(Vacant(first) || first!=null && first==(InTransit?boarding:driven)?.body)room-=2.3f;
                // Nobody drives through the camera while Jack gets in or out.
                if(InTransit){
                    var lens=view.transform.position-origin-here;var side=Vector3.Cross(Vector3.up,forward);
                    float ahead=Vector3.Dot(lens,forward)-d.car.front,across=Vector3.Dot(lens,side);
                    if(ahead>0 && (Mathf.Abs(across)<1.25f || across*Vector3.Dot(boarding.body.position-origin-here,side)<0))room=Mathf.Min(room,ahead-1.8f);
                }
                // Watch the player's approach before entering the junction, even when
                // their car is outside our own lane. Include time spent clearing the lane.
                foreach(var c in cars){
                    var relative=c.body.position-origin-here;
                    var velocity=c.body.linearVelocity;
                    if(relative.sqrMagnitude>1050 || velocity.sqrMagnitude<.36f)continue;
                    var path=velocity.normalized;
                    var normal=Vector3.Cross(Vector3.up,path);
                    float cosine=Vector3.Dot(normal,forward);
                    if(Mathf.Abs(cosine)<.53f)continue;
                    float ahead=Vector3.Dot(normal,relative)/cosine;
                    float playerDistance=Vector3.Dot(forward*ahead-relative,path);
                    if(ahead>2.1f && ahead<15 && playerDistance>-2.9f && playerDistance<velocity.magnitude*2.35f+4)
                        room=Mathf.Min(room,ahead-4.6f);
                }
                // Reserve crossing space by estimated arrival. Stable priority breaks ties, and
                // whoever has waited too long simply goes.
                foreach(var other in drivers){
                    if(d.stuck>5+k*.35f)break;
                    if(other==d || other.route==d.route)continue;
                    Vector3 off=other.route.At(other.distance)-here;
                    if(off.sqrMagnitude>420)continue;
                    var facing=other.car.body.transform.forward;
                    if(Mathf.Abs(Vector3.Dot(forward,facing))>.6f)continue;
                    float ours=Vector3.Dot(off,forward),theirs=-Vector3.Dot(off,facing);
                    if(ours<2 || theirs< -3 || theirs>12)continue;
                    // East/west traffic goes first unless the other car already entered.
                    if(theirs<3.25f || (Mathf.Abs(forward.z)>.75f && ours>3.25f && other.speed>.1f))
                        room=Mathf.Min(room,ours-4.25f);
                }
                goal=d.held||d.rest>0?0:Mathf.Min(Pace(d,goal),Mathf.Sqrt(10*Mathf.Max(0,room-.68f)));
                d.stuck=d.speed<.15f && !d.held && d.rest<=0?d.stuck+dt:Mathf.Max(0,d.stuck-dt*2);
                if(d.car.brake)d.car.brake.gameObject.SetActive(goal<d.speed-.1f||goal<.2f);
                d.speed=Mathf.MoveTowards(d.speed,goal,(goal<d.speed?d.held?9:6:2.1f)*dt);
                float advance=Mathf.Clamp(d.speed*dt,0,Mathf.Max(0,room));
                d.distance=Mathf.Repeat(d.distance+advance,d.route.Length);
                var next=d.route.At(d.distance);
                var orientation=Quaternion.LookRotation(d.route.At(d.distance+.1f)-next);
                body.MovePosition(origin+next);body.MoveRotation(orientation);
                d.roll=Mathf.Repeat(d.roll+advance*Mathf.Rad2Deg/.351f,360);
                float steer=Vector3.SignedAngle(forward,turn,Vector3.up);
                d.car.steer=steer;Twist(d.car,steer*HelmRatio);
                for(int i=0;i<4;i++)d.car.wheels[i].localRotation=Quaternion.Euler(0,i<2?steer:0,0)*Quaternion.Euler(d.roll,0,0);
            }
        }
    }
}
