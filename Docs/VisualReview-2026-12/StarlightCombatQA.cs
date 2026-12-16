// Unity 6000.3.13f1. Put under Assets/Editor only in an isolated MotionReview copy.
// Run -batchmode -executeMethod StarlightCombatQA.Run, then pass the StarlightAC
// output folder to node starlight-AC-unity.cjs to compare against the original recordings.
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
public static class StarlightCombatQA
{
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static StarlightCombatQA()
    {
        EditorApplication.playModeStateChanged += s => {
            if(s!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool("StarlightCombatQA",false))return;
            SessionState.EraseBool("StarlightCombatQA");
            GameManager.Instance.StartCoroutine(RunTests());
        };
    }
    public static void Run()
    {
        if (PlayerSettings.productName != "MotionReview") throw new Exception("Use the isolated review project");
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        SessionState.SetBool("StarlightCombatQA",true);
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
        Debug.Log("[StarlightCombatQA] PASS");
        EditorApplication.Exit(0);
    }
    static void Assert(bool ok,string label){if(!ok)throw new Exception("[StarlightCombatQA] "+label);}
    static Camera cam;
    static Canvas canvas;
    static Texture2D tex;
    static RenderTexture rt;
    static void Setup(int w,int h){
        if(rt!=null){cam.targetTexture=null;rt.Release();UnityEngine.Object.Destroy(rt);UnityEngine.Object.Destroy(tex);}
        rt=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32);
        tex=new Texture2D(896,384,TextureFormat.RGB24,false);
        rt.Create();cam.targetTexture=rt;cam.aspect=(float)w/h;
        canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=cam;canvas.planeDistance=1;
        Canvas.ForceUpdateCanvases();
        var layout=canvas.transform.Find("BattleLayout").GetComponent("StarLayout");
        layout.GetType().GetMethod("Fit",Private).Invoke(layout,null);
        Canvas.ForceUpdateCanvases();cam.Render();cam.Render();
    }

    static BoardManager Board=>BoardManager.Instance;
    static Vector2Int origin=new Vector2Int(1,3);
    static PlayerUnit hero;
    static FileStream stream;
    static string dir="StarlightAC";
    static int pxX,pxY;
    static void Capture(int id,int frame,bool full)
    {
        Canvas.ForceUpdateCanvases();cam.Render();
        var old=RenderTexture.active;RenderTexture.active=rt;
        tex.ReadPixels(new Rect(pxX,pxY,896,384),0,0,false);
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
    static void Clear(int stage)
    {
        EnemyManager.Instance.Reset();FloorObjectManager.Instance.ClearAll();WallManager.Instance.ClearAll();
        hero.PlaceOnBoard(origin);hero.StartTurn();
        if(hero.currentHp!=3)typeof(Unit).GetField("health",Private).SetValue(hero,3);
        GameUI.Instance.Refresh();
        Spawn(9,new Vector2Int(7,7));
    }
    static IEnumerator Check(){
        yield return null;TitleScreen.Instance.Hide();
        Directory.CreateDirectory(dir);
        var gm=GameManager.Instance;
        cam=Camera.main;canvas=GameUI.Instance.GetComponent<Canvas>();
        CombatPresentationSettings.Density=1;
        UnityEngine.Random.InitState(515);
        foreach(int stage in new[]{3}){
            int[] ids=new[]{9,10,14};
            gm.StartGame(stage);yield return new WaitForSecondsRealtime(1.65f);
            hero=TurnManager.Instance.GetPlayer();Assert(hero!=null,"no hero");
            Setup(1920,1080);yield return null;
            Time.captureDeltaTime=1f/30f;
            foreach(int id in ids){
                Clear(stage);
                yield return new WaitForSeconds(.72f);
                Vector3 cell=cam.WorldToScreenPoint(Board.GridToWorld(origin));
                var step=cam.WorldToScreenPoint(Board.GridToWorld(origin+Vector2Int.right)).x-cell.x;
                pxX=Mathf.RoundToInt(cell.x+step*2.5f-448f);pxY=Mathf.RoundToInt(cell.y-192f);
                int x=id==14?6:5;
                var enemy=Spawn(id,new Vector2Int(x,id==10?4:3));
                var sr=enemy.GetComponent<SpriteRenderer>();
                Debug.Log($"[StarlightCombatQA] {stage} / {id} {sr.sprite.texture.name}, start {x}, cell {step:F2}, crop {pxX},{pxY}");
                using(var log=new StreamWriter($"{dir}/{id}.csv"))
                using(stream=File.Create($"{dir}/{id}.rgb")){
                    log.WriteLine("frame,hp,enemy,base,shown,step,enemyX,enemyY,danger,intent,scale,simTime");
                    int contact=-1;
                    for(int n=0;n<210;n++){
                        if((n==22&&id!=10)||n==45||n==72){
                            enemy.ExecuteTurn(hero);enemy.RefreshWarning();
                        }
                        if(n==103&&enemy.currentHp>1)enemy.TakeDamage(1);
                        if(n==127&&enemy.IsAlive)enemy.TakeDamage(enemy.currentHp);
                        bool first=contact<0&&hero.currentHp<3;
                        if(first){
                            contact=n;
                            Assert(sr.sprite.texture.name.EndsWith("Cast")&&sr.sprite.rect.x==sr.sprite.rect.width,"contact pose "+id);
                        }
                        if(n==70)Assert(enemy.HasAttackIntent && sr.sprite.texture.name.EndsWith("Ready"),"intent "+id);
                        if(n==115)Assert(sr.sprite.texture.name.EndsWith("Idle"),"idle restore "+id);
                        if(n==130)Assert(sr.sprite.texture.name.EndsWith("Vanish"),"death "+id);
                        Capture(id,n,n==58||first);
                        if(enemy!=null&&enemy.gameObject.activeInHierarchy){
                            var body=enemy.transform.Find("HitSprite")?.GetComponent<SpriteRenderer>();
                            var vis=body!=null&&body.enabled?body:sr;
                            var sp=vis.sprite;
                            var pos=cam.WorldToScreenPoint(vis.transform.position);
                            log.WriteLine($"{n},{hero.currentHp},{enemy.currentHp},{sr.sprite.texture.name},{sp.texture.name},{(int)(sp.rect.x/sp.rect.width)},{pos.x-pxX:F1},{384f-pos.y+pxY:F1},{Board.GetTile(origin).IsDanger},{enemy.HasAttackIntent},{enemy.transform.localScale.x:F2},{Time.time:F3}");
                        }else log.WriteLine($"{n},{hero.currentHp},0,off,off,0,0,0,false,false,0,{Time.time:F3}");
                        yield return null;
                    }
                    Assert(contact>72&&3-hero.currentHp==(id==10?2:1),"damage "+id);
                    Assert(enemy==null||!enemy.gameObject.activeInHierarchy,"cleanup "+id);
                    Debug.Log($"[StarlightCombatQA] {id} contact={contact} damage={3-hero.currentHp} expected={enemy?.attackDamage}");
                }
            }
            Clear(stage);
            var shade=Spawn(10,new Vector2Int(5,5));
            shade.TakeDamage(1);
            yield return null;
            shade.TakeDamage(shade.currentHp);
            yield return null;
            Assert(shade.GetComponent<SpriteRenderer>().sprite.texture.name=="StarlightShadeVanish","uncopied shadow death");
            Clear(stage);
            var owl=Spawn(14,new Vector2Int(1,6));
            yield return new WaitForSeconds(.55f);
            owl.ExecuteTurn(hero);owl.RefreshWarning();
            Assert(owl.HasAttackIntent,"vertical intent");
            owl.ExecuteTurn(hero);owl.RefreshWarning();
            owl.TakeDamage(owl.currentHp);
            yield return new WaitForSeconds(.35f);
            Assert(hero.currentHp==3,"cancelled strike");
            Debug.Log("[StarlightCombatQA] untransformed death and attack cancellation PASS");
            Clear(stage);
            var mirror=(DoppelgangerUnit)Spawn(10,new Vector2Int(3,3));
            yield return new WaitForSeconds(.5f);
            mirror.ExecuteTurn(hero);mirror.RefreshWarning();
            yield return new WaitForSeconds(.65f);
            mirror.CompleteDefeatReplacement(hero);
            yield return new WaitForSecondsRealtime(.65f);
            Assert(mirror.GetComponent<SpriteRenderer>().sprite.texture.name=="Player_Stage3_Board","perfect imitation");
            Debug.Log("[StarlightCombatQA] perfect imitation PASS");
            var stages=StageManager.Instance;
            typeof(StageManager).GetProperty("CurrentMap").SetValue(stages,2);
            stages.SpawnCurrentMap();
            yield return new WaitForSeconds(.8f);
            Assert(EnemyManager.Instance.GetActiveEnemies().Count==5,"3-2 spawn");
            typeof(StageManager).GetProperty("CurrentMap").SetValue(stages,3);
            UnityEngine.Random.InitState(54);
            stages.SpawnCurrentMap();
            yield return new WaitForSecondsRealtime(4.2f);
            var active=EnemyManager.Instance.GetActiveEnemies();
            Assert(active.Count==1,"3-3 spawn");
            var boss=active[0];
            Assert(boss is ArchmageUnit && boss.GetComponent<SpriteRenderer>().sprite.texture.name=="ArchmagePoses","boss sprite");
            boss.ExecuteTurn(hero);
            int count=0;
            foreach(var e in EnemyManager.Instance.GetActiveEnemies()) if(e is StarMothUnit && e.IsAlive)count++;
            Assert(count==2,"summoned "+count);
            using(stream=File.Create($"{dir}/archmage.rgb")){
                for(int i=0;i<42;i++){
                    Capture(11,i,i==8||i==14||i==39||i==20);
                    if(i==8){
                        int fxCount=0;
                        foreach(var mark in UnityEngine.Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None))
                            if(mark.enabled&&mark.sprite!=null&&mark.sprite.texture.name=="StarlightSummon")fxCount++;
                        Assert(fxCount==count,"summon marks "+fxCount);
                    }
                    yield return null;
                }
            }
            Debug.Log("[StarlightCombatQA] Archmage + 2 StarMoth PASS");
            Assert((bool)typeof(StageManager).GetMethod("RetryCurrentMap",Private).Invoke(stages,null),"retry failed");
            yield return new WaitForSeconds(.5f);
            active=EnemyManager.Instance.GetActiveEnemies();
            Assert(active.Count==1 && active[0] is ArchmageUnit,"retry boss");
            Debug.Log("[StarlightCombatQA] 3-3 retry PASS");
            Time.captureDeltaTime=0;gm.ReturnToIdle();yield return null;yield return null;
        }
    }
}
