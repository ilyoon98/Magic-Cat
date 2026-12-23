#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

// Copy to Assets only in a disposable QA project, with separate PlayerPrefs.
public sealed class MenuReviewQA : MonoBehaviour
{
    const string Session = "MenuReviewQA.Play";
    static string Folder => Path.GetFullPath(Application.dataPath + "/../../MenuQA");
    static bool IsQA => Application.isBatchMode && Application.companyName == "CatsPlayQA" &&
        Application.productName == "FocusReview17" && Path.GetFileName(Path.GetDirectoryName(Folder)) == "FocusReview17";
    public static void Run()
    {
        if (!IsQA) throw new InvalidOperationException("Requires a disposable QA project");
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        SessionState.SetBool(Session,true);
        EditorApplication.EnterPlaymode();
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void OnSceneLoaded()
    {
        if (!IsQA || !SessionState.GetBool(Session,false)) return;
        SessionState.EraseBool(Session);
        new GameObject("Menu review").AddComponent<MenuReviewQA>();
    }
    Keyboard keys;
    Gamepad pad;
    Mouse mouse;
    Camera cam;
    RenderTexture rt;
    float deadline;
    bool failed;
    void Update()
    {
        if (failed || Time.realtimeSinceStartup > deadline) EditorApplication.Exit(2);
    }
    void Setup(int width, int height)
    {
        cam = Camera.main;
        var canvas = GameUI.Instance.GetComponent<Canvas>();
        if (rt) { cam.targetTexture=null; rt.Release(); Destroy(rt); }
        rt = new RenderTexture(width,height,24,RenderTextureFormat.ARGB32);
        rt.Create();
        cam.targetTexture=rt;
        cam.aspect=(float)width/height;
        canvas.renderMode=RenderMode.ScreenSpaceCamera;
        canvas.worldCamera=cam;
        canvas.planeDistance=1;
        Canvas.ForceUpdateCanvases();
    }
    void Capture(string name)
    {
        Canvas.ForceUpdateCanvases();
        cam.Render();
        var old=RenderTexture.active;
        RenderTexture.active=rt;
        var pic=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        pic.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
        pic.Apply();
        File.WriteAllBytes(Path.Combine(Folder,name+".png"),pic.EncodeToPNG());
        Destroy(pic);
        RenderTexture.active=old;
        Debug.Log("Menu capture "+name+" focus "+MenuFocusOutline.Current);
    }
    static void Check(bool ok, string msg)
    {
        if (!ok) throw new Exception("Menu validation failed: "+msg+" on "+MenuFocusOutline.Current);
        Debug.Log("Menu PASS "+msg);
    }
    static void Focus(string name) => Check(MenuFocusOutline.Current && MenuFocusOutline.Current.name==name,name);
    static Button Find(string name) => GameObject.Find(name).GetComponent<Button>();
    IEnumerator Keypress(Key key)
    {
        InputSystem.QueueStateEvent(keys,new KeyboardState(key));
        yield return null;
        InputSystem.QueueStateEvent(keys,new KeyboardState());
        yield return null;
        yield return new WaitForSecondsRealtime(.33f);
    }
    IEnumerator Press(GamepadButton button)
    {
        InputSystem.QueueStateEvent(pad,new GamepadState().WithButton(button));
        yield return null;
        InputSystem.QueueStateEvent(pad,new GamepadState());
        yield return null;
        yield return new WaitForSecondsRealtime(.33f);
    }
    IEnumerator Point(string name, bool click)
    {
        var state=new MouseState{position=cam.WorldToScreenPoint(Find(name).transform.position)};
        InputSystem.QueueStateEvent(mouse,state);
        yield return null;
        yield return null;
        if (click)
        {
            InputSystem.QueueStateEvent(mouse,state.WithButton(MouseButton.Left));
            yield return null;
            InputSystem.QueueStateEvent(mouse,new MouseState { position=state.position });
        }
        yield return new WaitForSecondsRealtime(.4f);
    }
    // Actual production controls only. No changes to the button graphics or timing.
    sealed class Probe
    {
        public readonly Button control;
        readonly RectTransform hit, plate, tail;
        readonly Rect hitBounds;
        readonly RectTransform[] labels;
        readonly Rect[] labelBounds;
        readonly float left;
        public float MaxWidth { get; private set; }

        public Probe(string name)
        {
            control=Find(name);
            hit=(RectTransform)control.transform;
            plate=hit.Find("FocusEdge") as RectTransform ?? (RectTransform)hit.parent;
            tail=hit.Find("FocusShadow") as RectTransform;
            left=Bounds(plate).xMin;
            hitBounds=Bounds(hit);
            labels=Array.ConvertAll(control.GetComponentsInChildren<Text>(), t=>t.rectTransform);
            labelBounds=Array.ConvertAll(labels,Bounds);
        }
        static Rect Bounds(RectTransform r)
        {
            var corners=new Vector3[4];
            r.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x,corners[0].y,corners[2].x,corners[2].y);
        }
        static bool Same(Rect a,Rect b) => Vector2.Distance(a.min,b.min)<.0001f &&
            Vector2.Distance(a.max,b.max)<.0001f;
        public void Verify(Probe next)
        {
            Rect b=Bounds(plate);
            if(Mathf.Abs(b.xMin-left)>.0001f || !Same(hitBounds,Bounds(hit)))
                throw new Exception($"Hit area or left edge shifted {control.name} left {left:F6} -> {b.xMin:F6}, hit {hitBounds.ToString("F6")} -> {Bounds(hit).ToString("F6")}");
            for(int i=0;i<labels.Length;i++)
                if(!Same(labelBounds[i],Bounds(labels[i]))) throw new Exception("Label shifted "+control.name);
            float right=tail ? Mathf.Max(b.xMax,Bounds(tail).xMax) : b.xMax;
            if(next!=null && right>=next.left) throw new Exception("Selection overlap "+control.name);
            MaxWidth=Mathf.Max(MaxWidth,plate.rect.width);
            if(!control.interactable && plate.rect.width>562) throw new Exception("Locked card expanded");
        }
    }

    int frame;
    IEnumerator Record(string[] names, int[] sequence, int duration, int page)
    {
        // The whole page slides on entry. Begin measurement after its fade completes.
        yield return new WaitForSecondsRealtime(.45f);
        Canvas.ForceUpdateCanvases();
        var probes=Array.ConvertAll(names,name=>new Probe(name));
        var pic=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        for(int n=0;n<sequence.Length;n++)
        {
            var control=probes[sequence[n]].control;
            MenuFocusOutline.Select(control);
            if(page==2 && n!=0) control.onClick.Invoke();
            for(int k=0;k<duration;k++)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                for(int i=0;i<probes.Length;i++)
                    probes[i].Verify(page!=0 && i+1<probes.Length ? probes[i+1] : null);
                cam.Render();
                var prev=RenderTexture.active;
                RenderTexture.active=rt;
                pic.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0,false);
                RenderTexture.active=prev;
                File.WriteAllBytes(Path.Combine(Folder,$"focus{frame++:D3}.jpg"),pic.EncodeToJPG(95));
            }
        }
        Destroy(pic);
        foreach(var p in probes)
        {
            Debug.Log($"WIDTH {p.control.name} max={p.MaxWidth}");
            if (p.control.interactable && p.MaxWidth<=((RectTransform)p.control.transform).rect.width)
                throw new Exception("No extension "+p.control.name);
        }
        for(int k=0;k<25;k++)
        {
            MenuFocusOutline.Select(probes[sequence[k%sequence.Length]].control);
            yield return null;
            for(int i=0;i<probes.Length;i++)
                probes[i].Verify(page!=0 && i+1<probes.Length ? probes[i+1] : null);
        }
    }
    IEnumerator MotionChecks()
    {
        Time.captureDeltaTime=1f/48;
        int density=CombatPresentationSettings.Density;
        CombatPresentationSettings.Density=1;
        yield return Record(new[]{"StartButton","GalleryButton","HowToPlayButton","SettingsButton","QuitButton"},
            new[]{0,1,2,3,4,0},36,0);
        CombatPresentationSettings.Density=0;
        MenuFocusOutline.Select(Find("GalleryButton"));
        yield return null;
        yield return null;
        Check(Find("GalleryButton").GetComponent<UIButtonFeedback>().SelectionMotion.Value==1,"reduced motion immediately selected");
        Check(Find("StartButton").GetComponent<UIButtonFeedback>().SelectionMotion.Value==0,"reduced motion immediately cleared");
        CombatPresentationSettings.Density=1;
        Find("StartButton").onClick.Invoke();
        yield return Record(new[]{"StageCard1/Card","StageCard2/Card","StageCard3/Card"},
            new[]{1,0,1,0,1},30,1);
        MenuFocusOutline.Select(GameObject.Find("StageCard2/Card").GetComponent<Button>());
        Find("SwitchMenu").onClick.Invoke();
        yield return Record(new[]{"StageTab1","StageTab2","StageTab3","CategoryTab0","CategoryTab1","CategoryTab2"},
            new[]{1,0,1,2,1,3,4,5,4},28,2);
        CombatPresentationSettings.Density=density;
        Debug.Log($"FOCUS B PASS {frame} rendered, 75 rapid changes");
    }

    IEnumerator Start()
    {
        deadline=Time.realtimeSinceStartup+100;
        Application.logMessageReceived+=(s,stack,type)=>{
            if(stack.Contains("UnityEditor.Search.SearchDatabase")) return;
            if(type==LogType.Error || type==LogType.Assert || type==LogType.Exception) failed=true;
        };
        Directory.CreateDirectory(Folder);
        yield return null;
        yield return null;
        InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        keys=InputSystem.AddDevice<Keyboard>();
        pad=InputSystem.AddDevice<Gamepad>();
        mouse=InputSystem.AddDevice<Mouse>();
        Time.captureDeltaTime=1f/30;
        Setup(1280,720);
        ProgressManager.ResetAll();
        Check(GalleryScreen.CollectionCount()=="2 / 37",GalleryScreen.CollectionCount());
        ProgressManager.UnlockClear(1);
        ProgressManager.UnlockStage(2);
        Check(GalleryScreen.CollectionCount()=="14 / 37",GalleryScreen.CollectionCount());
        ProgressManager.UnlockGallery(2,2);
        ProgressManager.UnlockBackground(2);
        ProgressManager.RecordMapClear(2,1,8);
        ProgressManager.RecordMapClear(2,2,9);
        Check(GalleryScreen.CollectionCount()=="16 / 37",GalleryScreen.CollectionCount());
        TitleScreen.Instance.Show();
        yield return new WaitForSecondsRealtime(.88f);
        Capture("title");
        Focus("StartButton");
        yield return Keypress(Key.DownArrow);
        yield return Keypress(Key.Enter);
        Check(GameObject.Find("Collected").GetComponent<Text>().text=="4 / 13","latest unlocked gallery");
        yield return Keypress(Key.Escape);
        Focus("GalleryButton");
        yield return Keypress(Key.DownArrow);
        Focus("HowToPlayButton");
        Capture("guide-row");
        yield return Press(GamepadButton.DpadDown);
        Focus("SettingsButton");
        yield return Keypress(Key.DownArrow);
        Focus("QuitButton");
        yield return Keypress(Key.UpArrow);
        Focus("SettingsButton");
        yield return Keypress(Key.Enter);
        yield return Keypress(Key.Escape);
        Focus("SettingsButton");
        yield return Keypress(Key.UpArrow);
        Focus("HowToPlayButton");
        yield return Keypress(Key.UpArrow);
        yield return Keypress(Key.UpArrow);
        Focus("StartButton");
        yield return Keypress(Key.Enter);
        Capture("stages");
        Check(MenuFocusOutline.Current.transform.parent.name=="StageCard2","stage 2 selected");
        Check(!GameObject.Find("StageCard3/Card").GetComponent<Button>().interactable,"stage 3 locked");
        yield return Press(GamepadButton.DpadUp);
        Focus("SwitchMenu");
        yield return Press(GamepadButton.South);
        Capture("gallery");
        Focus("Cell_1_0");
        yield return Keypress(Key.LeftArrow);
        Focus("Preview");
        yield return Keypress(Key.RightArrow);
        Focus("Cell_1_0");
        yield return Point("Cell_1_2",true);
        Capture("locked");
        Focus("Cell_1_2");
        yield return Point("Cell_1_1",false);
        Focus("Cell_1_1");
        yield return Keypress(Key.Enter);
        Focus("FVClose");
        yield return Keypress(Key.RightArrow);
        Check(GameObject.Find("FVPage").GetComponent<Text>().text=="1 / 2","skip locked pages");
        Capture("expanded");
        yield return Press(GamepadButton.East);
        Focus("Cell_1_0");
        yield return Keypress(Key.Escape);
        Check(MenuFocusOutline.Current.transform.parent.name=="StageCard2","stage restored");
        yield return Keypress(Key.Escape);
        Focus("StartButton");
        yield return Keypress(Key.DownArrow);
        Focus("GalleryButton");
        yield return Keypress(Key.Enter);
        yield return Point("CategoryTab0",true);
        Check(GameObject.Find("PortraitCategory"),"portrait tab active");
        Capture("filtered");
        Check(!GameObject.Find("Artwork").GetComponent<Image>().enabled,"filtered portrait");
        CheatManager.Instance.ToggleShowImages();
        GalleryScreen.Instance.RefreshAll();
        Check(GameObject.Find("Artwork").GetComponent<Image>().enabled,"portrait available");
        yield return Point("Cell_0_0",true);
        Focus("FVClose");
        CheatManager.Instance.ToggleShowImages();
        GalleryScreen.Instance.RefreshAll();
        Check(!GameObject.Find("GalleryFullView") && !GameObject.Find("Artwork").GetComponent<Image>().enabled,"filter while expanded");
        yield return Point("CategoryTab2",true);
        Capture("defeat-locks");
        yield return Point("StageTab1",true);
        Check(!GameObject.Find("Cell_1_8"),"five slots");
        yield return Point("StageTab2",true);
        Check(GameObject.Find("Cell_1_8"),"six slots");
        yield return Point("CategoryTab1",true);
        yield return Point("SwitchMenu",true);
        yield return Keypress(Key.Escape);
        Focus("Cell_1_0");
        yield return Keypress(Key.Escape);
        Focus("GalleryButton");
        ProgressManager.UnlockClear(2);
        ProgressManager.UnlockStage(3);
        Check(GalleryScreen.CollectionCount()=="27 / 37",GalleryScreen.CollectionCount());
        ProgressManager.UnlockClear(3);
        Check(GalleryScreen.CollectionCount()=="37 / 37",GalleryScreen.CollectionCount());
        Setup(1024,768);
        TitleScreen.Instance.Show();
        yield return new WaitForSecondsRealtime(.5f);
        Capture("title43");
        yield return Keypress(Key.UpArrow);
        yield return Keypress(Key.Enter);
        Capture("stages43");
        Setup(1680,720);
        yield return new WaitForSecondsRealtime(.5f);
        Capture("stagesWide");
        yield return Point("SwitchMenu",true);
        Capture("galleryWide");
        if (Array.IndexOf(Environment.GetCommandLineArgs(),"-motionReview")>=0)
        {
            GalleryScreen.Instance.Hide();
            Setup(1280,720);
            ProgressManager.ResetAll();
            ProgressManager.UnlockClear(1);
            ProgressManager.UnlockStage(2);
            ProgressManager.UnlockGallery(2,2);
            ProgressManager.UnlockBackground(2);
            TitleScreen.Instance.Show();
            yield return MotionChecks();
            StageSelectScreen.Instance.Hide();
            GalleryScreen.Instance.Show(2);
            ProgressManager.UnlockClear(2);
            ProgressManager.UnlockStage(3);
            ProgressManager.UnlockClear(3);
        }
        CheatManager.Instance.ToggleShowImages();
        int total = 0;
        for (int stage=1; stage<=3; stage++)
        {
            GalleryScreen.Instance.Show(stage);
            foreach (string tab in new[]{"CategoryTab0","CategoryTab1","CategoryTab2"})
            {
                Find(tab).onClick.Invoke();
                foreach (var img in GameObject.Find("GalleryDetail").GetComponentsInChildren<Image>())
                {
                    if (img.name!="Img") continue;
                    Check(img.enabled && img.sprite, "loaded "+stage+" "+img.transform.parent.name);
                    total++;
                }
            }
        }
        Check(total==37,"all artwork");
        CheatManager.Instance.ToggleShowImages();
        GalleryScreen.Instance.Hide();
        StageSelectScreen.Instance.Show(1);
        yield return new WaitForSecondsRealtime(.4f);
        yield return Keypress(Key.Enter);
        Check(!GameObject.Find("StageSelectScreen"),"stage launch");
        ProgressManager.ResetAll();
        Debug.Log("MENU QA COMPLETE");
        EditorApplication.Exit(0);
    }
}
#endif
