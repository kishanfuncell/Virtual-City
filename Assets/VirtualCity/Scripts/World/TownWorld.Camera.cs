using System.Collections.Generic;
using UnityEngine;

namespace VirtualCity
{
    // The camera over Jack's shoulder, and while he drives, gets in and gets out. Every shot grows out of the one before.
    // The car moves it: it falls back when he pulls away, closes in when he brakes, looks into a
    // bend and leans with it, and the lens opens with the speed.
    public sealed partial class TownWorld
    {
        const float ChasePitch=13;
        float pace,bend,surge,knock;    // how fast 0..1; how far into a bend and how hard on the gas or the brake -1..1; a bump 0..1
        float trail,level,berth,climb;   // the speed a moment ago, the eased height of the car, the way the camera has behind it, how far up it goes for want of that
        float heading,calm,lag;          // the way the car points, how fast it turns, eased, and how far his head is behind that
        Vector3 wasAt,wasGoing;
        Coupe ridden;
        static float Soft(float rate,float dt)=>1-Mathf.Exp(-rate*dt);
        // A lens in page units (720 wide), so that things have the same size on every phone.
        float Fov(float lens)=>2*Mathf.Atan(tall/2/lens)*Mathf.Rad2Deg;
        void Sway(float dt)
        {
            var b=driven.body;var v=b.linearVelocity;
            float along=Vector3.Dot(v,b.transform.forward);
            if(ridden!=driven || (b.position-wasAt).sqrMagnitude>4){   // another car, or this one set back in its lane
                ridden=driven;pace=bend=surge=knock=calm=lag=climb=0;trail=along;level=b.position.y;wasGoing=v;berth=ChaseRoom;heading=Facing;
            }
            wasAt=b.position;
            float turned=Mathf.DeltaAngle(heading,Facing);heading=Facing;
            calm=Mathf.Lerp(calm,turned/dt,Soft(10,dt));
            lag=Mathf.Clamp((lag+calm*dt-turned)*Mathf.Exp(-dt*2),-6,6);
            pace=Mathf.Lerp(pace,Mathf.InverseLerp(2.5f,13.5f,along),Soft(1.5f,dt));
            // He looks where he steers, a little before the car goes there.
            float into=Mathf.Clamp(b.angularVelocity.y*.8f+Move.x*.4f,-1,1)*Mathf.InverseLerp(.5f,4,along);
            bend=Mathf.Lerp(bend,into,Soft(2.6f,dt));
            trail=Mathf.Lerp(trail,along,Soft(2.6f,dt));
            surge=Mathf.Lerp(surge,Mathf.Clamp((along-trail)*.55f,-1,1),Soft(6,dt));
            knock=Mathf.Max(knock*Mathf.Exp(-dt*5.5f),Mathf.InverseLerp(2,8,(v-wasGoing).magnitude));wasGoing=v;
            level=Mathf.Lerp(level,b.position.y,Soft(7,dt));
        }
        // Degrees: the road, hardly to be seen, and a hit.
        Vector3 Tremble{get{
            float N(float rate)=>Mathf.PerlinNoise(clock*rate,rate)-.5f;
            return new Vector3(N(9.1f),N(7.3f),N(8.2f))*(.16f*pace*pace)+new Vector3(N(23),N(19),N(21))*(4.4f*knock);
        }}
        float High=>meshes[driven.kind.body].bounds.max.y;
        float ChaseRoom=>Mathf.Lerp(7.8f,8.9f,pace)+(High-1.2f)*1.6f+surge*.6f;
        // Behind the car, which stands low in the picture, just above the pedals.
        void ChaseCamera(float dt)
        {
            var at=driven.body.position;at.y=level+.42f+High*.42f;
            float lens=Mathf.Lerp(1070,930,pace)*Mathf.Clamp(tall/1280,.76f,1)*(1-.2f*climb),want=ChaseRoom,pitch=Pitch-2.5f*pace+13*climb;
            var back=Quaternion.Euler(pitch,Yaw,0)*Vector3.back;
            // A wall holds it back, softly while there is time. A lamp or a palm may pass through the picture.
            float Free(float radius)
            {
                float free=want;int n=physics.SphereCast(at,radius,back,roadHits,want,Scenery,QueryTriggerInteraction.Ignore);
                for(int i=0;i<n;i++){
                    var size=roadHits[i].collider.bounds.size;
                    if(roadHits[i].distance>0 && Mathf.Max(size.x,size.z)>.6f)free=Mathf.Min(free,roadHits[i].distance);
                }
                return free;
            }
            float soft=Free(.7f);
            // With a wall right behind the car it climbs and looks over the roof.
            climb=Mathf.Lerp(climb,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.72f,.4f,soft*Mathf.Cos(pitch*Mathf.Deg2Rad)/want)),Soft(2.5f,dt));
            berth=soft<berth?Mathf.Lerp(berth,soft,Soft(10,dt)):Mathf.MoveTowards(berth,soft,dt*3);
            subject=berth=Mathf.Min(berth,Mathf.Max(.5f,Free(.19f)-.04f));
            view.fieldOfView=Fov(lens);
            float up=Mathf.Atan((stand-tall/2)/lens)*Mathf.Rad2Deg;
            view.transform.SetPositionAndRotation(at+back*berth,
                Quaternion.Euler(pitch-up-surge*.7f,Yaw+bend*4.5f,-bend*(.7f+1.3f*pace))*Quaternion.Euler(Tremble));
        }

        // On foot. The camera stands over his shoulder, and parasols and bus shelters have nothing up there
        // for it to bump into: where one comes near the line between them it goes down and looks in below.
        // It is quick on the way down and slow on the way up, so it stays low from one parasol to the next.
        List<Vector3> shades;
        float stoop,stoopSpeed;
        void Shoulder(Transform eye,float dt)
        {
            shades??=plan.FindAll(s=>s.name.StartsWith("Cafe")||s.name=="Shelter").ConvertAll(s=>s.at);
            var pivot=origin+Where+Vector3.up*1.36f;
            var offset=-eye.forward*4.03f+eye.right*.36f;
            var line=new Vector2(offset.x,offset.z);float near=9;
            foreach(var s in shades){
                var to=new Vector2(s.x-Where.x,s.z-Where.z);
                near=Mathf.Min(near,(to-line*Mathf.Clamp01(Vector2.Dot(to,line)/line.sqrMagnitude)).sqrMagnitude);
            }
            float want=Mathf.SmoothStep(0,1,Mathf.InverseLerp(3.4f,1.7f,Mathf.Sqrt(near)));
            stoop=Mathf.SmoothDamp(stoop,want,ref stoopSpeed,want>stoop?.1f:.55f,99,dt);
            float low=Mathf.Lerp(offset.y,Mathf.Min(offset.y,.12f),stoop);
            float down=(Mathf.Atan2(offset.y,line.magnitude)-Mathf.Atan2(low,line.magnitude))*Mathf.Rad2Deg;
            offset.y=low;eye.rotation=Quaternion.Euler(Pitch-down,Yaw,0);
            if(physics.SphereCast(pivot,.19f,offset.normalized,out var hit,offset.magnitude,Scenery|(1<<Layer),QueryTriggerInteraction.Ignore))
                offset=offset.normalized*Mathf.Max(.01f,hit.distance-.035f);
            eye.position=pivot+offset;subject=offset.magnitude;
            if(subject<.78f)jack.root.gameObject.SetActive(false);
        }

        // Jack at the door: he is in the middle and the car behind him, the camera goes round on the
        // outside, no higher than his chest, and comes up to the window once he sits. Car space;
        // angles are 0 straight left of the car and grow towards its nose.
        float round,far,high,near,raised,lift,roundSpeed,farSpeed,highSpeed,liftSpeed;
        void OpenDoorShot()
        {
            var back=boarding.body.transform.InverseTransformDirection(-view.transform.forward);
            round=leaving?float.NaN:Mathf.Atan2(back.z,-back.x)*Mathf.Rad2Deg;
            far=near=Mathf.Max(subject,1.2f);high=back.y*far;raised=lift=roundSpeed=farSpeed=highSpeed=liftSpeed=0;
        }
        void DoorCamera(float dt)
        {
            var t=boarding.body.transform;float outer=outerNow;
            var him=t.InverseTransformPoint(jack.hips.position);him.y=.58f;
            float two=seizing?Ease(outer,.9f,Pause)*(1-Ease(tug,PullTime-.5f,PullTime)):0;
            float inside=Ease(outer,2.1f,3.9f);
            // Going in he is seen from the front, with his hand on the handle; coming out the camera ends up behind him.
            float side=leaving?Mathf.Lerp(-46,0,Ease(outer,.1f,2.4f)):Mathf.Lerp(46,0,Ease(outer,.35f,1.5f));
            float goal=Mathf.Atan2(him.z*.232f,-him.x)*Mathf.Rad2Deg+Mathf.Lerp(side,2,two),off=Mathf.Lerp(3.35f,4.2f,two);
            if(float.IsNaN(round)){round=goal;far=off;high=.32f;near=9;}
            round=Mathf.SmoothDampAngle(round,goal,ref roundSpeed,.55f,80,dt);
            far=Mathf.SmoothDamp(far,off,ref farSpeed,.5f,99,dt);
            high=Mathf.SmoothDamp(high,.32f,ref highSpeed,.5f,99,dt);
            var handle=t.InverseTransformPoint(boarding.door.TransformPoint(OuterPull));
            var aim=Vector3.Lerp(him,handle,.25f*Ease(outer,-.8f,.1f)*(1-Ease(outer,1,1.6f)));
            aim=Vector3.Lerp(aim,new Vector3(-1.15f,.52f,-.42f),two);
            Vector3 From(float angle,float away,float up)=>new Vector3(-Mathf.Cos(angle*Mathf.Deg2Rad)*away,up,Mathf.Sin(angle*Mathf.Deg2Rad)*away);
            // Between walls or other cars and over a flower bed it looks down from above, no more than it has to.
            // Getting out it knows beforehand how high that is, from the place where he will stand.
            var stand=him;float last=goal,k=0;
            if(leaving){stand=t.InverseTransformPoint(waiting);stand.y=.58f;last=Mathf.Atan2(stand.z*.232f,-stand.x)*Mathf.Rad2Deg-46;}
            stand=t.TransformPoint(stand);
            Vector3 Up(Vector3 v,float by)=>Vector3.Lerp(v,new Vector3(v.x,0,v.z).normalized*1.9f+Vector3.up*2.4f,Mathf.SmoothStep(0,1,by));
            bool Blocked(Vector3 v){v=t.TransformDirection(Up(v,k));return Clearance(stand,v)<2 || Clearance(stand+.4f*Vector3.down,v)<2.4f;}
            while(k<1 && (Blocked(From(round,far,high)) || Blocked(From(goal,off,.32f)) || leaving &&
                (Blocked(From(last,off,.32f)) || Blocked(From((goal+last)/2,off,.32f)))))k+=.2f;
            lift=Mathf.Max(lift,Mathf.Min(1,k));
            raised=Mathf.SmoothDamp(raised,lift,ref liftSpeed,.3f,2,dt);
            // At his window it is down again, or the roof would hide his face.
            var window=Vector3.Lerp(new Vector3(-2.72f,1.02f,-.34f),new Vector3(-2.40f,.98f,-.16f),Ease(outer,3.6f,6));
            var spot=Vector3.Lerp(aim+Up(From(round,far,high),raised),window,inside);
            aim=Vector3.Lerp(aim,new Vector3(-.50f,Mathf.Lerp(.60f,.76f,Ease(outer,4.4f,5.8f)),0),inside);
            var at=t.TransformPoint(aim);var d=t.TransformPoint(spot)-at;float want=d.magnitude,free=Clearance(at,d);
            // It makes way without a jolt, and a wider lens keeps him whole.
            near=Mathf.Min(near,want);
            near=free<near?Mathf.Max(free,near-(1+(near-free)*9)*dt):Mathf.Min(free,near+dt*3);
            subject=Mathf.Max(1.1f,near);
            view.fieldOfView=Fov(Mathf.Lerp(Mathf.Lerp(1480,1370,two),1420,inside)*Mathf.Clamp(subject/want,.6f,1));
            view.transform.position=at+d.normalized*subject;
            view.transform.LookAt(at);
            sky.position=view.transform.position;
        }
        // How far one sees from here to there past walls and other cars.
        float Clearance(Vector3 at,Vector3 d)
        {
            float free=d.magnitude;
            int n=physics.SphereCast(at,.15f,d/free,roadHits,free,Scenery|Vehicles,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++)if(roadHits[i].distance>0 && roadHits[i].rigidbody!=boarding.body)free=Mathf.Min(free,roadHits[i].distance-.09f);
            return free;
        }

        // ---- from one shot to the next
        // The picture as it was, in the space of the car, which may roll on while the camera is under way,
        // or going along with Jack on his way to it.
        Vector3 shotPlace,shotAim,shotFoot;
        Quaternion shotTurn;
        Vector3? shotWay;
        Transform shotCar;
        bool shotWalk;
        int shotSeat;       // 1 out of his seat, -1 into it
        float shotLens,shotSpan,shotTime=1,subject=4;      // subject: how far off is what the camera looks at
        // To the driver's own eyes and out of them the way leads through his open window. It bends towards
        // one of the first two points: from the door over his shoulder, or from behind the car along its side.
        // The third leads round the corner of the car, between its door and its tail.
        static readonly Vector3 Sill=new(-1.6f,1.06f,-.8f),Flank=new(-2.7f,1.35f,.2f),Corner=new(-4.4f,1.6f,-3.4f);
        void HoldShot(Coupe car,float span,Vector3? way=null,int seat=0)
        {
            var v=view.transform;shotCar=car.body.transform;shotWay=way;shotSeat=seat;shotSpan=span;shotLens=view.fieldOfView;shotTime=0;
            shotWalk=InTransit && !leaving && elapsed==0;shotFoot=walker.transform.position;
            shotPlace=shotCar.InverseTransformPoint(v.position);shotTurn=Quaternion.Inverse(shotCar.rotation)*v.rotation;
            shotAim=shotCar.InverseTransformPoint(v.position+v.forward*subject);
        }
        // Turning and tipping at once would lay the picture on its side half way; it keeps the lean of its two ends.
        static float Askew(Quaternion q)=>Mathf.DeltaAngle(0,(Quaternion.Inverse(Quaternion.LookRotation(q*Vector3.forward))*q).eulerAngles.z);
        void EaseShot(float dt)
        {
            if(shotTime>=1 || !shotCar)return;      // a car that is taken off the street takes its shot with it
            shotTime=Mathf.Min(1,shotTime+dt/shotSpan);
            float u=Mathf.SmoothStep(0,1,shotTime);
            var v=view.transform;var to=v.position;
            var along=shotWalk?walker.transform.position-shotFoot:Vector3.zero;
            var from=shotCar.TransformPoint(shotPlace)+along;var turn=shotCar.rotation*shotTurn;
            var place=Vector3.Lerp(from,to,u);
            if(shotWay is {} way)place+=(shotCar.TransformPoint(way)-(from+to)*.5f)*(2*u*(1-u));
            // Outside it keeps its eyes on Jack or on the car the whole way. Beside his seat it turns to him early and away late.
            var ahead=shotSeat!=0?Quaternion.Slerp(turn,v.rotation,Mathf.SmoothStep(0,1,shotTime*1.35f-(shotSeat<0?.35f:0)))*Vector3.forward:
                Vector3.Lerp(shotCar.TransformPoint(shotAim)+along,to+v.forward*subject,u)-place;
            v.SetPositionAndRotation(place,Quaternion.LookRotation(ahead)*Quaternion.Euler(0,0,Mathf.LerpAngle(Askew(turn),Askew(v.rotation),u)));
            view.fieldOfView=Mathf.Lerp(shotLens,view.fieldOfView,u);
            sky.position=v.position;
        }
    }
}
