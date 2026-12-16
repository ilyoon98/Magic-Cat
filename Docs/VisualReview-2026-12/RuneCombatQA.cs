using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
public static class RuneCombatQA
{
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static RuneCombatQA()
    {
        EditorApplication.playModeStateChanged += s => {
            if(s!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool("RuneCombatQA",false))return;
            SessionState.EraseBool("RuneCombatQA");
            GameManager.Instance.StartCoroutine(RunTests());
        };
    }
    public static void Run()
    {
        if (PlayerSettings.productName != "MotionReview") throw new Exception("Use the isolated review project");
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        SessionState.SetBool("RuneCombatQA",true);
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
        Debug.Log("[RuneCombatQA] PASS");
        EditorApplication.Exit(0);
    }
    static void Assert(bool ok,string label){if(!ok)throw new Exception("[RuneCombatQA] "+label);}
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
    static string dir="RuneFrames";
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
    const BindingFlags Static=BindingFlags.NonPublic|BindingFlags.Static;
    static void Aim(int index)=>typeof(PlayerInputController).GetMethod("SelectFromHud",Static).Invoke(null,new object[]{index});
    static int Selected=>(int)typeof(PlayerInputController).GetProperty("SelectedSkill",Static).GetValue(null);
    static void Choose(int k){
        var caster=(ElementalPlayerUnit)hero;
        var next=(ElementalPlayerUnit.Element)k;
        if(caster.CurrentElement==next)return;
        int used=hero.ActionsUsed;
        var ok=typeof(ElementalPlayerUnit).GetMethod("TrySelectElement",Private).Invoke(caster,new object[]{next});
        Assert((bool)ok&&hero.ActionsUsed==used&&caster.CurrentElement==next,"free switch");
        GameUI.Instance.Refresh();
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
        Center(P(0),P(7));
        ResetBoard(P(1));var orc=Spawn(2,P(6));
        yield return new WaitForSecondsRealtime(.84f);
        var q=hero.GetSkill(1);
        var timer=typeof(Skill_ElementPlace).GetMethod("CooldownFor",Private);
        int Cool(int k)=>(int)timer.Invoke(q,new object[]{(ElementalPlayerUnit.Element)k});
        Aim(1);yield return null;Assert(Selected==1,"aim");
        Aim(1);yield return null;Assert(Selected==0&&hero.ActionsUsed==0,"cancel");
        Assert(!hero.TryUseSkill(1,P(6))&&hero.ActionsUsed==0&&q.DisplayCooldown==0,"occupied");
        for(int k=0;k<4;k++){
            hero.StartTurn();floors.ClearAll();
            string e=((ElementalPlayerUnit.Element)k).ToString();
            for(int j=0;j<k;j++)Assert(Cool(j)==Math.Max(0,3-(k-j)),"independent cooldown "+j);
            var hp=orc.currentHp;
            int arrival=-1;
            using(stream=File.Create($"{dir}/spell{k}.rgb")){
                for(int n=0;n<103;n++){
                    if(n==0)Choose(k);
                    if(n==20){
                        Assert(hero.TryAttackToward(P(6)),"basic "+e);
                        Assert(Visible("Rune"+e+"Bolt")&&Visible("Rune"+e+"Spark"),"bolt or spark "+e);
                    }
                    if(n==24){
                        Choose((k+1)%4);
                        Assert(Visible("Rune"+e+"Bolt")&&orc.currentHp==hp,"in flight switch");
                    }
                    if(n==26)Assert(!Visible("Element_"+e),"old shift icon "+e);
                    if(n==44){
                        Assert(orc.currentHp==hp-1,"basic damage");
                        Choose(k);
                    }
                    if(n==65){
                        Assert(q.DisplayCooldown==0&&hero.TryUseSkill(1,P(3)),"place "+e);
                        var obj=floors.GetAt(P(3));
                        Assert(Visible("Rune"+e+"Cast")&&obj!=null&&(int)obj.Element==k,"element "+e);
                        Assert(Cool(k)==3&&hero.ActionsUsed==2,"Q cooldown");
                        GameUI.Instance.Refresh();
                    }
                    if(n==95)Assert(!Visible("Rune"+e+"Cast")&&!Visible("Rune"+e+"Bolt"),"stale");
                    yield return null;
                    if(orc.currentHp<hp&&arrival<0)arrival=n;
                    Capture(10+k,n,n==23||n==26||n==69||n==74);
                }
            }
            Assert(arrival>24 && arrival<=40,"arrival "+arrival);
            Debug.Log($"[RuneCombatQA] {e} arrival={arrival} cooldown={Cool(k)} PASS");
        }
        hero.StartTurn();hero.StartTurn();hero.StartTurn();
        for(int k=0;k<4;k++)Assert(Cool(k)==0,"expiry");
        Assert(!hero.TryUseSkill(1,P(3))&&hero.ActionsUsed==0,"floor occupied");
        floors.ClearAll();
        typeof(StageManager).GetProperty("CurrentMap").SetValue(sm,3);
        sm.SpawnCurrentMap();yield return new WaitForSecondsRealtime(4.35f);
        Center(P(0),P(7));
        for(int route=0;route<4;route++){
            ResetBoard(P(6));
            var boss=(CentaurusUnit)Spawn(3,P(1));yield return new WaitForSecondsRealtime(.86f);
            int contact=-1;bool dust=false,brake=false;
            using(stream=File.Create($"{dir}/charge{route}.rgb")){
                for(int n=0;n<102;n++){
                    if(n==9){boss.ExecuteTurn(hero);boss.RefreshWarning();}
                    if(n==17)Assert(Count("EclipseWallRoute")==6&&Board.GetTile(P(7)).IsDanger,"route length");
                    if(n==25){
                        if(route==1)Assert(hero.TryMove(Vector2Int.up),"dodge");
                        if(route==2)floors.SpawnElement(FloorObject.ElementType.Earth,P(4));
                        if(route==3)floors.SpawnElement(FloorObject.ElementType.Water,P(4));
                        boss.RefreshWarning();
                    }
                    if(n==40){
                        int steps=route==2?2:route==3?3:6;
                        Assert(Count("EclipseWallRoute")==steps,"forecast "+route+" "+Count("EclipseWallRoute"));
                        for(int x=2;x<=7;x++)Assert(Board.GetTile(P(x)).IsDanger==(x<=1+steps),"red "+x);
                    }
                    if(n==49)boss.ExecuteTurn(hero);
                    yield return null;
                    if(n>=49){
                        Assert(Count("EclipseWallRoute")==0 && !boss.HasAttackIntent,"route cleared");
                        dust|=Visible("RuneHoofDust");brake|=Visible("RuneBrake");
                    }
                    if(hero.currentHp<3&&contact<0)contact=n;
                    Capture(20+route,n,n==40||n==52||n==58||n==62||n==contact);
                }
            }
            var expected=new[]{5,7,3,0}[route];
            Assert(boss.GridPos==P(expected),"end "+route+" "+boss.GridPos);
            Assert(hero.currentHp==(route==0?1:3),"charge hp "+hero.currentHp);
            Assert(dust&&brake==(route==0||route==2),"stop mark "+route);
            if(route==2)Assert(Board.GetTile(P(4)).IsWall&&hero.GetDirectionalAttackTarget(Vector2Int.left)==null,"blocked");
            if(route==3)Assert(boss.currentHp==6 && floors.GetAt(P(4))==null,"water push "+boss.currentHp);
            for(int x=0;x<8;x++)Assert(!Board.GetTile(P(x)).IsDanger,"stale warning "+x);
            Debug.Log($"[RuneCombatQA] route {route} end={boss.GridPos} contact={contact} PASS");
            Retry();yield return new WaitForSecondsRealtime(.9f);
        }
        ResetBoard(P(3));
        foreach(var dir in new[]{Vector2Int.up,Vector2Int.down,Vector2Int.left}){
            ResetBoard(P(3));var boss=(CentaurusUnit)Spawn(3,P(3)-dir*2);
            yield return new WaitForSeconds(.68f);
            boss.ExecuteTurn(hero);boss.RefreshWarning();
            var mark=boss.transform.Find("ChargeRoute");
            Assert(mark!=null && Vector3.Dot(mark.right,(Vector3)(Vector2)dir)>.99f,"direction "+dir);
            boss.TakeDamage(20);
            Assert(!Board.GetTile(hero.GridPos).IsDanger && Count("EclipseWallRoute")==0,"death warning");
            Retry();yield return new WaitForSeconds(.7f);
        }
        Debug.Log("[RuneCombatQA] up, down, left and death cleanup PASS");
        Time.captureDeltaTime=0;
    }
}
