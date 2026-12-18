using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
public static class ArcanaQA
{
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static ArcanaQA()
    {
        EditorApplication.playModeStateChanged += s => {
            if(s!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool("ArcanaQA",false))return;
            SessionState.EraseBool("ArcanaQA");
            GameManager.Instance.StartCoroutine(RunTests());
        };
    }
    public static void Run()
    {
        if (PlayerSettings.productName != "MoonlitReview") throw new Exception("Use the isolated review project");
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        SessionState.SetBool("ArcanaQA",true);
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
        Debug.Log("[ArcanaQA] PASS");
        EditorApplication.Exit(0);
    }
    static void Assert(bool ok,string label){if(!ok)throw new Exception("[ArcanaQA] "+label);}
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
    static ArcanePlayerUnit hero;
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
        Spawn(9,new Vector2Int(7,7)); // Keep the board active after a defeat.
    }
    static void Frame(string label,int n){
        if(n!=4&&stream==null)return;
        Capture(n==4?label:null);
        if(stream!=null){var bytes=tex.GetRawTextureData();stream.Write(bytes,0,bytes.Length);}
    }
    static bool Visible(string clip){
        foreach(var sr in EffectManager.Instance.GetComponentsInChildren<SpriteRenderer>())
            if(sr.enabled&&sr.sprite!=null&&sr.sprite.texture.name=="Astral"+clip)return true;
        return false;
    }
    static bool Flying(string label){
        foreach(var projectile in UnityEngine.Object.FindObjectsByType<SkillProjectile>(FindObjectsSortMode.None))
            foreach(var sr in projectile.GetComponentsInChildren<SpriteRenderer>())
                if(sr.sprite!=null&&sr.sprite.texture.name=="Astral"+label)return true;
        return false;
    }
    static IEnumerator Check(){
        yield return null;TitleScreen.Instance.Hide();
        Directory.CreateDirectory("NoxReel");
        var gm=GameManager.Instance;var sm=StageManager.Instance;
        cam=Camera.main;canvas=GameUI.Instance.GetComponent<Canvas>();
        CombatPresentationSettings.Density=1;
        UnityEngine.Random.InitState(42);
        gm.StartGame(3);yield return new WaitForSecondsRealtime(1.85f);
        hero=(ArcanePlayerUnit)TurnManager.Instance.GetPlayer();
        var q=hero.GetComponent<Skill_Teleport>();
        Setup(1280,720);
        Time.captureDeltaTime=1f/30f;
        var settle=new WaitForSeconds(.80f);
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-magicReel")>=0)
            stream=File.Create("NoxReel/astral.rgb");
        Clear();
        var target=Spawn(14,Aim);var next=Spawn(14,Aim+Right);
        yield return settle;
        for(int i=0;i<10;i++){yield return null;Frame("basic-idle",i);}
        Assert(hero.TryAttackToward(Aim)&&Visible("Pages")&&Flying("Spark"),"basic launch");
        bool impact=false;
        for(int i=0;i<30;i++){yield return null;Frame("basic-flight",i);impact|=Visible("SparkHit");}
        Assert(target.currentHp==2&&next.currentHp==3&&impact,"basic impact");
        Debug.Log("[ArcanaQA] basic PASS");
        Clear();target=Spawn(14,Aim);next=Spawn(14,Aim+Up*3);
        yield return settle;
        Assert(q.GetDisplayCharges()==2&&!hero.TryUseSkill(1,Origin+4*Right),"range");
        WallManager.Instance.PlaceWall(Origin+Right);
        Assert(!hero.TryUseSkill(1,Origin+Right)&&q.GetDisplayCharges()==2&&hero.ActionsUsed==0,"blocked");
        WallManager.Instance.ClearAll();
        var end=Origin+Up*3;
        Assert(hero.TryUseSkill(1,end)&&hero.GridPos==end&&hero.HasSpatialEcho&&
            hero.SpatialEchoPos==Origin&&q.GetDisplayCharges()==1&&Visible("Fold")&&Visible("Unfold"),"warp");
        for(int i=0;i<36;i++){yield return null;Frame("parallel-teleport",i);}
        Assert(hero.TryUseSkill(2,Aim+Up*3)&&!hero.HasSpatialEcho&&Flying("Comet")&&Flying("Echo"),"parallel");
        for(int i=0;i<34;i++){yield return null;Frame("parallel-beams",i);}
        Assert(target.currentHp==2&&next.currentHp==1,"parallel hits");
        hero.StartTurn();yield return null;
        Assert(q.GetDisplayCharges()==1&&GameObject.Find("SpatialEchoVisual")==null,"charge wait");
        hero.StartTurn();Assert(q.GetDisplayCharges()==2,"charge restored");
        Debug.Log("[ArcanaQA] parallel and charges PASS");
        Clear();target=Spawn(10,Aim+Right);next=Spawn(10,Aim+Right*2);
        yield return settle;
        Assert(hero.TryUseSkill(1,Origin+2*Right),"overlap setup");
        for(int i=0;i<32;i++){yield return null;Frame("overlap-step",i);}
        Assert(hero.TryUseSkill(2,Aim)&&!hero.HasSpatialEcho,"overlap");
        bool main=false,echo=false;
        for(int i=0;i<35;i++){
            yield return null;Frame("overlap-beams",i);
            main|=Visible("CometHit");echo|=Visible("EchoHit");
        }
        Debug.Log($"[ArcanaQA] overlap {target.currentHp} {next.currentHp} hits {main}/{echo}");
        Assert(target.currentHp==2&&next.currentHp==2&&main&&echo,"combined damage");
        hero.StartTurn();
        Assert(hero.TryUseSkill(2,Aim)&&Flying("Comet")&&!Flying("Echo"),"single use");
        for(int i=0;i<32;i++){yield return null;Frame("solo",i);}
        stream?.Close();Time.captureDeltaTime=0;
        Assert(target.currentHp==0&&!hero.HasSpatialEcho,"single hit");
        sm.AdvanceMap();yield return new WaitForSecondsRealtime(2f);
        hero=(ArcanePlayerUnit)TurnManager.Instance.GetPlayer();
        Assert(sm.CurrentMap==2&&hero.GetComponent<Skill_Teleport>().GetDisplayCharges()==2,"map refill");
        Clear();yield return settle;
        Assert(hero.TryUseSkill(1,Origin+Up)&&hero.HasSpatialEcho,"retry prep");
        gm.Pause();yield return null;Assert(gm.TryRetryCurrentMap(),"retry");
        yield return new WaitForSecondsRealtime(2f);
        Assert(GameObject.Find("SpatialEchoVisual")==null&&!Visible("Unfold")&&!SkillProjectile.HasActiveProjectiles,"cleanup");
        gm.ReturnToIdle();yield return null;
    }
}
