using System.Collections.Generic;
using UnityEngine;

namespace VirtualCity
{
    // The shared clips were made for one slim body. Each of the six keeps arms and hands
    // outside his own, and a clip never cuts in from another pose.
    public sealed partial class TownWorld
    {
        // One slice of a standing body: height, half width, how far it goes back and
        // forward of the spine, metres.
        readonly struct Slice
        {
            public readonly float y,wide,back,front;
            public Slice(float y,float wide,float back,float front){this.y=y;this.wide=wide;this.back=back;this.front=front;}
        }
        // Measured on each of the six in the clothes they wear here: Cookie, Elena, Rachel,
        // Vik, Chen, Sofia. girth is the thickness of the arms, Cookie being 1.
        // Then the six of Neon Bay: Viktor, Mia, Dino, Harris, Rodriguez, Santos.
        static readonly int[] measured={0,1,2,3,4,5,6,27,10,26,17,16};
        static readonly float[] girth={1,.5f,.5f,.95f,.8f,.5f,1,.5f,.95f,.85f,.9f,.95f};
        static readonly Slice[][] builds={
            new Slice[]{new(.50f,.285f,.150f,.200f),new(.70f,.300f,.150f,.205f),new(.86f,.300f,.180f,.215f),new(.97f,.302f,.215f,.275f),
                new(1.12f,.302f,.225f,.330f),new(1.22f,.298f,.220f,.340f),new(1.32f,.280f,.205f,.300f),new(1.42f,.225f,.190f,.230f)},
            new Slice[]{new(.69f,.174f,.114f,.123f),new(.78f,.169f,.101f,.114f),new(.87f,.165f,.114f,.102f),new(.96f,.157f,.113f,.102f),
                new(1.05f,.137f,.066f,.099f),new(1.14f,.141f,.048f,.119f),new(1.23f,.152f,.069f,.134f),new(1.32f,.147f,.073f,.118f)},
            new Slice[]{new(.72f,.170f,.066f,.125f),new(.82f,.176f,.070f,.110f),new(.91f,.169f,.107f,.101f),new(1.01f,.195f,.103f,.120f),
                new(1.10f,.167f,.073f,.107f),new(1.20f,.148f,.045f,.131f),new(1.29f,.158f,.062f,.156f),new(1.39f,.145f,.105f,.123f)},
            new Slice[]{new(.74f,.287f,.095f,.170f),new(.84f,.274f,.117f,.169f),new(.94f,.252f,.172f,.177f),new(1.04f,.238f,.174f,.193f),
                new(1.13f,.218f,.159f,.202f),new(1.23f,.225f,.140f,.195f),new(1.33f,.233f,.148f,.199f),new(1.43f,.274f,.153f,.207f)},
            new Slice[]{new(.67f,.255f,.092f,.161f),new(.77f,.238f,.122f,.161f),new(.88f,.211f,.154f,.178f),new(.98f,.196f,.148f,.173f),
                new(1.08f,.198f,.139f,.169f),new(1.18f,.212f,.141f,.168f),new(1.28f,.226f,.143f,.167f),new(1.39f,.200f,.138f,.153f)},
            new Slice[]{new(.72f,.171f,.071f,.150f),new(.82f,.185f,.100f,.148f),new(.91f,.187f,.132f,.129f),new(1.00f,.181f,.129f,.119f),
                new(1.09f,.145f,.084f,.114f),new(1.18f,.143f,.095f,.115f),new(1.27f,.214f,.152f,.144f),new(1.37f,.195f,.148f,.134f)},
            new Slice[]{new(.79f,.240f,.075f,.150f),new(.90f,.214f,.136f,.166f),new(1.00f,.196f,.150f,.165f),new(1.11f,.184f,.114f,.159f),
                new(1.21f,.179f,.101f,.175f),new(1.31f,.169f,.110f,.175f),new(1.42f,.206f,.117f,.173f),new(1.52f,.211f,.116f,.152f)},
            new Slice[]{new(.70f,.170f,.068f,.123f),new(.79f,.177f,.083f,.106f),new(.89f,.174f,.115f,.103f),new(.98f,.165f,.101f,.133f),
                new(1.07f,.155f,.075f,.149f),new(1.16f,.132f,.063f,.162f),new(1.25f,.149f,.078f,.175f),new(1.35f,.159f,.076f,.118f)},
            new Slice[]{new(.79f,.237f,.074f,.143f),new(.90f,.215f,.107f,.137f),new(1.00f,.195f,.135f,.146f),new(1.11f,.173f,.114f,.145f),
                new(1.21f,.189f,.140f,.164f),new(1.31f,.188f,.146f,.168f),new(1.42f,.220f,.148f,.166f),new(1.52f,.214f,.130f,.139f)},
            new Slice[]{new(.75f,.230f,.081f,.138f),new(.85f,.205f,.091f,.129f),new(.95f,.185f,.107f,.124f),new(1.05f,.163f,.100f,.148f),
                new(1.15f,.150f,.081f,.150f),new(1.25f,.161f,.098f,.159f),new(1.35f,.211f,.120f,.152f),new(1.45f,.208f,.119f,.125f)},
            new Slice[]{new(.79f,.251f,.091f,.146f),new(.90f,.221f,.121f,.142f),new(1.00f,.205f,.161f,.156f),new(1.11f,.204f,.167f,.150f),
                new(1.21f,.186f,.160f,.153f),new(1.31f,.198f,.145f,.162f),new(1.42f,.217f,.141f,.162f),new(1.52f,.222f,.131f,.141f)},
            new Slice[]{new(.79f,.237f,.074f,.143f),new(.90f,.215f,.134f,.137f),new(1.00f,.201f,.135f,.155f),new(1.11f,.185f,.115f,.151f),
                new(1.21f,.189f,.140f,.163f),new(1.31f,.197f,.148f,.170f),new(1.42f,.214f,.146f,.174f),new(1.52f,.217f,.137f,.155f)}
        };
        sealed class Manner
        {
            public readonly Transform[] joints;
            public readonly Quaternion[] held;
            public readonly Transform[,] arm=new Transform[2,4];
            public Transform chest;
            public AnimationClip clip;
            public float fade;
            public Vector3 lean;
            public bool stood;
            public Manner(Transform rig)
            {
                var all=new List<Transform>();
                foreach(var t in rig.GetComponentsInChildren<Transform>(true)){
                    if(t.childCount>0)all.Add(t);
                    // The women's rig has one spine joint fewer. The upper one comes later.
                    if(t.name=="spine_02.x" || t.name=="spine_03.x")chest=t;
                    for(int h=0;h<2;h++){
                        var side=h==0?".l":".r";
                        if(t.name=="arm_stretch"+side)arm[h,0]=t;
                        if(t.name=="forearm_stretch"+side)arm[h,1]=t;
                        if(t.name=="hand"+side)arm[h,2]=t;
                        if(t.name=="middle1"+side)arm[h,3]=t;
                    }
                }
                joints=all.ToArray();held=new Quaternion[joints.Length];
            }
        }
        readonly Manner[] manners=new Manner[6];
        const float Settle=.32f;

        // Plays a clip on one of the six, easing out of whatever he was doing before.
        void Perform(int i,AnimationClip clip,float dt)
        {
            var host=hosts[i];
            var m=manners[i]??=new Manner(host.rig);
            if(m.clip!=clip){
                if(m.clip){
                    for(int j=0;j<m.joints.Length;j++)m.held[j]=m.joints[j].localRotation;
                    m.fade=1;
                    // A gesture starts from its first frame, with the hands down.
                    host.phase=-clock*host.stepRate;
                }
                m.clip=host.clip=clip;
            }
            Sample(host);
            ClearBody(host,m);
            if(m.fade<=0)return;
            float w=Mathf.SmoothStep(0,1,m.fade);
            for(int j=0;j<m.joints.Length;j++)m.joints[j].localRotation=Quaternion.Slerp(m.joints[j].localRotation,m.held[j],w);
            m.fade-=dt/Settle;
            ClearBody(host,m);
        }

        // Swings each arm out at the shoulder and elbow until it is clear of the body.
        // The forearm keeps its direction, so a gesture still reads the same.
        void ClearBody(Figure f,Manner m)
        {
            int build=System.Array.IndexOf(measured,f.id);
            if(!m.chest || build<0)return;
            var shape=builds[build];float size=girth[build],low=shape[0].y,high=shape[^1].y;
            var root=f.root;
            Vector3 Local(Transform t)=>root.InverseTransformPoint(t.position);
            var pelvis=Local(f.hips);var chest=Local(m.chest);
            // The slices were measured standing: follow only what he leans beyond that.
            if(!m.stood){m.stood=true;m.lean=chest-pelvis;}
            chest-=new Vector3(m.lean.x,0,m.lean.z);
            Vector3 Push(Vector3 p,float thick)
            {
                int k=1;while(k<shape.Length-1&&p.y>shape[k].y)k++;
                var a=shape[k-1];var b=shape[k];float u=Mathf.InverseLerp(a.y,b.y,p.y);
                // The slices lean with the spine.
                var spot=Vector3.LerpUnclamped(pelvis,chest,Mathf.Clamp(Mathf.InverseLerp(pelvis.y,chest.y,p.y),0,1));
                float x=p.x-spot.x,z=p.z-spot.z;
                float wide=Mathf.Lerp(a.wide,b.wide,u),deep=z<0?Mathf.Lerp(a.back,b.back,u):Mathf.Lerp(a.front,b.front,u);
                float r=Mathf.Sqrt(x*x+z*z);if(r<.01f)return Vector3.zero;
                float n=Mathf.Pow(Mathf.Pow(Mathf.Abs(x)/wide,2.5f)+Mathf.Pow(Mathf.Abs(z)/deep,2.5f),.4f);
                float over=r/n+thick-r;
                // Soft contact: starts a little early and never snaps.
                float soft=.03f*size;
                over=over<-soft?0:over<soft?(over+soft)*(over+soft)/(4*soft):over;
                over*=Mathf.SmoothStep(0,1,Mathf.InverseLerp(low-.10f,low+.02f,p.y))*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(high-.12f,high+.02f,p.y)));
                return new Vector3(x,0,z)*(over/r);
            }
            for(int h=0;h<2;h++){
                var upper=m.arm[h,0];var fore=m.arm[h,1];var hand=m.arm[h,2];var knuckle=m.arm[h,3];
                if(!upper||!fore||!hand)continue;
                for(int pass=0;pass<3;pass++){
                    var s=Local(upper);var e=Local(fore);var w=Local(hand);var g=knuckle?Local(knuckle):w;
                    float l1=(e-s).magnitude,l2=(w-e).magnitude;
                    var elbow=e;
                    for(int i=0;i<3;i++)elbow=s+(elbow+Push(elbow,.062f*size)-s).normalized*l1;
                    var wrist=elbow+(w-e);
                    for(int i=0;i<3;i++){
                        var tip=g+(g-w)*.9f;var move=Vector3.zero;
                        void Test(Vector3 p,float thick,float lever){var v=Push(p,thick)*lever;if(v.sqrMagnitude>move.sqrMagnitude)move=v;}
                        Test(Vector3.Lerp(elbow,wrist,.5f),.056f*size,1.6f);
                        Test(wrist,.042f*size,1);Test(wrist+g-w,.040f*size,.9f);Test(wrist+tip-w,.022f*size,.8f);
                        wrist=elbow+(wrist+move-elbow).normalized*l2;
                    }
                    AimJoint(upper,fore.position-upper.position,root.TransformVector(elbow-s));
                    AimJoint(fore,hand.position-fore.position,root.TransformPoint(wrist)-fore.position);
                }
            }
        }
    }
}
