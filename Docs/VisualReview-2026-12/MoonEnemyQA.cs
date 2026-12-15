using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
public static class MoonEnemyQA
{
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static MoonEnemyQA()
    {
        EditorApplication.playModeStateChanged += s => {
            if(s!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool("MoonEnemyQA",false))return;
            SessionState.EraseBool("MoonEnemyQA");
            GameManager.Instance.StartCoroutine(RunTests());
        };
    }
    public static void Run()
    {
        if (PlayerSettings.productName != "MoonlitReview") throw new Exception("Use the isolated review project");
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        SessionState.SetBool("MoonEnemyQA",true);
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
        Debug.Log("[MoonEnemyQA] PASS");
        EditorApplication.Exit(0);
    }
    static void Assert(bool ok,string label){if(!ok)throw new Exception("[MoonEnemyQA] "+label);}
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
    static PlayerUnit hero;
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
        Spawn(5,new Vector2Int(7,7)); // Keep the board active after a defeat.
    }
    static void Frame(string label,int n){
        if(n!=4&&stream==null)return;
        Capture(n==4?label:null);
        if(stream!=null){var bytes=tex.GetRawTextureData();stream.Write(bytes,0,bytes.Length);}
    }
    static IEnumerator Check(){
        yield return null;
        TitleScreen.Instance.Hide();
        Directory.CreateDirectory("NoxReel");
        var gm=GameManager.Instance;
        cam=Camera.main;canvas=GameUI.Instance.GetComponent<Canvas>();
        CombatPresentationSettings.Density=1;
        UnityEngine.Random.InitState(131);
        gm.StartGame(2);yield return new WaitForSecondsRealtime(1.5f);
        hero=TurnManager.Instance.GetPlayer();
        Setup(1280,720);
        Time.captureDeltaTime=1f/30f;
        var settle=new WaitForSeconds(.62f);
        foreach(int block in new[]{4,8}){
            Clear();
            var eye=Spawn(7,Aim);
            yield return settle;
            Assert(eye.attackRange==4&&eye.IsInAttackRange(hero),"range 4");
            eye.ExecuteTurn(hero);eye.RefreshWarning();
            Assert(eye.HasAttackIntent&&Board.GetTile(Origin).IsDanger,"warning before blocker");
            if(block==4)WallManager.Instance.PlaceWall(Aim-Right);
            else Spawn(4,Aim-Right);
            eye.RefreshWarning();
            Assert(!eye.IsInAttackRange(hero)&&!Board.GetTile(Origin).IsDanger,"blocker preview "+block);
            eye.ExecuteTurn(hero);
            yield return settle;
            Assert(hero.currentHp==3&&!eye.HasAttackIntent,"blocker damage "+block);
        }
        foreach(int count in new[]{0,1,2}){
            Clear();
            var big=Spawn(4,Aim);
            yield return settle;
            var dirs=new[]{Up,-Up,Right,-Right};
            for(int i=count;i<dirs.Length;i++)WallManager.Instance.PlaceWall(Aim+dirs[i]);
            big.TakeDamage(3);yield return new WaitForSeconds(.91f);
            var list=EnemyManager.Instance.GetActiveEnemies();
            Assert(list.Count==count+1,"split count "+count);
            for(int i=0;i<count;i++){
                var child=Board.GetTile(Aim+dirs[i]).OccupiedUnit as SmallSlimeUnit;
                Assert(child!=null&&child.currentHp==1&&Vector3.Distance(child.transform.position,Board.GetTile(child.GridPos).transform.position)<.1f,"split landing "+i);
                child.TakeDamage(1);
            }
            yield return settle;
            Assert(EnemyManager.Instance.GetActiveEnemies().Count==1,"recursive split");
        }
        Debug.Log("[MoonEnemyQA] blockers and split 0/1/2 PASS");
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"-magicReel")>=0)
            stream=File.Create("NoxReel/mobs.rgb");
        foreach(var id in new[]{7,8,12,4,5}){
            Clear();yield return settle;
            var start=id==4||id==5?Origin+Right*2:Aim;
            var e=Spawn(id,start);
            var sr=e.GetComponent<SpriteRenderer>();
            string original=sr.sprite.texture.name;
            string key=id==7?"Eye":id==8?"Claw":id==12?"Marten":id==4?"Slime":"Mini";
            Debug.Log($"[MoonEnemyQA] {id} {original}");
            for(int i=0;i<18;i++){yield return null;Frame(key+"-spawn",i);}
            for(int step=0;step<4&&!e.IsInAttackRange(hero);step++){
                var from=e.GridPos;
                e.ExecuteTurn(hero);e.RefreshWarning();
                for(int i=0;i<19;i++){yield return null;Frame(key+"-move"+step,i);}
                Assert(e.GridPos!=from&&!e.HasAttackIntent&&hero.currentHp==3,key+" movement "+e.GridPos);
            }
            Assert(e.IsInAttackRange(hero),key+" reached range");
            e.ExecuteTurn(hero);e.RefreshWarning();
            Assert(e.HasAttackIntent&&Board.GetTile(Origin).IsDanger&&hero.currentHp==3,key+" intent");
            Assert(!sr.flipX,key+" warning faces left");
            for(int i=0;i<15;i++){yield return null;Frame(key+"-warn",i);}
            e.ExecuteTurn(hero);
            Assert(!e.HasAttackIntent&&hero.currentHp==3&&sr.sprite.texture.name!=original,key+" windup");
            int poses=0;bool captured=false;
            for(int i=0;i<21;i++){
                if(sr.sprite.texture.name!=original){
                    int step=(int)(sr.sprite.rect.x/sr.sprite.rect.width);
                    poses|=1<<step;
                    if(step==1&&!captured){
                        Assert(hero.currentHp==3-e.attackDamage,key+" impact sync");Capture(key+"-contact");captured=true;
                    }
                }
                Frame(key+"-attack",i);yield return null;
            }
            Assert(captured&&poses==7&&sr.sprite.texture.name==original&&hero.currentHp==3-e.attackDamage,key+" recovery "+poses);
            if(e.currentHp>1){
                e.TakeDamage(1);
                bool hurt=false;
                var impact=e.transform.Find("HitSprite").GetComponent<SpriteRenderer>();
                for(int i=0;i<14;i++){
                    hurt|=impact.enabled&&impact.sprite.texture.name.Contains("Hurt")&&sr.forceRenderingOff;
                    Frame(key+"-hurt",i);yield return null;
                }
                for(int i=0;i<90&&impact.enabled;i++)yield return null;
                Assert(!impact.enabled&&!sr.forceRenderingOff,key+" hit recovery");
                Assert(hurt&&sr.sprite.texture.name==original,key+" hurt pose");
            }
            e.TakeDamage(e.currentHp);
            var seen=new System.Collections.Generic.HashSet<Sprite>();
            for(int i=0;i<26;i++){
                if(e!=null&&e.gameObject.activeInHierarchy)seen.Add(sr.sprite);
                Frame(key+"-vanish",i);yield return null;
            }
            Assert(seen.Count>=10&&(e==null||!e.gameObject.activeSelf),key+" vanish "+seen.Count);
            Debug.Log($"[MoonEnemyQA] {key} poses {poses}, defeat {seen.Count}");
        }
        stream?.Close();
        Time.captureDeltaTime=0;gm.ReturnToIdle();yield return null;
    }
}
