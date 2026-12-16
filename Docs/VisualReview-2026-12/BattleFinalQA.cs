using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
public static class BattleFinalQA
{
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static BattleFinalQA()
    {
        EditorApplication.playModeStateChanged += s => {
            if(s!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool("BattleFinalQA",false))return;
            SessionState.EraseBool("BattleFinalQA");
            GameManager.Instance.StartCoroutine(RunTests());
        };
    }
    public static void Run()
    {
        if (PlayerSettings.productName != "MotionReview") throw new Exception("Use the isolated review project");
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        SessionState.SetBool("BattleFinalQA",true);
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
        Debug.Log("[BattleFinalQA] PASS");
        EditorApplication.Exit(0);
    }
    static void Assert(bool ok,string label){if(!ok)throw new Exception("[BattleFinalQA] "+label);}
    static Camera cam;
    static Canvas canvas;
    static Texture2D tex;
    static RenderTexture rt;
    static void Setup(int w,int h){
        if(rt!=null){cam.targetTexture=null;rt.Release();UnityEngine.Object.Destroy(rt);UnityEngine.Object.Destroy(tex);}
        rt=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32);
        tex=new Texture2D(848,320,TextureFormat.RGB24,false);
        rt.Create();cam.targetTexture=rt;cam.aspect=(float)w/h;
        canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=cam;canvas.planeDistance=1;
        Canvas.ForceUpdateCanvases();
        var layout=canvas.transform.Find("BattleLayout").GetComponent("StarLayout");
        layout.GetType().GetMethod("Fit",Private).Invoke(layout,null);
        Canvas.ForceUpdateCanvases();cam.Render();cam.Render();
    }

    static BoardManager Board=>BoardManager.Instance;
    static PlayerUnit hero;
    static FileStream stream;
    static string dir="FinalFrames";
    static int pxX,pxY;
    static void Capture(int id,int frame,bool full)
    {
        Canvas.ForceUpdateCanvases();cam.Render();
        var old=RenderTexture.active;RenderTexture.active=rt;
        tex.ReadPixels(new Rect(pxX,pxY,848,320),0,0,false);
        var raw=tex.GetRawTextureData();stream.Write(raw,0,raw.Length);
        if (full) {
            var large=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            large.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0,false);
            File.WriteAllBytes($"{dir}/full-{id}-{frame}.png",large.EncodeToPNG());
            UnityEngine.Object.Destroy(large);
        }
        RenderTexture.active=old;
    }
    static EnemyUnit Spawn(int id,Vector2Int v)=>EnemySpawnManager.Instance.SpawnEnemy(id,v);
    static int Count(string name){
        int count=0;
        foreach(var sr in UnityEngine.Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
            if(sr.enabled && sr.sprite!=null && sr.sprite.texture.name==name)count++;
        return count;
    }
    static bool Visible(string name)=>Count(name)>0;
    static void Center(Vector2Int a,Vector2Int b){
        var m=(cam.WorldToScreenPoint(Board.GridToWorld(a))+cam.WorldToScreenPoint(Board.GridToWorld(b)))*.5f;
        pxX=Mathf.RoundToInt(m.x-tex.width*.5f);pxY=Mathf.RoundToInt(m.y-tex.height*.5f);
    }
    static void ResetBoard(Vector2Int pos){
        EnemyManager.Instance.Reset();FloorObjectManager.Instance.ClearAll();WallManager.Instance.ClearAll();
        hero=TurnManager.Instance.GetPlayer();hero.ForceMove(pos);hero.StartTurn();
        if(hero.currentHp<3)hero.Heal(3);
        GameUI.Instance.Refresh();
    }
    static void Retry(){
        Assert((bool)typeof(StageManager).GetMethod("RetryCurrentMap",Private).Invoke(StageManager.Instance,null),"retry");
    }

    static Vector2Int P(int x,int y=3)=>new Vector2Int(x,y);
    static string Portrait=>((UnityEngine.UI.Image)typeof(PortraitPanel).GetField("bigPortraitImage",Private).GetValue(PortraitPanel.Instance)).sprite.name;
    static IEnumerator Check(){
        yield return null;Directory.CreateDirectory(dir);TitleScreen.Instance.Hide();
        var gm=GameManager.Instance;
        cam=Camera.main;canvas=GameUI.Instance.GetComponent<Canvas>();
        CombatPresentationSettings.Density=1;UnityEngine.Random.InitState(305);
        gm.StartGame(1);yield return new WaitForSecondsRealtime(1.85f);
        Setup(1920,1080);yield return null;Time.captureFramerate=30;Center(P(0),P(7));
        ResetBoard(P(2));var last=Spawn(1,P(4));yield return new WaitForSecondsRealtime(.7f);
        int victory=-1,hit=-1;bool idle=false;
        using(stream=File.Create($"{dir}/victory.rgb")){
            for(int n=0;n<104;n++){
                if(n==10)hero.TakeDamage(1);
                if(n==43)last.TakeDamage(90);
                yield return null;
                if(hit<0&&Portrait.Contains("Hit_"))hit=n;
                if(n>19&&Portrait.Contains("HP2_Idle"))idle=true;
                if(victory<0&&Visible("RuneEarthSpark")&&Visible("RuneWaterSpark")){
                    victory=n;Assert(!ResultScreen.BlocksGameplayInput,"late reveal");
                }
                Capture(1,n,n==hit||(victory>=0&&n==victory+2)||n==36);
            }
        }
        Debug.Log($"[BattleFinalQA] hit={hit} idle={idle} win={victory} state={gm.CurrentState}");
        Assert(hit>=10&&idle&&victory>43&&gm.CurrentState==GameManager.GameState.MapClear,"lumi");
        ResultScreen.Instance.Hide();gm.ReturnToIdle();yield return null;yield return null;
        for(int stage=2;stage<=3;stage++){
            gm.StartGame(stage);yield return new WaitForSecondsRealtime(1.38f);
            ResetBoard(P(2));var id=stage==2?7:14;
            var a=Spawn(id,P(1,6));yield return new WaitForSecondsRealtime(.71f);
            int dist=Math.Min(a.attackRange,4);
            Assert(dist>=2,"distance");
            a.ForceMove(P(2+dist));
            var def=EnemyDataTable.Get(id);
            Assert(def.AttackType==EnemyDataTable.AttackType.Diamond&&a.IsInAttackRange(hero),"range "+id+" "+def.AttackType);
            WallManager.Instance.PlaceWall(P(3));Assert(!a.IsInAttackRange(hero),"wall");WallManager.Instance.ClearAll();
            var block=Spawn(1,P(3));Assert(!a.IsInAttackRange(hero),"unit block");block.ForceMove(P(7,7));
            hero.ForceMove(P(3,4));Assert(!a.IsInAttackRange(hero),"diagonal");hero.ForceMove(P(2));
            yield return new WaitForSecondsRealtime(.4f);
            int impact=-1;
            using(stream=File.Create($"{dir}/shot{stage}.rgb")){
                for(int n=0;n<104;n++){
                    if(n==10||n==52){a.ExecuteTurn(hero);a.RefreshWarning();}
                    if(n==41)Assert(a.HasAttackIntent&&Board.GetTile(P(2)).IsDanger&&!Board.GetTile(P(3,4)).IsDanger,"forecast "+id);
                    yield return null;
                    if(impact<0&&hero.currentHp<3)impact=n;
                    Capture(stage,n,n==41||n==impact);
                }
            }
            Debug.Log($"[BattleFinalQA] {id} {def.AttackType} range={def.AttackRange} shot={impact} HP={hero.currentHp}");
            Assert(impact>52&&hero.currentHp==3-a.attackDamage&&!Board.GetTile(P(2)).IsDanger,"impact "+id);
            gm.ReturnToIdle();yield return null;yield return null;
        }
        Time.captureFramerate=0;
        for(int j=0;j<6;j++){
            TitleScreen.Instance.Show();yield return null;
            TitleScreen.Instance.Hide();GalleryScreen.Instance.Show();yield return null;
            GalleryScreen.Instance.Hide();StageSelectScreen.Instance.Show();yield return null;
            StageSelectScreen.Instance.Hide();
        }
        TitleScreen.Instance.Show();yield return new WaitForSecondsRealtime(1.6f);
        var audio=AudioManager.Instance.GetComponentsInChildren<AudioSource>();
        foreach(var src in audio)if(src.loop&&src.clip!=null)Assert(src.clip.name.Contains("Title"),"lingering "+src.clip.name);
        Assert(audio.Length==13,"audio sources");
        Debug.Log("[BattleFinalQA] rapid home gallery selection PASS");
    }
}
