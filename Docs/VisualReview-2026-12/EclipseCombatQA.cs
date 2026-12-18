using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
public static class EclipseCombatQA
{
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static EclipseCombatQA()
    {
        EditorApplication.playModeStateChanged += s => {
            if(s!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool("EclipseCombatQA",false))return;
            SessionState.EraseBool("EclipseCombatQA");
            GameManager.Instance.StartCoroutine(RunTests());
        };
    }
    public static void Run()
    {
        if (PlayerSettings.productName != "MoonlitReview") throw new Exception("Use the isolated review project");
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        SessionState.SetBool("EclipseCombatQA",true);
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
        Debug.Log("[EclipseCombatQA] PASS");
        EditorApplication.Exit(0);
    }
    static void Assert(bool ok,string label){if(!ok)throw new Exception("[EclipseCombatQA] "+label);}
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
    static readonly Vector2Int Origin = new Vector2Int(1, 3);
    static readonly Vector2Int Aim = new Vector2Int(5, 3);
    static readonly Vector2Int Center = new Vector2Int(4, 3);
    static readonly Vector2Int Right = Vector2Int.right, Up = Vector2Int.up;
    static BoardManager Board => BoardManager.Instance;
    static FloorObjectManager Floor => FloorObjectManager.Instance;
    static EnemyUnit Spawn(int id,Vector2Int v)=>EnemySpawnManager.Instance.SpawnEnemy(id,v);
    static BlackWhitePlayerUnit hero;
    static Skill_BlackMagic Q;
    static Skill_WhiteMagic E;
    static void SetHP(Unit u,int hp) => typeof(Unit).GetField("health",Private).SetValue(u,hp);
    static void ClearBoard(Vector2Int start, BlackWhitePlayerUnit.Mode mode=BlackWhitePlayerUnit.Mode.None,int gauge=50)
    {
        EnemyManager.Instance.Reset();
        Floor.ClearAll();
        WallManager.Instance.ClearAll();
        for(int x=0;x<8;x++)for(int y=0;y<8;y++) Board.GetTile(new Vector2Int(x,y)).SetWall(false);
        if(hero.GridPos!=start)hero.PlaceOnBoard(start);
        hero.StartTurn();Q.ReduceCooldown(99);E.ReduceCooldown(99);
        hero.SetMode(mode);
        if (hero.Gauge!=gauge)
            hero.AddGauge(hero.Gauge>gauge?BlackWhitePlayerUnit.Mode.Black:BlackWhitePlayerUnit.Mode.White,
                Mathf.Abs(hero.Gauge-gauge));
        GameUI.Instance.Refresh();
    }
    static int Tiles(){
        int count=0;
        for(int x=0;x<8;x++)for(int y=0;y<8;y++)
            if(Floor.GetAt(new Vector2Int(x,y))?.Type==FloorObject.ObjectType.HolyGround)count++;
        return count;
    }
    static bool Visible(string clip){
        foreach(var sr in EffectManager.Instance.GetComponentsInChildren<SpriteRenderer>())
            if(sr.sprite!=null && sr.sprite.texture.name=="Eclipse"+clip)return true;
        return false;
    }
    static string Portrait(){
        var image=(UnityEngine.UI.Image)typeof(PortraitPanel).GetField("bigPortraitImage",Private).GetValue(PortraitPanel.Instance);
        return image.sprite.name;
    }
    static bool record;
    static FileStream stream;
    static void Frame(string label,int frame){
        if(!record && frame!=4)return;
        Capture(frame==4?label:null);
        if(record){var bytes=tex.GetRawTextureData();stream.Write(bytes,0,bytes.Length);}
    }
    static IEnumerator Check(){
        yield return null;
        TitleScreen.Instance.Hide();
        Directory.CreateDirectory("NoxReel");
        var gm=GameManager.Instance;var sm=StageManager.Instance;
        cam=Camera.main;canvas=GameUI.Instance.GetComponent<Canvas>();
        CombatPresentationSettings.Density=1;
        UnityEngine.Random.InitState(131);
        gm.StartGame(2);yield return new WaitForSecondsRealtime(1.25f);
        hero=TurnManager.Instance.GetPlayer() as BlackWhitePlayerUnit;
        Assert(hero!=null,"stage 2");
        Q=hero.GetComponent<Skill_BlackMagic>();E=hero.GetComponent<Skill_WhiteMagic>();
        foreach(string name in new[]{"Silver","Umbral","Ivory","NightCast","DayCast","MoonBreak","Daymark","Chain","Seal","Smite","Mercy","Grace","Coronation"}){
            var t=Resources.Load<Texture2D>("Effects/Eclipse"+name);
            Assert(t!=null&&t.filterMode==FilterMode.Point&&t.mipmapCount==1&&t.width==(t.height==64?512:1536),"import "+name);
        }
        Assert(hero.GetComponent<SpriteRenderer>().sprite.texture.name=="Player_Stage2_Board","original board");
        Assert(Portrait().StartsWith("Stage2_HP3_Idle"),"hp3 idle "+Portrait());
        Setup(1280,720);yield return null;
        record=Array.IndexOf(Environment.GetCommandLineArgs(),"-magicReel")>=0;
        if(record)stream=File.Create("NoxReel/nox.rgb");
        Time.captureDeltaTime=1f/30f;
        var wait=new WaitForSecondsRealtime(.65f);
        ClearBoard(Origin);
        var target=Spawn(4,Aim);var next=Spawn(4,Aim+Right*2);yield return wait;
        Assert(!hero.TryAttackToward(Origin+Up)&&hero.ActionsUsed==0,"empty silver");
        Assert(hero.TryAttackToward(Aim),"silver");
        Assert(!hero.TryAttackToward(Aim)&&hero.IsProjectilePending,"repeat while flying");
        for(int n=0;n<32;n++){yield return null;Frame("01-silver",n);}
        Assert(target.currentHp==2&&next.currentHp==3&&!hero.IsProjectilePending,"first target only");
        ClearBoard(Origin,BlackWhitePlayerUnit.Mode.Black,25);
        target=Spawn(4,Aim);SetHP(target,1);var top=Spawn(7,Aim+Up);var bottom=Spawn(12,Aim-Up);
        var remote=Spawn(7,Aim+Up*2);yield return wait;
        Assert(hero.TryAttackToward(Aim),"black basic");
        bool chain=false;
        for(int n=0;n<42;n++){yield return null;Frame("02-chain",n);if(Visible("Chain")){if(!chain)Capture("Chain");chain=true;}}
        Assert(chain&&hero.Gauge==0&&top.currentHp==1&&bottom.currentHp==2&&remote.currentHp==2,"chain only once");
        Assert(Board.GetTile(Aim-Right).OccupiedUnit is EnemyUnit left&&left.currentHp==1&&
               Board.GetTile(Aim+Right).OccupiedUnit is EnemyUnit right&&right.currentHp==1,"split not damaged");
        ClearBoard(Origin,BlackWhitePlayerUnit.Mode.White,75);WallManager.Instance.PlaceWall(Origin+2*Right);
        target=Spawn(4,Aim);yield return wait;
        Assert(!hero.TryAttackToward(Aim+Up)&&hero.Gauge==75&&hero.ActionsUsed==0,"white empty tile");
        Assert(hero.TryAttackToward(Aim)&&Visible("Daymark"),"target marker");
        for(int n=0;n<33;n++){yield return null;Frame("03-ivory",n);}
        Assert(target.currentHp==2&&hero.Gauge==100,"wall ignored");
        Debug.Log("[EclipseCombatQA] basic attacks PASS");
        ClearBoard(Origin);
        target=Spawn(4,Aim);next=Spawn(4,Origin+2*Right);
        top=Spawn(12,Aim+Up);yield return wait;
        Assert(!hero.TryUseSkill(1,Origin)&&hero.ActionsUsed==0&&hero.Gauge==50,"invalid Q");
        Assert(hero.TryUseSkill(1,Aim)&&Visible("NightCast"),"Q");
        bool order=false;
        for(int n=0;n<32;n++){yield return null;Frame("04-Q",n);if(next.currentHp==2&&target.currentHp==3)order=true;}
        Assert(order&&target.currentHp==2&&next.currentHp==2&&top.currentHp==3&&hero.Gauge==25&&Q.currentCooldown==2,"Q line");
        sm.AdvanceMap();yield return new WaitForSecondsRealtime(1.1f);
        hero=(BlackWhitePlayerUnit)TurnManager.Instance.GetPlayer();
        Q=hero.GetComponent<Skill_BlackMagic>();E=hero.GetComponent<Skill_WhiteMagic>();
        Assert(sm.CurrentMap==2,"map 2");
        ClearBoard(Origin,BlackWhitePlayerUnit.Mode.Black,0);
        target=Spawn(4,Aim);top=Spawn(12,Aim+Up-Right);bottom=Spawn(4,Aim-Up+Right);yield return wait;
        Assert(hero.TryUseSkill(1,Aim),"Q+");
        for(int n=0;n<36;n++){yield return null;Frame("05-Q3",n);}
        Assert(target.currentHp==1&&bottom.currentHp==1&&top.currentHp==1&&hero.Gauge==50&&
            hero.CurrentMode==BlackWhitePlayerUnit.Mode.Black,"Q+ 3 lanes");
        int qCooldown=Q.currentCooldown;
        Debug.Log("[EclipseCombatQA] empowered Q cooldown "+qCooldown+" / "+E.currentCooldown);
        ClearBoard(new Vector2Int(0,0),BlackWhitePlayerUnit.Mode.Black,0);
        target=Spawn(4,new Vector2Int(6,1));yield return wait;
        Assert(hero.TryUseSkill(1,new Vector2Int(1,0)),"Q+ edge");
        Assert(UnityEngine.Object.FindObjectsByType<SkillProjectile>(FindObjectsSortMode.None).Length==2,"two in-bounds lanes");
        yield return wait;
        Assert(target.currentHp==1,"edge hit");
        ClearBoard(Origin);
        Spawn(12,Aim+2*Right+Up*2);yield return wait;
        Assert(hero.TryUseSkill(2,Center)&&Visible("DayCast")&&Tiles()==5&&E.currentCooldown==2,"E five tiles");
        for(int n=0;n<32;n++){yield return null;Frame("06-E",n);}
        Assert(hero.Gauge==75&&hero.CurrentMode==BlackWhitePlayerUnit.Mode.White,"E mode");
        hero.StartTurn();E.ReduceCooldown(99);
        Assert(!hero.TryUseSkill(2,Center)&&hero.Gauge==75&&hero.ActionsUsed==0&&!Visible("DayCast"),"no available tiles");
        ClearBoard(Origin,BlackWhitePlayerUnit.Mode.White,100);
        Spawn(12,Aim+2*Right+Up*2);yield return wait;
        Assert(hero.TryUseSkill(2,Center)&&Tiles()==9,"E+ nine");
        for(int n=0;n<37;n++){yield return null;Frame("07-E9",n);if(n==9)Capture("Spread");}
        Assert(hero.Gauge==50&&hero.CurrentMode==BlackWhitePlayerUnit.Mode.White,"E+ balance");
        int eCooldown=E.currentCooldown;
        Debug.Log("[EclipseCombatQA] empowered E cooldown "+Q.currentCooldown+" / "+eCooldown);
        ClearBoard(Origin);target=Spawn(4,Center);yield return wait;
        Assert(hero.TryUseSkill(2,Center)&&Visible("Smite")&&target.currentHp==2&&Tiles()==4&&Floor.GetAt(Center)==null,"instant trigger");
        for(int n=0;n<32;n++){yield return null;Frame("08-Instant",n);}
        ClearBoard(Origin,BlackWhitePlayerUnit.Mode.White,75);
        var edge=Vector2Int.zero;WallManager.Instance.PlaceWall(edge+Up);
        Floor.Spawn(FloorObject.ObjectType.Heart,edge+Right);
        Assert(hero.TryUseSkill(2,edge)&&Tiles()==1,"wall heart edge");
        ClearBoard(Origin,BlackWhitePlayerUnit.Mode.White,75);
        target=Spawn(4,Aim);yield return wait;
        hero.TakeDamage(1);
        float hurtAt=Time.unscaledTime;
        var hits=new System.Collections.Generic.HashSet<string>{Portrait()};
        for(int n=0;n<240;n++){
            yield return null;
            if(n<30)Frame("09-Hit",n);
            if(Portrait().Contains("_Hit_"))hits.Add(Portrait());
            if(n==9)Debug.Log($"[EclipseCombatQA] hp={hero.currentHp} age={Time.unscaledTime-hurtAt:F3} {Portrait()}");
            if(n>=29&&Portrait().StartsWith("Stage2_HP2_Idle"))break;
        }
        Assert(hits.Count==3&&Portrait().StartsWith("Stage2_HP2_Idle"),"HP 3 -> Hit -> 2 "+hits.Count+" "+Portrait());
        Floor.Spawn(FloorObject.ObjectType.HolyGround,Origin+Right);
        Assert(hero.TryMove(Right),"step");
        bool healing=false;
        for(int n=0;n<38;n++){yield return null;Frame("10-Heal",n);if(Visible("Mercy")){if(!healing)Capture("Heal");healing=true;}}
        Assert(healing&&hero.currentHp==3&&Tiles()==0&&Portrait().StartsWith("Stage2_HP3_Idle"),"heal +1");
        hero.StartTurn();Floor.Spawn(FloorObject.ObjectType.HolyGround,hero.GridPos+Right);
        Assert(hero.TryMove(Right),"step full");
        bool full=false;
        for(int n=0;n<30;n++){yield return null;Frame("11-Full",n);full|=Visible("Grace");}
        Assert(full&&hero.currentHp==3&&Tiles()==0,"consume at full");
        Floor.Spawn(FloorObject.ObjectType.HolyGround,Center);
        target.PlaceOnBoard(Center);
        bool smite=false;
        for(int n=0;n<36;n++){yield return null;Frame("12-Smite",n);smite|=Visible("Smite");}
        Assert(smite&&target.currentHp==2&&Tiles()==0,"step damage");
        if(record){stream.Close();record=false;}
        Time.captureDeltaTime=0;
        sm.AdvanceMap();yield return new WaitForSecondsRealtime(2.4f);
        Assert(sm.CurrentMap==3,"map 3");
        hero=(BlackWhitePlayerUnit)TurnManager.Instance.GetPlayer();
        Q=hero.GetComponent<Skill_BlackMagic>();E=hero.GetComponent<Skill_WhiteMagic>();
        CombatPresentationSettings.Density=0;
        ClearBoard(Origin,BlackWhitePlayerUnit.Mode.White,100);
        Spawn(4,Aim+2*Right);yield return wait;
        Assert(hero.TryUseSkill(2,Center)&&Tiles()==9,"map3 E+");
        gm.Pause();yield return null;Assert(gm.TryRetryCurrentMap(),"retry");
        yield return new WaitForSecondsRealtime(2.1f);
        Assert(!Visible("Seal")&&!Visible("DayCast")&&!SkillProjectile.HasActiveProjectiles,"retry cleanup");
        hero=(BlackWhitePlayerUnit)TurnManager.Instance.GetPlayer();
        Q=hero.GetComponent<Skill_BlackMagic>();E=hero.GetComponent<Skill_WhiteMagic>();
        ClearBoard(Origin,BlackWhitePlayerUnit.Mode.White,75);
        target=Spawn(5,Aim);yield return wait;
        Assert(hero.TryAttackToward(Aim),"finisher");
        bool won=false;
        float end=Time.realtimeSinceStartup+2f;
        while(Time.realtimeSinceStartup<end){
            if(Visible("Coronation")){won=true;yield return new WaitForSecondsRealtime(.12f);Capture("Victory");break;}
            yield return null;
        }
        Assert(won,"victory ring");
        CombatPresentationSettings.Density=1;gm.ReturnToIdle();yield return null;yield return null;
        Assert(!Visible("Seal")&&!Visible("Coronation")&&!SkillProjectile.HasActiveProjectiles,"exit cleanup");
        Assert(qCooldown==0&&eCooldown==0,"empowered cooldowns "+qCooldown+" / "+eCooldown);
    }
}
