using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
public static class AsterEchoQA
{
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static AsterEchoQA()
    {
        EditorApplication.playModeStateChanged += s => {
            if(s!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool("AsterEchoQA",false))return;
            SessionState.EraseBool("AsterEchoQA");
            GameManager.Instance.StartCoroutine(RunTests());
        };
    }
    public static void Run()
    {
        if (PlayerSettings.productName != "MotionReview") throw new Exception("Use the isolated review project");
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        SessionState.SetBool("AsterEchoQA",true);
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
        Debug.Log("[AsterEchoQA] PASS");
        EditorApplication.Exit(0);
    }
    static void Assert(bool ok,string label){if(!ok)throw new Exception("[AsterEchoQA] "+label);}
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

    const string dir="EchoFrames";
    static ArcanePlayerUnit hero;
    static readonly Vector2Int A=new Vector2Int(2,3), B=new Vector2Int(4,3);
    static int Echoes(){
        int count=0;
        foreach(var sr in UnityEngine.Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
            if(sr.enabled && sr.name=="SpatialEchoVisual")count++;
        return count;
    }
    static int failures;
    static void Expect(bool ok,string label){
        if(!ok){failures++;Debug.LogError("[AsterEchoQA] FAIL "+label);}
    }
    static void Snap(string label){
        Canvas.ForceUpdateCanvases();cam.Render();
        var old=RenderTexture.active;RenderTexture.active=rt;
        tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0,false);
        File.WriteAllBytes($"{dir}/{rt.width}-{label}.png",tex.EncodeToPNG());
        RenderTexture.active=old;
    }
    static UnityEngine.UI.Image Image(string name)=>
        (UnityEngine.UI.Image)typeof(PortraitPanel).GetField(name,Private).GetValue(PortraitPanel.Instance);
    static EnemyUnit Prepare(){
        hero=(ArcanePlayerUnit)TurnManager.Instance.GetPlayer();
        EnemyManager.Instance.Reset();FloorObjectManager.Instance.ClearAll();WallManager.Instance.ClearAll();
        hero.ForceMove(A);hero.StartTurn();
        var enemy=EnemySpawnManager.Instance.SpawnEnemy(9,new Vector2Int(7,7));
        GameUI.Instance.Refresh();return enemy;
    }
    static void Warp(Vector2Int pos){
        Assert(hero.TryUseSkill(1,pos)&&hero.GridPos==pos&&hero.HasSpatialEcho,"Q "+pos);
        GameUI.Instance.Refresh();
    }
    static void Clean(string label){
        Expect(!hero.HasSpatialEcho && Echoes()==0&&!Image("echoIcon").enabled,label+" active="+hero.HasSpatialEcho+" objects="+Echoes());
    }
    static IEnumerator Check(){
        yield return null;TitleScreen.Instance.Hide();Directory.CreateDirectory(dir);
        var gm=GameManager.Instance;var tm=TurnManager.Instance;
        cam=Camera.main;canvas=GameUI.Instance.GetComponent<Canvas>();
        CombatPresentationSettings.Density=1;UnityEngine.Random.InitState(515);
        Time.captureDeltaTime=1f/30f;
        foreach(int width in new[]{1280,1920}){
            gm.StartGame(3);yield return new WaitForSecondsRealtime(1.85f);
            Setup(width,width*9/16);yield return null;
            Prepare();yield return new WaitForSecondsRealtime(.85f);
            var portrait=Image("bigPortraitImage");var rtPortrait=portrait.rectTransform;
            var anchor=rtPortrait.anchoredPosition;var size=rtPortrait.sizeDelta;
            var sr=hero.GetComponent<SpriteRenderer>();
            var sprite=sr.sprite;var scale=hero.transform.localScale;
            Assert(sprite.texture.name=="Player_Stage3_Board","board "+sprite.texture.name);
            Snap("HP3");
            for(int hp=2;hp>=1;hp--){
                var origin=hero.GridPos;
                Warp(hp==2?B:A);Assert(hero.SpatialEchoPos==origin,"origin");
                yield return new WaitForSecondsRealtime(.36f);
                Assert(Echoes()==1,"one echo");
                var ratio=GameObject.Find("SpatialEchoVisual").transform.localScale.x/scale.x;
                Debug.Log($"[AsterEchoQA] {width} echo size {ratio:F3}");
                Expect(ratio>.85f&&ratio<1.05f,"echo scale");
                hero.TakeDamage(1);
                var frames=new System.Collections.Generic.HashSet<string>();
                float until=Time.unscaledTime+.65f;
                bool captured=false;
                while(Time.unscaledTime<until){
                    string name=portrait.sprite.name;
                    if(name.StartsWith("Stage3_Hit_"))frames.Add(name);
                    if(!captured&&frames.Count==2){Snap("hit"+hp);captured=true;}
                    yield return null;
                }
                Expect(frames.Count==3&&portrait.sprite.name.StartsWith("Stage3_HP"+hp+"_Idle"),"hit frames "+frames.Count+" "+portrait.sprite.name);
                Expect(hero.currentHp==hp&&sr.sprite==sprite&&Vector3.Distance(scale,hero.transform.localScale)<.001f,"board rest");
                Expect(rtPortrait.anchoredPosition==anchor&&rtPortrait.sizeDelta==size,"portrait drift");
                Snap("HP"+hp);
                tm.SkipTurn();yield return null;yield return null;
                Assert(gm.CurrentState==GameManager.GameState.EnemyTurn,"enemy turn "+gm.CurrentState);
                Clean("turn end "+hp);Snap("end"+hp);
                for(int n=0;n<150&&gm.CurrentState==GameManager.GameState.EnemyTurn;n++)yield return null;
                yield return null;Clean("next turn");Assert(gm.CurrentState==GameManager.GameState.PlayerTurn,"back");
            }
            hero.RefillTeleportForNewMap();Warp(B);
            gm.Pause();yield return null;Assert(gm.TryRetryCurrentMap(),"retry");
            yield return new WaitForSecondsRealtime(.75f);
            hero=(ArcanePlayerUnit)tm.GetPlayer();
            Clean("retry");Expect(hero.currentHp==3 && hero.GetComponent<SpriteRenderer>().sprite==sprite,"retry pose");Snap("retry");
            Prepare();yield return new WaitForSecondsRealtime(.65f);
            Warp(B);yield return new WaitForSecondsRealtime(.28f);
            Assert(hero.TryUseSkill(2,new Vector2Int(6,3)),"E");
            tm.OnPlayerActed();
            Assert(!hero.HasSpatialEcho&&Echoes()==1,"retain fired echo during shot");
            yield return new WaitForSecondsRealtime(.8f);
            Clean("E fade");
            for(int n=0;n<150&&gm.CurrentState==GameManager.GameState.EnemyTurn;n++)yield return null;
            var last=Prepare();yield return new WaitForSecondsRealtime(.65f);
            Warp(B);yield return new WaitForSecondsRealtime(.42f);
            last.TakeDamage(5);
            for(int n=0;n<150&&gm.CurrentState!=GameManager.GameState.MapClear;n++)yield return null;
            Assert(gm.CurrentState==GameManager.GameState.MapClear,"victory");
            yield return null;yield return null;Clean("victory");Snap("clear");
            gm.ReturnToIdle();yield return null;yield return null;
            Expect(Echoes()==0,"home");
            Debug.Log($"[AsterEchoQA] {width} complete");
        }
        Time.captureDeltaTime=0;Assert(failures==0,failures+" checks failed");
    }
}
