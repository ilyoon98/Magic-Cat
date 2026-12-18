using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
public static class MotionBoard
{
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static MotionBoard()
    {
        EditorApplication.playModeStateChanged += s => {
            if(s!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool("MotionBoard",false))return;
            SessionState.EraseBool("MotionBoard");
            GameManager.Instance.StartCoroutine(RunTests());
        };
    }
    public static void Run()
    {
        if (PlayerSettings.productName != "MotionReview") throw new Exception("Use the isolated review project");
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        SessionState.SetBool("MotionBoard",true);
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
        Debug.Log("[MotionBoard] PASS");
        EditorApplication.Exit(0);
    }
    static void Assert(bool ok,string label){if(!ok)throw new Exception("[MotionBoard] "+label);}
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
    static string dir="BattleFrames";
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
        Spawn(stage==1?1:stage==2?5:9,new Vector2Int(7,7));
    }
    static IEnumerator Check(){
        yield return null;TitleScreen.Instance.Hide();
        Directory.CreateDirectory(dir);
        var gm=GameManager.Instance;
        cam=Camera.main;canvas=GameUI.Instance.GetComponent<Canvas>();
        CombatPresentationSettings.Density=1;
        UnityEngine.Random.InitState(515);
        foreach(int stage in new[]{1,2,3}){
            int[] ids=stage==1? new[]{1,2,13,3}:stage==2?new[]{8,7,12,4,5,6}:new[]{9,10,14};
            gm.StartGame(stage);yield return new WaitForSecondsRealtime(1.65f);
            hero=TurnManager.Instance.GetPlayer();Assert(hero!=null,"no hero");
            Setup(1920,1080);yield return null;
            Time.captureDeltaTime=1f/30f;
            foreach(int id in ids){
                if(File.Exists($"{dir}/{id}.csv")&&File.Exists($"{dir}/{id}.rgb")&&new FileInfo($"{dir}/{id}.rgb").Length==896L*384*3*210)continue;
                Clear(stage);
                yield return new WaitForSeconds(.72f);
                Vector3 cell=cam.WorldToScreenPoint(Board.GridToWorld(origin));
                var step=cam.WorldToScreenPoint(Board.GridToWorld(origin+Vector2Int.right)).x-cell.x;
                pxX=Mathf.RoundToInt(cell.x+step*2.5f-448f);pxY=Mathf.RoundToInt(cell.y-192f);
                int x=id switch {1=>4,2=>4,13=>3,3=>6,8=>5,7=>6,12=>3,4=>3,5=>3,6=>4,9=>5,10=>5,14=>6,_=>3};
                var enemy=Spawn(id,new Vector2Int(x,id==10?4:3));
                var sr=enemy.GetComponent<SpriteRenderer>();
                Debug.Log($"[MotionBoard] {stage} / {id} {sr.sprite.texture.name}, start {x}, cell {step:F2}, crop {pxX},{pxY}");
                using(var log=new StreamWriter($"{dir}/{id}.csv"))
                using(stream=File.Create($"{dir}/{id}.rgb")){
                    log.WriteLine("frame,hp,enemy,base,shown,step,enemyX,enemyY,danger,intent,scale,simTime");
                    int contact=-1;
                    for(int n=0;n<210;n++){
                        if((n==22&&id!=3&&id!=10)||n==45||n==(id==3?65:72)){
                            enemy.ExecuteTurn(hero);enemy.RefreshWarning();
                        }
                        if(n==103&&enemy.currentHp>1)enemy.TakeDamage(1);
                        if(n==127&&enemy.IsAlive)enemy.TakeDamage(enemy.currentHp);
                        bool first=contact<0&&hero.currentHp<3;
                        if(first)contact=n;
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
                    Debug.Log($"[MotionBoard] {id} contact={contact} damage={3-hero.currentHp} expected={enemy?.attackDamage}");
                }
            }
            Time.captureDeltaTime=0;gm.ReturnToIdle();yield return null;yield return null;
        }
    }
}
