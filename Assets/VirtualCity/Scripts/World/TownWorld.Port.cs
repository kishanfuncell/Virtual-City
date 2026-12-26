using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace VirtualCity
{
    // The island: streets, houses, sea and sky, with a clock and physics of its own.
    public sealed partial class TownWorld
    {
        internal static readonly Vector3[] Doors = {
            new(0,.15f,-6.55f),new(28,.15f,-6.55f),new(28,.15f,21.45f),
            new(0,.15f,21.45f),new(-28,.15f,21.45f),new(-28,.15f,-6.55f)
        };
        const int Ground=28, Solid=29, Pedestrian=27;
        const int Scenery=(1<<Ground)|(1<<Solid);
        readonly Figure[] hosts=new Figure[6];
        readonly List<Vector3> gardens=new();
        readonly List<Transform> jets=new();
        readonly List<Coupe> cars=new();
        readonly List<Transform> bones=new();
        Vector3[] oldPositions;
        Quaternion[] oldRotations;
        CharacterController walker;
        Figure jack;
        TownActor playerRole;
        PortMotion clips;
        Scene local;
        PhysicsScene physics;
        Transform sky;
        Material skyMaterial;
        Vector3 origin;
        float accumulator, vertical, freeLook;
        internal bool FirstPerson {get;private set;}
        internal int Talking {get;private set;}=-1;
        internal int Speaker=-1;
        internal int Nearest {get;private set;}=-1;
        internal bool NearCar {get;private set;}
        internal bool Driving=>driven!=null;
        internal float Yaw {get;private set;}
        internal float Pitch {get;private set;}
        internal Vector3 Where=>(Driving?driven.body.position:walker.transform.position)-origin;
        internal bool HasParked=>closest!=null && cars.Contains(closest);
        internal Vector3 Parked=>(Driving?driven:closest).body.position-origin;
        // Which way Jack, or his car, is pointing: degrees clockwise from north.
        internal float Facing=>(Driving?driven.body.transform:walker.transform).eulerAngles.y;
        internal float Kph=>Driving?driven.body.linearVelocity.magnitude*3.6f:0;
        internal float Roll=>Driving?Vector3.Dot(driven.body.linearVelocity,driven.body.transform.forward):0;     // metres a second, below zero backwards
        internal int Grounded=>Driving?driven.contacts:0;
        internal Vector2 Move,Look;
        internal bool Sprint,Brake;
        internal Camera Eye=>view;
        static int opened;               // a scene needs a name of its own
        internal RenderTexture ScreenFeed=>target;
        internal void SetupPort(float ratio){var s=SetupSteps(ratio);while(s.MoveNext()){}}
        // In pieces, so that a loading screen can move. Yields how far it has got.
        internal IEnumerator<float> SetupSteps(float ratio)
        {
            local=SceneManager.CreateScene("Virtual City "+ ++opened,new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.MoveGameObjectToScene(gameObject,local);
            physics=local.GetPhysicsScene();
            transform.position=origin=new Vector3(1400,0,1400);
            paint=new Material(Resources.Load<Shader>("VirtualCity/Harbour"));
            paint.SetVector("_Centre",origin);
            clips=Resources.Load<PortMotion>("VirtualCity/PortMotion");
            playerRole=Resources.Load<TownActor>(TownActor.Key(39));
            paint.enableInstancing=true;
            Dusk(true);
            yield return .05f;
            ReadKit("Port");if(TownLedger.Town>0)ReadKit("Bay");yield return .25f;
            ReadKit("Traffic");yield return .35f;
            ReadKit("Rooms");ReadKit("Handy");ReadKit("Cockpit");yield return .5f;
            BuildIsland();yield return .65f;
            var body=Node("Jack • controller",transform,new Vector3(-.88f,.18f,-8.62f));
            body.gameObject.layer=Pedestrian;
            walker=body.gameObject.AddComponent<CharacterController>();
            walker.radius=.32f;walker.height=1.80f;walker.center=Vector3.up*.9f;
            walker.skinWidth=.025f;walker.minMoveDistance=0;walker.stepOffset=.225f;
            jack=Person(39,1,0);
            jack.root.SetParent(body,false);
            foreach(Transform t in jack.rig.GetComponentsInChildren<Transform>(true))
                if(t.childCount>0)bones.Add(t);
            oldPositions=new Vector3[bones.Count];oldRotations=new Quaternion[bones.Count];
            BindArms();yield return .7f;
            Populate();yield return .85f;
            HireRiders();yield return .95f;
            view=Node("Port • player camera",transform,Vector3.zero).gameObject.AddComponent<Camera>();
            view.cullingMask=1<<Layer;view.nearClipPlane=.055f;view.farClipPlane=430;
            view.clearFlags=CameraClearFlags.SolidColor;view.backgroundColor=Haze;
            view.allowHDR=false;view.depth=-68;
            var dome=GameObject.CreatePrimitive(PrimitiveType.Sphere);
            // Its collider by its full name: otherwise a phone build strips that class out, and the town does not open.
            dome.name="Sea sky";dome.layer=Layer;dome.GetComponent<SphereCollider>().enabled=false;
            sky=dome.transform;sky.SetParent(transform,false);sky.localScale=Vector3.one*820;
            skyMaterial=new Material(Resources.Load<Shader>("VirtualCity/HarbourSky"));
            // Without a property block the batcher of the render pipeline leaves the dome out in a build: no sky on a phone.
            var paper=dome.GetComponent<MeshRenderer>();var own=new MaterialPropertyBlock();own.SetFloat("_Own",1);
            paper.sharedMaterial=skyMaterial;paper.SetPropertyBlock(own);
            ResizePort(ratio);
            Physics.SyncTransforms();
            Pitch=11;
            TickPort(.016f);
        }
        static readonly int Night=Shader.PropertyToID("_TownNight"),Beam=Shader.PropertyToID("_TownBeam"),BeamTo=Shader.PropertyToID("_TownBeamTo");
        static bool Dark=>TownLedger.Town==1;
        static Color Haze=>Dark?new Color(.36f,.17f,.42f):new Color(.72f,.85f,.91f);
        // Neon Bay is a town of the night. Indoors the lights are always on.
        static void Dusk(bool outside){Shader.SetGlobalFloat(Night,outside&&Dark?1:0);Shader.SetGlobalVector(BeamTo,Vector4.zero);}
        void Headlights()
        {
            if(!Dark)return;
            if(!Driving||Inside>=0){Shader.SetGlobalVector(BeamTo,Vector4.zero);return;}
            var t=driven.body.transform;var to=(t.forward-t.up*.055f).normalized;
            Shader.SetGlobalVector(Beam,t.position+t.forward*1.9f+t.up*.62f);
            Shader.SetGlobalVector(BeamTo,new Vector4(to.x,to.y,to.z,1));
        }
        // Low and medium quality give a vertex two bones. A sleeve is up to 3 cm off its place then and the arm comes
        // through it, so the towns have four, whatever the level is or becomes.
        SkinWeights thrift;int thriftLevel;
        void Dress()
        {
            if(QualitySettings.skinWeights>=SkinWeights.FourBones)return;
            thrift=QualitySettings.skinWeights;thriftLevel=QualitySettings.GetQualityLevel();
            QualitySettings.skinWeights=SkinWeights.FourBones;
        }
        internal void ResizePort(float ratio)
        {
            int w=Mathf.Clamp(Screen.width,540,960),height=Mathf.RoundToInt(w/ratio);
            if(target && target.width==w && target.height==height)return;
            Release();
            target=new RenderTexture(w,height,24,RenderTextureFormat.ARGB32){name="Port live",antiAliasing=2};
            view.targetTexture=target;view.aspect=ratio;
        }
        internal void ShutdownPort()
        {
            gameObject.SetActive(false);Dusk(false);
            if(skyMaterial)Destroy(skyMaterial);
            if(combustion)Destroy(combustion);
            if(reeds)Destroy(reeds);
            if(plaster)Destroy(plaster);
            if(glow){Destroy(glow);Destroy(tube);}
            if(square){Destroy(square);Destroy(shadePerson);Destroy(shadeCar);}
            if(local.IsValid()&&local.isLoaded)SceneManager.UnloadSceneAsync(local);
            else Destroy(gameObject);
        }
        void ReadKit(string file)
        {
            var packed=Resources.Load<TextAsset>("VirtualCity/"+file);
            if(!packed)return;
            using var zip=new GZipStream(new MemoryStream(packed.bytes),CompressionMode.Decompress);
            using var input=new BinaryReader(zip);
            int version=input.ReadInt32();
            if(version!=(file=="Port"||file=="Bay"?2:1))throw new InvalidDataException("Rebuild "+file+".bytes, see Explore.md");
            int count=input.ReadInt32();
            for(int n=0;n<count;n++){
                string name=input.ReadString();
                int nv=input.ReadInt32(),ni=input.ReadInt32();
                var pos=new Vector3[nv];var normals=new Vector3[nv];var colors=new Color32[nv];
                byte[] v=input.ReadBytes(nv*16);
                for(int i=0,k=0;i<nv;i++,k+=16){
                    // Whole centimetres, plus a signed remainder for the curved bodywork.
                    pos[i]=new Vector3(System.BitConverter.ToInt16(v,k)+(sbyte)v[k+13]/254f,
                        System.BitConverter.ToInt16(v,k+2)+(sbyte)v[k+14]/254f,
                        System.BitConverter.ToInt16(v,k+4)+(sbyte)v[k+15]/254f)*.01f;
                    normals[i]=new Vector3((sbyte)v[k+6],(sbyte)v[k+7],(sbyte)v[k+8])/127;
                    colors[i]=new Color32(v[k+9],v[k+10],v[k+11],v[k+12]);
                }
                var indices=new int[ni];
                System.Buffer.BlockCopy(input.ReadBytes(ni*4),0,indices,0,ni*4);
                var m=new Mesh{name=name,vertices=pos,normals=normals,colors32=colors,triangles=indices};
                m.UploadMeshData(name!="Hull");meshes.Add(name,m);
            }
            // The second town is made of the same parts, and has a plan of its own.
            if(version<2||file=="Port"&&TownLedger.Town>0)return;
            // Where everything stands, what it bumps, and the light on the ground.
            for(int n=input.ReadInt32();n>0;n--){
                var spot=new Spot{name=input.ReadString()};
                spot.at=new Vector3(input.ReadSingle(),input.ReadSingle(),input.ReadSingle());
                spot.yaw=input.ReadSingle();spot.scale=input.ReadSingle();
                spot.tint=new Color32(input.ReadByte(),input.ReadByte(),input.ReadByte(),255);
                spot.small=input.ReadByte()>0;
                plan.Add(spot);
            }
            for(int n=input.ReadInt32();n>0;n--)
                solids.Add((new Vector3(input.ReadSingle(),input.ReadSingle(),input.ReadSingle()),
                    new Vector3(input.ReadSingle(),input.ReadSingle(),input.ReadSingle()),input.ReadSingle()));
            int side=input.ReadInt32();
            streetSun=new Texture2D(side,side,TextureFormat.RG16,true,true){name="Mercer street light",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear,anisoLevel=4};
            streetSun.SetPixelData(input.ReadBytes(side*side*2),0);
            streetSun.Apply(true,true);
            paint.SetTexture("_StreetSun",streetSun);
        }
        // Tint one part without a material of its own.
        static MaterialPropertyBlock tints;
        static readonly int Fleet=Shader.PropertyToID("_Fleet"),Live=Shader.PropertyToID("_Live");
        static void Paint(Transform part,Color color,bool moving=false)
        {
            tints??=new MaterialPropertyBlock();tints.Clear();
            tints.SetVector(Fleet,new Vector4(color.r,color.g,color.b,color==Color.white?0:1));
            tints.SetFloat(Live,moving?1:0);
            part.GetComponent<Renderer>().SetPropertyBlock(tints);
        }
        static readonly Color[] Gondolas={new(.91f,.36f,.43f),new(1,.79f,.36f),new(.22f,.66f,.63f),new(.97f,.95f,.90f)};
        struct Spot{public string name;public Vector3 at;public float yaw,scale;public Color tint;public bool small;}
        readonly List<Spot> plan=new();
        readonly List<(Vector3 at,Vector3 size,float yaw)> solids=new();
        readonly List<Renderer> clutter=new();
        readonly List<Transform> seats=new();
        Transform wheel;
        float tidied;
        // Bins, papers and hydrants stop drawing once they are too far away to read.
        void Tidy(float dt)
        {
            tidied-=dt;if(tidied>0)return;
            tidied=.3f;
            Dress();
            var eye=view.transform.position;
            foreach(var r in clutter)r.enabled=(r.transform.position-eye).sqrMagnitude<48*48;
        }
        Mesh square;
        Material shadePerson,shadeCar;
        // Soft contact shadow, sized in metres.
        Transform Shadow(Transform parent,Vector3 point,float width,float length,bool car)
        {
            if(!square){
                square=new Mesh{name="Shade",vertices=new[]{new Vector3(-1,0,-1),new Vector3(-1,0,1),new Vector3(1,0,1),new Vector3(1,0,-1)},triangles=new[]{0,1,2,0,2,3}};
                var soft=Resources.Load<Shader>("VirtualCity/SoftShade");
                shadePerson=new Material(soft);shadePerson.SetFloat("_Core",.05f);shadePerson.SetFloat("_Depth",.42f);
                shadeCar=new Material(soft);shadeCar.SetFloat("_Core",.52f);shadeCar.SetFloat("_Depth",.6f);
            }
            var o=Node("shadow",parent,point);
            o.gameObject.AddComponent<MeshFilter>().sharedMesh=square;
            var draw=o.gameObject.AddComponent<MeshRenderer>();
            draw.sharedMaterial=car?shadeCar:shadePerson;
            draw.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;draw.receiveShadows=false;
            o.localScale=new Vector3(width/2,1,length/2);
            return o;
        }
        BoxCollider Obstacle(Vector3 position,Vector3 size,int layer=Solid)
        {
            var go=Node("Collision",transform,position).gameObject;
            go.layer=layer;var c=go.AddComponent<BoxCollider>();c.size=size;return c;
        }
        void BuildIsland()
        {
            Obstacle(Vector3.down*.2f,new Vector3(180,.4f,180),Ground);
            foreach(var spot in plan){
                var t=Part(spot.name,transform,spot.at);
                t.localRotation=Quaternion.Euler(0,spot.yaw,0);
                t.localScale=Vector3.one*spot.scale;
                if(spot.tint!=Color.white)Paint(t,spot.tint);
                if(spot.small)clutter.Add(t.GetComponent<Renderer>());
                if(spot.name=="Block"){
                    // Rounded kerbs: people and tyres feel the same corner they see.
                    var kerb=Node("Kerb",transform,spot.at);kerb.gameObject.layer=Ground;
                    kerb.gameObject.AddComponent<MeshCollider>().sharedMesh=meshes["Hull"];
                }
                if(spot.name=="Garden"){
                    gardens.Add(spot.at);
                    var edge=Node("Fountain lip",transform,spot.at+Vector3.up*.39f);
                    edge.gameObject.layer=Solid;
                    var cap=edge.gameObject.AddComponent<CapsuleCollider>();cap.radius=3.38f;cap.height=6.76f;
                    for(int q=0;q<12;q++)jets.Add(Part("Dot",transform,spot.at));
                }
                if(spot.name=="Pier"){
                    wheel=Part("Wheel",transform,spot.at+new Vector3(0,12.6f,-36));
                    for(int k=0;k<16;k++){
                        float a=k*Mathf.PI/8;
                        var seat=Part("Gondola",wheel,new Vector3(Mathf.Cos(a),Mathf.Sin(a),0)*10.4f);
                        Paint(seat,Gondolas[k%4]);seats.Add(seat);
                    }
                }
            }
            foreach(var (at,size,yaw) in solids)Obstacle(at,size).transform.localRotation=Quaternion.Euler(0,yaw,0);
            for(int site=0;site<6;site++){
                int trade=TownLedger.Trade(site);
                var p=Doors[site]+new Vector3(0,-.004f,6.55f);
                Obstacle(p+new Vector3(0,3,.35f),new Vector3(11.45f,6.4f,10.96f));
                Obstacle(p+new Vector3(0,3.98f,-5.75f),new Vector3(11.5f,2.7f,1.94f));
                if(trade==1||trade==5)foreach(int t in new[]{-1,1})
                    Obstacle(p+new Vector3(t*3.5f,.47f,-4.83f),new Vector3(2.85f,1.04f,1.02f));
                if(trade==2)foreach(float x in new[]{-4.62f,-1.785f,1.785f,4.62f})
                    Obstacle(p+new Vector3(x,1.8f,-4.69f),new Vector3(.98f,3.5f,.98f));
                if(trade!=2 && trade!=5){
                    float roof=trade==0?2.44f:trade==1?1.83f:trade==3?1.86f:2.32f;
                    motors.Add(Part("Rotor",transform,p+new Vector3(-2.90f,(roof+.70f)*2.48f,2.66f)));
                }
                var host=hosts[site]=Person(TownLedger.Host(site),1,site+1);
                // He or she is indoors, see TownWorld.Rooms.
                host.root.gameObject.SetActive(false);
                Part("Ring",transform,Doors[site]+new Vector3(0,.007f,-.62f));
            }
            int index=0;
            foreach(var p in gardens)foreach(int side in new[]{-1,1}){
                var f=Person(TownLedger.Extra(new[]{10,17,28,27,22,20,31,13}[index]),1,index++,true);
                f.a=p+new Vector3(5.75f*side,.008f,-5.3f*side);
                f.b=p+new Vector3(5.75f*side,.008f,5.3f*side);
                people.Add(f);
            }
        }
    }
}
