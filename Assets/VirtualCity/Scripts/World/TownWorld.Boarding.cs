using System.Collections.Generic;
using UnityEngine;

namespace VirtualCity
{
    public sealed partial class TownWorld
    {
        readonly Vector3 seatPoint=new(-.418f,.274f,-.12f);
        readonly Vector3 hinge=new(-.9f,0,.82f);
        internal bool InTransit=>me.boarding!=null;

        internal string UseCar()
        {
            if(InTransit || Serving || Hailing || Talking>=0)return null;
            if(!Driving && !NearCar){
                if(CanTake)Hail();
                return null;
            }
            seizing=false;
            return Board(Driving?driven:closest);
        }
        // From wherever they are to their door, round the nearer end of the car.
        bool FindDoor(Coupe car,Vector3 from)
        {
            var t=car.body.transform;var p=t.InverseTransformPoint(Over(t,from));
            float back=meshes[car.kind.body].bounds.min.z;
            // The nearer end, the other end, then once more close along the bumper: with traffic standing
            // nose to tail he squeezes through between two cars. Only walls can keep him out.
            for(int attempt=0;attempt<4;attempt++){
                bool squeeze=attempt>1;float room=squeeze?.34f:.62f;
                way.Clear();way.Add(from);
                if(p.x>-1.02f){
                    bool nose=(p.z>(car.front+back)/2)!=(attempt%2==1);
                    float z=nose?car.front+room:back-room;
                    if(nose?p.z<z:p.z>z)way.Add(Over(t,t.TransformPoint(Mathf.Max(p.x,1.42f),0,z)));
                    way.Add(Over(t,t.TransformPoint(-1.5f,0,z)));
                }
                way.Add(Over(t,waiting));
                bool clear=true;wayLength=0;
                for(int i=1;i<way.Count;i++){
                    var a=way[i-1];var d=way[i]-a;d.y=0;wayLength+=d.magnitude;
                    int n=d.magnitude<.05f?0:physics.SphereCast(a+Vector3.up,.24f,d.normalized,roadHits,d.magnitude,squeeze?1<<Solid:(1<<Solid)|Vehicles,QueryTriggerInteraction.Ignore);
                    for(int k=0;k<n;k++)if(roadHits[k].rigidbody!=car.body)clear=false;
                }
                if(clear)return true;
            }
            return false;
        }
        Vector3 Along(float metres,out Vector3 heading)
        {
            heading=Vector3.zero;
            for(int i=1;i<way.Count;i++){
                var d=way[i]-way[i-1];d.y=0;float l=d.magnitude;
                if(l<.01f)continue;
                heading=d/l;
                if(metres<=l||i==way.Count-1){
                    var p=way[i-1]+heading*Mathf.Min(metres,l);
                    p.y=physics.Raycast(new Vector3(p.x,now.place.position.y+1.2f,p.z),Vector3.down,out var ground,3,1<<Ground)?ground.point.y+.022f:way[i].y;
                    return p;
                }
                metres-=l;
            }
            return way[way.Count-1];
        }
        string Board(Coupe car)
        {
            if(Driving && Kph>3)return "Brake to a stop first";
            var trouble=MakeRoom(car,Driving,walker.transform.position);
            if(trouble!=null)return trouble;
            // He runs to the door; a step or two he walks.
            runs=wayLength>1.3f && clips.run;dash=runs?Mathf.Lerp(3.3f,RunSpeed,Mathf.InverseLerp(1.3f,5,wayLength)):2.3f;
            approach=leaving?0:wayLength/dash;
            leftSteps[3].to=seizing?1.5f:1.58f;
            walker.enabled=false;
            jack.root.gameObject.SetActive(true);
            // From his own eyes on foot, and back to them, it is a cut: the way would lead through his body.
            if(!leaving){if(!FirstPerson)HoldShot(car,.8f);}
            else if(FirstPerson)HoldShot(car,.9f,Sill,1);
            else HoldShot(car,1,Corner);
            OpenDoorShot();
            // Whoever stands right behind backs off a little: the camera is to see this car, not the roof of the next one.
            float tail=meshes[car.kind.body].bounds.min.z;
            if(!leaving)foreach(var o in drivers){
                var nose=car.body.transform.InverseTransformPoint(o.car.body.transform.TransformPoint(0,0,o.car.front));
                if(o.car!=car && nose.z<tail && nose.z>tail-2.6f && Mathf.Abs(nose.x)<1.6f)o.asked=true;
            }
            return null;
        }
        // Ground to stand on, space for the door and, on the way in, a way round the car.
        string MakeRoom(Coupe car,bool outward,Vector3 from)
        {
            var t=car.body.transform;
            if(t.up.y<.9f)return "Use Reset to right the car";
            if(!Floor(t,t.TransformPoint(-1.41f,0,-.2f)+2*Vector3.up,4,out var ground)||
               !Floor(t,t.TransformPoint(Stance)+2*Vector3.up,4,out var kerb))return "No safe footing";
            var mask=(1<<Solid)|Vehicles|(1<<Pedestrian);
            // A passenger steps out over the kerb and has to make do with less.
            float wide=now.right?.66f:.94f;
            int count=physics.OverlapBox(Over(t,t.TransformPoint(-.98f-wide,.59f,-.04f)),new Vector3(wide,.77f,1.15f),blockers,t.rotation,mask);
            for(int i=0;i<count;i++)if(blockers[i]!=walker && blockers[i].attachedRigidbody!=car.body && !blockers[i].transform.IsChildOf(now.place)){
                // A passer-by makes room: at once while Jack walks round, before the door opens if he is inside.
                var passer=Passer(blockers[i]);
                if(passer!=null && !outward)continue;
                if(passer!=null && passer.stood>0)TurnBack(passer);
                if(passer!=null)return "Somebody is at the door";
                // A driver who stands there backs off. If it is his tail that is in the way, he drives on.
                foreach(var o in drivers)if(o.car.body==blockers[i].attachedRigidbody){
                    var his=o.car.body.transform;
                    if(his.InverseTransformPoint(t.TransformPoint(-1.5f,0,0)).z>(o.car.front+o.car.tail)/2)o.asked=true;else o.rest=0;
                    return "Wait • that driver makes room";
                }
                return "Door blocked • move clear first";
            }
            waiting=kerb+Vector3.up*.022f;
            if(!outward && !FindDoor(car,from))return "No way round to the door";
            boarding=car;leaving=outward;elapsed=lastOuter=0;stepping=planned=false;tug=0;flung=0;
            doorstep=ground+Vector3.up*.022f;
            if(!car.body.isKinematic)car.body.linearVelocity=car.body.angularVelocity=Vector3.zero;
            car.body.isKinematic=true;
            return null;
        }
        float atWheel;      // 1: sits as one drives, 0: as one gets in and out
        void SeatedPose(Coupe car,float phase)
        {
            var hip=Sit(self,car,phase,doorstep);
            float hold=1-Mathf.SmoothStep(0,1,(phase-.14f)*3.5f);
            if(now==me)DrivePose(self,car,Mathf.SmoothStep(0,1,atWheel));
            if(hold>.001f && !now.right){
                HoldWheel(self,car,0,hold);
                HoldWheel(self,car,1,hold);
            }
            else if(hold>.001f){Rest(self,car,0,hold);Rest(self,car,1,hold);}
            Shade(new Vector3(hip.x,doorstep.y,hip.z),Mathf.InverseLerp(.4f,.75f,phase));
        }
        void BindArms()
        {
            me=now=Enlist(jack,walker.transform,playerRole.idle,playerRole.walk,false);
            BindSounds();
        }
        static void ClearSill(Coupe car,Transform foot,float phase,bool first,Vector3 doorstep)
        {
            if(phase>.78f)return;
            var t=car.body.transform;
            var calf=foot.parent;
            var thigh=calf.parent;
            float u=Mathf.InverseLerp(first?.05f:.365f,first?.39f:.659f,phase);
            float x=Mathf.SmoothStep(first?-.55f:-.285f,first?-1.36f:-1.405f,u);
            // The left foot lands behind the right: they must not cross on the way.
            float z=Mathf.SmoothStep(.36f,first?-.405f:-.03f,u);
            float floor=t.InverseTransformPoint(doorstep).y+.122f;
            float y=Mathf.SmoothStep(.154f,floor,Mathf.InverseLerp(.64f,1,u))+.115f*Mathf.Sin(u*Mathf.PI);
            Vector3 target=Vector3.Lerp(t.TransformPoint(x,y,z),foot.position,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.69f,.78f,phase)));
            var v=target-thigh.position;
            float top=(calf.position-thigh.position).magnitude,bot=(foot.position-calf.position).magnitude;
            float d=Mathf.Clamp(v.magnitude,.1f,top+bot-.001f);
            float along=(top*top+d*d-bot*bot)/(2*d);
            var pole=Vector3.ProjectOnPlane(Vector3.Slerp(t.forward,-t.right,u),v).normalized;
            var joint=v.normalized*along+pole*Mathf.Sqrt(Mathf.Max(0,top*top-along*along));
            var rotation=foot.rotation;
            thigh.rotation=Quaternion.FromToRotation(calf.position-thigh.position,joint)*thigh.rotation;
            calf.rotation=Quaternion.FromToRotation(foot.position-calf.position,thigh.position+v-calf.position)*calf.rotation;
            foot.rotation=rotation;
        }
        // In and out he is twice as quick as in the clip he does it with. The way to the door is at his own pace.
        const float Quick=2;
        float dash;bool runs;
        void Transfer(float dt)
        {
            elapsed+=elapsed<approach?dt:dt*Quick;
            var t=boarding.body.transform;
            float s=elapsed-approach;
            if(s<0){
                walker.transform.position=Along(elapsed*dash,out var dir);
                if(dir.sqrMagnitude>.01f)walker.transform.rotation=Quaternion.RotateTowards(walker.transform.rotation,
                    elapsed>approach-.18f?t.rotation*Quaternion.Euler(0,42,0):Quaternion.LookRotation(dir),dt*760);
                if(runs)Stride(clips.run,Mathf.Max(.85f,dash/RunSpeed),dt);else Stride(playerRole.walk,dash/WalkSpeed,dt);
                Footfalls(dt,dash*dt,runs);
                lastOuter=outerNow=s;
                return;
            }
            // The driver comes out while Jack stands at the open door; his own steps wait.
            dt*=Quick;
            if(!planned){PlanSteps();planned=true;lastOuter=-dt;}
            if(seizing && s>Pause){
                float before=tug;
                tug=Mathf.Min(PullTime,s-Pause);
                s=Mathf.Max(Pause,s-PullTime);
                DragOut(before);
            }
            Doorway(s,dt);
            if(s<TransferTime)return;
            boarding.body.isKinematic=false;boarding.idle=0;
            if(leaving){if(!FirstPerson)HoldShot(boarding,.8f);}
            else if(FirstPerson)HoldShot(boarding,.9f,Sill,-1);
            else HoldShot(boarding,1.1f,Corner);
            if(seizing){boarding.body.gameObject.layer=Layer;cars.Add(boarding);closest=boarding;seizing=false;}
            if(leaving){
                RestoreShadow();
                walker.transform.SetPositionAndRotation(waiting,Quaternion.Euler(0,Yaw,0));
                jack.root.localScale=Vector3.one;jack.root.localPosition=Vector3.zero;jack.root.localRotation=Quaternion.identity;
                walker.enabled=true;vertical=0;driven=null;Pitch=FirstPerson?1:11;
            }else{
                driven=boarding;
                Yaw=t.eulerAngles.y;Pitch=FirstPerson?7:ChasePitch;freeLook=0;
            }
            boarding=null;
        }
        // Hands, feet and door, s seconds after reaching it. Jack's and every passenger's.
        void Doorway(float s,float dt)
        {
            // The same timeline runs in reverse when he gets out.
            float q=leaving?s:TransferTime-s;
            float outer=TransferTime-q;
            if(leaving && lastOuter<=0)lastOuter=outer+dt;
            DoorSounds(lastOuter,outer);
            lastOuter=outerNow=outer;
            float slam=Ease(q,.46f,1.33f);
            float wide=Mathf.Max(0,opening.Evaluate(outer));
            if(tug>0){flung=Mathf.Max(flung,Mathf.Lerp(wide,64,Ease(tug,0,.42f)));wide=Mathf.Max(wide,flung);}
            Leaf.localRotation=Quaternion.Euler(0,Mathf.Min(64*slam,wide),0);
            if(now.right)boarding.side.localRotation=Quaternion.Inverse(Leaf.localRotation);
            if(outer<Outside)DoorPose(outer,dt);
            else{
                // Keep moving from the turn into the seat: only the last part eases out.
                float u=Mathf.InverseLerp(SeatIn,SeatIn+Slide,q);
                SeatedPose(boarding,Seated*Mathf.Pow(u,1.35f));
                float reach=Ease(q,.015f,.36f)*(1-Ease(q,1.45f,1.79f));
                float grip=Ease(q,.27f,.44f)*(1-Ease(q,1.33f,1.52f));
                Grasp(true,reach,grip);
            }
        }
        const float SeatIn=1.78f,Slide=1.95f,Outside=2.4f,TransferTime=SeatIn+Slide+Outside;
        static float Ease(float time,float a,float b)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,time));
    }
}
