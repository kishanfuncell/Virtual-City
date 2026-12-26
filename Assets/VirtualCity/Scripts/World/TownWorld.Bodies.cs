using System.Collections.Generic;
using UnityEngine;

namespace VirtualCity
{
    // The joints that sitting, steering and door work need. Jack has one, so has everybody
    // who can sit behind a wheel.
    public sealed partial class TownWorld
    {
        sealed class Limbs
        {
            public Figure f;
            public Transform left,right,spine,chest,neck,head;
            public readonly Transform[,] arms=new Transform[2,3];
            public readonly Transform[,,] digits=new Transform[2,5,3];
            public readonly Transform[] clavicle=new Transform[2];
            // The seated clip leaves on the passenger side. Each joint takes the reflected
            // pose of its opposite number, so nobody is ever turned inside out.
            public Transform[] joints;
            public int[] mate;
            public Quaternion[] offset,turned;
            public Vector3[] moved;
            // The seated axis of the clip against this body, and its pelvis in the seat.
            public Quaternion alignment;
            public Vector3 seat;
            public Renderer[] skins;
            public float roof;
        }
        static readonly string[] Fingers={"index","middle","ring","pinky","thumb"};
        static Quaternion Reflect(Quaternion q)=>new(q.x,-q.y,-q.z,q.w);
        Limbs Bind(Figure f)
        {
            var b=new Limbs{f=f,skins=f.rig.GetComponentsInChildren<Renderer>(true)};
            var list=new List<Transform>();
            foreach(var t in f.hips.GetComponentsInChildren<Transform>(true)){
                var n=t.name;
                if(n.EndsWith(".l")||n.EndsWith(".r")||n.EndsWith(".x"))list.Add(t);
                switch(n){
                    case "foot.l":b.left=t;break;
                    case "foot.r":b.right=t;break;
                    case "spine_01.x":b.spine=t;break;
                    case "spine_03.x":b.chest=t;break;
                    case "neck.x":b.neck=t;break;
                    case "head.x":b.head=t;break;
                }
                for(int h=0;h<2;h++){
                    var side=h==0?".l":".r";
                    if(n=="shoulder"+side)b.clavicle[h]=t;
                    if(n=="arm_stretch"+side)b.arms[h,0]=t;
                    if(n=="forearm_stretch"+side)b.arms[h,1]=t;
                    if(n=="hand"+side)b.arms[h,2]=t;
                    for(int g=0;g<5;g++)for(int j=0;j<3;j++)if(n==Fingers[g]+(j+1)+side)b.digits[h,g,j]=t;
                }
            }
            var joints=b.joints=list.ToArray();
            b.mate=new int[joints.Length];b.offset=new Quaternion[joints.Length];
            b.turned=new Quaternion[joints.Length];b.moved=new Vector3[joints.Length];
            var rest=new Dictionary<Transform,Quaternion>();
            foreach(var skin in f.rig.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
                if(!skin.sharedMesh)continue;
                var binds=skin.sharedMesh.bindposes;var parts=skin.bones;
                for(int i=0;i<parts.Length&&i<binds.Length;i++)
                    if(parts[i]&&!rest.ContainsKey(parts[i]))rest[parts[i]]=binds[i].inverse.rotation;
            }
            for(int i=0;i<joints.Length;i++){
                var name=joints[i].name;
                var other=name.EndsWith(".l")?name.Substring(0,name.Length-1)+"r":name.EndsWith(".r")?name.Substring(0,name.Length-1)+"l":name;
                b.mate[i]=System.Array.FindIndex(joints,x=>x.name==other);
                if(b.mate[i]<0)b.mate[i]=i;
                b.offset[i]=rest.TryGetValue(joints[i],out var own)&&rest.TryGetValue(joints[b.mate[i]],out var opposite)
                    ?Quaternion.Inverse(Reflect(opposite))*own:Quaternion.identity;
            }
            f.rig.localPosition=Vector3.zero;
            // That clip is a man's. A woman has one bone less in her back, so it does not know her arms and head.
            if(!b.chest)f.pose.Under(Resources.Load<TownActor>(TownActor.Key(f.id)).idle);
            f.pose.At(clips.carExit,0);
            var ahead=f.root.InverseTransformDirection((b.left.position+b.right.position)*.5f-f.hips.position);
            ahead.y=0;
            b.alignment=Quaternion.Inverse(Quaternion.LookRotation(ahead));
            b.seat=b.alignment*f.root.InverseTransformPoint(f.hips.position);
            Sample(f);
            return b;
        }
        void SampleSeat(Limbs b,float phase)
        {
            var r=b.f.root;var joints=b.joints;
            r.localScale=Vector3.one;
            b.f.rig.localPosition=Vector3.zero;
            b.f.pose.At(clips.carExit,phase*(clips.carExit.length-.002f));
            var back=Quaternion.Inverse(r.rotation);
            for(int i=0;i<joints.Length;i++){
                var p=r.InverseTransformPoint(joints[i].position);p.x=-p.x;
                b.moved[i]=p;b.turned[i]=Reflect(back*joints[i].rotation);
            }
            for(int i=0;i<joints.Length;i++)
                joints[i].SetPositionAndRotation(r.TransformPoint(b.moved[b.mate[i]]),r.rotation*b.turned[b.mate[i]]*b.offset[i]);
        }
        // The roof of a car keeps the sun off whoever sits under it.
        static readonly int Roof=Shader.PropertyToID("_Roof");
        static void Under(Limbs b,float roof)
        {
            if(b.roof==roof)return;
            b.roof=roof;tints??=new MaterialPropertyBlock();tints.Clear();tints.SetFloat(Roof,roof);
            foreach(var skin in b.skins)if(skin)skin.SetPropertyBlock(tints);
        }
        // Sits at phase 0, stands beside the car at 1. step is where he puts his feet.
        Vector3 Sit(Limbs b,Coupe car,float phase,Vector3 step)
        {
            var t=car.body.transform;
            b.f.root.rotation=t.rotation*Quaternion.Inverse(b.alignment);
            SampleSeat(b,phase);
            Vector3 pelvis=b.alignment*b.f.root.InverseTransformPoint(b.f.hips.position);
            // Keys sampled from the 90-frame source. Travel is separate from the rig's
            // root curves because Unity may strip horizontal displacement on import.
            float u=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.12f,.76f,phase));
            var seat=t.TransformPoint(seatPoint);
            var hip=Vector3.Lerp(seat,step,u);
            hip.y=seat.y+(pelvis.y-b.seat.y)+Mathf.SmoothStep(0,1,u)*(step.y+b.seat.y-seat.y);
            b.f.root.position+=hip-b.f.hips.position;
            Under(b,Brow(car.kind.body)==Vector3.zero?0:1-u);
            ClearSill(car,b.left,phase,true,step);
            ClearSill(car,b.right,phase,false,step);
            return hip;
        }
    }
}
