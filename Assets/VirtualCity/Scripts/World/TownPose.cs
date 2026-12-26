using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace VirtualCity
{
    // Puts a body into the pose of a clip at any moment, at once. AnimationClip.SampleAnimation does that in the
    // Editor, but not in a build: there it asks for an Animator, and without one everybody stands with their arms out.
    public sealed class TownPose : MonoBehaviour
    {
        readonly List<AnimationClip> clips=new();
        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        int now=-1;

        public void At(AnimationClip clip,float time)
        {
            if(!graph.IsValid())Begin();
            int n=clips.IndexOf(clip);
            if(n<0){
                n=clips.Count;clips.Add(clip);
                mixer.SetInputCount(n+1);
                graph.Connect(AnimationClipPlayable.Create(graph,clip),0,mixer,n);
            }
            if(n!=now){
                if(now>=0)mixer.SetInputWeight(now,0);
                mixer.SetInputWeight(n,1);now=n;
            }
            mixer.GetInput(n).SetTime(time);
            graph.Evaluate();
        }
        // A clip made for another body does not reach every bone, and what it misses would stand as in the model: arms
        // straight out. With this the rest of the body stays as it is in a clip of its own.
        public void Under(AnimationClip own)
        {
            if(!graph.IsValid())Begin();
            var layers=AnimationLayerMixerPlayable.Create(graph,2);
            graph.Connect(AnimationClipPlayable.Create(graph,own),0,layers,0);
            graph.Connect(mixer,0,layers,1);
            layers.SetInputWeight(0,1);layers.SetInputWeight(1,1);
            graph.GetOutput(0).SetSourcePlayable(layers);
        }
        void Begin()
        {
            if(!TryGetComponent<Animator>(out var animator))animator=gameObject.AddComponent<Animator>();
            animator.applyRootMotion=animator.fireEvents=false;
            animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            graph=PlayableGraph.Create("Town");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            mixer=AnimationMixerPlayable.Create(graph);
            AnimationPlayableOutput.Create(graph,"Town",animator).SetSourcePlayable(mixer);
        }
        void OnDestroy(){if(graph.IsValid())graph.Destroy();}
    }
}
