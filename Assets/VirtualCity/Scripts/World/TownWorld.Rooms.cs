using System.Collections.Generic;
using UnityEngine;

namespace VirtualCity
{
    // Behind each of the six doors is a room with its owner and a few guests. One is built
    // at a time, far enough from the street that neither can be seen from the other.
    public sealed partial class TownWorld
    {
        // Where each of them is at work, see TownWorld.Work.cs. Sit and Dance need no tools.
        enum Act {Sit,Dance,Drink,Piano,Engine,Overhead,Wipe,Bench,Sweep,Note,Desk,Fruit,Label,Bottle,Counter,Phone,Proof,Read,Roller,Stack,Type,Shaker}
        sealed class Guest
        {
            public Figure f;
            public Limbs b;
            public Act act;
            public float seat,beat;
            public float lack,stretch;   // how far the hands fall short, and how much deeper the body bends for it
            public Transform left,right;
            public Vector3 ear;
        }
        internal enum Shot {Host,Jack,Wide}
        static readonly Vector3 RoomAt=new(300,0,0),HostSpot=new(0,0,5.3f);
        const float TalkSpot=3.72f;
        // Who spends the evening where, in the order of RoomSpots.
        static readonly (int id,Act act)[][] Company={
            new[]{(27,Act.Dance),(12,Act.Dance),(26,Act.Shaker),(10,Act.Drink),(36,Act.Dance),(37,Act.Drink)},
            new[]{(18,Act.Fruit),(21,Act.Counter),(28,Act.Fruit),(11,Act.Label),(20,Act.Bottle),(32,Act.Phone)},
            new[]{(24,Act.Sit),(18,Act.Sit),(28,Act.Sit),(26,Act.Sit),(20,Act.Sit),(11,Act.Read)},
            new[]{(22,Act.Engine),(32,Act.Wipe),(30,Act.Overhead),(37,Act.Bench),(31,Act.Note),(36,Act.Sweep)},
            new[]{(27,Act.Drink),(24,Act.Piano),(26,Act.Sit),(11,Act.Drink),(21,Act.Sit),(10,Act.Drink)},
            new[]{(26,Act.Proof),(28,Act.Roller),(24,Act.Desk),(21,Act.Stack),(18,Act.Note),(11,Act.Type)}
        };
        // How far the colours of each room turn in the second town. Fruit stays the colour of fruit.
        static readonly float[] Hues={-1.15f,0,-2.1f,2.6f,1.5f,-.9f};
        static bool Woman(int id)=>id==1||id==2||id==5||id==18||id==27;
        readonly List<Guest> guests=new();
        Transform room;
        Material plaster;
        internal int Inside {get;private set;}=-1;
        internal Shot Framing;
        internal bool Strolling {get;private set;}
        internal bool AtExit {get;private set;}
        Vector3 InRoom=>walker.transform.position-origin-RoomAt;

        internal void EnterRoom(int site)
        {
            Inside=site;Nearest=-1;
            if(!plaster)plaster=new Material(Resources.Load<Shader>("VirtualCity/Room"));
            int trade=TownLedger.Trade(site);
            room=Node("Room • "+TownLedger.Place(site),transform,RoomAt);
            foreach(var part in new[]{"Room"+trade,"Room"+trade+(TownLedger.Town==0?"A":"B")})
                if(meshes.ContainsKey(part))Part(part,room,Vector3.zero).GetComponent<Renderer>().sharedMaterial=plaster;
            void Block(Vector3 at,Vector3 size,int layer){
                var o=Node("Collision",room,at).gameObject;o.layer=layer;o.AddComponent<BoxCollider>().size=size;
            }
            Block(new Vector3(0,-.2f,4.5f),new Vector3(12,.4f,11),Ground);
            foreach(var b in RoomSolids[trade])Block(b.center,b.size,Solid);
            Block(HostSpot+Vector3.up*.86f,new Vector3(.62f,1.7f,.55f),Pedestrian);
            var host=hosts[site].root;
            host.gameObject.SetActive(true);
            host.localPosition=RoomAt+HostSpot;host.localRotation=Quaternion.Euler(0,180,0);
            var spots=RoomSpots[trade];var company=Company[trade];
            for(int i=0;i<spots.Length&&i<company.Length;i++)Invite(TownLedger.Extra(company[i].id),company[i].act,spots[i],i);
            Place(RoomAt+new Vector3(0,.03f,.95f),0);Pitch=FirstPerson?1:9;
            Strolling=true;Framing=Shot.Wide;wide=0;AtExit=false;
            view.farClipPlane=60;sky.gameObject.SetActive(false);Dusk(false);
            plaster.SetFloat("_Shift",TownLedger.Town==0?0:Hues[trade]);
            view.backgroundColor=new Color(.06f,.06f,.09f);
            if(trade==0)Music("club",.30f);else if(trade==4)Music("lounge",.26f);
        }
        void Invite(int id,Act act,RoomSpot spot,int i)
        {
            var g=new Guest{act=act,seat=spot.seat,beat=i*.37f};
            g.f=Person(id,1,i*3+5);
            var r=g.f.root;
            r.SetParent(room,false);r.localPosition=spot.at;r.localRotation=Quaternion.Euler(0,spot.yaw,0);
            if(g.seat>0)g.f.clip=Woman(id)?clips.sitF:clips.sit;
            if(act!=Act.Sit)g.b=Bind(g.f);
            if(act!=Act.Sit&&act!=Act.Dance)Equip(g);
            if(g.seat>0)r.GetChild(0).gameObject.SetActive(false);
            else{
                var body=r.gameObject.AddComponent<CapsuleCollider>();
                body.radius=.27f;body.height=1.75f;body.center=Vector3.up*.88f;r.gameObject.layer=Pedestrian;
            }
            guests.Add(g);
        }
        internal void LeaveRoom()
        {
            if(Inside<0)return;
            EndTalk();
            hosts[Inside].root.gameObject.SetActive(false);
            var door=Doors[Inside];
            room.gameObject.SetActive(false);Destroy(room.gameObject);room=null;guests.Clear();
            Inside=-1;Strolling=AtExit=false;Music(null,0);
            view.farClipPlane=430;sky.gameObject.SetActive(true);
            view.backgroundColor=Haze;Dusk(true);
            // Out on the pavement, wherever nobody has parked.
            var spot=door+new Vector3(0,.03f,-1.75f);
            foreach(float x in new[]{0,1.6f,-1.6f,3.2f,-3.2f}){
                spot.x=door.x+x;
                if(physics.OverlapSphere(origin+spot+Vector3.up*.9f,.42f,blockers,Vehicles|(1<<Pedestrian)|(1<<Solid),QueryTriggerInteraction.Ignore)==0)break;
            }
            Place(spot,180);Pitch=FirstPerson?1:11;
        }
        // Puts Jack somewhere, on foot.
        internal void Place(Vector3 spot,float yaw)
        {
            walker.enabled=false;
            walker.transform.SetPositionAndRotation(origin+spot,Quaternion.Euler(0,yaw,0));
            jack.root.localPosition=Vector3.zero;jack.root.localRotation=Quaternion.identity;
            walker.enabled=true;vertical=0;Yaw=yaw;freeLook=0;shotTime=1;
            Physics.SyncTransforms();
        }
        // Puts him outside a door, a few steps away from it. Mission starts and retries.
        internal void PlaceAt(int site,float along=0)
        {
            if(Driving){var car=driven;driven=null;RestoreShadow();car.body.linearVelocity=Vector3.zero;Steady(car);}
            LeaveRoom();
            Place(Doors[site]+new Vector3(along,.03f,-1.75f),along>0?-70:along<0?70:180);
        }
        static void Steady(Coupe car){car.idle=99;}

        void RoomLife(float dt)
        {
            foreach(var g in guests){
                Sample(g.f);
                if(g.seat>0){
                    float hip=g.f.root.InverseTransformPoint(g.f.hips.position).y;
                    g.f.rig.localPosition+=Vector3.up*(g.seat+.095f-hip);
                }
                if(g.act==Act.Dance)Groove(g);
                else if(g.act!=Act.Sit)Busy(g);
            }
            if(!Strolling)return;
            if(InRoom.z>=TalkSpot-.02f)Strolling=false;
        }
        void RoomTracking()
        {
            NearCar=false;nearRide=null;
            var p=InRoom;
            Nearest=!Strolling && (p-HostSpot).magnitude<2.3f?Inside:-1;
            AtExit=!Strolling && p.z<1.75f && Mathf.Abs(p.x)<1.6f;
        }
        // Two joints of a limb, so that its end is at target and the middle points at pole.
        static void Bend(Transform top,Transform mid,Transform end,Vector3 target,Vector3 pole)
        {
            var v=target-top.position;
            float a=(mid.position-top.position).magnitude,b=(end.position-mid.position).magnitude;
            float d=Mathf.Clamp(v.magnitude,.08f,a+b-.002f);v=v.normalized*d;
            float along=(a*a+d*d-b*b)/(2*d);
            var joint=v.normalized*along+Vector3.ProjectOnPlane(pole,v).normalized*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
            top.rotation=Quaternion.FromToRotation(mid.position-top.position,joint)*top.rotation;
            mid.rotation=Quaternion.FromToRotation(end.position-mid.position,top.position+v-mid.position)*mid.rotation;
        }
        // Dancing on the spot at 116 beats a minute: knees, hips and hands on the beat.
        void Groove(Guest g)
        {
            var b=g.b;var r=g.f.root;
            float beat=clock*116f/60+g.beat,swing=Mathf.Sin(beat*Mathf.PI),dip=Mathf.Abs(Mathf.Cos(beat*Mathf.PI));
            var feet=new[]{b.left,b.right};
            var soles=new[]{b.left.position,b.right.position};var turns=new[]{b.left.rotation,b.right.rotation};
            b.f.hips.position+=r.right*(.055f*swing)-r.up*(.035f+.045f*dip);
            b.f.hips.rotation=Quaternion.AngleAxis(7*swing,r.forward)*Quaternion.AngleAxis(9*Mathf.Sin(beat*Mathf.PI+.6f),r.up)*b.f.hips.rotation;
            for(int i=0;i<2;i++){
                bool lift=(i==0)==(swing>0);
                var sole=soles[i]+r.up*(lift?.055f*Mathf.Abs(swing)*(1-dip):0)+r.right*(i==0?-.05f:.05f);
                Bend(feet[i].parent.parent,feet[i].parent,feet[i],sole,r.forward+r.right*(i==0?-.25f:.25f));
                feet[i].rotation=turns[i];
            }
            Rotate(b.spine,r.forward,-9*swing);Rotate(b.chest,r.up,-13*Mathf.Sin(beat*Mathf.PI+.6f));
            Rotate(b.chest,r.right,5*dip);Rotate(b.neck,r.forward,6*swing);Rotate(b.head,r.right,7*dip);
            // Three ways to hold the hands, changed every eight beats.
            int style=(Mathf.FloorToInt(beat/8)+g.f.id)%3;
            float into=Mathf.SmoothStep(0,1,Mathf.Min(Mathf.Repeat(beat,8),1));
            for(int h=0;h<2;h++){
                Vector3 Hands(int s){
                    float side=h==0?-1:1,pump=Mathf.Sin(beat*Mathf.PI+(h==0?0:Mathf.PI));
                    return s==0?new Vector3(side*.27f+.05f*swing,1.12f+.10f*pump,.30f+.05f*pump):
                        s==1?new Vector3(side*(.33f+.04f*dip),1.66f+.09f*dip,.12f):
                        new Vector3(side*(h==0?.36f:.24f)+.10f*swing,h==0?1.02f:1.60f+.10f*dip,.24f);
                }
                var hand=r.TransformPoint(Vector3.Lerp(Hands((style+2)%3),Hands(style),into));
                Bend(b.arms[h,0],b.arms[h,1],b.arms[h,2],hand,-r.up*.8f+r.right*(h==0?-.7f:.7f)-r.forward*.25f);
            }
        }

        // The camera for a conversation: who is talking, or the whole room while the
        // narrator is.
        void RoomCamera()
        {
            var eye=view.transform;
            if(Framing==Shot.Wide||Talking<0){
                wide+=Time.unscaledDeltaTime;
                float u=Mathf.SmoothStep(0,1,wide/9);
                view.fieldOfView=view.aspect<1?62:54;
                eye.position=origin+RoomAt+Vector3.Lerp(new Vector3(-1.95f,2.02f,1.15f),new Vector3(-1.35f,1.86f,1.5f),u);
                eye.LookAt(origin+RoomAt+new Vector3(.18f,1.12f,5));
                return;
            }
            wide=0;
            bool reply=Framing==Shot.Jack;
            var who=reply?jack.root:hosts[Talking].root;
            // The picture is half a screen high: head near the top, hands in frame.
            // Room for Cookie's wide gestures.
            float back=hosts[Talking].id==0 && !reply?2.45f:1.95f;
            if(view.aspect<1)back/=view.aspect;
            view.fieldOfView=36;
            var aim=who.position+Vector3.up*((reply?jack:hosts[Talking]).crown-back*.25f);
            eye.position=aim+who.forward*back+Vector3.up*.14f+who.right*.22f;
            eye.LookAt(aim);
        }
        float wide;

        AudioSource band;
        void Music(string clip,float volume)
        {
            if(clip==null){if(band)band.Stop();return;}
            if(!band){band=gameObject.AddComponent<AudioSource>();band.loop=true;band.playOnAwake=false;band.spatialBlend=0;}
            band.clip=Resources.Load<AudioClip>("VirtualCity/Street/"+clip);
            bandLevel=volume;
            if(band.clip&&(City.Host.EffectsOn))band.Play();
        }
        float bandLevel;
        // The band plays softer while people talk.
        void Duck(float dt){if(band&&band.isPlaying)band.volume=Mathf.MoveTowards(band.volume,bandLevel*(Talking>=0?.35f:1),dt*.8f);}
    }
}
