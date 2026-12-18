using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
public static class ArchmageCombatQA
{
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static ArchmageCombatQA()
    {
        EditorApplication.playModeStateChanged += s => {
            if(s!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool("ArchmageCombatQA",false))return;
            SessionState.EraseBool("ArchmageCombatQA");
            GameManager.Instance.StartCoroutine(RunTests());
        };
    }
    public static void Run()
    {
        if (PlayerSettings.productName != "MotionReview") throw new Exception("Use the isolated review project");
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        SessionState.SetBool("ArchmageCombatQA",true);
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
        Debug.Log("[ArchmageCombatQA] PASS");
        EditorApplication.Exit(0);
    }
    static void Assert(bool ok,string label){if(!ok)throw new Exception("[ArchmageCombatQA] "+label);}
    static Camera cam;
    static Canvas canvas;
    static Texture2D tex;
    static RenderTexture rt;
    static void Setup(int w,int h){
        if(rt!=null){cam.targetTexture=null;rt.Release();UnityEngine.Object.Destroy(rt);UnityEngine.Object.Destroy(tex);}
        rt=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32);
        tex=new Texture2D(864,864,TextureFormat.RGB24,false);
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
    static string dir="MageFrames";
    static int pxX,pxY;
    static void Capture(int id,int frame,bool full)
    {
        Canvas.ForceUpdateCanvases();cam.Render();
        var old=RenderTexture.active;RenderTexture.active=rt;
        tex.ReadPixels(new Rect(pxX,pxY,864,864),0,0,false);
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
    static bool Visible(string name){
        foreach(var sr in UnityEngine.Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
            if(sr.enabled && sr.sprite!=null && sr.sprite.texture.name==name)return true;
        return false;
    }
    static IEnumerator Check(){
        yield return null;TitleScreen.Instance.Hide();
        Directory.CreateDirectory(dir);
        var gm=GameManager.Instance;
        cam=Camera.main;canvas=GameUI.Instance.GetComponent<Canvas>();
        CombatPresentationSettings.Density=1;
        UnityEngine.Random.InitState(515);
        gm.StartGame(3);yield return new WaitForSecondsRealtime(1.65f);
        Setup(1920,1080);yield return null;
        var stages=StageManager.Instance;
        typeof(StageManager).GetProperty("CurrentMap").SetValue(stages,3);
        stages.SpawnCurrentMap();yield return new WaitForSecondsRealtime(4.2f);
        var center=(cam.WorldToScreenPoint(Board.GridToWorld(Vector2Int.zero))+cam.WorldToScreenPoint(Board.GridToWorld(new Vector2Int(7,7))))*.5f;
        pxX=Mathf.RoundToInt(center.x)-432;pxY=Mathf.RoundToInt(center.y)-432;
        var safe=new Vector2Int(1,0);
        Time.captureDeltaTime=1f/30f;
        foreach(int id in new[]{1,2,3}){
            hero=TurnManager.Instance.GetPlayer();
            var active=EnemyManager.Instance.GetActiveEnemies();
            Assert(active.Count==1 && active[0] is ArchmageUnit && Visible("ArchmagePoses"),"3-3 spawn");
            Assert(!Visible("ArchmageCircle") && !Visible("ArchmageStun"),"initial aura");
            EnemyManager.Instance.Reset();FloorObjectManager.Instance.ClearAll();
            hero.ForceMove(new Vector2Int(3,1));hero.StartTurn();
            var boss=(ArchmageUnit)Spawn(11,new Vector2Int(3,5));
            yield return new WaitForSecondsRealtime(.9f);GameUI.Instance.Refresh();
            var aura=boss.transform.Find("ArchmageAura").GetComponent<SpriteRenderer>();
            var body=boss.GetComponent<SpriteRenderer>();
            int Remaining()=>(int)typeof(ArchmageUnit).GetProperty("WaveTurnsRemaining",Private).GetValue(boss);
            bool Stunned()=>(bool)typeof(ArchmageUnit).GetProperty("IsStaggered",Private).GetValue(boss);
            bool wave=false,doll=false,threads=false;
            using(stream=File.Create($"{dir}/{id}.rgb")){
                for(int n=0;n<114;n++){
                    if(n==12){
                        UnityEngine.Random.InitState(54);
                        boss.ExecuteTurn(hero);
                        Assert(Remaining()==3 && aura.enabled && aura.sprite.texture.name=="ArchmageCircle" && aura.sortingOrder<body.sortingOrder,"charge");
                        int count=0;
                        foreach(var e in EnemyManager.Instance.GetActiveEnemies()) if(e is StarMothUnit && e.IsAlive)count++;
                        Assert(count==2,"moths");
                        int shields=0;
                        for(int x=0;x<8;x++)for(int y=0;y<8;y++)
                            if(Board.GetTile(new Vector2Int(x,y)).IsWaveShelter)shields++;
                        Assert(shields==7 && Board.GetTile(safe).IsWaveShelter && !Board.GetTile(hero.GridPos).IsWaveShelter,"shelter map");
                    }
                    if(n==29){
                        boss.ExecuteTurn(hero);
                        Assert(Remaining()==2 && aura.enabled,"charge continues");
                    }
                    if(id==1 && n==37)boss.TakeDamage(1);
                    if(n==46){
                        boss.ExecuteTurn(hero);
                        Assert(Remaining()==1 && aura.enabled,"imminent");
                    }
                    if(id==2 && n==62){
                        Assert(!Board.GetTile(safe).IsOccupied,"shelter occupied");
                        Assert(hero.TryUseSkill(1,safe) && hero.GridPos==safe,"Q into shelter");
                        GameUI.Instance.Refresh();
                    }
                    if(n==70 && id==2){
                        var status=(UnityEngine.UI.Text)typeof(GameUI).GetField("bossCastStatusText",Private).GetValue(GameUI.Instance);
                        Assert(status.text.Contains("파동 안전"),"Q hint");
                    }
                    if(id==1 && n==64){
                        boss.TakeDamage(2);
                        Assert(Stunned() && Remaining()==0 && aura.enabled && aura.sprite.texture.name=="ArchmageStun","interrupt");
                    }
                    if(n==(id==1?95:76)){
                        boss.ExecuteTurn(hero);
                        Assert(Remaining()==0 && !aura.enabled && !Stunned(),"release / spent stun");
                        Assert(!Board.GetTile(safe).IsWaveShelter,"stale shield");
                        Assert(id==3 ? !hero.IsAlive : hero.currentHp==3,"exposure "+id);
                    }
                    if(n>=76 && n<106){
                        wave|=Visible("ArchmageWave");
                        doll|=Visible("Player_Stage3_Doll");
                        threads|=Visible("ArchmageThreads");
                    }
                    Capture(id,n,n==35||n==58||n==73||n==85||n==91||n==99);
                    yield return null;
                }
            }
            Debug.Log($"[ArchmageCombatQA] case {id} wave={wave} doll={doll} threads={threads}");
            Assert(wave==(id!=1) && doll==(id==3) && threads==(id==3),"effect routing");
            if(id<3){
                Assert((bool)typeof(StageManager).GetMethod("RetryCurrentMap",Private).Invoke(stages,null),"retry failed");
                yield return new WaitForSecondsRealtime(.8f);
            }
        }
        Time.captureDeltaTime=0;
    }
}
