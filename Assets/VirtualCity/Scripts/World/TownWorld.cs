using System.Collections.Generic;
using UnityEngine;

namespace VirtualCity
{
    // The parts and people of Port Mercer, on a camera of its own far outside the story set.
    public sealed partial class TownWorld : MonoBehaviour
    {
        const int Layer = 30;
        readonly Dictionary<string,Mesh> meshes = new Dictionary<string,Mesh>();
        readonly List<Transform> motors = new List<Transform>();
        readonly List<Figure> people = new List<Figure>();
        Material paint;
        Texture2D streetSun;
        Camera view;
        RenderTexture target;
        float clock;
        class Figure
        {
            public Transform root, rig, hips;
            public TownPose pose;
            public AnimationClip clip;

            public float stepRate, crown=1.8f;
            public int id;
            public float phase;
            public Vector3 a, b;
        }
        Transform Node(string name,Transform parent,Vector3 point)
        {
            var go=new GameObject(name){layer=Layer};
            go.transform.SetParent(parent,false);
            go.transform.localPosition=point;
            return go.transform;
        }
        Transform Part(string key,Transform parent,Vector3 point)
        {
            var o=Node(key,parent,point);
            o.gameObject.AddComponent<MeshFilter>().sharedMesh=meshes[key];
            var draw=o.gameObject.AddComponent<MeshRenderer>();
            draw.sharedMaterial=paint;
            draw.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            draw.receiveShadows=false;
            draw.lightProbeUsage=UnityEngine.Rendering.LightProbeUsage.Off;
            draw.reflectionProbeUsage=UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return o;
        }
        Figure Person(int id,float scale,int seed,bool walking=false)
        {
            var role=Resources.Load<TownActor>(TownActor.Key(id));
            var f=new Figure{id=id,phase=seed*1.79f,clip=walking?role.walk:role.idle};
            f.root=Node(TownLedger.Called(id),transform,Vector3.zero);
            f.root.gameObject.SetActive(false);
            f.root.localScale=Vector3.one*scale;
            Shadow(f.root,new Vector3(0,.012f,0),1.05f,.9f,false);
            var actor=Instantiate(role.second&&City.Host.SecondJack?role.second:role.actor,f.root,false);
            actor.SetActive(true);
            f.rig=actor.transform;
            f.rig.localPosition=Vector3.zero;
            f.rig.localRotation=Quaternion.identity;
            foreach(var t in actor.GetComponentsInChildren<Transform>(true)){
                t.gameObject.layer=Layer;
                if(!f.hips && t.name=="root.x")f.hips=t;
            }
            foreach(var behaviour in actor.GetComponentsInChildren<Behaviour>(true)){
                behaviour.enabled=false;
                if(behaviour is MonoBehaviour)Destroy(behaviour);
            }
            f.pose=actor.AddComponent<TownPose>();
            foreach(var c in actor.GetComponentsInChildren<Collider>(true))c.enabled=false;
            foreach(var body in actor.GetComponentsInChildren<Rigidbody>(true))body.isKinematic=true;
            foreach(var r in actor.GetComponentsInChildren<Renderer>(true)){
                r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows=false;
                if(r is SkinnedMeshRenderer skin)skin.updateWhenOffscreen=false;
                if(r is ParticleSystemRenderer||r is TrailRenderer||r is LineRenderer)r.enabled=false;
            }
            f.root.gameObject.SetActive(true);
            f.stepRate=walking ? .94f : 1f;
            Sample(f);
            // Some hair and clothes carry bounds from another rig and would be culled in a
            // close shot. Give every part a box round the whole person.
            foreach(var skin in actor.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
                var anchor=skin.rootBone?skin.rootBone:skin.transform;
                skin.localBounds=new Bounds(anchor.InverseTransformPoint(f.root.position+Vector3.up*.95f*scale),
                    Vector3.one*2.4f*scale/Mathf.Abs(anchor.lossyScale.x));
            }
            foreach(var t in actor.GetComponentsInChildren<Transform>(true))
                if(t.name=="head.x")f.crown=t.position.y-f.root.position.y+.23f*scale;
            return f;
        }
        void Sample(Figure f)
        {
            f.rig.localPosition=Vector3.zero;
            f.pose.At(f.clip,Mathf.Repeat(clock*f.stepRate+f.phase,f.clip.length));
            if(f.hips){
                var pelvis=f.root.InverseTransformPoint(f.hips.position);
                f.rig.localPosition+=new Vector3(-pelvis.x,0,-pelvis.z);
            }
        }
        void Release(){
            if(target){view.targetTexture=null;target.Release();Destroy(target);}
        }
        void OnDestroy()
        {
            if(view)Release();
            if(thrift!=0&&QualitySettings.GetQualityLevel()==thriftLevel)QualitySettings.skinWeights=thrift;
            foreach(var m in meshes.Values)Destroy(m);
            if(paint)Destroy(paint);
            if(glass)Destroy(glass);
            if(streetSun)Destroy(streetSun);
        }
    }
}
