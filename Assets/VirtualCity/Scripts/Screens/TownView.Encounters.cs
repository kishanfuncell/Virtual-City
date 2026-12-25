using UnityEngine;
using static VirtualCity.TownLedger;

namespace VirtualCity
{
    public sealed partial class TownView
    {
        AudioSource speech;
        AudioClip playing;
        void StopVoice(){
            if(port)port.Silence();
            if(speech){speech.Stop();speech.clip=null;}
            if(playing)playing.UnloadAudioData();
            playing=null;
        }
        void PlayClip(AudioClip clip)
        {
            if(clip&&playing==clip)return;
            StopVoice();
            playing=clip;
            if(!speech){
                speech=gameObject.AddComponent<AudioSource>();
                speech.playOnAwake=false;
                speech.spatialBlend=0;
                speech.priority=15;
            }
            speech.clip=clip;
            speech.mute=!City.Host.VoiceOn;
            if(!clip)return;
            // Recordings are only read from storage when somebody speaks.
            if(clip.loadState!=AudioDataLoadState.Loaded)clip.LoadAudioData();
            speech.Play();
        }
        void UpdateVoice(){
            if(!speech)return;
            speech.mute=!City.Host.VoiceOn;
            port.Articulate(speech);
            if(speech.isPlaying)return;
            port.Speaker=-1;
            if(script==null&&line==3){line=2;DrawConversation();}
        }
        // The last Next, or Leave. A mission carries on in the street.
        void Finish()
        {
            StopVoice();
            if(script==null){port.EndTalk();DrawExplore();return;}
            if(turning)return;
            bool last=step>=Job.steps.Length-1;
            GoOut(()=>{
                port.EndTalk();script=null;
                if(last)Win();else{checkpoint=step+1;Advance();}
            });
        }
    }
}
