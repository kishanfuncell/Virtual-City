using System.Collections.Generic;
using UnityEngine;

namespace VirtualCity
{
    public sealed partial class TownWorld
    {
        // Drive the story head and matching beard together, after the pose sampler.
        internal const int JackVoice = 39;
        readonly Dictionary<int,List<(SkinnedMeshRenderer skin,int shape,bool rounded)>> mouths=new();
        readonly float[] window=new float[1200]; // 50 ms at the supplied 24 kHz
        int activeMouth=-1;
        Vector2 vowels;

        void ApplyMouth(int id,Vector2 weights)
        {
            if(!mouths.TryGetValue(id,out var shapes)){
                shapes=new();
                var actor=id==JackVoice?jack:System.Array.Find(hosts,h=>h!=null&&h.id==id)??(fare?.id==id?fare.who.b.f:former?.id==id?former.who.b.f:null);
                if(actor==null)return;
                foreach(var skin in actor.rig.GetComponentsInChildren<SkinnedMeshRenderer>(true)){
                    foreach(int key in FaceShapes.Resolve(skin.sharedMesh,"Mouth AAA"))
                        shapes.Add((skin,key,false));
                    foreach(int key in FaceShapes.Resolve(skin.sharedMesh,"Mouth OOO"))
                        shapes.Add((skin,key,true));
                }
                mouths.Add(id,shapes);
            }
            foreach(var slot in shapes)
                slot.skin.SetBlendShapeWeight(slot.shape,slot.rounded?weights.y:weights.x);
        }

        internal void Silence()
        {
            if(activeMouth>=0)ApplyMouth(activeMouth,Vector2.zero);
            activeMouth=-1;
            vowels=Vector2.zero;
        }

        internal void Articulate(AudioSource voice)
        {
            if(activeMouth!=Speaker)Silence();
            if(Speaker<0 || !voice || !voice.isPlaying || !voice.clip){Silence();return;}
            activeMouth=Speaker;
            var clip=voice.clip;
            int start=voice.timeSamples;
            int length=Mathf.Min(clip.samples-start,window.Length);
            // Read a centred window from the source rather than music or mic
            // output. This also follows the timeline when the player mutes VO.
            int before=Mathf.Min(start,window.Length/3);
            var target=Vector2.zero;
            if(length>0 && clip.GetData(window,start-before)){
                float low=0,energy=0,bass=0,brightness=0,prev=0;
                int count=Mathf.Min(window.Length,length+before);
                for(int j=0;j<count;j++){
                    float v=window[j];
                    low+=.115f*(v-low);
                    bass+=low*low;
                    energy+=v*v;
                    brightness+=(v-prev)*(v-prev);prev=v;
                }
                // Approximation for the game's two vowel shapes. Suppress fricatives
                // and favour the rounded mouth on low, sustained sounds.
                float rms=Mathf.Sqrt(energy/count);
                if(rms>.009f){
                    float open=Mathf.Clamp01((rms-.009f)*8.8f);
                    float hiss=Mathf.InverseLerp(.13f,.8f,brightness/energy);
                    float round=Mathf.InverseLerp(.31f,.84f,bass/energy);
                    target=new Vector2(84*(1-.81f*round),72*round)*open*(1-.88f*hiss);
                }
            }
            vowels=Vector2.Lerp(vowels,target,1-Mathf.Exp(-Time.unscaledDeltaTime*34));
            ApplyMouth(activeMouth,vowels);
        }
    }
}
