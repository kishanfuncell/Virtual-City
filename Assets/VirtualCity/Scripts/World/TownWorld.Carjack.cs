using System.Collections.Generic;
using UnityEngine;

namespace VirtualCity
{
    // Jack owns no car. He stops one in the street, opens the door with his left hand, pulls
    // the driver out with his right and drives off. The driver runs for it.
    public sealed partial class TownWorld
    {
        // One of the few people who sit in whichever traffic cars are close enough to see into.
        sealed class Rider
        {
            public Limbs b;
            public Driver at;
            public float flee=-1,yaw,turned;
            public Quaternion[] held;
            public Vector3 step,hips;
            public CapsuleCollider shape;
            public bool Free=>at==null && flee<0;
        }
        static readonly int[] Motorists={13,16,29,22,28};
        const float Pause=1.53f,PullTime=2.15f;
        readonly List<Rider> riders=new();
        readonly List<Driver> closeby=new();
        readonly Queue<int> missing=new();
        Driver nearRide,prey;
        Rider victim;
        bool seizing;
        float hailed,rounds;
        AudioClip[] shouts;
        internal string Notice;
        internal bool CanTake=>nearRide!=null;
        internal bool Hailing=>prey!=null;
        internal string RideName=>nearRide==null?"":nearRide.car.kind.title;

        void HireRiders()
        {
            foreach(int id in Motorists){
                var f=Person(id,1,riders.Count+30);
                var r=new Rider{b=Bind(f)};
                r.held=new Quaternion[r.b.joints.Length];
                r.shape=f.root.gameObject.AddComponent<CapsuleCollider>();
                r.shape.radius=.3f;r.shape.height=1.75f;r.shape.center=Vector3.up*.9f;r.shape.enabled=false;
                f.root.gameObject.layer=Pedestrian;f.root.gameObject.SetActive(false);
                riders.Add(r);
            }
        }
        void SeatRider(Rider r,Driver d)
        {
            if(r.at!=null)r.at.rider=null;
            r.at=d;d.rider=r;r.flee=-1;r.shape.enabled=false;
            var root=r.b.f.root;
            root.gameObject.SetActive(true);root.GetChild(0).gameObject.SetActive(false);
            root.SetParent(d.car.body.transform,true);
            Drives(r);
        }
        void Drives(Rider r)
        {
            var car=r.at.car;r.turned=car.twist;
            Sit(r.b,car,0,Vector3.zero);DrivePose(r.b,car,1);
            HoldWheel(r.b,car,0,1);HoldWheel(r.b,car,1,1);
        }
        // In a bend the hands go round with the wheel. One driver a frame, and only where Jack can see it.
        void Steering()
        {
            Rider most=null;float off=1.2f;
            foreach(var r in riders){
                if(r.at==null||r==victim)continue;
                float gap=Mathf.Abs(r.at.car.twist-r.turned);var p=r.at.car.body.position;
                if(gap>off && (p-view.transform.position).sqrMagnitude<24*24 && InView(p,.1f)){off=gap;most=r;}
            }
            if(most!=null)Drives(most);
        }
        bool InView(Vector3 p,float margin=.06f)
        {
            var v=view.WorldToViewportPoint(p);
            return v.z>0 && v.x>-margin && v.x<1+margin && v.y>-margin && v.y<1+margin;
        }
        // A few times a second: seat drivers in the nearest cars, clear away what Jack has
        // abandoned and send a new car out for each one he took.
        void Rounds(float dt)
        {
            foreach(var r in riders)if(r.flee>=0)Run(r,dt);
            Steering();
            rounds-=dt;if(rounds>0)return;
            rounds=.35f;
            var me=Driving?driven.body.position:walker.transform.position;
            closeby.Clear();closeby.AddRange(drivers);
            closeby.Sort((a,b)=>(a.car.body.position-me).sqrMagnitude.CompareTo((b.car.body.position-me).sqrMagnitude));
            int n=Mathf.Min(riders.Count,closeby.Count);
            for(int i=0;i<n;i++){
                var d=closeby[i];
                if(d.rider!=null||(d.car.body.position-me).sqrMagnitude>44*44)continue;
                var spare=Spare(n);
                if(spare!=null)SeatRider(spare,d);
            }
            for(int i=cars.Count-1;i>=0;i--){
                var c=cars[i];
                if(c==driven||c==boarding||c==FareCar)continue;
                c.idle+=.35f;
                float d=(c.body.position-me).magnitude;
                if(d<48 && (c.idle<25||d<18||InView(c.body.position,.2f)))continue;
                cars.RemoveAt(i);if(closest==c)closest=null;
                Destroy(c.body.gameObject);
            }
            // A queue nobody can see dissolves: whoever has waited longest starts again further on.
            Driver late=null;
            foreach(var d in drivers)if(d.stuck>12&&!d.held&&(late==null||d.stuck>late.stuck)&&(d.car.body.position-me).sqrMagnitude>24*24&&!InView(d.car.body.position,.2f))late=d;
            if(late!=null)for(int i=0;i<6;i++){
                float to=Random.value*late.route.Length;var place=origin+late.route.At(to);
                if((place-me).sqrMagnitude<34*34||InView(place,.2f)||physics.OverlapSphere(place+Vector3.up*.4f,6,blockers,Vehicles|(1<<Pedestrian),QueryTriggerInteraction.Ignore)>0)continue;
                late.distance=to;late.stuck=late.speed=0;
                late.car.body.position=place;late.car.body.rotation=Quaternion.LookRotation(late.route.At(to+.1f)-late.route.At(to));
                break;
            }
            if(missing.Count==0)return;
            var lane=circuits[Random.Range(0,circuits.Length)];
            float at=Random.value*lane.Length;var spot=origin+lane.At(at);
            if((spot-me).sqrMagnitude<58*58||InView(spot,.15f)||physics.OverlapSphere(spot+Vector3.up*.4f,6,blockers,Vehicles,QueryTriggerInteraction.Ignore)>0)return;
            Join(missing.Dequeue(),lane,at);
        }
        Rider Spare(int near)
        {
            foreach(var r in riders)if(r.Free)return r;
            foreach(var r in riders)if(r.at!=null && r.at!=prey && closeby.IndexOf(r.at)>=near)return r;
            return null;
        }

        void Hail()
        {
            prey=nearRide;prey.held=true;hailed=0;
        }
        void LetGo(string why){if(prey!=null)prey.held=false;prey=null;Notice=why;}
        void Halt(float dt)
        {
            hailed+=dt;Move=Vector2.zero;
            var d=prey;var gap=d.car.body.position-walker.transform.position;gap.y=0;
            walker.transform.rotation=Quaternion.RotateTowards(walker.transform.rotation,Quaternion.LookRotation(gap),dt*420);
            if(gap.magnitude>8||hailed>4){LetGo("It got away");return;}
            if(d.speed>.02f)return;
            if(d.rider==null){
                closeby.Clear();closeby.AddRange(drivers);
                closeby.Sort((a,b)=>(a.car.body.position-d.car.body.position).sqrMagnitude.CompareTo((b.car.body.position-d.car.body.position).sqrMagnitude));
                var spare=Spare(1);
                if(spare!=null)SeatRider(spare,d);
            }
            seizing=true;
            var trouble=Board(d.car);
            if(trouble!=null){seizing=false;LetGo(trouble);return;}
            victim=d.rider;tug=0;prey=null;
            missing.Enqueue(System.Array.IndexOf(Fleetlist,d.car.kind));
            drivers.Remove(d);
            if(victim==null)return;
            var foot=d.car.body.transform.TransformPoint(-1.54f,0,.08f);
            victim.step=physics.Raycast(foot+2*Vector3.up,Vector3.down,out var ground,4,1<<Ground)?ground.point+Vector3.up*.022f:doorstep;
        }
        // The driver's side of it. Runs on the same clock as Jack's hand.
        void DragOut(float before)
        {
            var v=victim;if(v==null||v.flee>=0)return;
            bool At(float t)=>before<t && tug>=t;
            float p=.80f*Mathf.Pow(Mathf.InverseLerp(.66f,1.52f,tug),1.2f);
            Sit(v.b,boarding,p,v.step);DrivePose(v.b,boarding,1-Ease(tug,.05f,.5f));
            float hold=1-Ease(tug,.36f,.66f);
            if(hold>0){HoldWheel(v.b,boarding,0,hold);HoldWheel(v.b,boarding,1,hold);}
            // He sees Jack coming, then goes where his collar goes.
            float fright=Ease(tug,.05f,.35f)*(1-Ease(tug,.9f,1.3f));
            var up=boarding.body.transform.up;
            Rotate(v.b.neck,up,-34*fright);Rotate(v.b.head,up,-30*fright);
            float drag=Ease(tug,.62f,.8f)*(1-Ease(tug,1.25f,1.5f));
            Rotate(v.b.spine,boarding.body.transform.forward,16*drag);
            // Head first and away from Jack, who stands behind the door post.
            float dive=Ease(tug,.55f,.9f)*(1-Ease(tug,1.3f,1.52f));
            Rotate(v.b.spine,boarding.body.transform.right,15*dive);Rotate(v.b.chest,boarding.body.transform.right,9*dive);
            if(At(.42f))Shout(0);
            if(tug<1.52f)return;
            // On his feet: straight into a run.
            var root=v.b.f.root;
            v.hips=v.b.f.hips.position;
            for(int i=0;i<v.held.Length;i++)v.held[i]=v.b.joints[i]==v.b.f.hips?v.b.joints[i].rotation:v.b.joints[i].localRotation;
            v.at=null;v.flee=0;
            root.SetParent(transform,true);root.GetChild(0).gameObject.SetActive(true);
            root.position=new Vector3(v.hips.x,v.step.y,v.hips.z);
            v.yaw=boarding.body.transform.eulerAngles.y-104;
            root.rotation=Quaternion.Euler(0,v.yaw,0);
            v.b.f.clip=clips.run;v.b.f.stepRate=1.08f;v.b.f.phase=-clock*1.08f;
            v.shape.enabled=true;victim=null;
        }
        void Shout(int which)
        {
            if(shouts==null){shouts=new AudioClip[5];for(int i=0;i<5;i++)shouts[i]=Resources.Load<AudioClip>("VirtualCity/Street/shout"+i);}
            Sound(which==0?shouts[0]:shouts[Random.Range(1,5)],.8f);
        }
        void Run(Rider v,float dt)
        {
            float before=v.flee;v.flee+=dt;
            var root=v.b.f.root;var p=root.position;
            var ahead=root.forward;
            // Keep off walls and out of cars: turn towards whichever side is open.
            if(physics.SphereCast(p+Vector3.up,.25f,ahead,out _,1.9f,(1<<Solid)|Vehicles,QueryTriggerInteraction.Ignore)){
                bool right=physics.Raycast(p+Vector3.up,Quaternion.Euler(0,50,0)*ahead,3,(1<<Solid)|Vehicles);
                v.yaw+=(right?-230:230)*dt;
            }
            // Round the open door and off past the nose of the car, not into the camera.
            if(before>.25f && v.flee<.54f)v.yaw+=230*dt;
            root.rotation=Quaternion.RotateTowards(root.rotation,Quaternion.Euler(0,v.yaw,0),dt*400);
            p+=root.forward*(4.3f*Ease(v.flee,-.1f,.55f)*dt);
            if(physics.Raycast(p+Vector3.up,Vector3.down,out var ground,1.8f,1<<Ground))p.y=Mathf.MoveTowards(p.y,ground.point.y+.009f,dt*1.6f);
            root.position=p;
            Sample(v.b.f);
            float w=1-Ease(v.flee,0,.34f);
            if(w>0)for(int i=0;i<v.held.Length;i++){
                var j=v.b.joints[i];
                if(j==v.b.f.hips){j.rotation=Quaternion.Slerp(j.rotation,v.held[i],w);j.position=new Vector3(j.position.x,Mathf.Lerp(j.position.y,v.hips.y,w),j.position.z);}
                else j.localRotation=Quaternion.Slerp(j.localRotation,v.held[i],w);
            }
            if(before<.55f && v.flee>=.55f)Shout(1);
            float gap=(p-walker.transform.position).magnitude;
            if(v.flee<3||gap<14&&v.flee<9||InView(p+Vector3.up)&&gap<40&&v.flee<16)return;
            v.flee=-1;v.shape.enabled=false;root.gameObject.SetActive(false);
        }
        // Jack's right hand on the driver's shoulder. Fingers behind it, thumb in front.
        void Collar(float reach,float curl)
        {
            var v=victim;
            if(v==null||reach<=0)return;
            var car=boarding.body.transform;
            var shoulder=v.b.arms[0,0].position;
            var up=Vector3.up;var to=shoulder-arms[1,0].position;to.y=0;to.Normalize();
            var side=Vector3.Cross(up,to);
            var hold=new Hold{
                wrist=shoulder-to*(.105f+.05f*(1-curl))+up*(.085f+.05f*(1-curl)),
                along=to*.80f-up*.42f,index=-side,
                pole=-up*.75f+side*.55f-to*.2f,
                near=to*.72f-up*.70f,middle=-up-to*.05f,tip=-up*.55f-to*.75f,
                thumbNear=-side*.62f+to*.45f-up*.5f,thumbMiddle=-up*.8f+to*.35f,thumbTip=-up*.85f-to*.2f
            };
            Stretch(1,hold.wrist,reach,16,.13f);
            Take(1,hold,reach,curl);
        }
    }
}
