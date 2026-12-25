using System.Collections.Generic;
using UnityEngine;

namespace VirtualCity
{
    // Whoever is getting into a car or out of it: Jack at the driver's door, a passenger at
    // the other one. TownWorld.Boarding and TownWorld.Door move `now`. They only know the
    // driver's side; for a passenger every point is taken across the middle of the car first,
    // and the finished pose is taken back (Cross).
    public sealed partial class TownWorld
    {
        sealed class Boarder
        {
            public Limbs b;
            public Transform place;             // stands on the ground, the figure hangs from it
            public AnimationClip idle,walk;
            public bool right;                  // by the passenger's door
            public Coupe boarding;
            public bool leaving,planned,stepping;
            public float elapsed,approach,wayLength,lastOuter,outerNow,flung,tug,footing,legLength;
            public Vector3 doorstep,waiting,heldHips,shadowScale,shadowPlace;
            public Vector2 ballRest;
            public Quaternion[] heldTurn,walkIn;
            public readonly Quaternion[] toesFlat=new Quaternion[2];
            public readonly List<Vector3> way=new();
            public readonly Tread[] leftSteps=(Tread[])LeftPlan.Clone(),rightSteps=(Tread[])RightPlan.Clone();
        }
        Boarder me,now;
        ref Coupe boarding=>ref now.boarding;
        ref bool leaving=>ref now.leaving;
        ref bool planned=>ref now.planned;
        ref bool stepping=>ref now.stepping;
        ref float elapsed=>ref now.elapsed;
        ref float approach=>ref now.approach;
        ref float wayLength=>ref now.wayLength;
        ref float lastOuter=>ref now.lastOuter;
        ref float outerNow=>ref now.outerNow;
        ref float flung=>ref now.flung;
        ref float tug=>ref now.tug;
        ref float footing=>ref now.footing;
        ref Vector3 doorstep=>ref now.doorstep;
        ref Vector3 waiting=>ref now.waiting;
        ref Vector3 heldHips=>ref now.heldHips;
        ref Quaternion[] heldTurn=>ref now.heldTurn;
        ref Quaternion[] walkIn=>ref now.walkIn;
        Quaternion[] toesFlat=>now.toesFlat;
        Vector2 ballRest=>now.ballRest;
        Vector3 shadowScale=>now.shadowScale;
        Vector3 shadowPlace=>now.shadowPlace;
        float legLength=>now.legLength;
        List<Vector3> way=>now.way;
        Tread[] leftSteps=>now.leftSteps;
        Tread[] rightSteps=>now.rightSteps;
        Limbs self=>now.b;
        Figure body=>now.b.f;
        Transform leftFoot=>now.b.left;
        Transform rightFoot=>now.b.right;
        Transform spine=>now.b.spine;
        Transform chest=>now.b.chest;
        Transform neck=>now.b.neck;
        Transform head=>now.b.head;
        Transform[,] arms=>now.b.arms;
        Transform[] clavicle=>now.b.clavicle;
        Transform[] joints=>now.b.joints;
        // The door as the hands see it. A passenger's own door swings on the other side.
        Transform Leaf=>now.right?boarding.ghost:boarding.door;

        Boarder Enlist(Figure f,Transform place,AnimationClip idle,AnimationClip walk,bool right)
        {
            var p=new Boarder{b=Bind(f),place=place,idle=idle,walk=walk,right=right};
            var foot=p.b.left;var toe=foot.GetChild(0);
            var ball=toe.position-foot.position;
            p.ballRest=new Vector2(ball.y,new Vector2(ball.x,ball.z).magnitude);
            p.toesFlat[0]=toe.localRotation;p.toesFlat[1]=p.b.right.GetChild(0).localRotation;
            var shin=foot.parent;
            p.legLength=Vector3.Distance(shin.parent.position,shin.position)+Vector3.Distance(shin.position,foot.position);
            var shade=f.root.GetChild(0);p.shadowScale=shade.localScale;p.shadowPlace=shade.localPosition;
            return p;
        }
        // A point on the driver's side for the same point on the passenger's side, and back.
        static Vector3 Mirrored(Transform car,Vector3 p){p=car.InverseTransformPoint(p);p.x=-p.x;return car.TransformPoint(p);}
        Vector3 Over(Transform car,Vector3 p)=>now.right?Mirrored(car,p):p;
        // The ground under a point, on whichever side this person really is.
        bool Floor(Transform car,Vector3 top,float reach,out Vector3 point)
        {
            bool found=physics.Raycast(Over(car,top),Vector3.down,out var hit,reach,1<<Ground);
            point=found?Over(car,hit.point):top;return found;
        }
        // Puts the whole pose on the other side of the car. Each joint takes the reflection of
        // its opposite number, as in SampleSeat. Twice changes nothing.
        void Cross()
        {
            var t=boarding.body.transform;var b=now.b;var root=b.f.root;var joints=b.joints;
            var back=Quaternion.Inverse(t.rotation);
            for(int i=0;i<joints.Length;i++){
                b.moved[i]=Mirrored(t,joints[i].position);b.turned[i]=t.rotation*Reflect(back*joints[i].rotation);
            }
            root.SetPositionAndRotation(Mirrored(t,root.position),t.rotation*Reflect(back*root.rotation));
            var shade=root.GetChild(0);var at=shade.localPosition;at.x=-at.x;shade.localPosition=at;
            for(int i=0;i<joints.Length;i++)
                joints[i].SetPositionAndRotation(b.moved[b.mate[i]],b.turned[b.mate[i]]*b.offset[i]);
        }
    }
}
