using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
public static class RuneEnemiesQA
{
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static RuneEnemiesQA()
    {
        EditorApplication.playModeStateChanged += s => {
            if(s!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool("RuneEnemiesQA",false))return;
            SessionState.EraseBool("RuneEnemiesQA");
            GameManager.Instance.StartCoroutine(RunTests());
        };
    }
    public static void Run()
    {
        if (PlayerSettings.productName != "MotionReview") throw new Exception("Use the isolated review project");
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        SessionState.SetBool("RuneEnemiesQA",true);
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
        Debug.Log("[RuneEnemiesQA] PASS");
        EditorApplication.Exit(0);
    }
    static void Assert(bool ok,string label){if(!ok)throw new Exception("[RuneEnemiesQA] "+label);}
    static Camera cam;
    static Canvas canvas;
    static Texture2D tex;
    static RenderTexture rt;
    static void Setup(int w,int h){
        if(rt!=null){cam.targetTexture=null;rt.Release();UnityEngine.Object.Destroy(rt);UnityEngine.Object.Destroy(tex);}
        rt=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32);
        tex=new Texture2D(608,320,TextureFormat.RGB24,false);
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
    static string dir="MobFrames";
    static int pxX,pxY;
    static void Capture(int id,int frame,bool full)
    {
        Canvas.ForceUpdateCanvases();cam.Render();
        var old=RenderTexture.active;RenderTexture.active=rt;
        tex.ReadPixels(new Rect(pxX,pxY,608,320),0,0,false);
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
    static void NoOverlap(EnemyUnit unit,string name){
        var badge=unit.transform.Find("StatusMarkers/"+name).GetComponent<SpriteRenderer>();
        var hp=unit.transform.Find("HPDisplay/Border").GetComponent<SpriteRenderer>();
        var sign=unit.transform.Find("AttackIntentIndicator/WarningRing");
        Assert(badge.enabled&&badge.gameObject.activeInHierarchy&&badge.bounds.min.y>hp.bounds.max.y,name+" HP bar");
        if(sign!=null){
            var b=sign.GetComponent<SpriteRenderer>();
            Assert(!b.bounds.Intersects(badge.bounds),"overlap "+name);
        }
    }
    static IEnumerator Check(){
        yield return null;TitleScreen.Instance.Hide();Directory.CreateDirectory(dir);
        var gm=GameManager.Instance;var sm=StageManager.Instance;
        cam=Camera.main;canvas=GameUI.Instance.GetComponent<Canvas>();
        CombatPresentationSettings.Density=1;UnityEngine.Random.InitState(408);
        gm.StartGame(1);yield return new WaitForSecondsRealtime(1.95f);
        Setup(1920,1080);yield return null;
        var floors=FloorObjectManager.Instance;
        Time.captureDeltaTime=1f/30f;
        Center(P(2),P(5));
        foreach(int id in new[]{1,2,13}){
            ResetBoard(P(2));Spawn(1,P(7,7));
            int reach=id==2?2:1;
            var enemy=Spawn(id,P(id==13?4:5));var sr=enemy.GetComponent<SpriteRenderer>();
            yield return new WaitForSecondsRealtime(.73f);
            int contact=-1;
            using(stream=File.Create($"{dir}/attack{id}.rgb")){
                for(int n=0;n<136;n++){
                    if(n==10||n==38||n==68){enemy.ExecuteTurn(hero);enemy.RefreshWarning();}
                    if(n==33)Assert(enemy.GridPos==P(2+reach),"approach "+id+" at "+enemy.GridPos);
                    if(n==58)Assert(Board.GetTile(hero.GridPos).IsDanger&&enemy.HasAttackIntent,"forecast "+id);
                    if(n==94&&enemy.currentHp>1)enemy.TakeDamage(1);
                    if(n==109)enemy.TakeDamage(enemy.currentHp);
                    yield return null;
                    if(hero.currentHp<3&&contact<0){
                        contact=n;var sprite=sr.sprite;
                        Assert(sprite.rect.x==sprite.rect.width,"impact "+sprite.texture.name);
                        Assert(!Board.GetTile(hero.GridPos).IsDanger,"stale red");
                        Debug.Log($"[RuneEnemiesQA] id={id} contact={n} {sprite.texture.name} hp={hero.currentHp}");
                    }
                    if(n==111&&id==13)Assert(Visible("BriarHound_Stage1_LeafDissolve"),"leaf dissolve");
                    Capture(id,n,n==58||n==contact||n==97||n==112);
                }
            }
            Assert(contact>68&&contact<88&&hero.currentHp==3-(id==2?2:1),"damage "+id);
            Retry();yield return new WaitForSecondsRealtime(.85f);
        }
        ResetBoard(P(2));Spawn(13,P(6));var trap=floors.Spawn(FloorObject.ObjectType.Trap,P(3));
        floors.Spawn(FloorObject.ObjectType.Heart,P(4));
        floors.SpawnElement(FloorObject.ElementType.Earth,P(5));
        using(stream=File.Create($"{dir}/floor.rgb")){
            for(int n=0;n<115;n++){
                if(n==12)Assert(gm.CurrentState==GameManager.GameState.PlayerTurn&&hero.TryMove(Vector2Int.right),"enter trap");
                if(n==42){Assert(hero.currentHp==2&&!trap.IsActive,"trap");hero.StartTurn();floors.OnTurnStart();Assert(hero.TryMove(Vector2Int.right),"to heart");}
                if(n==70){Assert(hero.currentHp==3&&floors.GetAt(P(4))==null,"heart");hero.StartTurn();floors.OnTurnStart();}
                if(n==88)Assert(trap.IsActive&&!hero.TryMove(Vector2Int.right)&&!hero.TryAttackToward(P(6)),"rearm wall");
                yield return null;Capture(41,n,n==19||n==60||n==88);
            }
        }
        Debug.Log("[RuneEnemiesQA] trap heart wall PASS");
        Retry();yield return new WaitForSecondsRealtime(.82f);
        ResetBoard(P(3));var gob=Spawn(1,P(2));var orc=Spawn(2,P(5));
        yield return new WaitForSeconds(.85f);
        var status=orc.GetComponent<StatusEffectHandler>();
        floors.SpawnElement(FloorObject.ElementType.Wood,P(5)).TryActivate(orc);
        Assert(status.IsConductive,"conductive");
        yield return new WaitForSeconds(.6f);
        NoOverlap(orc,"Conductive");
        floors.SpawnElement(FloorObject.ElementType.Fire,P(5)).TryActivate(orc);
        Assert(!status.IsConductive&&status.HasAnyEffect(),"burn");
        gob.ExecuteTurn(hero);gob.RefreshWarning();orc.ExecuteTurn(hero);orc.RefreshWarning();
        yield return new WaitForSeconds(.8f);
        NoOverlap(orc,"Burn");
        using(stream=File.Create($"{dir}/duo.rgb")){
            int first=-1,second=-1;
            for(int n=0;n<61;n++){
                if(n==12){status.TickEffects();Assert(orc.currentHp==3 && !status.HasAnyEffect(),"burn damage");}
                if(n==30){gob.ExecuteTurn(hero);orc.ExecuteTurn(hero);}
                yield return null;
                if(hero.currentHp==2&&first<0)first=n;
                if(hero.currentHp==0&&second<0)second=n;
                Capture(40,n,n==3||n==first||n==second);
            }
            Assert(first>30&&second>first,"double "+first+" "+second);
            Debug.Log($"[RuneEnemiesQA] distinct goblin + orc {first}/{second} PASS");
        }
        Time.captureDeltaTime=0;
    }
}
