#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;
using Random = UnityEngine.Random;
using V = UnityEngine.Vector2Int;

// Copy into Assets in a disposable test project. All battle actions come from
// Input System devices. The fixture is responsible only for entering the board.
public sealed class BossRouteQA : MonoBehaviour
{
    const string Session = "BossRouteQA.Active";
    const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
    static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, "../.."));
    static string Arg(string key,string fallback)
    {
        var args=Environment.GetCommandLineArgs();
        int j=Array.IndexOf(args,"-"+key);
        return j<0 ? fallback : args[j+1];
    }
    static bool IsQA => Application.isBatchMode && Application.companyName=="CatsPlayQA"
        && Application.productName=="CatsJourney17" && Path.GetFileName(Root)=="CatsJourney17";
    public static void Run()
    {
        if(!IsQA) throw new InvalidOperationException("Only run in a separate QA project");
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        SessionState.SetBool(Session,true);
        EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void OnSceneLoaded()
    {
        if(!IsQA || !SessionState.GetBool(Session,false)) return;
        SessionState.EraseBool(Session);
        new GameObject("Boss input review").AddComponent<BossRouteQA>();
    }
    Keyboard keys;
    Mouse mouse;
    Gamepad pad;
    RenderTexture rt;
    Camera cam;
    Texture2D pic;
    string folder;
    Vector2 cursor;
    bool failed;
    int count;
    float deadline;
    static PlayerUnit Hero => TurnManager.Instance.GetPlayer();
    static BoardManager Board => BoardManager.Instance;
    static GameManager Game => GameManager.Instance;
    static StageManager Stage => StageManager.Instance;
    static T UI<T>(string field) => (T)typeof(GameUI).GetField(field,Private).GetValue(GameUI.Instance);
    static void Expect(bool value, string reason)
    {
        if(!value) throw new InvalidOperationException("Route check failed: "+reason);
    }
    void Update()
    {
        if(failed || Time.realtimeSinceStartup>deadline)
        {
            Debug.Log("Route aborted at "+count);
            EditorApplication.Exit(2);
        }
    }
    static string Cell(V p) => ((char)('A'+p.x)).ToString()+(8-p.y);
    static V Pos(string cell)
    {
        Expect(cell.Length==2 && cell[0]>='A' && cell[0]<='H' && cell[1]>='1' && cell[1]<='8',cell);
        return new V(cell[0]-'A',8-(cell[1]-'0'));
    }
    void Setup(int width,int height=0)
    {
        cam=Camera.main;
        var canvas=GameUI.Instance.GetComponent<Canvas>();
        if(rt!=null)
        {
            cam.targetTexture=null;
            rt.Release();
            Destroy(rt);
            Destroy(pic);
        }
        rt=new RenderTexture(width,height==0?width*9/16:height,24,RenderTextureFormat.ARGB32);
        pic=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        rt.Create();
        cam.targetTexture=rt;
        cam.aspect=(float)rt.width/rt.height;
        canvas.renderMode=RenderMode.ScreenSpaceCamera;
        canvas.worldCamera=cam;
        canvas.planeDistance=1;
        Canvas.ForceUpdateCanvases();
        var layout=canvas.transform.Find("BattleLayout").GetComponent<StarLayout>();
        layout.GetType().GetMethod("Fit",Private).Invoke(layout,null);
        Canvas.ForceUpdateCanvases();
        cam.Render();
    }
    void Snapshot(string token)
    {
        Canvas.ForceUpdateCanvases();
        cam.Render();
        var old=RenderTexture.active;
        RenderTexture.active=rt;
        pic.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0,false);
        RenderTexture.active=old;
        var path=Path.Combine(folder,(++count).ToString());
        File.WriteAllBytes(path+".png",pic.EncodeToPNG());
        string tip=UI<GameObject>("tileInfoPanel").activeInHierarchy
            ? UI<Text>("tileInfoTitle").text+" / "+UI<Text>("tileInfoBody").text.Replace('\n',' ') : "";
        string enemies=string.Join(" ", EnemyManager.Instance.GetActiveEnemies().Where(f=>f && f.IsAlive)
            .Select(f=>$"{f.name}@{Cell(f.GridPos)}={f.currentHp}{(f.HasAttackIntent?"!":"")}"));
        string status=$"{count} {token} {Stage.CurrentStage}-{Stage.CurrentMap} T{Stage.CurrentMapTurns} "+
            $"{Game.CurrentState} {Cell(Hero.GridPos)} HP{Hero.currentHp} used={Hero.ActionsUsed} {enemies} {tip}";
        File.AppendAllText(Path.Combine(folder,"turns.txt"),status+Environment.NewLine);
        Debug.Log("[Route] "+status);
    }
    void Point(MouseButton? button=null)
    {
        var state=new MouseState{position=cursor};
        InputSystem.QueueStateEvent(mouse,button.HasValue?state.WithButton(button.Value):state);
    }
    IEnumerator Send(string token)
    {
        var p=token.Split(':');
        if(p[0]=="wait")
        {
            yield return new WaitForSecondsRealtime(float.Parse(p[1],System.Globalization.CultureInfo.InvariantCulture));
            yield break;
        }
        if(p[0]=="key") InputSystem.QueueStateEvent(keys,new KeyboardState(Enum.Parse<Key>(p[1])));
        else if(p[0]=="pad") InputSystem.QueueStateEvent(pad,new GamepadState().WithButton(Enum.Parse<GamepadButton>(p[1])));
        else if(p[0]=="stick") InputSystem.QueueStateEvent(pad,new GamepadState{rightStick=new Vector2(int.Parse(p[1]),int.Parse(p[2]))});
        else if(p[0]=="click" || p[0]=="hover" || p[0]=="right")
        {
            cursor=cam.WorldToScreenPoint(Board.GridToWorld(Pos(p[1])));
            Point();
            yield return null;
            yield return null;
            if(p[0]!="hover") Point(p[0]=="click"?MouseButton.Left:MouseButton.Right);
        }
        else throw new InvalidOperationException(token);
        yield return null;
        InputSystem.QueueStateEvent(keys,new KeyboardState());
        InputSystem.QueueStateEvent(pad,new GamepadState());
        Point();
        yield return null;
        yield return null;
        yield return new WaitForSecondsRealtime(.34f);
        float until=Time.realtimeSinceStartup+12;
        while(Time.realtimeSinceStartup<until && (Game.CurrentState==GameManager.GameState.EnemyTurn ||
            Hero.IsInBoardMotion || SkillProjectile.HasActiveProjectiles)) yield return null;
        yield return new WaitForSecondsRealtime(.36f);
    }
    static string BoardState() => Cell(Hero.GridPos)+" "+Hero.currentHp+" "+
        string.Join(" ",EnemyManager.Instance.GetActiveEnemies().Where(e=>e && e.IsAlive)
            .Select(e=>e.name+":"+Cell(e.GridPos)+":"+e.currentHp).OrderBy(s=>s));
    IEnumerator Controls()
    {
        // Retry must restore the real entry checkpoint, including HP, after a
        // fixed attack fixture replaces its board. No retry/menu API shortcuts.
        string checkpoint=BoardState();
        int stage=Stage.CurrentStage;
        foreach(string mode in new[]{"keys","mouse","pad"})
        {
            bool controller=mode=="pad";
            string name=$"stage={stage} width={rt.width} mode={mode}";
            EnemyManager.Instance.Reset();
            FloorObjectManager.Instance.ClearAll();
            WallManager.Instance.ClearAll();
            Hero.ForceMove(Pos("B5"));
            Hero.StartTurn();
            var foe=EnemySpawnManager.Instance.SpawnEnemy(7,Pos("F5"));
            GameUI.Instance.Refresh();
            int before=foe.currentHp;
            yield return Send("hover:F5");
            yield return Send(controller?"pad:LeftShoulder":"key:Q");
            Expect(PlayerInputController.SelectedSkill==1,"aim "+name);
            yield return Send(controller?"pad:East":"right:F5");
            Expect(PlayerInputController.SelectedSkill==0 && Hero.ActionsUsed==0,"cancel "+name);
            yield return Send(mode=="keys"?"key:D":controller?"pad:DpadRight":"click:C5");
            Expect(Hero.GridPos==Pos("C5") && Hero.ActionsUsed==1,"step "+name);
            yield return Send(controller?"pad:South":"click:F5");
            if(controller) yield return Send("pad:DpadRight");
            yield return Send(controller?"pad:South":"click:F5");
            Expect(foe && foe.currentHp==before-1,"damage "+name+" hp="+foe?.currentHp);
            yield return Send(controller?"pad:Start":"key:Escape");
            Expect(Game.CurrentState==GameManager.GameState.Paused,"pause "+name);
            var resume=MenuFocusOutline.Current;
            Expect(resume && resume.name=="ResumeBtn","default focus "+name+" "+resume?.name);
            if(mode=="mouse")
            {
                var retry=(RectTransform)resume.navigation.selectOnDown.transform;
                cursor=cam.WorldToScreenPoint(retry.TransformPoint(retry.rect.center));
                Point();
                yield return null;
                yield return null;
            }
            else yield return Send(controller?"pad:DpadDown":"key:DownArrow");
            var selected=MenuFocusOutline.Current;
            Expect(selected && selected.name=="RetryMapBtn","menu "+name+" "+selected?.name);
            if(mode=="mouse")
            {
                Point(MouseButton.Left);
                yield return null;
                Point();
            }
            else yield return Send(controller?"pad:South":"key:Enter");
            yield return new WaitForSecondsRealtime(1.35f);
            Expect(Game.CurrentState==GameManager.GameState.PlayerTurn && !GameUI.IsMenuOpen &&
                Hero.ActionsUsed==0 && PlayerInputController.SelectedSkill==0 &&
                Stage.CurrentStage==stage && Stage.CurrentMap==3 && BoardState()==checkpoint,
                "retry "+name+" "+BoardState());
            Snapshot("retry-"+mode);
            File.AppendAllText(Path.Combine(folder,"controls.txt"),"PASS "+name+Environment.NewLine);
        }
    }
    Rect Pixels(RectTransform panel)
    {
        Vector2 a=cam.WorldToScreenPoint(panel.TransformPoint(panel.rect.min));
        Vector2 b=cam.WorldToScreenPoint(panel.TransformPoint(panel.rect.max));
        return Rect.MinMaxRect(a.x,a.y,b.x,b.y);
    }
    IEnumerator Tips()
    {
        // This is a layout test. Use an empty board so the hero can occupy all 64
        // cells. Real input and real tooltip content are exercised by the routes.
        var ui=GameUI.Instance;
        var tip=UI<RectTransform>("tileInfoRect");
        var cast=(RectTransform)UI<GameObject>("bossCastPanel").transform;
        EnemyManager.Instance.Reset();
        FloorObjectManager.Instance.ClearAll();
        WallManager.Instance.ClearAll();
        string path=Path.Combine(folder,"tips.csv");
        if(!File.Exists(path))
            File.WriteAllText(path,"width,height,scale,casting,checks,overlap,offscreen,castOverlap,pointerOverlap\n");
        int failures=0;
        Vector2 Center(V pos) => cam.WorldToScreenPoint(Board.GridToWorld(pos));
        for(int scale=0;scale<3;scale++)
        {
            UITheme.CycleUIScale();
            yield return null;
            yield return null;
            foreach(bool casting in new[]{false,true})
            {
                if(casting) ui.ShowBossCountdown(2,3,0,3);
                else ui.HideBossCountdown();
                Canvas.ForceUpdateCanvases();
                Rect reserved=Pixels(cast);
                Vector2 span=(Center(V.one)-Center(V.zero))*1.49f;
                int checks=0,over=0,off=0,hidden=0,pointer=0;
                for(int i=0;i<64;i++)
                {
                    var pos=new V(i%8,i/8);
                    Hero.ForceMove(pos);
                    Rect moves=new Rect(Center(pos)-span,span*2);
                    for(int j=0;j<64;j++)
                    for(int fire=0;fire<2;fire++)
                    {
                        var aim=Center(new V(j%8,j/8));
                        ui.ShowTileInfo("검사","위치",aim,fire==1);
                        Rect bounds=Pixels(tip);
                        checks++;
                        if(bounds.Overlaps(moves))over++;
                        if(bounds.xMin<0 || bounds.yMin<0 || bounds.xMax>rt.width || bounds.yMax>rt.height)off++;
                        if(casting && bounds.Overlaps(reserved))hidden++;
                        if(bounds.Contains(aim))pointer++;
                    }
                }
                ui.HideTileInfo();
                ui.HideBossCountdown();
                string row=$"{rt.width},{rt.height},{UITheme.UIScaleLabel},{casting},{checks},{over},{off},{hidden},{pointer}";
                Debug.Log("[Tips] "+row);
                File.AppendAllText(path,row+Environment.NewLine);
                failures+=over+off+hidden+pointer;
                yield return null;
            }
        }
        Expect(failures==0,"tooltip positioning "+failures);
    }
    IEnumerator Start()
    {
        deadline=Time.realtimeSinceStartup+2700;
        Application.logMessageReceived+=(s,stack,type)=>{
            if(stack.Contains("UnityEditor.Search.SearchDatabase")) return;
            if(type==LogType.Error || type==LogType.Assert || type==LogType.Exception) failed=true;
        };
        string label=Arg("route","review");
        Expect(label.All(char.IsLetterOrDigit),"route label");
        folder=Path.Combine(Root,label);
        Directory.CreateDirectory(folder);
        yield return null;
        yield return null;
        TitleScreen.Instance.Hide();
        InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        keys=InputSystem.AddDevice<Keyboard>();
        mouse=InputSystem.AddDevice<Mouse>();
        pad=InputSystem.AddDevice<Gamepad>();
        Time.captureDeltaTime=1f/30;
        int stage=int.Parse(Arg("area","1"));
        int hp=int.Parse(Arg("hp","1"));
        int seed=int.Parse(Arg("layout","13"));
        Expect(stage>=1 && stage<=3 && hp>=1 && hp<=3,"entry");
        bool controls=Arg("suite","")=="inputs";
        int width=int.Parse(Arg("width","1280"));
        for(int index=0;index<(controls?6:1);index++)
        {
            if(index>0)
            {
                Game.ReturnToIdle();
                yield return null;
            }
            yield return Enter(controls?index%3+1:stage,seed,hp,controls?(index<3?1280:1920):width);
            if(controls) yield return Controls();
            else if(Arg("suite","")=="tips")
            {
                foreach(var size in new[]{new V(1280,720),new V(1920,1080),new V(1280,800),
                    new V(1024,768),new V(2560,1080)})
                {
                    Setup(size.x,size.y);
                    yield return Tips();
                }
            }
            else yield return Interactive();
        }
        InputSystem.RemoveDevice(keys);
        InputSystem.RemoveDevice(mouse);
        InputSystem.RemoveDevice(pad);
        cam.targetTexture=null;
        rt.Release();
        Destroy(pic);
        Debug.Log("[Route] completed "+label);
        EditorApplication.Exit(failed?2:0);
    }
    IEnumerator Enter(int stage,int seed,int hp,int width)
    {
        // Match BalancePlay's first-visit layout without changing the saved clear flag.
        const string first="MapClear_S1_M1";
        int prior=PlayerPrefs.GetInt(first);
        bool hadKey=PlayerPrefs.HasKey(first);
        PlayerPrefs.SetInt(first,0);
        Random.InitState(seed);
        try { Game.StartGame(stage); }
        finally
        {
            if(hadKey) PlayerPrefs.SetInt(first,prior);
            else PlayerPrefs.DeleteKey(first);
        }
        Stage.AdvanceMap();
        var saved=Random.state;
        if(hp<3) Hero.TakeDamage(3-hp);
        Random.state=saved;
        Stage.AdvanceMap();
        GameUI.Instance.HideBossWarning();
        yield return null;
        Setup(width);
        yield return new WaitForSecondsRealtime(1.9f);
        Expect(Hero.currentHp==hp && Stage.CurrentMap==3 && Stage.CurrentStage==stage,"board");
        Snapshot("start");
    }
    IEnumerator Interactive()
    {
        bool done=false;
        while(!done)
        {
            var path=Path.Combine(folder,count+".cmd");
            File.WriteAllText(Path.Combine(folder,"ready.txt"),count.ToString());
            var until=DateTime.UtcNow.AddMinutes(4);
            while(!File.Exists(path) && DateTime.UtcNow<until)
            {
                System.Threading.Thread.Sleep(80);
                yield return null;
            }
            Expect(File.Exists(path),"input timeout");
            var input=File.ReadAllText(path).Trim();
            foreach(var token in input.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries))
            {
                if(token=="done"){done=true; break;}
                yield return Send(token);
                Snapshot(token);
            }
        }
    }
}
#endif
