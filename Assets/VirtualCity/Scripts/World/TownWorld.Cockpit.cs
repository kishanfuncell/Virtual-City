using UnityEngine;

namespace VirtualCity
{
    // The car Jack sits in, from the inside: a fine steering wheel, dials that move and trim on the
    // dash. One set, handed on from car to car, made by Tools/Township/cockpit.py. With the View
    // button he sees it through his own eyes.
    public sealed partial class TownWorld
    {
        internal bool Cockpit=>FirstPerson && Driving && !InTransit;
        // Degrees the wheel turns each way, as far as the hands follow.
        internal const float CabinLock=38;
        const float Lens=600;                   // page units from the eye to the page, 720 wide
        const float Aside=-4;                   // the head turns a little to the left, so that the whole left hand is in the picture
        float tall=1280,stand=990;              // the picture on that page, and how far down it the hub stands, or the car seen from behind
        static readonly Vector3 DriverEye=new(-.325f,.92f,-.05f),
            Pod=new(-.432f,.660f,.566f),PodUp=new(0,.9563f,.2924f),PodFace=new(0,.2924f,-.9563f);
        Transform cabin,fineHelm,dashTrim,dashShelf,visors,speedHand,revHand;
        readonly Transform[] figures=new Transform[2];
        Coupe fitted;
        Vector2 glance;
        float dialAt;
        int shown;

        void Furnish()
        {
            cabin=Node("Cockpit",transform,Vector3.zero);
            Transform Add(string name,Vector3 at){var p=Part(name,cabin,at);Paint(p,Color.white,true);return p;}
            fineHelm=Add("HelmFine",RimCentre);Add("Dials",Vector3.zero);dashTrim=Add("Trim",Vector3.zero);dashShelf=Add("Shelf",Vector3.zero);visors=Add("Visor",Vector3.zero);
            speedHand=Add("Needle",OnPod(0,0));revHand=Add("NeedleSmall",OnPod(.1085f,-.010f));
            for(int i=0;i<2;i++){figures[i]=Add("Digit0",Pod);figures[i].localRotation=Hand(0);}
        }
        // The line the sun visors turn on, close under each roof; none where the car is open.
        static Vector3 Brow(string body)=>body switch{
            "Sedan" or "Taxi"=>new(0,1.184f,.468f),"Hatch"=>new(0,1.179f,.445f),"Muscle"=>new(0,1.177f,.405f),
            "Suv"=>new(0,1.304f,.645f),"Pickup"=>new(0,1.190f,.527f),"Van"=>new(0,1.391f,.525f),_=>Vector3.zero};
        static Vector3 OnPod(float x,float y)=>Pod+Vector3.right*x+PodUp*y+PodFace*.0005f;
        // Flat on the dials, turned clockwise from the top.
        static Quaternion Hand(float turn)=>Quaternion.LookRotation(PodUp,PodFace)*Quaternion.Euler(0,turn,0);
        void Fit(float dt)
        {
            var car=me.boarding??driven;
            if(!cabin){Furnish();fitted=null;cabin.gameObject.SetActive(false);}
            if(car!=fitted){
                if(fitted!=null && fitted.helm)fitted.helm.gameObject.SetActive(true);
                fitted=car;dialAt=0;shown=-1;
                cabin.SetParent(car!=null?car.body.transform:transform,false);cabin.gameObject.SetActive(car!=null);
                if(car!=null){car.helm.gameObject.SetActive(false);dashTrim.gameObject.SetActive(car.kind.body!="Roadster");dashShelf.gameObject.SetActive(car.kind.body is "Van" or "Suv");}
                if(car!=null){
                    // Folded up under the roof; in the van they hang down along its sloping brow.
                    var brow=Brow(car.kind.body);visors.gameObject.SetActive(brow!=Vector3.zero);
                    visors.localPosition=brow;visors.localRotation=Quaternion.Euler(car.kind.body=="Van"?-123.4f:0,0,0);
                }
            }
            if(car==null)return;
            fineHelm.localRotation=car.helm.localRotation;
            dialAt=Mathf.Lerp(dialAt,Kph,1-Mathf.Exp(-dt*9));
            speedHand.localRotation=Hand(Mathf.Min(dialAt,83)*3.25f-130);
            revHand.localRotation=Hand((motor && motor.isPlaying?Mathf.InverseLerp(.5f,2.3f,motor.pitch):0)*260-130);
            int kph=Mathf.Min(99,Mathf.RoundToInt(Kph));bool two=kph>9;
            if(kph==shown)return;
            shown=kph;
            for(int i=0;i<2;i++){
                figures[i].gameObject.SetActive(i==0||two);
                figures[i].GetComponent<MeshFilter>().sharedMesh=meshes["Digit"+(i==0&&two?kph/10:kph%10)];
                figures[i].localPosition=OnPod(two?i*.0122f-.0061f:0,-.0330f);
            }
        }
        void Twist(Coupe car,float turn){car.twist=turn;car.helm.localRotation=Quaternion.AngleAxis(turn,RimFace);}

        // How tall the picture is on the page, and how far down it the hub has to stand. The head
        // tips until it does, so the wheel has one size and one place in every car.
        internal void Page(float height,float down){tall=height;stand=down;}
        void DriverCamera()
        {
            var t=driven.body.transform;var eye=view.transform;var hub=RimCentre-DriverEye;
            float lens=Lens*(1-.06f*pace),look=bend*5.5f+lag;
            float down=(Mathf.Atan2(-hub.y,hub.z)-Mathf.Atan((stand-tall/2)/lens))*Mathf.Rad2Deg;
            // His eyes go into the bend and his head is pressed out of it: round the hub, so both hands keep their place in the picture.
            var head=RimCentre-Quaternion.Euler(0,look,0)*hub+Vector3.back*(surge*.02f);
            view.fieldOfView=Fov(lens);subject=6;
            eye.SetPositionAndRotation(t.TransformPoint(head),
                t.rotation*Quaternion.Euler(down+glance.y-surge*.9f,Aside+look+glance.x,-bend*1.6f)*Quaternion.Euler(Tremble*.8f));
            sky.position=eye.position;
        }
        // A drag looks about in the car. The eyes come back to the road by themselves, at once when he steers.
        void Glance(float dt)
        {
            if(!Cockpit){glance=Vector2.zero;return;}
            glance=new Vector2(Mathf.Clamp(glance.x+Look.x,-95,95),Mathf.Clamp(glance.y-Look.y,-12,26));
            if(Look==Vector2.zero && Mathf.Abs(Move.x)>.04f)freeLook=0;
            if(freeLook<=0)glance*=Mathf.Exp(-dt*6);
        }
        // His own head and collar would be in the way of his eyes.
        void ClearSight()
        {
            var skull=me.b.head;
            bool within=skull && jack.root.gameObject.activeSelf && (skull.position-view.transform.position).sqrMagnitude<.34f*.34f;
            if(skull)skull.localScale=within?Vector3.zero:Vector3.one;
            view.nearClipPlane=within?.17f:.055f;
        }
        // Hands off the arrows: the turn that brings a car whose nose is nearly in line with the street along it.
        internal float Straighten{get{
            var t=driven.body.transform;float off=Mathf.DeltaAngle(Mathf.Round(Facing/90)*90,Facing);
            return Vector3.Dot(driven.body.linearVelocity,t.forward)>2 && Mathf.Abs(off)<18?Mathf.Clamp(-off/25,-.3f,.3f):0;
        }}
        internal Vector2 HubView=>view.WorldToViewportPoint(driven.body.transform.TransformPoint(RimCentre));
    }
}
