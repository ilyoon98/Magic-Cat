#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Runs only in the isolated review project. Captures engine PCM, never the microphone.
public sealed class BossMixQA : MonoBehaviour
{
    const string Flag="BossMixQA.Active";
    const BindingFlags Private=BindingFlags.NonPublic|BindingFlags.Instance;
    static string Root => Path.GetFullPath(Path.Combine(Application.dataPath,"../.."));
    static bool IsQA => Application.isBatchMode && Application.companyName=="CatsPlayQA" &&
        Application.productName=="CatsJourney17" && Path.GetFileName(Root)=="CatsJourney17";
    static GameManager Game => GameManager.Instance;
    static AudioManager Sound => AudioManager.Instance;
    static T Field<T>(object obj,string key) => (T)obj.GetType().GetField(key,Private).GetValue(obj);
    static void Require(bool ok,string why)
    {
        if(!ok) throw new InvalidOperationException("[MixQA] "+why);
    }
    public static void Run()
    {
        Require(IsQA,"isolated project only");
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        SessionState.SetBool(Flag,true);
        EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Load()
    {
        if(!IsQA || !SessionState.GetBool(Flag,false)) return;
        SessionState.EraseBool(Flag);
        new GameObject("Boss mix review").AddComponent<BossMixQA>();
    }
    static void Capture(FileStream file)
    {
        int n=AudioRenderer.GetSampleCountForCaptureFrame();
        if(n<=0) return;
        using var target=new NativeArray<float>(2*n,Allocator.Temp);
        Require(AudioRenderer.Render(target),"render");
        if(file==null) return;
        var bytes=new byte[sizeof(float)*target.Length];
        Buffer.BlockCopy(target.ToArray(),0,bytes,0,bytes.Length);
        file.Write(bytes,0,bytes.Length);
    }
    static void Cue(string id) => Sound.PlaySFX("SFX_"+id);
    static void Burst(int stage,AudioSource[] pool)
    {
        string hit=new[]{"","Impact_Centaur","Impact_Golem","Impact_Archmage"}[stage];
        string cue=new[]{"","Floor_Fire","Pierce","Archmage_WaveImminent"}[stage];
        for(int i=0;i<8;i++) { Cue(hit); Cue(cue); Cue("Hit"); }
        int Count(string key) => pool.Count(v=>v.isPlaying && v.clip && v.clip.name.EndsWith("SFX_"+key));
        Require(Count(hit)==1 && Count(cue)==1 && Count("Hit")==1,
            "burst "+stage+" "+Count(hit)+"/"+Count(cue)+"/"+Count("Hit"));
    }
    bool failed;
    void Update()
    {
        if(failed || Time.realtimeSinceStartup>600) EditorApplication.Exit(2);
    }
    IEnumerator Start()
    {
        Application.logMessageReceived+=(s,stack,t)=>{
            if(stack.Contains("UnityEditor.Search.SearchDatabase")) return;
            if(t==LogType.Error || t==LogType.Assert || t==LogType.Exception) failed=true;
        };
        yield return null;
        TitleScreen.Instance.Hide();
        var dir=Path.Combine(Root,"Mix");
        Directory.CreateDirectory(dir);
        var pool=Field<AudioSource[]>(Sound,"sfxVoices");
        var log=Path.Combine(dir,"mix.csv");
        File.WriteAllText(log,"stage,mode,frames,first,last,loopsAfter,rate,channels\n");
        var bg=Sound.BGMVolume;
        var fx=Sound.SFXVolume;
        Sound.SetSFXVolume(1);
        Sound.SetBGMVolume(.8f);
        UnityEngine.Random.InitState(132);
        Time.captureFramerate=30;
        Require(AudioSettings.speakerMode==AudioSpeakerMode.Stereo && AudioRenderer.Start(),"stereo offline recording");
        Debug.Log($"[MixQA] rate={AudioSettings.outputSampleRate}, dsp={AudioSettings.dspTime}");
        try
        {
            for(int stage=1;stage<=3;stage++)
            {
                Game.StartGame(stage);
                StageManager.Instance.AdvanceMap();
                for(int t=0;t<30;t++){yield return null; Capture(null);}
                foreach(string mode in new[]{"entry","retry","interrupt"})
                {
                    if(mode=="entry") StageManager.Instance.AdvanceMap();
                    else {Game.Pause(); Require(Game.TryRetryCurrentMap(),"retry");}
                    var panel=Field<BossWarningOverlay>(GameUI.Instance,"bossWarning");
                    Require(panel && panel.isActiveAndEnabled,"inactive panel");
                    int length=mode=="entry"?126:mode=="retry"?48:33;
                    int first=-1,last=-1;
                    using var file=File.Create(Path.Combine(dir,$"{stage}-{mode}.f32"));
                    // The overlay uses unscaled wall time. Offline audio advances in
                    // fixed blocks, so pace the editor to the same clock as the PCM.
                    double clock=0;
                    for(int t=0;t<length;t++)
                    {
                        if(mode=="interrupt" && t==11) Game.ReturnToIdle();
                        if(mode=="entry" && t==67) Burst(stage,pool);
                        if(t>0)
                            while(Time.realtimeSinceStartupAsDouble-clock<t/30d)
                                System.Threading.Thread.Sleep(1);
                        yield return null;
                        if(t==0)clock=Time.realtimeSinceStartupAsDouble;
                        int loops=pool.Count(v=>v.loop && v.clip);
                        Require(loops==0 || loops==2,"partial warning");
                        if(loops>0)
                        {
                            Require(panel.isActiveAndEnabled,"loop after exit");
                            if(first<0) first=t;
                            Require(t==first || last==t-1,"loop interrupted");
                            last=t;
                            foreach(var v in pool.Where(v=>v.loop))
                                Require(v.isPlaying && Mathf.Abs(v.clip.length/v.pitch-.8f)<.001f,"loop period");
                        }
                        else if(first>=0) Require(!panel.isActiveAndEnabled,"silent panel");
                        Capture(file);
                    }
                    int after=pool.Count(v=>v.loop && v.clip);
                    Require(Math.Abs(file.Length/8d/AudioSettings.outputSampleRate-length/30d)<.06,"PCM duration "+file.Length);
                    int expected=mode=="entry"?48:mode=="retry"?24:11;
                    string result=$"{stage},{mode},{length},{first},{last},{after},{AudioSettings.outputSampleRate},2";
                    Debug.Log("[MixQA] "+result);
                    File.AppendAllText(log,result+Environment.NewLine);
                    Require(first>=0 && Math.Abs(last-first+1-expected)<=2 &&
                        !panel.isActiveAndEnabled && after==0,"warning duration "+result);
                }
            }
        }
        finally
        {
            AudioRenderer.Stop();
            Sound.SetSFXVolume(fx);
            Sound.SetBGMVolume(bg);
            Time.captureFramerate=0;
        }
        Debug.Log("[MixQA] PASS");
        EditorApplication.Exit(failed?2:0);
    }
}
#endif
