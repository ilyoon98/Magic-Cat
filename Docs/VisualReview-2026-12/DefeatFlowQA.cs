using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
public static class DefeatFlowQA
{
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static DefeatFlowQA()
    {
        EditorApplication.playModeStateChanged += s => {
            if(s!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool("DefeatFlowQA",false))return;
            SessionState.EraseBool("DefeatFlowQA");
            GameManager.Instance.StartCoroutine(RunTests());
        };
    }
    public static void Run()
    {
        if (PlayerSettings.productName != "MotionReview") throw new Exception("Use the isolated review project");
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        SessionState.SetBool("DefeatFlowQA",true);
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
        Debug.Log("[DefeatFlowQA] PASS");
        EditorApplication.Exit(0);
    }
    static void Assert(bool ok,string label){if(!ok)throw new Exception("[DefeatFlowQA] "+label);}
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
    static string dir="DefeatFrames";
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
    static Sprite Current=>Read<UnityEngine.UI.Image>(PortraitPanel.Instance,"bigPortraitImage").sprite;
    static string Portrait=>Current==null?"-":string.IsNullOrEmpty(Current.name)?Current.texture.name:Current.name;
    static void Press(string field){
        var btn=Scene<UnityEngine.UI.Button>(field);
        Assert(btn.isActiveAndEnabled&&btn.interactable,"button "+field);
        btn.onClick.Invoke();
    }
    static void IsolatedProgress(){
        Assert(Application.companyName=="MagicCatsVisualQA"&&Application.productName=="MotionReview","isolated preferences");
        ProgressManager.ResetAll();
    }

    static readonly string[] Keys={"Trap","Goblin","Orc","Centaur","Slime","Slime","Golem","Eyeball","ShadowHand","StarMoth","Doppelganger","Archmage","EclipseMarten","BriarHound","ChronoOwl"};
    static void Hit(EnemyUnit source,int amount, bool wave=false){
        var ctor=typeof(Unit).Assembly.GetType("CombatHitSource").GetConstructors(Private)[0];
        object context=ctor.Invoke(new object[]{source,null,null});
        typeof(Unit).GetMethod("TakeImpact",Private).Invoke(hero,new object[]{amount,context,wave});
    }
    static IEnumerator Check(){
        yield return null;Directory.CreateDirectory(dir);TitleScreen.Instance.Hide();
        cam=Camera.main;canvas=GameUI.Instance.GetComponent<Canvas>();
        var gm=GameManager.Instance;var sm=StageManager.Instance;
        IsolatedProgress();
        if(!CheatManager.Instance.ShowSensitiveImages)CheatManager.Instance.ToggleShowImages();
        CombatPresentationSettings.Density=1;UnityEngine.Random.InitState(204);
        var layout=new[]{new[]{1,2,13,3,0,1},new[]{4,5,7,8,12,6,0},new[]{9,10,14,11,0}};
        var observed=new System.Collections.Generic.HashSet<string>();
        for(int stage=1;stage<=3;stage++){
            ProgressManager.UnlockStage(stage);
            gm.StartGame(stage);yield return new WaitForSecondsRealtime(1.6f);
            Setup(1280,720);yield return null;
            var row=layout[stage-1];
            for(int i=0;i<row.Length;i++){
                int id=row[i];string key=Keys[id];int sample=stage*10+i;
                ResetBoard(new Vector2Int(3,3));
                var enemy=Spawn(id==0?row[0]:id,new Vector2Int(4,3));
                var other=Spawn(row[1],new Vector2Int(7,7));
                yield return new WaitForSecondsRealtime(.66f);
                bool fresh=observed.Add(stage+key);
                Assert(ProgressManager.IsDefeatUnlocked(stage,key)!=fresh,"before "+key);
                Assert(hero.currentHp==3&&Portrait.StartsWith($"Stage{stage}_HP3_Idle"),"restart "+Portrait);
                hero.TakeDamage(2);yield return new WaitForSecondsRealtime(.58f);
                Assert(Portrait.StartsWith($"Stage{stage}_HP1_Idle"),"low "+Portrait);
                if(id==0){
                    var trap=FloorObjectManager.Instance.Spawn(FloorObject.ObjectType.Trap,hero.GridPos);
                    Assert(trap.TryActivate(hero),"trap trigger");
                }else Hit(enemy,1,id==11);
                Hit(other,1);
                Assert(!hero.IsAlive&&GameManager.LastKillerName==key,$"last hit {key} vs {GameManager.LastKillerName}");
                float start=Time.unscaledTime;float reveal=-1,art=-1;bool played=false;
                while(!Result&&Time.unscaledTime-start<15){
                    yield return null;
                    float now=Time.unscaledTime-start;
                    if(hero!=null && (bool)typeof(Unit).GetProperty("IsPlayingDefeatPresentation",Private).GetValue(hero))played=true;
                    if(reveal<0&&Current!=null&&Current==Read<Sprite>(PortraitPanel.Instance,"defeatPortrait")){
                        reveal=now;GameUI.Instance.Refresh();Capture(sample,1);
                    }
                    if(art<0&&Scene<GameObject>("sceneRoot").activeInHierarchy)art=now;
                }
                var image=Scene<UnityEngine.UI.Image>("sceneImage");
                string result=image.sprite!=null?image.sprite.name:"missing";
                bool discovery=Scene<UnityEngine.UI.Text>("defeatDiscoveryText").enabled;
                Debug.Log($"[DefeatFlowQA] S{stage}/{id} {key} board={played} {Portrait} at {reveal:F2} to {result} at {art:F2} first={discovery}");
                Assert(Portrait.Contains("HP0_"+key),"portrait source "+Portrait);
                Assert(Result&&played&&reveal>=0&&art-reveal>=.62f&&result.EndsWith("_"+key),"sequence "+key);
                Assert(ProgressManager.IsDefeatUnlocked(stage,key)&&discovery==fresh,"unlocked "+key);
                Capture(sample,2);
                bool last=i==row.Length-1;
                Press(last?"btn2":"btn1");
                yield return null;float deadline=Time.unscaledTime+8;
                while(SpecialSceneController.Instance.IsTransitioning&&Time.unscaledTime<deadline)yield return null;
                Assert(!Result&&gm.CurrentState==(last?GameManager.GameState.Idle:GameManager.GameState.PlayerTurn),"next state "+gm.CurrentState);
                if(last)TitleScreen.Instance.Hide();
                yield return null;
            }
            var gallery=GalleryScreen.Instance;
            gallery.Show();
            typeof(GalleryScreen).GetMethod("OpenDetail",Private).Invoke(gallery,new object[]{stage});
            typeof(GalleryScreen).GetMethod("SetDetailCategory",Private).Invoke(gallery,new object[]{2});
            yield return new WaitForSecondsRealtime(.52f);
            int total=Read<int>(gallery,"defeatCount");
            var opened=Read<bool[,]>(gallery,"cellUnlocked");
            Assert(total==(stage==2?6:5),"size "+total);
            for(int j=0;j<total;j++)Assert(opened[1,j+3],"missing gallery cell "+j);
            Capture(stage,3);
            Debug.Log($"[DefeatFlowQA] gallery stage {stage} {total}/{total} PASS");
            gallery.Hide();yield return null;
        }
        Assert(observed.Count==16,"unique");
    }
}
