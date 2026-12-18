using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
public static class BattleInputQA
{
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static BattleInputQA()
    {
        EditorApplication.playModeStateChanged += s => {
            if(s!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool("BattleInputQA",false))return;
            SessionState.EraseBool("BattleInputQA");
            GameManager.Instance.StartCoroutine(RunTests());
        };
    }
    public static void Run()
    {
        if (PlayerSettings.productName != "MotionReview") throw new Exception("Use the isolated review project");
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        SessionState.SetBool("BattleInputQA",true);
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
        Debug.Log("[BattleInputQA] PASS");
        EditorApplication.Exit(0);
    }
    static void Assert(bool ok,string label){if(!ok)throw new Exception("[BattleInputQA] "+label);}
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
    static string dir="InputFrames";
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
    const BindingFlags Static=BindingFlags.NonPublic|BindingFlags.Static;
    static int Selected=>(int)typeof(PlayerInputController).GetProperty("SelectedSkill",Static).GetValue(null);
    static Keyboard keyboard;
    static Gamepad pad;
    static Mouse mouse;
    static Vector2Int P(int x,int y=3)=>new Vector2Int(x,y);
    static void KeyDown(Key key)=>InputSystem.QueueStateEvent(keyboard,new KeyboardState(key));
    static void PadDown(GamepadButton key)=>InputSystem.QueueStateEvent(pad,new GamepadState().WithButton(key));
    static void Point(int x,MouseButton? button=null){
        var state=new MouseState{position=cam.WorldToScreenPoint(Board.GridToWorld(P(x)))};
        InputSystem.QueueStateEvent(mouse,button.HasValue?state.WithButton(button.Value):state);
    }
    static void Release(){
        InputSystem.QueueStateEvent(keyboard,new KeyboardState());
        InputSystem.QueueStateEvent(pad,new GamepadState());
    }
    static IEnumerator Check(){
        yield return null;Directory.CreateDirectory(dir);TitleScreen.Instance.Hide();
        cam=Camera.main;canvas=GameUI.Instance.GetComponent<Canvas>();
        var gm=GameManager.Instance;var sm=StageManager.Instance;
        UnityEngine.Random.InitState(77);
        InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        keyboard=InputSystem.AddDevice<Keyboard>();pad=InputSystem.AddDevice<Gamepad>();mouse=InputSystem.AddDevice<Mouse>();
        gm.StartGame(2);yield return new WaitForSecondsRealtime(1.8f);
        for(int r=0;r<2;r++){
            int w=r==0?1280:1920;Setup(w,w*9/16);yield return null;
            for(int d=0;d<=2;d++){
                CombatPresentationSettings.Density=d;
                int sample=r*10+d;
                if(sample>0){
                    gm.Pause();Assert(gm.TryRetryCurrentMap(),"retry "+sample);yield return new WaitForSecondsRealtime(.74f);
                }
                ResetBoard(P(1));var foe=Spawn(7,P(5));var hp=foe.currentHp;
                FloorObjectManager.Instance.Spawn(FloorObject.ObjectType.Trap,P(4,2));
                Point(5);yield return new WaitForSecondsRealtime(.71f);
                KeyDown(Key.Q);yield return null;
                Debug.Log($"[BattleInputQA] q={keyboard.qKey.wasPressedThisFrame} device={Keyboard.current==keyboard} enabled={keyboard.enabled} state={gm.CurrentState} selected={Selected}");
                Release();yield return null;
                Assert(Selected==1,"keyboard aim "+sample);Capture(sample,1);
                Point(5,MouseButton.Right);yield return null;Point(5);yield return null;
                Assert(Selected==0&&hero.ActionsUsed==0,"mouse cancel");
                PadDown(GamepadButton.LeftShoulder);yield return null;Release();yield return null;
                Assert(Selected==1,"pad aim");
                PadDown(GamepadButton.East);yield return null;Release();yield return null;
                Assert(Selected==0&&hero.ActionsUsed==0,"pad cancel");
                if(d==0)KeyDown(Key.D);
                else if(d==1)Point(2,MouseButton.Left);
                else PadDown(GamepadButton.DpadRight);
                yield return null;Release();Point(5);yield return new WaitForSecondsRealtime(.46f);
                Assert(hero.GridPos==P(2)&&hero.ActionsUsed==1,$"move {sample} {hero.GridPos}");
                if(d==2)PadDown(GamepadButton.South);else Point(5,MouseButton.Left);
                yield return null;Release();Point(5);yield return null;
                if(d==2){PadDown(GamepadButton.DpadRight);yield return null;Release();yield return null;}
                Capture(sample,2);
                if(d==2)PadDown(GamepadButton.South);else Point(5,MouseButton.Left);
                yield return null;Release();Point(5);yield return new WaitForSecondsRealtime(.55f);
                Assert(foe.currentHp==hp-1,$"attack {sample} {foe.currentHp}/{hp}");
                Debug.Log($"[BattleInputQA] {w} density {d} aim cancel move attack PASS");
                yield return new WaitForSecondsRealtime(1.3f);
            }
        }
        KeyDown(Key.Escape);yield return null;Release();yield return null;
        Assert(gm.CurrentState==GameManager.GameState.Paused,"pause");
        PadDown(GamepadButton.Start);yield return null;Release();yield return null;
        Assert(gm.CurrentState!=GameManager.GameState.Paused,"unpause");
        gm.ReturnToIdle();
        CombatPresentationSettings.Density=1;InputSystem.RemoveDevice(mouse);InputSystem.RemoveDevice(keyboard);InputSystem.RemoveDevice(pad);
    }
}
