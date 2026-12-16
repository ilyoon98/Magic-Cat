using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
public static class BattleAudioQA
{
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static BattleAudioQA()
    {
        EditorApplication.playModeStateChanged += s => {
            if(s!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool("BattleAudioQA",false))return;
            SessionState.EraseBool("BattleAudioQA");
            GameManager.Instance.StartCoroutine(RunTests());
        };
    }
    public static void Run()
    {
        if (PlayerSettings.productName != "MotionReview") throw new Exception("Use the isolated review project");
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        SessionState.SetBool("BattleAudioQA",true);
        EditorApplication.EnterPlaymode();
    }
    static IEnumerator RunTests()
    {
        var it=Check();
        while(true){
            bool more;
            try { more=it.MoveNext(); }
            catch(Exception ex){ Debug.LogException(ex);EditorApplication.Exit(1);yield break; }
            if(!more)break;
            yield return it.Current;
        }
        Debug.Log("[BattleAudioQA] PASS");
        EditorApplication.Exit(0);
    }
    static void Assert(bool ok,string label){if(!ok)throw new Exception("[BattleAudioQA] "+label);}

    const string dir="SoundFrames";
    static AudioManager Sound=>AudioManager.Instance;
    static T Read<T>(string key)=>(T)typeof(AudioManager).GetField(key,Private).GetValue(Sound);
    static AudioSource Bed=>Read<AudioSource>("ambience");
    static AudioSource[] Voices=>Read<AudioSource[]>("sfxVoices");
    static void Cue(string key)=>Sound.PlaySFX("SFX_"+key);
    static void Warning(bool open)=>typeof(AudioManager).GetMethod(open?"StartBossWarningLoop":"StopBossWarningLoop",Private).Invoke(Sound,null);
    static int Loops()=>Array.FindAll(Voices,v=>v.loop&&v.clip!=null).Length;
    static int Count(string key)=>Array.FindAll(Voices,v=>v.clip!=null&&v.clip.name.EndsWith("SFX_"+key)).Length;
    static void Record(FileStream file){
        int samples=AudioRenderer.GetSampleCountForCaptureFrame();
        if(samples<=0)return;
        using(var target=new Unity.Collections.NativeArray<float>(samples*2,Unity.Collections.Allocator.Temp)){
            AudioRenderer.Render(target);
            var data=target.ToArray();
            var bytes=new byte[sizeof(float)*data.Length];
            Buffer.BlockCopy(data,0,bytes,0,bytes.Length);
            file.Write(bytes,0,bytes.Length);
        }
    }
    static IEnumerator Check(){
        yield return null;TitleScreen.Instance.Hide();Directory.CreateDirectory(dir);
        var gm=GameManager.Instance;var sm=StageManager.Instance;
        float originalBgm=Sound.BGMVolume,originalSfx=Sound.SFXVolume;
        Sound.SetSFXVolume(1);Sound.SetBGMVolume(.8f);
        UnityEngine.Random.InitState(132);
        Time.captureFramerate=30;
        bool recording=AudioRenderer.Start();
        Debug.Log($"[BattleAudioQA] recording={recording} rate={AudioSettings.outputSampleRate} channels={AudioSettings.speakerMode}");
        for(int stage=1;stage<=3;stage++){
            gm.StartGame(stage);
            int sources=Sound.GetComponentsInChildren<AudioSource>().Length;
            var source=Bed;
            Assert(source!=null&&source.loop&&source.clip!=null,"bed "+stage);
            var clip=source.clip;
            var pcm=new float[clip.samples];
            Assert(clip.GetData(pcm,0)&&pcm[0]==0&&pcm[pcm.Length-1]==0,"seam");
            double square=0;foreach(float x in pcm)square+=x*x;
            Debug.Log($"[BattleAudioQA] stage={stage} sources={sources} ambience={20*Math.Log10(Math.Sqrt(square/pcm.Length)):F1}dB");
            using(var f=File.Create($"{dir}/stage{stage}.f32")){
                for(int n=0;n<360;n++){
                    if(n==4)Sound.StopBGM();
                    if(n==47)Assert(source.volume>.3f,"audible");
                    if(n==60)Sound.CrossfadeBGM($"BGM_Stage{stage}",.4f);
                    if(stage==1){
                        if(n>=88&&n<=270){
                            int k=(n-88)/46;string key=new[]{"Fire","Earth","Wood","Water"}[k];
                            int phase=(n-88)%46;
                            if(phase==0)Cue("Rune_"+key);
                            if(phase==8){Cue("Land_"+key);Cue("Impact_Light");}
                            if(phase==22)Cue("Cast_"+key);
                            if(phase==34&&k!=1)for(int i=0;i<6;i++)Cue("Floor_"+key);
                        }
                    }
                    if(stage==2){
                        if(n==82)Cue("Cast_BlackMagic");
                        if(n==90){
                            for(int i=0;i<8;i++){Cue("Pierce");Cue("Impact_Heavy");}
                            Assert(Count("Pierce")==1,"pierce cooldown");
                        }
                        if(n==115)Cue("MoonChain");
                        if(n==120)Cue("SlimeSplit");
                        if(n==147)Cue("Cast_WhiteMagic");
                        if(n==171)Cue("SunSeal");
                        if(n==189)Cue("Heal");
                        if(n==232)Cue("GolemSlam");
                        if(n==238)Cue("Impact_Golem");
                    }
                    if(stage==3){
                        if(n==79)Cue("Cast_Teleport");
                        if(n==108)Cue("AstralSpark");
                        if(n==132){Cue("Cast_ArcaneBlast");Cue("AstralEcho");}
                        if(n==162)Cue("Archmage_WaveStart");
                        if(n==190){
                            Cue("Archmage_WaveImminent");
                            foreach(string cue in new[]{"Impact_Orc","Impact_Light","Impact_Heavy","Hit","Move","Pierce","Aim","Impact_Finish","Turn_Player","Impact_Goblin"})Cue(cue);
                            Assert(Count("Archmage_WaveImminent")==1,"voice priority");
                        }
                        if(n==215)Cue("Archmage_WaveCancel");
                        if(n==249)Cue("Archmage_WaveUnleash");
                    }
                    if(n==282){Warning(true);Assert(Loops()==2,"warnings");}
                    if(n==325){Warning(false);Assert(Loops()==0,"cancel");}
                    if(n==335){
                        Sound.SetBGMVolume(0);Sound.SetSFXVolume(0);
                        Warning(true);Assert(Loops()==2,"muted loops");
                        foreach(var v in Sound.GetComponentsInChildren<AudioSource>())Assert(v.volume==0||v.clip==null,"mute "+v.name+" "+v.volume);
                    }
                    if(n==350){Sound.SetSFXVolume(1);Sound.SetBGMVolume(.8f);Warning(false);}
                    yield return null;
                    if(recording)Record(f);
                }
            }
            for(int i=0;i<4;i++){
                gm.Pause();Assert(gm.TryRetryCurrentMap(),"retry");
                yield return null;
                Assert(source==Bed&&source.clip==clip&&Sound.GetComponentsInChildren<AudioSource>().Length==sources,"reuse");
            }
            Warning(true);gm.ReturnToIdle();yield return null;
            Assert(Loops()==0&&source.clip==null&&source.volume==0,"exit");
            Debug.Log($"[BattleAudioQA] stage {stage} mute retry exit PASS");
        }
        if(recording)AudioRenderer.Stop();
        Sound.SetSFXVolume(originalSfx);Sound.SetBGMVolume(originalBgm);Time.captureFramerate=0;
    }
}
