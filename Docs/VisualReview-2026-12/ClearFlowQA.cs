using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
public static class ClearFlowQA
{
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static ClearFlowQA()
    {
        EditorApplication.playModeStateChanged += s => {
            if(s!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool("ClearFlowQA",false))return;
            SessionState.EraseBool("ClearFlowQA");
            GameManager.Instance.StartCoroutine(RunTests());
        };
    }
    public static void Run()
    {
        if (PlayerSettings.productName != "MotionReview") throw new Exception("Use the isolated review project");
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        SessionState.SetBool("ClearFlowQA",true);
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
        Debug.Log("[ClearFlowQA] PASS");
        EditorApplication.Exit(0);
    }
    static void Assert(bool ok,string label){if(!ok)throw new Exception("[ClearFlowQA] "+label);}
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

    static BoardManager Board=>BoardManager.Instance;
    static PlayerUnit hero;
    static string dir="ClearFrames";
    static void Capture(int id,int frame)
    {
        Canvas.ForceUpdateCanvases();cam.Render();
        var old=RenderTexture.active;RenderTexture.active=rt;
        {
            var large=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            large.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0,false);
            File.WriteAllBytes($"{dir}/full-{id}-{frame}.png",large.EncodeToPNG());
            UnityEngine.Object.Destroy(large);
        }
        RenderTexture.active=old;
    }
    static EnemyUnit Spawn(int id,Vector2Int v)=>EnemySpawnManager.Instance.SpawnEnemy(id,v);
    static void ResetBoard(Vector2Int pos){
        EnemyManager.Instance.Reset();FloorObjectManager.Instance.ClearAll();WallManager.Instance.ClearAll();
        hero=TurnManager.Instance.GetPlayer();hero.ForceMove(pos);hero.StartTurn();
        if(hero.currentHp<3)hero.Heal(3);
        GameUI.Instance.Refresh();
    }
    static void Retry(){
        Assert((bool)typeof(StageManager).GetMethod("RetryCurrentMap",Private).Invoke(StageManager.Instance,null),"retry");
    }
    static T Read<T>(object owner,string field)=>(T)owner.GetType().GetField(field,Private).GetValue(owner);
    static T Scene<T>(string field)=>Read<T>(SpecialSceneController.Instance,field);
    static bool Result=>Scene<bool>("resultAcceptsInput");
    static string Portrait=>Read<UnityEngine.UI.Image>(PortraitPanel.Instance,"bigPortraitImage").sprite?.name??"-";
    static void Press(string field){
        var btn=Scene<UnityEngine.UI.Button>(field);
        Assert(btn.isActiveAndEnabled&&btn.interactable,"button "+field);
        btn.onClick.Invoke();
    }
    static void IsolatedProgress(){
        Assert(Application.companyName=="MagicCatsVisualQA"&&Application.productName=="MotionReview","isolated preferences");
        ProgressManager.ResetAll();
    }

    static IEnumerator Check(){
        yield return null;Directory.CreateDirectory(dir);TitleScreen.Instance.Hide();
        cam=Camera.main;canvas=GameUI.Instance.GetComponent<Canvas>();
        var gm=GameManager.Instance;var sm=StageManager.Instance;
        IsolatedProgress();CombatPresentationSettings.Density=1;UnityEngine.Random.InitState(119);
        if(CheatManager.Instance.ShowSensitiveImages)CheatManager.Instance.ToggleShowImages();
        gm.StartGame(1);yield return new WaitForSecondsRealtime(1.65f);
        Setup(1280,720);yield return null;
        hero=TurnManager.Instance.GetPlayer();
        hero.TakeDamage(2);yield return new WaitForSecondsRealtime(.52f);
        FloorObjectManager.Instance.Spawn(FloorObject.ObjectType.Trap,hero.GridPos).TryActivate(hero);
        float limit=Time.unscaledTime+8;bool pixel=false;
        while(!Result&&Time.unscaledTime<limit){
            if(Portrait.StartsWith("Stage1_HP0_Idle"))pixel=true;
            yield return null;
        }
        Assert(Result&&pixel&&Portrait.StartsWith("Stage1_HP0_Idle"),"pixel fallback "+Portrait);
        Press("btn1");yield return new WaitForSecondsRealtime(1.65f);
        Assert(!Result&&gm.CurrentState==GameManager.GameState.PlayerTurn,"retry");
        Debug.Log("[ClearFlowQA] pixel hp0 and retry PASS");
        for(int stage=1;stage<=3;stage++){
            for(int map=1;map<=3;map++){
                int id=10*stage+map;
                Assert(sm.CurrentStage==stage&&sm.CurrentMap==map&&gm.CurrentState==GameManager.GameState.PlayerTurn,"map "+id);
                Assert(!ProgressManager.IsMapCleared(stage,map),"early record");
                Assert(ProgressManager.IsStageUnlocked(stage),"locked "+stage);
                if(stage<3)Assert(!ProgressManager.IsStageUnlocked(stage+1),"early unlock");
                hero=TurnManager.Instance.GetPlayer();
                if(hero.currentHp<3)hero.Heal(3);
                yield return new WaitForSecondsRealtime(.42f);
                Assert(Portrait.StartsWith($"Stage{stage}_HP3_Idle"),"idle "+Portrait);
                Capture(id,0);
                if(stage==1&&map==1){
                    hero.TakeDamage(1);
                    float start=Time.unscaledTime;bool hit=false;
                    while(Time.unscaledTime-start<.65f){
                        if(!hit&&Portrait.StartsWith("Stage1_Hit_")){hit=true;Capture(id,3);}
                        yield return null;
                    }
                    Assert(hit&&hero.currentHp==2&&Portrait.StartsWith("Stage1_HP2_Idle"),"lumi idle");
                    Capture(id,4);hero.Heal(1);
                }
                // Normal damage and death callbacks, including both generations of slimes.
                for(int pass=0;pass<3;pass++){
                    foreach(var enemy in EnemyManager.Instance.GetActiveEnemies())
                        if(enemy!=null&&enemy.IsAlive)enemy.TakeDamage(99);
                    yield return null;
                }
                limit=Time.unscaledTime+12;
                var screen=ResultScreen.Instance;
                while(!Result&&!Read<GameObject>(screen,"panel").activeInHierarchy&&Time.unscaledTime<limit)yield return null;
                yield return new WaitForSecondsRealtime(.5f);
                Assert(gm.CurrentState==GameManager.GameState.MapClear&&ProgressManager.IsMapCleared(stage,map)&&ProgressManager.GetBestMapTurns(stage,map)>0,"record "+id);
                Assert(ResultScreen.BlocksGameplayInput||SpecialSceneController.Instance.IsTransitioning,"input blocked");
                Capture(id,1);
                if(map<3){
                    var msg=Read<UnityEngine.UI.Text>(screen,"recordText").text;
                    Assert(msg.Contains("첫 기록"),"first "+msg);
                    Read<UnityEngine.UI.Button>(screen,"primaryBtn").onClick.Invoke();
                }else{
                    Assert(Result&&ProgressManager.IsClearUnlocked(stage),"clear");
                    if(stage<3)Assert(ProgressManager.IsStageUnlocked(stage+1),"unlock");
                    Press(stage<3?"btn1":"btn2");
                }
                yield return null;
                limit=Time.unscaledTime+12;
                while(SpecialSceneController.Instance.IsTransitioning&&Time.unscaledTime<limit)yield return null;
                yield return new WaitForSecondsRealtime(map==2?3.7f:1.1f);
                Debug.Log($"[ClearFlowQA] {stage}-{map} clear best={ProgressManager.GetBestMapTurns(stage,map)} next={gm.CurrentState} PASS");
            }
        }
        Assert(gm.CurrentState==GameManager.GameState.Idle,"home");
        Capture(90,1);TitleScreen.Instance.Hide();gm.StartGame(1);yield return new WaitForSecondsRealtime(1.5f);
        GameUI.Instance.OpenMenu();yield return null;
        typeof(GameUI).GetMethod("GoStageSelect",Private).Invoke(GameUI.Instance,null);
        yield return new WaitForSecondsRealtime(.52f);
        Assert(gm.CurrentState==GameManager.GameState.Idle&&Read<GameObject>(StageSelectScreen.Instance,"panel").activeInHierarchy,"selection");
        Capture(91,1);
    }
}
