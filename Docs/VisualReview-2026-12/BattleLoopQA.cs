using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using Unity.Profiling;
using System.Collections.Generic;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
public static class BattleLoopQA
{
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static BattleLoopQA()
    {
        EditorApplication.playModeStateChanged += s => {
            if(s!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool("BattleLoopQA",false))return;
            SessionState.EraseBool("BattleLoopQA");
            GameManager.Instance.StartCoroutine(RunTests());
        };
    }
    public static void Run()
    {
        if (PlayerSettings.productName != "MotionReview") throw new Exception("Use the isolated review project");
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        SessionState.SetBool("BattleLoopQA",true);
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
        Debug.Log("[BattleLoopQA] PASS");
        EditorApplication.Exit(0);
    }
    static void Assert(bool ok,string label){if(!ok)throw new Exception("[BattleLoopQA] "+label);}
    static Camera cam;
    static Canvas canvas;
    static Texture2D tex;
    static RenderTexture rt;
    static void Setup(int w,int h){
        if(rt!=null){cam.targetTexture=null;rt.Release();UnityEngine.Object.Destroy(rt);UnityEngine.Object.Destroy(tex);}
        rt=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32);
        tex=new Texture2D(8,8,TextureFormat.RGB24,false);
        rt.Create();cam.targetTexture=rt;cam.aspect=(float)w/h;
        canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=cam;canvas.planeDistance=1;
        Canvas.ForceUpdateCanvases();
        var layout=canvas.transform.Find("BattleLayout").GetComponent("StarLayout");
        layout.GetType().GetMethod("Fit",Private).Invoke(layout,null);
        Canvas.ForceUpdateCanvases();cam.Render();cam.Render();
    }


    static string dir="LoopMetrics";

    static void Measure(int pass,List<double> frames,List<double> main,ProfilerRecorder textures){
        frames.Sort();main.Sort();long bytes=0;int count=0;
        foreach(var texture in Resources.FindObjectsOfTypeAll<Texture2D>()){
            if(texture==null)continue;
            count++;bytes+=UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(texture);
        }
        var sourceCount=AudioManager.Instance.GetComponentsInChildren<AudioSource>().Length;
        int loops=0;foreach(var v in AudioManager.Instance.GetComponentsInChildren<AudioSource>())
            if(v.loop&&v.clip!=null&&v.name!="Music A"&&v.name!="Music B"&&!v.name.StartsWith("Combat Pressure"))loops++;
        int systems=0,particles=0;
        foreach(var ps in UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None)){systems++;particles+=ps.particleCount;}
        int fading=UnityEngine.Object.FindObjectsByType<SkillProjectile>(FindObjectsSortMode.None).Length;
        int marks=0;
        foreach(var sr in UnityEngine.Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
            if(sr.enabled&&(sr.name=="WallRoute"||sr.name=="ChargeRoute"))marks++;
        double median=frames[frames.Count/2],p95=frames[(int)(frames.Count*.95f)];
        double thread=main.Count==0?-1:main[main.Count/2],tex=textures.Valid?textures.LastValue/1048576d:-1;
        Debug.Log($"[BattleLoopQA] pass={pass} frames={frames.Count} median={median:F2} p95={p95:F2} cpu={thread:F2} tex={tex:F1} all={count}/{bytes/1048576d:F1} particles={systems}/{particles} sound={sourceCount}/{loops} shots={fading} marks={marks}");
        Assert(loops==0&&sourceCount==13&&fading==0&&marks==0&&particles==0,"idle cleanup");
    }
    static IEnumerator Check(){
        yield return null;TitleScreen.Instance.Hide();Directory.CreateDirectory(dir);
        var gm=GameManager.Instance;var sm=StageManager.Instance;
        cam=Camera.main;canvas=GameUI.Instance.GetComponent<Canvas>();
        CombatPresentationSettings.Density=2;
        Time.captureFramerate=0;
        Setup(1280,720);
        using(var mainThread=ProfilerRecorder.StartNew(ProfilerCategory.Internal,"Main Thread",32))
        using(var textures=ProfilerRecorder.StartNew(ProfilerCategory.Memory,"Texture Memory",32)){
            for(int pass=0;pass<4;pass++){
                UnityEngine.Random.InitState(418);
                var times=new List<double>();var cpu=new List<double>();
                for(int stage=1;stage<=3;stage++){
                    gm.StartGame(stage);yield return new WaitForSecondsRealtime(.65f);
                    for(int map=1;map<=3;map++){
                        if(map>1){sm.AdvanceMap();yield return new WaitForSecondsRealtime(.34f);}
                        Assert(sm.CurrentMap==map&&sm.CurrentStage==stage,"map");
                        if(map==1){
                            gm.Pause();Assert(gm.TryRetryCurrentMap(),"retry");yield return new WaitForSecondsRealtime(.5f);
                        }
                        var foe=EnemyManager.Instance.GetActiveEnemies().Find(x=>x.IsAlive&&x.currentHp>1);
                        if(foe!=null)foe.TakeDamage(1);
                        var hero=TurnManager.Instance.GetPlayer();
                        EffectManager.Instance.PlayHeal(hero.transform.position);
                        double last=Time.realtimeSinceStartupAsDouble;
                        for(int i=0;i<24;i++){
                            yield return null;
                            double t=Time.realtimeSinceStartupAsDouble;
                            times.Add(1000*(t-last));last=t;
                            if(mainThread.Valid&&mainThread.LastValue>0)cpu.Add(mainThread.LastValue/1e6);
                        }
                    }
                    gm.ReturnToIdle();yield return new WaitForSecondsRealtime(.39f);
                }
                yield return new WaitForSecondsRealtime(.55f);
                Measure(pass,times,cpu,textures);
            }
        }
        CombatPresentationSettings.Density=1;
    }
}
