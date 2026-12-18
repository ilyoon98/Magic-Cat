using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
public static class BossHeaderQA
{
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static BossHeaderQA()
    {
        EditorApplication.playModeStateChanged += s => {
            if(s!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool("BossHeaderQA",false))return;
            SessionState.EraseBool("BossHeaderQA");
            GameManager.Instance.StartCoroutine(RunTests());
        };
    }
    public static void Run()
    {
        if (PlayerSettings.productName != "MotionReview") throw new Exception("Use the isolated review project");
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        SessionState.SetBool("BossHeaderQA",true);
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
        Debug.Log("[BossHeaderQA] PASS");
        EditorApplication.Exit(0);
    }
    static void Assert(bool ok,string label){if(!ok)throw new Exception("[BossHeaderQA] "+label);}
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
    static string dir="BossFrames";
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

    static Transform Bar=>canvas.transform.Find("BattleLayout/TopPanel/BossHealth");
    static EnemyUnit LivingBoss()=>EnemyManager.Instance.GetActiveEnemies().Find(x=>x.IsAlive&&x.IsBoss);
    static void Verify(EnemyUnit enemy,string name){
        Assert(Bar.gameObject.activeInHierarchy&&enemy!=null&&enemy.IsAlive,"boss missing "+name);
        var hp=Bar.Find("HP").GetComponent<UnityEngine.UI.Text>();
        var label=Bar.Find("Name").GetComponent<UnityEngine.UI.Text>();
        var face=Bar.Find("Face").GetComponent<UnityEngine.UI.Image>();
        var fill=(RectTransform)Bar.Find("Track/Fill");
        Assert(face.enabled&&face.sprite!=null&&label.text==name,"identity "+label.text);
        var key=typeof(EnemyUnit).Assembly.GetType("CombatHitSource").GetMethod("GetEnemyName",BindingFlags.Static|BindingFlags.NonPublic);
        Assert((string)key.Invoke(null,new object[]{enemy})==name,"notification");
        Assert(hp.text==$"{enemy.currentHp}/{enemy.maxHp}","hp "+hp.text);
        Assert(Mathf.Abs(fill.rect.width-254f*enemy.currentHp/enemy.maxHp)<.55f,"fill");
        foreach(var g in Bar.GetComponentsInChildren<UnityEngine.UI.Graphic>())Assert(!g.raycastTarget,"blocked "+g.name);
    }
    static IEnumerator Check(){
        yield return null;Directory.CreateDirectory(dir);TitleScreen.Instance.Hide();
        cam=Camera.main;canvas=GameUI.Instance.GetComponent<Canvas>();
        var gm=GameManager.Instance;var sm=StageManager.Instance;
        CombatPresentationSettings.Density=1;UnityEngine.Random.InitState(156);
        for(int stage=1;stage<=3;stage++){
            var name=new[]{"","켄타우로스","골렘","대마법사"}[stage];
            gm.StartGame(stage);yield return new WaitForSecondsRealtime(1.55f);
            Setup(1280,720);yield return null;Assert(!Bar.gameObject.activeSelf,"nonboss map");
            typeof(StageManager).GetProperty("CurrentMap").SetValue(sm,3);
            sm.SpawnCurrentMap();yield return new WaitForSecondsRealtime(4.35f);
            var boss=LivingBoss();Verify(boss,name);Capture(stage,0);
            boss.TakeDamage(2);Verify(boss,name);
            boss.Heal(1);Verify(boss,name);
            yield return new WaitForSecondsRealtime(.7f);
            ResetBoard(new Vector2Int(stage==1?6:5,3));
            Assert(!Bar.gameObject.activeSelf,"reset");
            boss=Spawn(new[]{0,3,6,11}[stage],new Vector2Int(stage==1?1:2,3));
            Spawn(new[]{0,2,7,14}[stage],new Vector2Int(7,7));
            if(stage==2)WallManager.Instance.PlaceWall(new Vector2Int(4,3));
            yield return new WaitForSecondsRealtime(.86f);
            boss.TakeDamage(stage==3?2:stage);Verify(boss,name);
            yield return new WaitForSecondsRealtime(.75f);
            boss.ExecuteTurn(hero);boss.RefreshWarning();
            yield return new WaitForSecondsRealtime(.51f);
            if(stage==2){boss.ExecuteTurn(hero);boss.RefreshWarning();yield return new WaitForSecondsRealtime(.58f);}
            Verify(boss,name);Capture(stage,1);
            Setup(1920,1080);yield return null;Verify(boss,name);Capture(stage,2);
            boss.TakeDamage(99);yield return null;
            Assert(!Bar.gameObject.activeSelf,"death");
            Retry();yield return new WaitForSecondsRealtime(3.3f);
            boss=LivingBoss();Verify(boss,name);
            Assert(boss.currentHp==boss.maxHp,"retry hp");
            Debug.Log("[BossHeaderQA] "+name+" full "+boss.maxHp+" damage heal forecast death reset retry PASS");
            gm.ReturnToIdle();yield return null;yield return null;
        }
    }
}
