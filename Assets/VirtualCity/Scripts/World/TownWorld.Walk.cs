using UnityEngine;

namespace VirtualCity
{
    public sealed partial class TownWorld
    {
        readonly AnimationClip[] resting=new AnimationClip[6];
        bool speaking;
        int said;
        internal void ToggleView(){
            if(Driving)HoldShot(driven,1.1f,Flank,FirstPerson?1:-1);
            FirstPerson=!FirstPerson;glance=Vector2.zero;Pitch=FirstPerson?(Driving?7:1):Driving?ChasePitch:11;
        }
        internal void BeginTalk(){
            if(Driving||Nearest<0)return;
            Talking=Nearest;
            Strolling=false;
            var d=hosts[Talking].root.position-walker.transform.position;d.y=0;
            walker.transform.forward=d;
            hosts[Talking].root.forward=-d;
            // Keep the player's chosen heading for the return to the street.
        }
        internal void EndTalk(){
            if(Talking>=0)hosts[Talking].root.gameObject.SetActive(true);
            Talking=Speaker=-1;Framing=Shot.Host;
        }
        const float WalkSpeed=1.72f,RunSpeed=4.7f;      // what the two clips were made for
        void Walk(float dt)
        {
            var t=walker.transform;
            var d=Quaternion.Euler(0,Yaw,0)*new Vector3(Move.x,0,Move.y);
            float speed=Sprint?RunSpeed:WalkSpeed;
            if(walker.isGrounded)vertical=-2;
            vertical=Mathf.Max(-20,vertical-18*dt);
            var start=t.position;
            walker.Move((d*speed+Vector3.up*vertical)*dt);
            var delta=t.position-start;delta.y=0;
            bool moving=delta.magnitude>dt*.1f && Move.sqrMagnitude>.01f;
            if(moving)t.rotation=Quaternion.RotateTowards(t.rotation,Quaternion.LookRotation(d),dt*630);
            if(FirstPerson){Footfalls(dt,moving?delta.magnitude:0,Sprint);return;}
            Stride(moving?(Sprint && clips.run?clips.run:playerRole.walk):playerRole.idle,moving?Mathf.Clamp(delta.magnitude/(dt*speed),.55f,1.22f):1,dt);
            Footfalls(dt,moving?delta.magnitude:0,Sprint && clips.run);
        }
        // The next pose of a clip at any rate, grown out of the last one.
        void Stride(AnimationClip clip,float rate,float dt)
        {
            for(int i=0;i<bones.Count;i++){
                oldPositions[i]=bones[i].localPosition;
                oldRotations[i]=bones[i].localRotation;
            }
            jack.clip=clip;jack.phase+=dt*(rate-1);jack.stepRate=1;
            Sample(jack);
            float blendTime=1-Mathf.Exp(-dt*25);
            for(int i=0;i<bones.Count;i++){
                bones[i].localPosition=Vector3.Lerp(oldPositions[i],bones[i].localPosition,blendTime);
                bones[i].localRotation=Quaternion.Slerp(oldRotations[i],bones[i].localRotation,blendTime);
            }
        }
        // Jack in a conversation: hands while he speaks, at ease when he has finished.
        void Answer(float dt)
        {
            for(int i=0;i<bones.Count;i++)oldRotations[i]=bones[i].localRotation;
            var clip=Speaker==JackVoice?clips.talk:playerRole.idle;
            if(jack.clip!=clip){if(clip==clips.talk)jack.phase=-clock;jack.clip=clip;jack.stepRate=1;}
            Sample(jack);
            float w=1-Mathf.Exp(-dt*9);
            for(int i=0;i<bones.Count;i++)bones[i].localRotation=Quaternion.Slerp(oldRotations[i],bones[i].localRotation,w);
        }
        void PortLife(float dt)
        {
            MarkLife(dt);
            if(Inside>=0){
                int i=Inside;var host=hosts[i];
                if(Talking==i)host.root.gameObject.SetActive(Framing!=Shot.Jack);
                if(!resting[i])resting[i]=host.clip;
                int who=host.id;var voice=Woman(who)?clips.talkF:clips.talk;
                // Cookie says one line with one hand and the next with both.
                if(who==0){
                    if(Speaker==0 && !speaking)said++;
                    speaking=Speaker==0;
                    if(said%2==0 && clips.cheer)voice=clips.cheer;
                }
                Perform(i,Speaker==who && voice?voice:resting[i],dt);
                RoomLife(dt);Duck(dt);
                return;
            }
            foreach(var f in people){
                var d=f.b-f.a;float length=d.magnitude;
                float s=Mathf.Repeat(clock*1.32f+f.phase,2*length);
                f.root.localPosition=f.a+d.normalized*Mathf.PingPong(s,length);
                f.root.rotation=Quaternion.RotateTowards(f.root.rotation,Quaternion.LookRotation(s<length?d:-d),420*dt);
                Sample(f);
            }
            foreach(var fan in motors)fan.Rotate(0,170*dt,0);
            if(wheel){
                wheel.localRotation=Quaternion.Euler(0,0,clock*5);
                foreach(var seat in seats)seat.rotation=Quaternion.identity;
            }
            Tidy(dt);
            for(int i=0;i<jets.Count;i++){
                float t=Mathf.Repeat(clock*1.2f+i*.41667f,1),a=i*Mathf.PI/6;
                jets[i].localPosition=gardens[i/12]+new Vector3(Mathf.Sin(a)*2*t,1.95f+2*t-3.48f*t*t,Mathf.Cos(a)*2*t);
            }
        }
        void Tracking()
        {
            if(Inside>=0){RoomTracking();return;}
            NearCar=false;Nearest=-1;nearRide=null;
            if(cars.Count==0)closest=null;
            if(Driving)return;
            float best=float.PositiveInfinity;
            foreach(var c in cars){
                float d=Vector3.Distance(walker.transform.position,c.body.position);
                if(d<best){closest=c;best=d;}
            }
            NearCar=best<3.85f;
            nearRide=null;
            float reach=NearCar?best:5.4f;
            foreach(var d in drivers){
                float gap=Vector3.Distance(walker.transform.position,d.car.body.position);
                if(gap<reach){reach=gap;nearRide=d;}
            }
            if(nearRide!=null)NearCar=false;
            for(int i=0;i<Doors.Length;i++)if((Doors[i]-Where).magnitude<3.1f)Nearest=i;
        }
        void FollowPort(float dt)
        {
            var eye=view.transform;
            if(Cockpit){DriverCamera();return;}
            view.fieldOfView=FirstPerson?72:64;
            if(Talking>=0||Strolling)RoomCamera();
            else if(Driving)ChaseCamera(dt);
            else{
                eye.rotation=Quaternion.Euler(Pitch,Yaw,0);
                if(FirstPerson){eye.position=walker.transform.position+Vector3.up*1.64f;subject=3;}
                else Shoulder(eye,dt);
            }
            sky.position=eye.position;
        }
        internal void TickPort(float dt)
        {
            dt=Mathf.Clamp(dt,.0001f,.08f);
            clock+=dt;
            if(Talking<0 && !InTransit){
                Yaw+=Look.x;Pitch=Mathf.Clamp(Pitch-Look.y,FirstPerson?-68:-24,FirstPerson?68:58);
                if(Look.sqrMagnitude>.0001f)freeLook=1.25f;else freeLook-=dt;
            }
            Glance(dt);Look=Vector2.zero;
            if(prey!=null)Halt(dt);
            if(Serving){Move=Vector2.zero;Brake=true;}
            atWheel=Mathf.MoveTowards(atWheel,Driving && !InTransit?1:0,dt*2.1f*Quick);
            if(InTransit)Transfer(dt);
            else if(!Driving && Talking<0)Walk(dt);
            // Transfer can finish this tick. Use the new camera mode before rendering
            // the first walking frame so the eye camera never sees Jack's head.
            bool replying=Talking>=0 && Framing!=Shot.Host;
            jack.root.gameObject.SetActive(replying || Strolling || InTransit || (Talking<0 && (Driving || !FirstPerson)));
            if(replying)Answer(dt);
            if(Inside<0){Pedestrians(dt);Rounds(dt);Fares(dt);}
            PortLife(dt);
            Physics.SyncTransforms();
            if(Inside>=0){
                Tracking();FollowPort(dt);EaseShot(dt);ClearSight();Headlights();
                return;
            }
            const float step=1f/60;
            accumulator+=dt;
            while(accumulator>=step){
                TrafficStep(step);
                if(Driving && !InTransit){
                    var b=driven.body;
                    var v=b.linearVelocity;
                    if(v.sqrMagnitude>.16f){
                        var extents=new Vector3(.95f,.69f,.12f);
                        var from=b.position+Vector3.up*.46f+v.normalized*2.2f;
                        float gap=.48f+v.sqrMagnitude/20f;
                        if(physics.BoxCast(from,extents,v.normalized,out var obstacle,b.rotation,gap,(1<<MovingCar)|(1<<Pedestrian),QueryTriggerInteraction.Ignore)){
                            Brake=true;
                            if(obstacle.distance<.4f)b.linearVelocity=Vector3.zero;
                        }
                    }
                }
                foreach(var car in cars)if(car!=boarding)Wheels(car,step);
                physics.Simulate(step);
                for(int i=0;i<cars.Count;i++)Upright(cars[i],step);
                accumulator-=step;
            }
            if(Cockpit)Twist(driven,Move.x*CabinLock);
            if(Driving && (FirstPerson || freeLook<=0)){
                var a=driven.body.rotation.eulerAngles.y;
                Yaw=FirstPerson?a:Mathf.LerpAngle(Yaw,a,Soft(Mathf.Lerp(3,4.2f,pace),dt));
            }
            MotorSound(dt);Fit(dt);
            Tracking();
            if(InTransit){ridden=null;DoorCamera(dt*Quick);}
            else{
                if(Driving){SeatedPose(driven,0);Sway(dt);}
                if(Serving)FareCamera();else FollowPort(dt);
            }
            EaseShot(dt);ClearSight();Headlights();
        }
    }
}
