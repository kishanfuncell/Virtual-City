using UnityEngine;

namespace VirtualCity
{
    public sealed partial class TownWorld
    {
        sealed class Coupe
        {
            public Rigidbody body;
            public Transform door,side,ghost;   // the taxi's front passenger opens the side door
            public readonly Transform[] wheels=new Transform[4];
            public readonly float[] roll=new float[4];
            public int contacts;
            public float steer,twist,front,tail,idle,adrift;  // twist: of the steering wheel; adrift: seconds without its wheels on the ground
            public Pose last;public bool settled;       // where it was a step ago
            public Transform helm,brake;
            public float sole;                          // height of the floor by the pedals
            public Model kind;
        }
        // Every body sits on the same platform: axles, hinge, seat and steering column. Bodies
        // come from Tools/Township/traffic.py, the GT from mercer_gt.py.
        sealed class Model
        {
            public readonly string body,rim,title;
            public readonly bool tinted;
            public Model(string body,string rim,string title,bool tinted=true){this.body=body;this.rim=rim;this.title=title;this.tinted=tinted;}
        }
        static readonly Model[] Fleetlist={
            new("Sedan","Rim_Steel","Sedan"),new("Taxi","Rim_Steel","Taxi",false),new("Hatch","Rim_Sport","Hatchback"),
            new("Muscle","Rim_Sport","Muscle car"),new("Cabrio","Rim_Wire","Cabriolet"),new("Suv","Rim_Sport","Off-roader"),
            new("Pickup","Rim_Steel","Pickup"),new("Van","Rim_Steel","Delivery van",false),new("Roadster","Alloy","Mercer GT",false)
        };
        internal const int TaxiCar=1,MuscleCar=3,VanCar=7,MercerCar=8;
        static readonly string[] Lacquer={"b8353f","2f6db3","6fc3b2","efe3c8","3c4258","e8743b","5f8a4e","f0b83a","d9dfe6","8d4a7d"};
        internal string CarName=>Driving?driven.kind.title:closest!=null?closest.kind.title:"";
        internal int CarKind=>Driving?System.Array.IndexOf(Fleetlist,driven.kind):-1;
        Coupe driven,closest;
        Material glass;
        AudioSource motor;
        AudioClip combustion;
        // A quiet four-stroke loop. Whole cycles avoid a discontinuity at the seam.
        void MotorSound(float dt)
        {
            if(!Driving){if(motor && motor.isPlaying)motor.Stop();return;}
            if(!motor){
                motor=gameObject.AddComponent<AudioSource>();
                motor.playOnAwake=false;motor.loop=true;
                const int hz=22050;
                var samples=new float[hz];
                for(int i=0;i<hz;i++){
                    float t=i*Mathf.PI*2/hz;
                    float phase=44*t+.14f*Mathf.Sin(11*t)+.19f*Mathf.Sin(2*t);
                    samples[i]=(.25f*Mathf.Sin(phase)+.29f*Mathf.Sin(phase*2)+
                        .13f*Mathf.Sin(phase*3)+.065f*Mathf.Sin(phase*5)+.035f*Mathf.Sin(phase*8))
                        *(.74f+.14f*Mathf.Sin(11*t)+.09f*Mathf.Sin(7*t));
                }
                combustion=AudioClip.Create("Mercer GT • idle",hz,1,hz,false);
                combustion.SetData(samples,0);motor.clip=combustion;
            }
            motor.mute=!City.Host.EffectsOn;
            if(!motor.isPlaying){motor.pitch=.85f;motor.volume=0;motor.Play();}
            float speed=Kph;
            float rpm=.82f+speed*.047f-(speed>23?.44f:0)-(speed>43?.52f:0);
            motor.pitch=Mathf.MoveTowards(motor.pitch,rpm,dt*2.65f);
            motor.volume=Mathf.MoveTowards(motor.volume,.065f+.08f*Mathf.Abs(Move.y),dt*.54f);
        }
        // Two reeds a third apart, as on an old roadster. Sounds for as long as it is held.
        AudioSource horn;
        AudioClip reeds;
        internal void Horn(bool on)
        {
            if(!horn){
                if(!on)return;
                horn=gameObject.AddComponent<AudioSource>();horn.playOnAwake=false;horn.loop=true;
                const int hz=22050;
                var samples=new float[hz/2];
                for(int i=0;i<samples.Length;i++){
                    float t=i*Mathf.PI*2/hz,v=0;
                    for(int k=1;k<8;k++)v+=(Mathf.Sin(392*k*t)+Mathf.Sin(494*k*t+.6f))*(k%2==1?1f:.55f)/(k+.6f);
                    samples[i]=.26f*v/(1+.35f*Mathf.Abs(v));
                }
                reeds=AudioClip.Create("Mercer GT • horn",samples.Length,1,hz,false);
                reeds.SetData(samples,0);horn.clip=reeds;horn.volume=0;
            }
            on&=Driving && !InTransit;
            horn.mute=!City.Host.EffectsOn;
            horn.volume=Mathf.MoveTowards(horn.volume,on?.34f:0,Time.unscaledDeltaTime*(on?6:4));
            if(on && !horn.isPlaying)horn.Play();
            else if(!on && horn.volume<=0 && horn.isPlaying)horn.Stop();
        }
        readonly Collider[] blockers=new Collider[8];
        const int TrafficMask=Vehicles|(1<<Solid)|(1<<Pedestrian);
        // Degrees of steering wheel for one degree at the front tyres.
        const float HelmRatio=1.35f;
        static Vector3 Axle(int i)=>new Vector3(i%2==0?-.79f:.79f,0,i<2?1.395f:-1.395f);
        Coupe NewCar(Model kind,Vector3 spot,Quaternion turn,Color paintwork)
        {
            var t=Node(kind.title,transform,spot);
            t.localRotation=turn;
            bool gt=kind.body=="Roadster";
            var car=new Coupe{kind=kind,sole=gt?.03f:kind.body=="Suv"?-.10f:-.16f};
            void Add(Transform part){Paint(part,kind.tinted?paintwork:Color.white,true);}
            Add(Part(kind.body,t,Vector3.zero));
            if(!glass)glass=new Material(Resources.Load<Shader>("VirtualCity/Windscreen"));
            Part(gt?"Windscreen":kind.body+"_Glass",t,Vector3.zero).GetComponent<Renderer>().sharedMaterial=glass;
            Shadow(t,Vector3.down*.335f,2.5f,5.2f,true);
            var size=meshes[kind.body].bounds;
            car.front=size.max.z;car.tail=size.min.z;
            var chassis=t.gameObject.AddComponent<BoxCollider>();
            chassis.center=new Vector3(0,.31f,size.center.z);chassis.size=new Vector3(1.86f,.82f,size.size.z-.1f);
            var roof=t.gameObject.AddComponent<BoxCollider>();
            float top=Mathf.Min(size.max.y,1.45f);
            roof.center=new Vector3(0,(top+.47f)/2,-.18f);roof.size=new Vector3(1.52f,top-.47f,1.99f);
            var body=car.body=t.gameObject.AddComponent<Rigidbody>();
            body.mass=1280;body.centerOfMass=new Vector3(0,.02f,0);
            body.linearDamping=.04f;body.angularDamping=1.62f;
            body.maxDepenetrationVelocity=1.6f;    // two cars that overlap slide apart, nobody is thrown
            body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
            car.door=Part(gt?"DriverDoor":kind.body+"_Door",t,hinge);Add(car.door);
            if(meshes.ContainsKey(kind.body+"_Side")){
                car.side=Part(kind.body+"_Side",t,new Vector3(-hinge.x,0,hinge.z));Add(car.side);
                car.ghost=Node("Passenger's door",t,hinge);
            }
            car.helm=Part("Helm",t,RimCentre);Add(car.helm);
            for(int i=0;i<4;i++){car.wheels[i]=Part(kind.rim,t,Axle(i));Add(car.wheels[i]);}
            if(!gt){car.brake=Part("BrakeLamp_"+kind.body,t,Vector3.zero);car.brake.gameObject.SetActive(false);}
            return car;
        }
        // A sprung corner carries about 3140 N at 10 cm compression.
        // Limit the combined braking and cornering force by the actual load.
        void Wheels(Coupe car,float dt)
        {
            var b=car.body;
            var t=b.transform;
            bool active=car==driven;
            float v=Vector3.Dot(b.linearVelocity,t.forward);
            float targetSteer=active?Move.x*Mathf.Lerp(32,11,Mathf.Abs(v)/16):0;
            car.steer=Mathf.MoveTowards(car.steer,targetSteer,110*dt);
            if(!active || !Cockpit)Twist(car,Mathf.MoveTowards(car.twist,car.steer*HelmRatio,400*dt));
            car.contacts=0;
            if(car.brake)car.brake.gameObject.SetActive(active && (Brake || Move.y*v<-.4f));
            for(int i=0;i<4;i++){
                var p=Axle(i);
                var angle=i<2?car.steer:0;
                var start=t.TransformPoint(p+Vector3.up*.29f);
                bool contact=physics.Raycast(start,-t.up,out var hit,.76f,1<<Ground,QueryTriggerInteraction.Ignore);
                p.y=contact?Mathf.Clamp(.64f-hit.distance,-.12f,.17f):-.12f;
                if(contact){
                    car.contacts++;
                    var vel=b.GetPointVelocity(hit.point);
                    float load=Mathf.Clamp((.74f-hit.distance)*31500-Vector3.Dot(vel,hit.normal)*3900,0,11000);
                    var fwd=Vector3.ProjectOnPlane(Quaternion.AngleAxis(angle,t.up)*t.forward,hit.normal).normalized;
                    var side=Vector3.Cross(hit.normal,fwd);
                    float along=Vector3.Dot(vel,fwd);
                    float push=-along*84;
                    if(!active || Brake)push=-along*5100;
                    else if(Mathf.Abs(Move.y)>.03f){
                        if(v*Move.y<-.4f)push=Move.y*4600;
                        else push+=Move.y*2600*Mathf.Clamp01((Move.y>0?18-v:6+v)*.4f);
                    }else push-=Mathf.Clamp(along,-1,1)*(along<0?1700:610);     // no thumb on UP or DOWN: the motor holds it back
                    var grip=Vector2.ClampMagnitude(new Vector2(push,-Vector3.Dot(vel,side)*3400),load*1.08f);
                    b.AddForceAtPosition(hit.normal*load,hit.point);
                    b.AddForceAtPosition(fwd*grip.x+side*grip.y,hit.point+hit.normal*.16f);
                    car.roll[i]=Mathf.Repeat(car.roll[i]+along*dt*Mathf.Rad2Deg/.351f,360);
                }
                car.wheels[i].localPosition=p;
                car.wheels[i].localRotation=Quaternion.Euler(0,angle,0)*Quaternion.Euler(car.roll[i],0,0);
            }
        }
        // No car ever ends up on its side or roof: it leans up to Lean degrees and no further,
        // cannot be thrown into the air, and is set back in its lane when it hangs somewhere
        // with its wheels off the ground. The cars in traffic follow their lane by themselves.
        const float Lean=15,Hop=2.2f,Stranded=1.7f;
        Vector3 felt;
        float jolt,felled;
        // The hardest knock since the last question, metres a second.
        internal float TakeJolt(){float j=jolt;jolt=0;return j;}
        void Upright(Coupe car,float dt)
        {
            var b=car.body;
            if(b.isKinematic){car.adrift=0;car.settled=false;return;}
            Restrain(car,dt);
            if(car==driven){
                // More than tyres can do in one step: he has hit something.
                var now=b.linearVelocity;now.y=0;float hit=(now-felt).magnitude;felt=now;
                if(hit>1.1f&&clock-felled>.25f){jolt=Mathf.Max(jolt,hit);felled=clock;}
            }
            var up=b.rotation*Vector3.up;
            float tilt=Vector3.Angle(Vector3.up,up);
            if(tilt>Lean*.6f){
                var axis=Vector3.Cross(Vector3.up,up).normalized;
                float grow=Vector3.Dot(b.angularVelocity,axis);
                if(grow>0)b.angularVelocity-=axis*grow*Mathf.InverseLerp(Lean*.6f,Lean,tilt);
            }
            var v=b.linearVelocity;
            if(v.y>Hop){v.y=Hop;b.linearVelocity=v;}
            car.adrift=car.contacts<2?car.adrift+dt:0;
            if(car.adrift>Stranded){car.adrift=0;Tow(car);}
        }
        // A wall hit at full speed can end inside the wall, and the solver then throws the car
        // metres away in one step. Such a step is taken back, and the car stands where it hit.
        void Restrain(Coupe car,float dt)
        {
            var b=car.body;var place=b.position;var turn=b.rotation;
            if(car.settled){
                float swing=Quaternion.Angle(car.last.rotation,turn);
                if((place-car.last.position).magnitude>.75f || swing>14){
                    place=car.last.position;turn=car.last.rotation;b.linearVelocity=b.angularVelocity=Vector3.zero;
                }else if(place.y-car.last.position.y>Hop*dt+.05f){
                    place.y=car.last.position.y+Hop*dt;
                }
            }
            var up=turn*Vector3.up;
            if(Vector3.Angle(Vector3.up,up)>Lean)turn=Quaternion.FromToRotation(up,Vector3.RotateTowards(Vector3.up,up,Lean*Mathf.Deg2Rad,0))*turn;
            if(place!=b.position||turn!=b.rotation)Put(car,place,turn);
            car.last=new Pose(place,turn);car.settled=true;
        }
        // The body and what is drawn, in the same frame.
        static void Put(Coupe car,Vector3 place,Quaternion turn)
        {
            car.body.position=place;car.body.rotation=turn;car.body.transform.SetPositionAndRotation(place,turn);
            car.last=new Pose(place,turn);
        }
        internal void Tow(){if(Driving)Tow(driven);}
        // Back on the wheels in the nearest right-hand lane, facing the way it was going.
        void Tow(Coupe car)
        {
            var b=car.body;var p=b.position-origin;var ahead=b.transform.forward;
            float sx=Mathf.Clamp(Mathf.Round((p.x+70)/28),0,5)*28-70,sz=Mathf.Clamp(Mathf.Round((p.z+70)/28),0,5)*28-70;
            bool north=Mathf.Abs(p.x-sx)<Mathf.Abs(p.z-sz);
            float sign=(north?ahead.z:ahead.x)<0?-1:1;
            var turn=Quaternion.Euler(0,north?(sign>0?0:180):sign*90,0);
            for(int k=0;k<14;k++){
                float shift=(k+1)/2*6*(k%2==0?1:-1);
                var spot=north?new Vector3(sx+Side*sign,.35f,Mathf.Clamp(p.z+shift,-68,68)):new Vector3(Mathf.Clamp(p.x+shift,-68,68),.35f,sz-Side*sign);
                int count=physics.OverlapBox(origin+spot+Vector3.up*.36f,new Vector3(1.1f,.6f,2.6f),blockers,turn,TrafficMask);
                bool clear=true;
                for(int i=0;i<count;i++)if(blockers[i].attachedRigidbody!=b)clear=false;
                if(!clear)continue;
                b.linearVelocity=b.angularVelocity=Vector3.zero;
                Put(car,origin+spot,turn);car.steer=0;car.adrift=0;
                if(car==driven){Yaw=turn.eulerAngles.y;Pitch=FirstPerson?7:ChasePitch;freeLook=0;}
                break;
            }
        }
    }
}
