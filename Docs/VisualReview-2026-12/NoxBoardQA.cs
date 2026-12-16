using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
public static class NoxBoardQA
{
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static NoxBoardQA()
    {
        EditorApplication.playModeStateChanged += s => {
            if(s!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool("NoxBoardQA",false))return;
            SessionState.EraseBool("NoxBoardQA");
            GameManager.Instance.StartCoroutine(RunTests());
        };
    }
    public static void Run()
    {
        if (PlayerSettings.productName != "MotionReview") throw new Exception("Use the isolated review project");
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        SessionState.SetBool("NoxBoardQA",true);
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
        Debug.Log("[NoxBoardQA] PASS");
        EditorApplication.Exit(0);
    }
    static void Assert(bool ok,string label){if(!ok)throw new Exception("[NoxBoardQA] "+label);}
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
    static string dir="NoxFrames";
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
    const BindingFlags Static=BindingFlags.NonPublic|BindingFlags.Static;
    static void Aim(int index)=>typeof(PlayerInputController).GetMethod("SelectFromHud",Static).Invoke(null,new object[]{index});
    static int Selected=>(int)typeof(PlayerInputController).GetProperty("SelectedSkill",Static).GetValue(null);
    static PlayerInputController Input=>(PlayerInputController)typeof(PlayerInputController).GetField("_instance",Static).GetValue(null);
    static System.Collections.Generic.List<Vector2Int> Cells=>(System.Collections.Generic.List<Vector2Int>)typeof(PlayerInputController).GetField("previewTiles",Private).GetValue(Input);
    static void Target(Vector2Int pos){
        typeof(PlayerInputController).GetField("gamepadAiming",Private).SetValue(Input,true);
        typeof(PlayerInputController).GetField("gamepadAimCell",Private).SetValue(Input,pos);
        typeof(PlayerInputController).GetMethod("UpdateSkillPreview",Private).Invoke(Input,null);
    }
    static void Confirm()=>typeof(PlayerInputController).GetMethod("ConfirmSkill",Private).Invoke(Input,null);
    static Vector2Int P(int x,int y=3)=>new Vector2Int(x,y);
    static IEnumerator Check(){
        yield return null;Directory.CreateDirectory(dir);TitleScreen.Instance.Hide();
        cam=Camera.main;canvas=GameUI.Instance.GetComponent<Canvas>();
        var gm=GameManager.Instance;var sm=StageManager.Instance;
        CombatPresentationSettings.Density=1;UnityEngine.Random.InitState(162);
        var pad=UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Gamepad>();
        gm.StartGame(2);yield return new WaitForSecondsRealtime(1.55f);
        Setup(1920,1080);yield return null;
        var floor=FloorObjectManager.Instance;var walls=WallManager.Instance;
        Time.captureDeltaTime=1f/30;
        Center(P(0),P(7));
        for(int scene=0;scene<2;scene++){
            if(scene==1){sm.AdvanceMap();yield return new WaitForSecondsRealtime(1.55f);}
            Assert(sm.CurrentMap==scene+1,"map");
            ResetBoard(P(1));var marten=Spawn(12,P(7,6));
            if(scene==1)walls.PlaceWall(P(5));
            var end=P(scene==1?5:7);
            var nox=(BlackWhitePlayerUnit)hero;var q=hero.GetComponent<Skill_BlackMagic>();
            yield return new WaitForSecondsRealtime(.8f);
            var gauge=nox.Gauge;var before=marten.GridPos;
            Assert(gauge>=25&&gauge<=50,"carry "+gauge);
            marten.ExecuteTurn(hero);
            Assert((before-marten.GridPos).sqrMagnitude==1,"marten step "+marten.GridPos);
            yield return new WaitForSecondsRealtime(.5f);
            Aim(1);Aim(2);Assert(Selected==2,"Q to E");Aim(2);Assert(Selected==0,"E cancel");
            Aim(1);Target(P(7));Assert(Selected==1&&Cells.Count==(scene==1?3:6),"preview "+Cells.Count);
            Aim(1);Assert(Selected==0&&Cells.Count==0&&hero.ActionsUsed==0&&nox.Gauge==gauge,"cancel");
            Aim(1);Target(P(1));Confirm();Assert(Selected==1&&hero.ActionsUsed==0&&q.currentCooldown==0,"invalid");
            Target(P(7));int reached=-1;var goal=Board.GridToWorld(end);
            using(stream=File.Create($"{dir}/line{scene}.rgb")){
                for(int n=0;n<90;n++){
                    if(n==32){Confirm();Assert(Selected==0&&Cells.Count==0&&hero.ActionsUsed==1&&q.currentCooldown==2&&nox.Gauge==gauge-25, $"commit {Selected}/{Cells.Count}/{hero.ActionsUsed}/{q.currentCooldown}/{nox.Gauge}");}
                    if(n==33){Aim(1);Assert(Selected==0&&hero.ActionsUsed==1,"repeat");}
                    yield return null;
                    var proj=UnityEngine.Object.FindFirstObjectByType<SkillProjectile>();
                    if(proj!=null){
                        Assert(proj.transform.position.x<=goal.x+.01f,"overshot");
                        if(Mathf.Abs(proj.transform.position.x-goal.x)<.001f&&reached<0)reached=n;
                    }
                    Capture(scene,n,n==17||n==reached);
                }
            }
            Assert(reached>32&&!SkillProjectile.HasActiveProjectiles,"endpoint "+reached);
            Debug.Log($"[NoxBoardQA] 2-{scene+1} cancel switch one step empty Q {end} arrival {reached} PASS");
        }
        ResetBoard(P(2));Spawn(12,P(7,7));yield return new WaitForSecondsRealtime(.65f);
        var trap=floor.Spawn(FloorObject.ObjectType.Trap,P(3));
        floor.Spawn(FloorObject.ObjectType.HolyGround,P(4));
        floor.Spawn(FloorObject.ObjectType.Heart,P(5));
        using(stream=File.Create($"{dir}/trap.rgb")){
            for(int n=0;n<90;n++){
                if(n==9)Assert(hero.TryMove(Vector2Int.right),"trap");
                if(n==37){Assert(!trap.IsActive&&hero.currentHp==2,"rest");floor.OnTurnStart();hero.StartTurn();Assert(hero.TryMove(Vector2Int.right),"holy");}
                if(n==65){Assert(hero.currentHp==3&&floor.GetAt(P(4))==null,"heal");floor.OnTurnStart();hero.StartTurn();}
                if(n==80)Assert(trap.IsActive&&floor.GetAt(P(5))!=null,"rearm");
                yield return null;Capture(2,n,n==22||n==51||n==84);
            }
        }
        sm.AdvanceMap();yield return new WaitForSecondsRealtime(4.35f);
        Assert(sm.CurrentMap==3,"map 3");
        ResetBoard(P(7));var boss=Spawn(6,P(0));yield return new WaitForSecondsRealtime(.88f);
        boss.ExecuteTurn(hero);yield return new WaitForSecondsRealtime(.65f);
        Assert(boss.GridPos==P(1),"golem pos "+boss.GridPos);
        walls.PlaceWall(P(3));
        var types=new[]{FloorObject.ObjectType.Trap,FloorObject.ObjectType.Heart,FloorObject.ObjectType.HolyGround};
        for(int i=0;i<3;i++)floor.Spawn(types[i],P(i+4));
        boss.ExecuteTurn(hero);boss.RefreshWarning();
        yield return new WaitForSecondsRealtime(.62f);
        for(int x=4;x<=7;x++)Assert(Board.GetTile(P(x)).IsDanger,"danger "+x);
        Aim(1);Target(P(1));
        using(stream=File.Create($"{dir}/wall.rgb")){
            for(int n=0;n<90;n++){
                if(n==18)Aim(1);
                if(n==37)boss.ExecuteTurn(hero);
                yield return null;Capture(3,n,n==12||n==26||n==48||n==84);
            }
        }
        Assert(hero.currentHp==1&&Board.GetTile(P(6)).IsWall&&!Board.GetTile(P(7)).IsDanger,"wall end "+hero.currentHp);
        for(int i=0;i<3;i++)Assert(floor.GetAt(P(i+4)).Type==types[i],"floor survived");
        var seal=floor.GetAt(P(6));var size=seal.transform.localScale.x;
        Assert(size<.5f && seal.transform.position.x<Board.GridToWorld(P(6)).x-.2f,"blocked seal");
        walls.ClearAll();yield return null;
        Assert(seal.transform.localScale.x>size*1.9f && Mathf.Abs(seal.transform.position.x-Board.GridToWorld(P(6)).x)<.01f,"restored seal");
        Debug.Log("[NoxBoardQA] trap rearm holy heal heart wall PASS");Time.captureDeltaTime=0;UnityEngine.InputSystem.InputSystem.RemoveDevice(pad);
    }
}
