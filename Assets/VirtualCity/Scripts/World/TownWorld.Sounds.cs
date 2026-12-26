using UnityEngine;

namespace VirtualCity
{
    // Footsteps and the car door. Every sound is tied to the pose on screen: a step when
    // the foot comes down, the latch, the stop and the slam when the door gets there.
    public sealed partial class TownWorld
    {
        AudioSource street,creak;
        AudioClip[] steps,strides;
        AudioClip latch,swing,stop,shut,cushion;
        int lastStep=-1;
        readonly float[] ahead=new float[2];
        readonly bool[] reaching=new bool[2];
        float sinceStep,walked;

        void BindSounds()
        {
            if(street)return;
            AudioClip Clip(string name)=>Resources.Load<AudioClip>("VirtualCity/Street/"+name);
            steps=new AudioClip[5];strides=new AudioClip[4];
            for(int i=0;i<steps.Length;i++)steps[i]=Clip("step"+i);
            for(int i=0;i<strides.Length;i++)strides[i]=Clip("run"+i);
            latch=Clip("latch");swing=Clip("swing");stop=Clip("stop");shut=Clip("shut");cushion=Clip("seat");
            street=gameObject.AddComponent<AudioSource>();
            street.playOnAwake=false;street.spatialBlend=0;
            creak=gameObject.AddComponent<AudioSource>();
            creak.playOnAwake=false;creak.spatialBlend=0;creak.clip=swing;creak.pitch=1.25f;
        }
        void Sound(AudioClip clip,float volume)
        {
            BindSounds();
            if(clip && City.Host.EffectsOn)street.PlayOneShot(clip,volume);
        }
        // The hinge is heard while the door moves, and not a moment longer.
        void Creak(float volume){BindSounds();if(City.Host.EffectsOn){creak.volume=volume;creak.Play();}}
        void Clunk(AudioClip clip,float volume){Sound(clip,volume);creak.Stop();}
        void Step(bool hard,float volume)
        {
            BindSounds();
            var set=hard?strides:steps;
            int i=Random.Range(0,set.Length);
            if(i==lastStep)i=(i+1)%set.Length;
            lastStep=i;sinceStep=0;
            Sound(set[i],volume*Random.Range(.86f,1f));
        }

        // Walking and running. A foot is on the ground the moment it stops gaining on the
        // body. In first person there is no body: count the same distance per step.
        void Footfalls(float dt,float distance,bool hard)
        {
            sinceStep+=dt;
            if(distance<=0){walked=0;ahead[0]=ahead[1]=0;reaching[0]=reaching[1]=false;return;}
            float loud=hard?.62f:.42f;
            if(FirstPerson && !InTransit){
                walked+=distance;
                float stride=hard?1.95f:1.13f;
                if(walked<stride)return;
                walked-=stride;Step(hard,loud);
                return;
            }
            for(int i=0;i<2;i++){
                float z=jack.root.InverseTransformPoint((i==0?leftFoot:rightFoot).position).z;
                bool gaining=z>ahead[i];
                if(reaching[i] && !gaining && ahead[i]>.1f && sinceStep>.2f)Step(hard,loud);
                reaching[i]=gaining;ahead[i]=z;
            }
        }

        // Getting in and out. last and now are times on the outside timeline, which runs
        // backwards when he gets out.
        void DoorSounds(float last,float now)
        {
            bool Passed(float at)=>leaving?last>at && now<=at:last<at && now>=at;
            void Feet(Tread[] track)
            {
                for(int i=leaving?2:1;i<track.Length;i++){
                    bool inside=i==track.Length-1 && !leaving;
                    if(Passed(leaving?track[i].from:track[i].to))Step(false,inside?.20f:.32f);
                }
            }
            Feet(leftSteps);Feet(rightSteps);
            const float End=TransferTime;
            if(!leaving){
                if(Passed(.45f))Sound(latch,.62f);
                if(Passed(.66f))Creak(.50f);
                if(Passed(1.97f))Clunk(stop,.40f);
                if(Passed(End-2.72f))Sound(cushion,.42f);
                if(Passed(End-1.36f))Creak(.34f);
                if(Passed(End-.55f))Clunk(shut,.68f);
            }else{
                if(Passed(End-.40f))Sound(latch,.55f);
                if(Passed(End-.52f))Creak(.42f);
                if(Passed(End-1.30f))Clunk(stop,.36f);
                if(Passed(End-2.15f))Sound(cushion,.34f);
                if(Passed(1.80f))Creak(.40f);
                if(Passed(.59f))Clunk(shut,.68f);
            }
        }
    }
}
