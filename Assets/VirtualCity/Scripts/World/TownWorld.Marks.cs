using System.Collections.Generic;
using UnityEngine;

namespace VirtualCity
{
    // What a mission puts in the street: rings of light, crates to pick up and the arrow
    // over the car that matters.
    public sealed partial class TownWorld
    {
        readonly List<Transform> marks=new();
        Mesh tube,cone;
        Material glow;
        Transform arrow;
        Driver quarry;
        int wanted=-1;
        bool shadowing;
        float looked;
        internal Vector3? Quarry=>quarry==null?null:quarry.car.body.position-origin;
        // Jack stands in front of it, so its driver sees just another car ahead.
        internal bool QuarryBehind=>quarry!=null && Vector3.Dot(quarry.car.body.transform.forward,quarry.car.body.position-origin-Where)<0;
        // He is behind it and heads the same way.
        internal bool Trailing=>quarry!=null && !QuarryBehind && (!Driving || Vector3.Dot(quarry.car.body.transform.forward,driven.body.transform.forward)>.3f);
        internal bool QuarryGone=>quarry!=null && !drivers.Contains(quarry);
        // A car of this kind that Jack has already taken and left somewhere.
        internal Vector3? Owned(int kind)
        {
            Vector3? best=null;float near=float.MaxValue;
            if(kind>=0)foreach(var c in cars)if(c.kind==Fleetlist[kind]){
                float gap=(c.body.position-walker.transform.position).sqrMagnitude;
                if(gap<near){near=gap;best=c.body.position-origin;}
            }
            return best;
        }
        AudioClip[] chimes;
        // Small rewards for the ear: a note for each thing found, a phrase at the end.
        internal void Chime(int which)
        {
            if(chimes==null){chimes=new AudioClip[10];for(int i=0;i<7;i++)chimes[i]=Resources.Load<AudioClip>("VirtualCity/Street/note"+i);
                chimes[7]=Resources.Load<AudioClip>("VirtualCity/Street/ready");chimes[8]=Resources.Load<AudioClip>("VirtualCity/Street/win");chimes[9]=Resources.Load<AudioClip>("VirtualCity/Street/lose");}
            Sound(chimes[which==20?8:which==21?9:which==9?7:Mathf.Clamp(which-1,0,6)],.6f);
        }
        internal static string BodyName(int kind)=>Fleetlist[kind].title;

        Transform Glow(Transform parent,Vector3 at,float radius,float height,Color color)
        {
            if(!tube){
                const int n=36;
                var v=new Vector3[n*2+2];var c=new Color[n*2+2];var t=new int[n*6];
                for(int i=0;i<=n;i++){
                    float a=i*Mathf.PI*2/n;var p=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                    v[i*2]=p;v[i*2+1]=p+Vector3.up;c[i*2]=Color.white;c[i*2+1]=new Color(1,1,1,0);
                    if(i==n)break;
                    int k=i*2;t[i*6]=k;t[i*6+1]=k+1;t[i*6+2]=k+2;t[i*6+3]=k+2;t[i*6+4]=k+1;t[i*6+5]=k+3;
                }
                tube=new Mesh{name="Glow",vertices=v,colors=c,triangles=t};
                glow=new Material(Resources.Load<Shader>("VirtualCity/Glow"));
            }
            var o=Node("Glow",parent,at);
            o.gameObject.AddComponent<MeshFilter>().sharedMesh=tube;
            var draw=o.gameObject.AddComponent<MeshRenderer>();
            draw.sharedMaterial=glow;draw.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;draw.receiveShadows=false;
            tints??=new MaterialPropertyBlock();tints.Clear();tints.SetColor(Tone,color);draw.SetPropertyBlock(tints);
            o.localScale=new Vector3(radius,height,radius);
            return o;
        }
        static readonly int Tone=Shader.PropertyToID("_Tone");
        static readonly Color Pink=new(1,.24f,.56f,.85f),Amber=new(1,.72f,.18f,.9f);

        internal void Mark(Vector2[] points,bool crates,bool photo=false)
        {
            Unmark();ordered=!crates&&!photo;
            foreach(var p in points){
                var at=new Vector3(p.x,.02f,p.y);
                if(physics.Raycast(origin+at+Vector3.up*3,Vector3.down,out var ground,5,1<<Ground))at.y=ground.point.y+.015f;
                var hold=Node("Mark",transform,at);
                Glow(hold,Vector3.zero,crates?.95f:photo?1.5f:2.6f,crates?1.5f:photo?2.2f:3.2f,crates||photo?Amber:Pink);
                if(crates){
                    var box=Part("Crates",hold,Vector3.up*.02f);box.localScale=Vector3.one*.72f;
                }
                marks.Add(hold);
            }
        }
        // A ring in front of a building, for the place a mission leads to.
        bool ordered;
        internal void MarkDoor(int site)
        {
            Unmark();ordered=false;
            var hold=Node("Mark",transform,Doors[site]+new Vector3(0,.01f,-.62f));
            Glow(hold,Vector3.zero,.92f,2.1f,Pink);marks.Add(hold);
        }
        internal void Unmark(int i){if(i<marks.Count)marks[i].gameObject.SetActive(false);}
        // The stop to drive to, and the one after it, smaller, so that a corner never comes as a surprise.
        int current;
        internal void OnlyMark(int i){current=i;for(int k=0;k<marks.Count;k++)marks[k].gameObject.SetActive(k==i||k==i+1);}
        internal void Unmark()
        {
            foreach(var m in marks)Destroy(m.gameObject);
            marks.Clear();
        }
        // Points at the nearest car of a kind. tail: keep to the same one and let it drive on.
        internal void Seek(int kind,bool tail)
        {
            if(kind==wanted&&tail==shadowing)return;
            wanted=kind;shadowing=tail;quarry=null;looked=0;
            if(kind<0&&arrow)arrow.gameObject.SetActive(false);
        }
        void MarkLife(float dt)
        {
            float pulse=1+.05f*Mathf.Sin(clock*4);
            for(int k=0;k<marks.Count;k++){
                var m=marks[k];if(!m.gameObject.activeSelf)continue;
                m.GetChild(0).localRotation=Quaternion.Euler(0,clock*40,0);
                float size=k==current+1&&ordered?.5f:1;
                m.localScale=new Vector3(pulse,1,pulse)*size;
                if(m.childCount>1)m.GetChild(1).localPosition=Vector3.up*(.12f+.06f*Mathf.Sin(clock*2.6f));
            }
            looked-=dt;
            if(wanted>=0 && looked<=0 && (quarry==null||!shadowing)){
                looked=.8f;
                var me=Driving?driven.body.position:walker.transform.position;
                float best=float.MaxValue;var pick=quarry;
                if(pick!=null&&!drivers.Contains(pick))pick=null;
                if(pick!=null)best=(pick.car.body.position-me).sqrMagnitude-900;
                foreach(var d in drivers)if(Fleetlist[wanted]==d.car.kind){
                    var to=d.car.body.position-me;float gap=to.sqrMagnitude;
                    // To follow: rather one that drives away from Jack, and not right at his bumper.
                    if(shadowing){float far=to.magnitude+(Vector3.Dot(d.car.body.transform.forward,to)<0?45:0)+(gap<14*14?30:0);gap=far*far;}
                    if(gap<best){best=gap;pick=d;}
                }
                quarry=pick;
            }
            bool show=quarry!=null&&drivers.Contains(quarry)&&Inside<0;
            if(show&&!arrow){
                const int n=20;
                var v=new List<Vector3>();var s=new List<Vector3>();var c=new List<Color32>();var t=new List<int>();
                var white=new Color32(255,255,255,3);
                for(int i=0;i<n;i++){
                    float a=i*Mathf.PI*2/n,b=(i+1)*Mathf.PI*2/n,m=(a+b)/2;
                    Vector3 P(float x)=>new(Mathf.Cos(x)*.42f,.95f,Mathf.Sin(x)*.42f);
                    int k=v.Count;
                    v.AddRange(new[]{Vector3.zero,P(b),P(a),new Vector3(0,1.08f,0),P(a),P(b)});
                    var side=new Vector3(Mathf.Cos(m),-.42f,Mathf.Sin(m)).normalized;
                    s.AddRange(new[]{side,side,side,Vector3.up,Vector3.up,Vector3.up});
                    for(int q=0;q<6;q++){c.Add(white);t.Add(k+q);}
                }
                cone=new Mesh{name="Arrow"};cone.SetVertices(v);cone.SetNormals(s);cone.SetColors(c);cone.SetTriangles(t,0);
                meshes["Arrow"]=cone;arrow=Part("Arrow",transform,Vector3.zero);
                Paint(arrow,new Color(1,.25f,.55f),true);
            }
            if(!arrow)return;
            arrow.gameObject.SetActive(show);
            if(show){
                arrow.position=quarry.car.body.position+Vector3.up*(1.75f+.16f*Mathf.Sin(clock*4.4f));
                arrow.rotation=Quaternion.Euler(0,clock*90,0);
            }
        }
        // The car he has to take slows down when Jack comes near, or he could never catch it on foot.
        float Pace(Driver d,float goal)=>
            d==quarry && !shadowing && !Driving && (d.car.body.position-walker.transform.position).sqrMagnitude<30*30?Mathf.Min(goal,2.1f):
            // The van Jack follows takes its time while he is far behind, so one missed corner does not end the job.
            d==quarry && shadowing?Mathf.Min(goal,(d.car.body.position-origin-Where).sqrMagnitude>36*36?2.4f:5.2f):goal;
    }
}
