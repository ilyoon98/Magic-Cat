using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
public static class SlamQA
{
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static SlamQA()
    {
        EditorApplication.playModeStateChanged += s => {
            if(s!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool("SlamQA",false))return;
            SessionState.EraseBool("SlamQA");
            GameManager.Instance.StartCoroutine(RunTests());
        };
    }
    public static void Run()
    {
        if (PlayerSettings.productName != "MoonlitReview") throw new Exception("Use the isolated review project");
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        SessionState.SetBool("SlamQA",true);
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
        Debug.Log("[SlamQA] PASS");
        EditorApplication.Exit(0);
    }
    static void Assert(bool ok,string label){if(!ok)throw new Exception("[SlamQA] "+label);}
    static Camera cam;
    static Canvas canvas;
    static Texture2D tex;
    static RenderTexture rt;
    static void Setup(int w,int h){
        if(rt!=null){cam.targetTexture=null;rt.Release();UnityEngine.Object.Destroy(rt);UnityEngine.Object.Destroy(tex);}
        rt=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32);
        tex=new Texture2D(w,h,TextureFormat.RGB24,false);
        rt.Create();cam.targetTexture=rt;cam.aspect=(float)w/h;
        canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=cam;canvas.planeDistance=1;
        Canvas.ForceUpdateCanvases();
        var layout=canvas.transform.Find("BattleLayout").GetComponent("StarLayout");
        layout.GetType().GetMethod("Fit",Private).Invoke(layout,null);
        Canvas.ForceUpdateCanvases();cam.Render();cam.Render();
    }
    static void Capture(string name=null){
        Canvas.ForceUpdateCanvases();cam.Render();RenderTexture.active=rt;
        tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();
        if(name!=null)File.WriteAllBytes("NoxReel/"+name+".png",tex.EncodeToPNG());
        RenderTexture.active=null;
    }

    static BoardManager Board => BoardManager.Instance;
    static EnemyUnit Spawn(int id,Vector2Int pos) => EnemySpawnManager.Instance.SpawnEnemy(id,pos);
    static readonly Vector2Int Origin=new Vector2Int(1,3);
    static readonly Vector2Int Aim=new Vector2Int(5,3);
    static readonly Vector2Int Right=Vector2Int.right,Up=Vector2Int.up;
    static PlayerUnit hero;
    static FileStream stream;
    static void Clear(){
        EnemyManager.Instance.Reset();
        FloorObjectManager.Instance.ClearAll();
        WallManager.Instance.ClearAll();
        hero.PlaceOnBoard(Origin);
        hero.StartTurn();
        if(hero.currentHp<3){
            typeof(Unit).GetField("health",Private).SetValue(hero,3);
            GameUI.Instance.Refresh();
        }
        Spawn(5,new Vector2Int(7,7)); // Keep the board active after a defeat.
    }
    static void Frame(string label,int n){
        if(n!=4&&stream==null)return;
        Capture(n==4?label:null);
        if(stream!=null){var bytes=tex.GetRawTextureData();stream.Write(bytes,0,bytes.Length);}
    }
    static bool Visible(string clip){
        foreach(var sr in EffectManager.Instance.GetComponentsInChildren<SpriteRenderer>())
            if(sr.enabled&&sr.sprite!=null&&sr.sprite.texture.name=="Eclipse"+clip)return true;
        return false;
    }
    static int Marks(EnemyUnit e){
        int count=0;
        foreach(var sr in e.GetComponentsInChildren<SpriteRenderer>())
            if(sr.name=="WallRoute"&&sr.enabled)count++;
        return count;
    }
    static IEnumerator Check(){
        yield return null;TitleScreen.Instance.Hide();
        Directory.CreateDirectory("NoxReel");
        var gm=GameManager.Instance;var sm=StageManager.Instance;
        cam=Camera.main;canvas=GameUI.Instance.GetComponent<Canvas>();
        CombatPresentationSettings.Density=1;
        UnityEngine.Random.InitState(131);
        gm.StartGame(2);yield return new WaitForSecondsRealtime(1.25f);
        sm.AdvanceMap();yield return new WaitForSecondsRealtime(1.4f);
        sm.AdvanceMap();yield return new WaitForSecondsRealtime(2.6f);
        Assert(sm.CurrentMap==3,"2-3");
        hero=TurnManager.Instance.GetPlayer();
        Setup(1280,720);
        Time.captureDeltaTime=1f/30f;
        var settle=new WaitForSeconds(.9f);
        var walls=WallManager.Instance;
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-magicReel")>=0)
            stream=File.Create("NoxReel/slam.rgb");
        foreach(string scene in new[]{"wall","direct","blocked","removed"}){
            Clear();yield return settle;
            var boss=Spawn(6,Aim+Right);
            yield return settle;
            Assert(boss is GolemUnit,"golem");
            boss.ExecuteTurn(hero);
            for(int i=0;i<19;i++){yield return null;Frame(scene+"-move",i);}
            Assert(boss.GridPos==Aim&&!boss.HasAttackIntent,"step "+boss.GridPos);
            if(scene=="direct")hero.PlaceOnBoard(Aim-Right*2);
            else walls.PlaceWall(Aim-Right*2);
            if(scene=="blocked")Spawn(4,Origin+Right);
            yield return settle;
            boss.ExecuteTurn(hero);
            bool direct=scene=="direct",blocked=scene=="blocked";
            Assert(boss.HasAttackIntent&&Board.GetTile(Aim+2*Up+2*Right).IsDanger&&!Board.GetTile(Aim+3*Up).IsDanger,"square");
            Assert(Board.GetTile(hero.GridPos).IsDanger!=blocked,"forecast "+scene);
            int marks=Marks(boss);
            Debug.Log("[SlamQA] "+scene+" routes "+marks);
            Assert((marks>0)==(!direct&&!blocked),"route "+scene);
            boss.RefreshWarning();
            Assert(Marks(boss)==marks,"duplicate arrows");
            for(int i=0;i<32;i++){yield return null;Frame(scene+"-intent",i);}
            if(scene=="removed"){
                walls.ClearAll();boss.RefreshWarning();
                Assert(!Board.GetTile(Origin).IsDanger&&Marks(boss)==0,"route invalidated");
                walls.PlaceWall(Aim-Right*2);boss.RefreshWarning();
                Assert(Marks(boss)>0,"route restored");
                boss.TakeDamage(1);
                yield return settle;
                boss.TakeDamage(boss.currentHp);yield return null;
                Assert(!Board.GetTile(Origin).IsDanger&&Marks(boss)==0,"cleared on death");
                yield return settle;continue;
            }
            boss.ExecuteTurn(hero);
            Assert(Marks(boss)==0&&!boss.HasAttackIntent&&hero.currentHp==3,"windup");
            float slam=-1,crash=-1,hit=-1;
            for(int i=0;i<40;i++){
                yield return null;Frame(scene+"-slam",i);
                if(Visible("Slam")&&slam<0){slam=Time.time;Capture(scene+"-fist");}
                if(Visible("WallCrash")&&crash<0){crash=Time.time;Capture(scene+"-impact");}
                if(hero.currentHp<3&&hit<0)hit=Time.time;
            }
            Debug.Log($"[SlamQA] {scene} slam={slam:F3} crash={crash:F3} hit={hit:F3} hp={hero.currentHp}");
            Assert(slam>0&&hero.currentHp==(blocked?3:1),scene+" damage");
            if(direct)Assert(crash<0&&Mathf.Abs(hit-slam)<.05f,"direct sync");
            else if(blocked)Assert(crash<0&&hit<0,"blocked");
            else Assert(crash>slam+.16f&&Mathf.Abs(hit-crash)<.08f&&Board.GetTile(Origin+Right).IsWall,"wall contact");
        }
        stream?.Close();Time.captureDeltaTime=0;
        gm.ReturnToIdle();yield return null;
    }
}
