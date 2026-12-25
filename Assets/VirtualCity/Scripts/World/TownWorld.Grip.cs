using UnityEngine;

namespace VirtualCity
{
    public sealed partial class TownWorld
    {
        // DriverDoor is authored in hinge space in Tools/Township/mercer_gt.py.
        static readonly Vector3 OuterPull = new(-.14f,.46f,-1.285f);
        static readonly Vector3 InnerPull = new(.183f,.45f,-.49f);
        static readonly Vector3 Edge = new(.075f,.595f,-1.43f);
        // Steering rim: centre, the driver's side of its plane and its top.
        static readonly Vector3 RimCentre = new(-.42f,.595f,.438f);
        static readonly Vector3 RimFace = new(0,.2276f,-.9738f);
        static readonly Vector3 RimTop = new(0,.9738f,.2276f);
        const float RimRadius=.187f;

        static void AimJoint(Transform joint,Vector3 current,Vector3 goal,float mix=1)
        {
            var p=joint.parent;
            var delta=Quaternion.FromToRotation(p.InverseTransformVector(current),p.InverseTransformVector(goal));
            joint.localRotation=Quaternion.Slerp(Quaternion.identity,delta,mix)*joint.localRotation;
        }

        // A closed hand: where the wrist goes, which way the knuckles and the index
        // side point, and the direction of each phalanx once it is wrapped.
        struct Hold
        {
            public Vector3 wrist,along,index,pole;
            public Vector3 near,middle,tip,thumbNear,thumbMiddle,thumbTip;
        }
        static Vector3 Elbow(Vector3 a,Vector3 wrist,float l1,float l2,Vector3 pole)
        {
            var v=wrist-a;float d=Mathf.Clamp(v.magnitude,.04f,l1+l2-.002f),along=(l1*l1+d*d-l2*l2)/(2*d);
            return a+v.normalized*along+Vector3.ProjectOnPlane(pole,v).normalized*Mathf.Sqrt(Mathf.Max(0,l1*l1-along*along));
        }
        void Take(int h,in Hold hold,float reach,float curl)=>Take(self,h,hold,reach,curl);
        static void Take(Limbs body,int h,in Hold hold,float reach,float curl)
        {
            var arms=body.arms;var digits=body.digits;
            var a=arms[h,0];var b=arms[h,1];var hand=arms[h,2];
            if(reach<=0||!a||!b||!hand)return;
            float l1=Vector3.Distance(a.position,b.position),l2=Vector3.Distance(b.position,hand.position);
            var v=Vector3.Lerp(hand.position,hold.wrist,reach)-a.position;
            var elbow=Elbow(a.position,a.position+v,l1,l2,Vector3.Slerp((b.position-a.position).normalized,hold.pole.normalized,reach));
            AimJoint(a,b.position-a.position,elbow-a.position);
            AimJoint(b,hand.position-b.position,a.position+v-b.position);
            if(!digits[h,0,0]||!digits[h,3,0])return;

            // Register the knuckle row before curling the phalanges.
            var knuckles=(digits[h,0,0].position+digits[h,3,0].position)*.5f;
            var parent=hand.parent;
            Quaternion Frame(Vector3 length,Vector3 width)=>Quaternion.LookRotation(
                parent.InverseTransformVector(length),parent.InverseTransformVector(width));
            var actual=Frame(knuckles-hand.position,digits[h,0,0].position-digits[h,3,0].position);
            var wanted=Frame(hold.along,hold.index);
            hand.localRotation=Quaternion.Slerp(Quaternion.identity,wanted*Quaternion.Inverse(actual),reach)*hand.localRotation;
            for(int f=0;f<5;f++){
                var first=digits[h,f,0];var mid=digits[h,f,1];var last=digits[h,f,2];
                if(!first||!mid||!last)continue;
                bool thumb=f==4;
                AimJoint(first,mid.position-first.position,thumb?hold.thumbNear:hold.near,Mathf.Max(curl,reach*.35f));
                AimJoint(mid,last.position-mid.position,thumb?hold.thumbMiddle:hold.middle,curl);
                AimJoint(last,last.position-mid.position,thumb?hold.thumbTip:hold.tip,curl);
            }
        }
        // Bring the shoulder into range before bending the elbow. Never stretch the
        // skeleton to bridge a gap or change the proportions of the outfit.
        void Stretch(int h,Vector3 wrist,float reach,float spineLimit,float maxShift)
        {
            var a=arms[h,0];var b=arms[h,1];var hand=arms[h,2];
            float length=Vector3.Distance(a.position,b.position)+Vector3.Distance(b.position,hand.position);
            for(int i=0;i<3;i++){
                float gap=Vector3.Distance(wrist,a.position)-length+.03f;
                if(gap<.001f)break;
                var arm=a.position-spine.position;
                float turn=Vector3.Angle(arm,wrist-spine.position);
                AimJoint(spine,arm,wrist-spine.position,reach*Mathf.Clamp01(Mathf.Min(spineLimit,gap*125)/Mathf.Max(turn,.01f)));
            }
            // Protract the clavicle, then transfer the remaining weight at the hips.
            if(clavicle[h]&&a.IsChildOf(clavicle[h])){
                var arm=a.position-clavicle[h].position;
                float gap=Vector3.Distance(a.position,wrist)-length+.014f;
                float angle=Vector3.Angle(arm,wrist-clavicle[h].position);
                AimJoint(clavicle[h],arm,wrist-clavicle[h].position,reach*Mathf.Clamp01(Mathf.Min(24,gap*475)/Mathf.Max(.01f,angle)));
            }
            var lean=wrist-a.position;
            float residual=Mathf.Clamp(lean.magnitude-length+.012f,0,maxShift)*reach;
            if(residual>0)body.hips.position+=lean.normalized*residual;
        }

        // Overhand grip on a door pull. Always the left hand, on both sides.
        void Grasp(bool inside,float reach,float curl)
        {
            if(reach<=0||!spine)return;
            var door=Leaf;var car=boarding.body.transform;
            var bar=door.TransformPoint(inside?InnerPull:OuterPull);
            var side=door.right*(inside?1:-1);var up=door.up;var index=door.forward*(inside?1:-1);
            var hold=new Hold{
                wrist=bar+side*(.079f+.063f*(1-curl))+up*(.095f+.035f*(1-curl)),
                along=-side*.83f-up*.62f,index=index,
                pole=inside?-up*.76f-car.forward*.55f-car.right*.37f:-up*.55f-car.forward*.55f-car.right*.45f,
                near=-up-side*.51f,middle=-up*.90f+side,tip=side+up*.16f,
                thumbNear=-up*.8f+side*.12f+index*.62f,thumbMiddle=-side*.75f-up*.55f+index*.25f,thumbTip=-side*.9f+up*.2f
            };
            Stretch(0,hold.wrist,reach,inside?13:6,inside?.102f:.06f);
            Take(0,hold,reach,curl);
        }
        // Fingers over the rear corner of the door, heel of the hand behind it.
        void Shove(float reach,float curl)
        {
            if(reach<=0||!spine)return;
            var door=Leaf;var car=boarding.body.transform;
            var top=door.TransformPoint(Edge);
            var outward=-door.right;var up=door.up;
            var hold=new Hold{
                wrist=top-outward*(.095f+.03f*(1-curl))+up*(.062f+.05f*(1-curl)),
                along=outward*.93f-up*.12f,index=door.forward,
                pole=-up*.7f-car.right*.5f-car.forward*.35f,
                near=outward*.8f-up*.55f,middle=-up+outward*.12f,tip=-up-outward*.25f,
                thumbNear=door.forward*.85f+outward*.3f-up*.3f,thumbMiddle=door.forward*.6f-up*.7f,thumbTip=-up+door.forward*.3f
            };
            Stretch(0,hold.wrist,reach,6,.05f);
            Take(0,hold,reach,curl);
        }
        // Ten to two: the hands hold the rim just above the spokes and go round with it. Each turns about
        // the rim until it lies in line with its forearm, as far as a wrist likes to bend, and the
        // fingers close on what they touch.
        const float Tube=.0162f,Above=21,Palmar=.100f;      // the rim's thickness, degrees over the spoke, from the wrist to the middle of the grip
        static void HoldWheel(Limbs b,Coupe car,int h,float weight)
        {
            var fore=b.arms[h,1];var hand=b.arms[h,2];if(weight<=0||!hand)return;
            var relaxed=hand.localRotation;
            Take(b,h,OnRim(b,car,h),weight,0);
            // The forearm follows the hand round by half, or the wrist looks wrung.
            var axis=(hand.position-fore.position).normalized;var own=fore.InverseTransformDirection(axis);
            var d=hand.localRotation*Quaternion.Inverse(relaxed);var held=hand.rotation;
            float roll=Mathf.DeltaAngle(0,2*Mathf.Rad2Deg*Mathf.Atan2(d.x*own.x+d.y*own.y+d.z*own.z,d.w));
            fore.rotation=Quaternion.AngleAxis(roll*.5f,axis)*fore.rotation;hand.rotation=held;
            Close(b,h,Rim(car),false,Mathf.InverseLerp(.7f,1,weight));
        }
        static Shape Rim(Coupe car)=>Shape.Ring(car.body.transform.TransformPoint(RimCentre),car.body.transform.TransformDirection(RimFace),RimRadius,Tube);
        static Hold OnRim(Limbs b,Coupe car,int h)
        {
            var t=car.body.transform;var arms=b.arms;var digits=b.digits;float side=h==0?-1:1;
            var out0=Quaternion.AngleAxis(car.twist-side*Above,RimFace)*new Vector3(side,0,0);
            var rim=t.TransformPoint(RimCentre+out0*RimRadius);
            Vector3 away=t.TransformDirection(out0),face=t.TransformDirection(RimFace),up=Vector3.Cross(away,face)*side;
            var a=arms[h,0].position;var wrist=arms[h,2].position;
            float l1=Vector3.Distance(a,arms[h,1].position),l2=Vector3.Distance(arms[h,1].position,wrist);
            float k=digits[h,0,0]&&digits[h,3,0]?Vector3.Distance((digits[h,0,0].position+digits[h,3,0].position)*.5f,wrist)/Reached:1;
            // The higher the hand, the further the elbow goes out.
            var hold=new Hold{wrist=rim+face*.09f,pole=-t.up+t.right*side*(.42f+.4f*Mathf.Max(0,Vector3.Dot(away,t.up)))};
            for(int i=0;i<4;i++){
                var fore=(hold.wrist-Elbow(a,hold.wrist,l1,l2,hold.pole)).normalized;
                float roll=Mathf.Clamp(Mathf.Atan2(Vector3.Dot(fore,away),-Vector3.Dot(fore,face))*Mathf.Rad2Deg+12,-25,55)*Mathf.Deg2Rad;
                float tilt=Mathf.Clamp(Mathf.Asin(Mathf.Clamp(Vector3.Dot(fore,up),-1,1))*.6f,-.26f,.35f);
                Vector3 ahead=away*Mathf.Sin(roll)-face*Mathf.Cos(roll),back=away*Mathf.Cos(roll)+face*Mathf.Sin(roll);
                hold.along=ahead*Mathf.Cos(tilt)+up*Mathf.Sin(tilt);hold.index=up*Mathf.Cos(tilt)-ahead*Mathf.Sin(tilt);
                hold.wrist=rim+back*(Skin*k+Tube)-hold.along*(Palmar*k);
            }
            hold.near=hold.middle=hold.tip=hold.thumbNear=hold.thumbMiddle=hold.thumbTip=hold.along;
            return hold;
        }
        // At the wheel. The seated clip leans back with its feet drawn in: bring the shoulders forward
        // until both hands reach the rim with the elbows bent, and stretch the legs under the column.
        static void DrivePose(Limbs b,Coupe car,float weight)
        {
            if(weight<=0||!b.spine||!b.chest)return;
            var t=car.body.transform;var arms=b.arms;
            float Short(int h)
            {
                float arm=Vector3.Distance(arms[h,0].position,arms[h,1].position)+Vector3.Distance(arms[h,1].position,arms[h,2].position);
                return Vector3.Distance(OnRim(b,car,h).wrist,arms[h,0].position)-arm*.95f;
            }
            float lean=0,turn=0;
            for(int i=0;i<4;i++){
                float l=Short(0),r=Short(1);
                float bow=Mathf.Clamp(lean+Mathf.Max(0,Mathf.Max(l,r)*.7f+Mathf.Min(l,r)*.3f)*150,0,15)-lean;
                float twist=Mathf.Clamp(turn+(l-r)*110,-9,9)-turn;
                b.spine.rotation=Quaternion.AngleAxis(bow*weight,t.right)*b.spine.rotation;
                b.chest.rotation=Quaternion.AngleAxis(twist*weight,t.up)*b.chest.rotation;
                lean+=bow;turn+=twist;
            }
            for(int h=0;h<2;h++){
                var bone=b.clavicle[h];if(!bone||!arms[h,0].IsChildOf(bone))continue;
                var goal=OnRim(b,car,h).wrist-bone.position;var arm=arms[h,0].position-bone.position;
                AimJoint(bone,arm,goal,weight*Mathf.Clamp01(Mathf.Min(16,Mathf.Max(0,Short(h))*420)/Mathf.Max(1,Vector3.Angle(arm,goal))));
            }
            if(b.neck)b.neck.rotation=Quaternion.AngleAxis(-lean*weight,t.right)*Quaternion.AngleAxis(-turn*weight,t.up)*b.neck.rotation;
            Pedal(b.left,t,new Vector3(-.535f,car.sole+.125f,.55f),-.35f,weight);
            Pedal(b.right,t,new Vector3(-.315f,car.sole+.125f,.55f),.35f,weight);
        }
        static void Pedal(Transform foot,Transform t,Vector3 ankle,float splay,float weight)
        {
            var calf=foot.parent;var thigh=calf.parent;var sole=foot.rotation;
            float top=Vector3.Distance(thigh.position,calf.position),low=Vector3.Distance(calf.position,foot.position);
            var v=Vector3.Lerp(foot.position,t.TransformPoint(ankle),weight)-thigh.position;
            float d=Mathf.Clamp(v.magnitude,.1f,top+low-.006f),along=(top*top+d*d-low*low)/(2*d);
            var pole=Vector3.ProjectOnPlane(Vector3.Slerp((calf.position-thigh.position).normalized,(t.up+t.right*splay).normalized,weight),v).normalized;
            var knee=v.normalized*along+pole*Mathf.Sqrt(Mathf.Max(0,top*top-along*along));
            AimJoint(thigh,calf.position-thigh.position,knee);
            AimJoint(calf,foot.position-calf.position,thigh.position+v.normalized*d-calf.position);
            foot.rotation=Quaternion.AngleAxis(-24*weight,t.right)*sole;
        }
    }
}
