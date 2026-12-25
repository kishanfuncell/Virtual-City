using UnityEngine;

namespace VirtualCity
{
    // Opening the driver's door. Jack takes the handle with his left hand, draws the
    // door while stepping clear of it, shoves it on by its rear edge and turns his
    // back to the seat. Getting out plays the same beats in reverse.
    public sealed partial class TownWorld
    {
        // Car space: x right, z forward, metres. Yaw is measured from the nose.
        struct Tread
        {
            public float from,to,yaw;
            public Vector3 spot;
            public Tread(float a,float b,float x,float z,float turn){from=a;to=b;yaw=turn;spot=new Vector3(x,0,z);}
        }
        const float Seated=.77f;
        static readonly Vector3 Stance=new(-1.37f,0,-.80f);
        static readonly Tread[] LeftPlan={new(0,0,0,0,0),new(0,.2f,-1.45f,-.68f,34),new(.86f,1.14f,-1.57f,-1.0f,4),new(1.26f,1.58f,-1.57f,-.58f,-16),new(1.98f,2.3f,0,0,0)};
        static readonly Tread[] RightPlan={new(0,0,0,0,0),new(.17f,.38f,-1.33f,-.93f,52),new(.6f,.88f,-1.40f,-1.17f,24),new(1.54f,1.98f,0,0,0)};
        static AnimationCurve Track(params float[] keys)
        {
            var c=new AnimationCurve();
            for(int i=0;i<keys.Length;i+=2)c.AddKey(new Keyframe(keys[i],keys[i+1]));
            for(int i=1;i<c.length-1;i++)c.SmoothTangents(i,0);
            return c;
        }
        readonly AnimationCurve
            hipX=Track(0,-1.37f,.5f,-1.35f,1.1f,-1.49f,1.5f,-1.49f,1.95f,-1.45f,2.3f,-1.41f),
            hipZ=Track(0,-.80f,.5f,-.78f,1.1f,-1.07f,1.5f,-.80f,1.95f,-.32f,2.3f,-.2f),
            turning=Track(0,42,.5f,44,1.1f,14,1.5f,-4,1.95f,-58,2.3f,-97),
            bending=Track(0,0,.36f,19,.62f,20,1.05f,8,1.3f,12,1.55f,11,1.95f,2,2.3f,0),
            dipping=Track(0,0,.4f,.022f,.7f,.025f,1.1f,.012f,1.5f,.02f,2.3f,0),
            opening=Track(.5f,0,.62f,1.5f,1.0f,14,1.22f,22,1.58f,38,1.98f,65,2.2f,63.6f,2.34f,64);

        // Copy of a finished pose, for crossfading into the seated clip.
        void Keep()
        {
            heldTurn??=new Quaternion[joints.Length];
            heldHips=body.hips.position;
            for(int i=0;i<joints.Length;i++)heldTurn[i]=joints[i]==body.hips?joints[i].rotation:joints[i].localRotation;
        }
        void Mix(float amount)
        {
            body.hips.position=Vector3.Lerp(body.hips.position,heldHips,amount);
            for(int i=0;i<joints.Length;i++){
                if(joints[i]==body.hips)joints[i].rotation=Quaternion.Slerp(joints[i].rotation,heldTurn[i],amount);
                else joints[i].localRotation=Quaternion.Slerp(joints[i].localRotation,heldTurn[i],amount);
            }
        }

        // Fix every footprint before the door moves: ground height included, so a
        // foot can rest on the kerb while the other stays in the road.
        void PlanSteps()
        {
            var t=boarding.body.transform;
            var toes=new[]{leftFoot.GetChild(0),rightFoot.GetChild(0)};
            Tread Print(Transform foot,Transform toe,float a,float b)
            {
                var p=t.InverseTransformPoint(foot.position);
                var d=t.InverseTransformDirection(toe.position-foot.position);
                float yaw=Mathf.Atan2(d.x,d.z);
                // Caught mid-stride with the heel up: the ball of the foot is what stays.
                if(d.y<ballRest.x){
                    float back=new Vector2(d.x,d.z).magnitude-ballRest.y;
                    p.x+=Mathf.Sin(yaw)*back;p.z+=Mathf.Cos(yaw)*back;
                }
                return new Tread(a,b,p.x,p.z,yaw*Mathf.Rad2Deg);
            }
            if(!leaving){
                leftSteps[0]=Print(leftFoot,toes[0],0,0);
                rightSteps[0]=Print(rightFoot,toes[1],0,0);
                Keep();walkIn=(Quaternion[])heldTurn.Clone();
            }else{
                walkIn=null;
                leftSteps[0]=leftSteps[1];rightSteps[0]=rightSteps[1];
            }
            // Where his feet come down beside the car, not where they stand on the pedals.
            float driving=atWheel;atWheel=0;SeatedPose(boarding,Seated);atWheel=driving;
            int l=leftSteps.Length-1,r=rightSteps.Length-1;
            leftSteps[l]=Print(leftFoot,toes[0],leftSteps[l].from,leftSteps[l].to);
            rightSteps[r]=Print(rightFoot,toes[1],rightSteps[r].from,rightSteps[r].to);
            foreach(var steps in new[]{leftSteps,rightSteps})for(int i=0;i<steps.Length;i++){
                var top=t.TransformPoint(steps[i].spot);top.y=doorstep.y+.9f;
                steps[i].spot.y=Floor(t,top,1.6f,out var hit)?hit.y+.022f:doorstep.y;
            }
        }
        const float HeelUp=24;
        static float Size(Vector3 a,Vector3 b)=>Mathf.Clamp((Vector3.Distance(a,b)-.04f)/.55f,.15f,1);
        // Turns the foot, and says where the ankle goes so that the ball of the foot stays
        // on its spot while the heel is up. heel is how far it has lifted, in degrees.
        Vector3 Plant(Transform foot,Vector3 sole,float yaw,float pitch,out Quaternion pose,out float heel)
        {
            var turn=boarding.body.transform.rotation*Quaternion.Euler(0,yaw,0);
            var ball=foot.GetChild(0).position-foot.position;
            var ahead=ball;ahead.y=0;
            var move=Quaternion.AngleAxis(pitch,turn*Vector3.right)*Quaternion.FromToRotation(ahead,turn*Vector3.forward);
            pose=move*foot.rotation;ball=move*ball;heel=0;
            var ankle=sole+Vector3.up*Ankle;
            var flat=turn*new Vector3(0,ballRest.x,ballRest.y);
            if(ball.y>=flat.y)return ankle;
            heel=Vector3.Angle(ball,flat);
            return ankle+flat-ball;
        }
        // Where a foot is: planted, or swinging heel first out of its last print.
        Vector3 Footfall(Tread[] steps,float time,out float yaw,out float pitch)
        {
            int i=steps.Length-1;
            while(i>0&&time<steps[i].from)i--;
            var to=steps[i];pitch=0;yaw=to.yaw;
            var t=boarding.body.transform;
            Vector3 World(Tread s){var p=t.TransformPoint(s.spot.x,0,s.spot.z);p.y=s.spot.y;return p;}
            var place=World(to);
            if(i==0||time>=to.to){
                // Roll onto the toes just before the next step.
                if(i<steps.Length-1&&steps[i+1].to>steps[i+1].from)
                    pitch=HeelUp*Ease(time,steps[i+1].from-.2f,steps[i+1].from)*Size(place,World(steps[i+1]));
                return place;
            }
            var last=steps[i-1];
            float u=Mathf.InverseLerp(to.from,to.to,time),s=Mathf.SmoothStep(0,1,u);
            var origin=World(last);
            float size=Size(origin,place);
            yaw=Mathf.LerpAngle(last.yaw,to.yaw,s);
            pitch=(HeelUp*(1-u)*(1-u)+22*Mathf.Sin(Mathf.PI*Mathf.Clamp01(u*1.6f))*(1-u)-9*Mathf.Sin(Mathf.PI*u)*u)*size;
            var at=Vector3.Lerp(origin,place,s);
            at.y=Mathf.Lerp(origin.y,place.y,Mathf.SmoothStep(0,1,u*1.5f))+.085f*size*Mathf.Sin(Mathf.PI*u);
            return at;
        }
        const float Ankle=.118f;
        void Leg(Transform foot,Vector3 sole,float yaw,float pitch)
        {
            var shin=foot.parent;var thigh=shin.parent;var toe=foot.GetChild(0);
            var turn=boarding.body.transform.rotation*Quaternion.Euler(0,yaw,0);
            var ankle=Plant(foot,sole,yaw,pitch,out var pose,out float heel);
            var upper=shin.position-thigh.position;var lower=foot.position-shin.position;var leg=ankle-thigh.position;
            float d=Mathf.Clamp(leg.magnitude,.1f,upper.magnitude+lower.magnitude-.002f);
            float along=(upper.sqrMagnitude+d*d-lower.sqrMagnitude)/(2*d);
            var ahead2=Vector3.Slerp(turn*Vector3.forward,body.root.forward,.5f);
            var pole=Vector3.ProjectOnPlane(ahead2,leg).normalized;
            var knee=leg.normalized*along+pole*Mathf.Sqrt(Mathf.Max(0,upper.sqrMagnitude-along*along));
            AimJoint(thigh,upper,knee);
            AimJoint(shin,foot.position-shin.position,thigh.position+leg.normalized*d-shin.position);
            foot.rotation=pose;
            // The toes stay flat while the heel is up.
            toe.localRotation=foot==leftFoot?toesFlat[0]:toesFlat[1];
            if(heel>0)Rotate(toe,turn*Vector3.right,-heel);
        }
        void Rotate(Transform joint,Vector3 axis,float angle){if(joint)joint.rotation=Quaternion.AngleAxis(angle,axis)*joint.rotation;}
        void LookTowards(Vector3 point,float amount)
        {
            if(!head||amount<=0)return;
            var gaze=body.root.InverseTransformPoint(point)-body.root.InverseTransformPoint(head.position);
            float yaw=Mathf.Clamp(Mathf.Atan2(gaze.x,gaze.z)*Mathf.Rad2Deg,-58,58);
            float pitch=Mathf.Clamp(-Mathf.Atan2(gaze.y,new Vector2(gaze.x,gaze.z).magnitude)*Mathf.Rad2Deg,-10,24);
            foreach(var joint in new[]{neck,head}){
                Rotate(joint,body.root.up,yaw*.5f*amount);
                Rotate(joint,Quaternion.AngleAxis(yaw*amount,body.root.up)*body.root.right,pitch*.5f*amount);
            }
        }
        // Everything outside the car. Time runs from the first touch of the handle to
        // the moment Jack starts to sit.
        void DoorPose(float time,float dt)
        {
            var t=boarding.body.transform;var door=Leaf;
            float seat=Ease(time,1.92f,Outside);
            if(seat>0){SeatedPose(boarding,Seated);Keep();}
            var left=Footfall(leftSteps,time,out float leftYaw,out float leftPitch);
            var right=Footfall(rightSteps,time,out float rightYaw,out float rightPitch);
            var ground=t.TransformPoint(hipX.Evaluate(time),0,hipZ.Evaluate(time));
            float support=Mathf.Min(left.y,right.y);
            footing=!stepping?support:Mathf.MoveTowards(footing,support,dt*1.1f);stepping=true;
            ground.y=footing;
            // Taking the car: lean in, haul back, straighten up.
            float lean=Ease(tug,.16f,.56f)*(1-Ease(tug,1.3f,1.95f)),haul=Ease(tug,.68f,1.25f)*(1-Ease(tug,1.55f,PullTime));
            float swing=30*lean-26*haul;
            ground+=t.rotation*Quaternion.Euler(0,turning.Evaluate(time)+swing,0)*new Vector3(0,0,-.03f*lean-.17f*haul);
            now.place.SetPositionAndRotation(ground,t.rotation*Quaternion.Euler(0,turning.Evaluate(time)+swing,0));
            body.root.localScale=Vector3.one;body.root.localPosition=Vector3.zero;body.root.localRotation=Quaternion.identity;
            body.clip=now.idle;Sample(body);
            if(!leaving&&time<.26f&&walkIn!=null)MixIn(1-Ease(time,0,.26f));

            // Hinge at the hips, keep the chin up, let the knees give a little.
            float bend=bending.Evaluate(time)+13*lean-9*haul;
            var side=body.root.right;
            body.hips.position-=Vector3.up*dipping.Evaluate(time)+body.root.forward*(bend*.0032f);
            Rotate(body.hips,side,bend*.42f);Rotate(leftFoot,side,-bend*.42f);Rotate(rightFoot,side,-bend*.42f);Rotate(spine,side,bend*.33f);Rotate(chest,side,bend*.25f);
            Rotate(neck,side,-bend*.6f);
            // Arms hang from the shoulders, whatever the back does.
            Rotate(arms[0,0],side,-bend*.9f);Rotate(arms[1,0],side,-bend*1.05f);
            float reach=Ease(time,.1f,.44f)*(1-Ease(time,.98f,1.14f));
            float push=Ease(time,1.02f,1.24f)*(1-Ease(time,1.56f,1.78f))*(1-Ease(tug,0,.24f));
            Rotate(chest,body.root.up,15*reach+6*push);

            // A long stride needs a lower pelvis, never a stretched leg.
            float drop=0;
            foreach(var (foot,sole,yaw,pitch) in new[]{(leftFoot,left,leftYaw,leftPitch),(rightFoot,right,rightYaw,rightPitch)}){
                var hip=foot.parent.parent.position;var gap=Plant(foot,sole,yaw,pitch,out _,out _)-hip;
                float across=new Vector2(gap.x,gap.z).magnitude,full=legLength-.012f;
                float over=-gap.y-Mathf.Sqrt(Mathf.Max(.09f,full*full-across*across));
                drop=Mathf.Max(drop,over);
            }
            body.hips.position-=Vector3.up*drop;

            var look=Vector3.Lerp(door.TransformPoint(OuterPull),door.TransformPoint(Edge),Ease(time,.95f,1.2f));
            look=Vector3.Lerp(look,t.TransformPoint(-.7f,.35f,.0f),Ease(time,1.45f,1.8f));
            if(victim!=null)look=Vector3.Lerp(look,victim.b.head.position,lean);
            LookTowards(look,Ease(time,0,.25f)*(1-Ease(time,1.75f,2.2f)));

            Grasp(false,reach,Ease(time,.36f,.5f)*(1-Ease(time,.96f,1.04f)));
            Shove(push,Ease(time,1.16f,1.28f)*(1-Ease(time,1.52f,1.62f)));
            Collar(Ease(tug,.2f,.58f)*(1-Ease(tug,1.2f,1.46f)),Ease(tug,.5f,.64f)*(1-Ease(tug,1.14f,1.26f)));
            if(seat>0)Mix(seat);
            Leg(leftFoot,left,leftYaw,leftPitch);Leg(rightFoot,right,rightYaw,rightPitch);
            Shade(ground,1);
        }
        // The blob shadow stays under him until he is over the sill.
        void Shade(Vector3 under,float size)
        {
            var shade=body.root.GetChild(0);
            shade.gameObject.SetActive(size>.02f);
            shade.position=new Vector3(under.x,under.y+shadowPlace.y,under.z);
            shade.localScale=shadowScale*size;
        }
        void RestoreShadow()
        {
            var shade=body.root.GetChild(0);
            shade.gameObject.SetActive(true);shade.localPosition=shadowPlace;shade.localScale=shadowScale;
        }
        void MixIn(float amount)
        {
            for(int i=0;i<joints.Length;i++)
                if(joints[i]!=body.hips)joints[i].localRotation=Quaternion.Slerp(joints[i].localRotation,walkIn[i],amount);
        }

        // The last frame of the walk stays in walkIn, so the first step grows out of it.
    }
}
