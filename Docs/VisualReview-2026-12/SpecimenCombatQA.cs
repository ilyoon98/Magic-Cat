using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
public static class SpecimenCombatQA
{
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static SpecimenCombatQA()
    {
        EditorApplication.playModeStateChanged += s => {
            if(s!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool("SpecimenCombatQA",false))return;
            SessionState.EraseBool("SpecimenCombatQA");
            GameManager.Instance.StartCoroutine(RunTests());
        };
    }
    public static void Run()
    {
        if (PlayerSettings.productName != "MotionReview") throw new Exception("Use the isolated review project");
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        SessionState.SetBool("SpecimenCombatQA",true);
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
        Debug.Log("[SpecimenCombatQA] PASS");
        EditorApplication.Exit(0);
    }
    static void Assert(bool ok,string label){if(!ok)throw new Exception("[SpecimenCombatQA] "+label);}
    static Camera cam;
    static Canvas canvas;
    static Texture2D tex;
    static RenderTexture rt;
    static void Setup(int w,int h){
        if(rt!=null){cam.targetTexture=null;rt.Release();UnityEngine.Object.Destroy(rt);UnityEngine.Object.Destroy(tex);}
        rt=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32);
        tex=new Texture2D(448,320,TextureFormat.RGB24,false);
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
    static string dir="SealFrames";
    static int pxX,pxY;
    static void Capture(int id,int frame,bool full)
    {
        Canvas.ForceUpdateCanvases();cam.Render();
        var old=RenderTexture.active;RenderTexture.active=rt;
        tex.ReadPixels(new Rect(pxX,pxY,448,320),0,0,false);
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
    const BindingFlags Static=BindingFlags.NonPublic|BindingFlags.Static;
    static void Aim()=>typeof(PlayerInputController).GetMethod("SelectFromHud",Static).Invoke(null,new object[]{1});
    static int Index(SpriteRenderer r)=>(int)(r.sprite.rect.x/r.sprite.rect.width);
    static void Retry(StageManager sm) =>
        Assert((bool)typeof(StageManager).GetMethod("RetryCurrentMap",Private).Invoke(sm,null),"retry failed");
    static IEnumerator Check(){
        yield return null;TitleScreen.Instance.Hide();
        Directory.CreateDirectory(dir);
        var gm=GameManager.Instance;var sm=StageManager.Instance;
        cam=Camera.main;canvas=GameUI.Instance.GetComponent<Canvas>();
        CombatPresentationSettings.Density=1;
        UnityEngine.Random.InitState(515);
        gm.StartGame(3);yield return new WaitForSecondsRealtime(1.85f);
        Setup(1920,1080);yield return null;
        var floors=FloorObjectManager.Instance;
        var cell=new Vector2Int(4,3);
        var screen=cam.WorldToScreenPoint(Board.GridToWorld(cell));
        pxX=Mathf.RoundToInt(screen.x)-224;pxY=Mathf.RoundToInt(screen.y)-160;
        Time.captureDeltaTime=1f/30f;
        foreach(int id in new[]{1,2,3}){
            if(id>1){
                typeof(StageManager).GetProperty("CurrentMap").SetValue(sm,id);
                sm.SpawnCurrentMap();yield return new WaitForSecondsRealtime(4.25f);
            }
            hero=TurnManager.Instance.GetPlayer();EnemyManager.Instance.Reset();floors.ClearAll();
            var start=cell+Vector2Int.right;
            hero.ForceMove(id==1?new Vector2Int(1,3):start);hero.StartTurn();
            var trap=floors.Spawn(FloorObject.ObjectType.Trap,cell);
            var heart=floors.Spawn(FloorObject.ObjectType.Heart,cell+new Vector2Int(-1,-1));
            var back=trap.GetComponent<SpriteRenderer>();
            var front=trap.transform.Find("TrapForeground").GetComponent<SpriteRenderer>();
            var owl=Spawn(14,id==1?start:new Vector2Int(0,5));
            yield return new WaitForSecondsRealtime(.85f);
            if(id==3){
                var boss=(ArchmageUnit)Spawn(11,new Vector2Int(3,5));
                yield return new WaitForSecondsRealtime(.55f);
                UnityEngine.Random.InitState(54);
                boss.ExecuteTurn(hero);boss.ExecuteTurn(hero);
                yield return new WaitForSecondsRealtime(.72f);
                Assert(!Board.GetTile(cell).IsWaveShelter,"exposed test cell");
                CombatPresentationSettings.Density=0;
            }
            GameUI.Instance.Refresh();
            Assert(back.sprite.texture.name=="Trap_Stage3_Seal_Cycle" && back.sprite.texture.filterMode==FilterMode.Point,"strip");
            Assert(!front.enabled && Index(back)==0 && trap.IsActive,"initial");
            Unit subject=id==1?(Unit)owl:hero;
            Assert(subject.currentHp==3,"full HP "+id);
            int land=-1;bool clasp=false,crystal=false,rearm=false;
            using(stream=File.Create($"{dir}/{id}.rgb")){
                for(int n=0;n<139;n++){
                    if(n==3 && id!=1)Aim();
                    if(n==19 && id==1)owl.PlaceOnBoard(cell);
                    if(n==25 && id!=1){
                        Aim();
                        Assert(hero.TryUseSkill(1,cell),"Q into trap");
                        Assert(((ArcanePlayerUnit)hero).HasSpatialEcho,"echo");
                        GameUI.Instance.Refresh();
                    }
                    if(n==62)subject.PlaceOnBoard(cell+Vector2Int.left);
                    if(n==81){
                        Assert(subject.currentHp==2 && !trap.IsActive && !trap.TryActivate(subject),"cooldown");
                        floors.OnTurnStart();
                        Assert(Index(front)==19 && !trap.IsActive,"last pip");
                    }
                    if(n==103)floors.OnTurnStart();
                    yield return null;
                    int f=Index(back);
                    if(!trap.IsActive && land<0){
                        land=n;
                        Assert(subject.currentHp==2 && subject.GridPos==cell,"landing damage "+id);
                    }
                    if(f>=1&&f<15){
                        Assert(front.enabled && Index(front)==f && front.sprite.texture.name=="Trap_Stage3_Seal_Foreground","sync");
                        Assert(front.sortingOrder>subject.GetComponent<SpriteRenderer>().sortingOrder,"layer");
                        if(id==3)Assert(front.color.a<.7f,"reduced flash");
                        clasp|=f<=4;crystal|=f>=5 && f<=10;
                    }
                    if(n==57)Assert(f==15 && Index(front)==15 && front.transform.localPosition.y>.1f,"occupied timer");
                    if(n==87)Assert(front.transform.localPosition==Vector3.zero,"unoccupied timer");
                    if(n>=103 && f>=16)rearm=true;
                    Capture(id,n,n==14||n==34||n==57||n==87||n==112);
                }
            }
            Assert(clasp&&crystal&&rearm&&trap.IsActive&&!front.enabled&&Index(back)==0,"cycle "+id);
            Assert(subject.currentHp==2 && floors.GetAt(heart.GridPos)==heart,"hp/heart");
            Debug.Log($"[SpecimenCombatQA] seal {id} landing={land} HP=2, 2/1/ready PASS");
            subject.PlaceOnBoard(cell);yield return new WaitForSecondsRealtime(.95f);
            Assert(subject.currentHp==1 && !trap.IsActive,"re-entry");
            if(id==1){
                floors.OnTurnStart();floors.OnTurnStart();
                yield return new WaitForSeconds(.32f);
                Assert(!owl.IsAlive && !trap.IsActive,"occupied rearm");
                Debug.Log("[SpecimenCombatQA] occupied rearm PASS");
            }
            Retry(sm);yield return new WaitForSecondsRealtime(.8f);
            Assert(trap==null && TurnManager.Instance.GetPlayer().currentHp==3,"reset");
            Debug.Log("[SpecimenCombatQA] retry "+id+" PASS");
        }
        CombatPresentationSettings.Density=1;
        foreach(int stage in new[]{1,2}){
            typeof(StageManager).GetProperty("CurrentStage").SetValue(sm,stage);
            typeof(StageManager).GetProperty("CurrentMap").SetValue(sm,1);
            sm.SpawnCurrentMap();yield return new WaitForSecondsRealtime(1f);
            hero=TurnManager.Instance.GetPlayer();
            floors.ClearAll();
            var trap=floors.Spawn(FloorObject.ObjectType.Trap,hero.GridPos);
            var back=trap.GetComponent<SpriteRenderer>();
            var front=trap.transform.Find("TrapForeground").GetComponent<SpriteRenderer>();
            Assert(back.sprite.texture.name=="Trap_Stage"+stage+"_Cycle","legacy stage "+stage);
            Assert(trap.TryActivate(hero)&&Index(back)==1,"trigger");
            yield return new WaitForSeconds(.36f);
            Assert(Index(back)==6 && Index(front)==6,"legacy cooldown");
            floors.OnTurnStart();Assert(Index(front)==10,"legacy one pip");
            floors.OnTurnStart();Assert(Index(back)==7,"legacy rearm");
            floors.ClearAll();
            Debug.Log("[SpecimenCombatQA] legacy "+stage+" PASS");
        }
        Time.captureDeltaTime=0;
    }
}
