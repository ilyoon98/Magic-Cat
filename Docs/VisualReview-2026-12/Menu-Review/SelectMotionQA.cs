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
public sealed class SelectMotionQA : MonoBehaviour
{
    const string Session = "SelectMotionQA.Play";
    static string Folder => Path.GetFullPath(Application.dataPath + "/../../SelectMotion");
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
        new GameObject("Menu review").AddComponent<SelectMotionQA>();
    }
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
    // Only the visual layers animate. Keep the text, counters and input rect unchanged.
    sealed class Plate
    {
        public readonly Button button;
        readonly RectTransform root;
        readonly Image shade, rim, fill, spark, echo;
        readonly Color normal;
        readonly int slot;
        readonly float width, height;
        readonly RectTransform[] labels;
        readonly Vector3[] positions;
        readonly Vector2[] sizes;
        readonly Vector3[] corners = new Vector3[4];
        readonly Vector3 origin;
        readonly float scale;
        float at=-10, start, value;
        bool active;

        public Plate(string name, int index)
        {
            slot=index;
            button=GameObject.Find(name).GetComponent<Button>();
            root=(RectTransform)button.transform;
            button.GetComponent<UIButtonFeedback>().enabled=false;
            root.localScale=Vector3.one;
            root.Find("FocusOutline").gameObject.AddComponent<CanvasGroup>().alpha=0;
            width=root.rect.width;
            height=root.rect.height;
            normal=button.image.color;
            button.transition=Selectable.Transition.None;
            button.image.color=Color.clear;
            shade=Tab("Tail",0);
            rim=Tab("Edge",1);
            fill=Tab("Ink",2);
            spark=StarLayout.Icon(root,AtlasUI.Shape.Spell,0,0,34,StarLayout.Gold);
            echo=StarLayout.Icon(root,AtlasUI.Shape.Spell,0,0,13,StarLayout.Mint);
            var text=button.GetComponentsInChildren<Text>(true);
            labels=Array.ConvertAll(text,t=>t.rectTransform);
            positions=Array.ConvertAll(labels,t=>t.position);
            sizes=Array.ConvertAll(labels,t=>t.rect.size);
            root.GetWorldCorners(corners);
            origin=corners[0];
            scale=root.lossyScale.x;
        }
        Image Tab(string name,int layer)
        {
            var tab=StarLayout.Box(root,name,0,0,width,height,Color.white);
            AtlasUI.Surface(tab,AtlasUI.Shape.Tab,Color.white);
            var r=tab.rectTransform;
            r.pivot=r.anchorMin=r.anchorMax=new Vector2(0,.5f);
            r.anchoredPosition=Vector2.zero;
            r.SetSiblingIndex(layer);
            return tab;
        }
        public void Tick(bool selected,float now,bool punch)
        {
            if(active!=selected){active=selected;at=now;start=value;}
            float t=now-at;
            if(!active) value=start*(1-Mathf.SmoothStep(0,1,t/.115f));
            else if(!punch) value=Mathf.Lerp(start,1,1-Mathf.Pow(1-Mathf.Clamp01(t/.18f),3));
            else
            {
                const float peak=1.23f;
                value=t<.092f ? Mathf.Lerp(start,peak,1-Mathf.Pow(1-t/.092f,2))
                    : Mathf.SmoothStep(peak,1,(t-.092f)/.124f);
            }
            float f=Mathf.Clamp01(value);
            float reach=slot==2 ? (punch?12:9) : (slot==3? .64f:1)*(punch?86:50);
            float extra=Mathf.Round(reach*value);
            float w=width+extra;
            float h=height;
            bool primary=slot==0;
            float border=(punch?5:4)*f;
            float flash=active ? Mathf.Clamp01(1-t/.24f) : 0;
            shade.enabled=punch && f>.01f;
            shade.rectTransform.anchoredPosition = new Vector2(0,-6*f);
            shade.rectTransform.sizeDelta=new Vector2(w+(slot==2 ? 0 : 8)*f,h);
            shade.color=Color.Lerp(Color.clear,new Color32(67,206,191,240),f);
            rim.rectTransform.sizeDelta=new Vector2(w,h);
            rim.color=Color.Lerp(normal,Color.Lerp(StarLayout.Gold,BattlePixelStyle.Paper,flash),f);
            fill.rectTransform.anchoredPosition=new Vector2(0,0);
            fill.rectTransform.sizeDelta=new Vector2(w-(punch&&slot!=2 ? 14 : 1)*f,h-border*2);
            fill.color=Color.Lerp(normal, primary ? new Color32(255,225,153,255) :
                punch ? new Color32(40,78,104,255) : new Color32(43,63,93,255),f);
            bool mark=punch && f>.01f;
            spark.enabled=mark;
            spark.color=primary ? BattlePixelStyle.Ink : StarLayout.Gold;
            spark.rectTransform.anchoredPosition=new Vector2(width*.5f+extra-(slot==2?32:45),0);
            spark.rectTransform.localScale=Vector3.one*(slot==2?.80f:1.10f)*value;
            spark.rectTransform.localEulerAngles=Vector3.forward*(1-f)*64;
            echo.enabled=mark && slot!=2 && flash>0;
            echo.rectTransform.anchoredPosition=new Vector2(width*.5f+extra-27,15+16*(1-flash));
            echo.rectTransform.localScale=Vector3.one*Mathf.Sin(Mathf.PI*flash)*1.45f;
        }
        public void Verify()
        {
            for(int i=0;i<labels.Length;i++)
                if(Vector3.Distance(positions[i],labels[i].position)>.0001f || labels[i].rect.size!=sizes[i] ||
                   Mathf.Abs(labels[i].lossyScale.x-scale)>.0001f) throw new Exception("Label drift "+button.name);
            rim.rectTransform.GetWorldCorners(corners);
            if(Vector3.Distance(origin,corners[0])>.0001f || root.rect.width!=width || root.rect.height!=height)
                throw new Exception("Origin drift "+button.name);
            if(slot==2 && rim.rectTransform.rect.width>width+17) throw new Exception("Neighbour overlap");
        }
    }
    IEnumerator Start()
    {
        deadline=Time.realtimeSinceStartup+220;
        Directory.CreateDirectory(Folder);
        yield return null;
        yield return null;
        Setup(1280,720);
        Time.captureDeltaTime=1f/48;
        TitleScreen.Instance.Show();
        GameObject.Find("GalleryButton").transform.Find("Count").GetComponent<Text>().text="16 / 37";
        for(int n=0;n<32;n++) yield return null;
        Canvas.ForceUpdateCanvases();
        var labels=new[]{"StartButton","GalleryButton","HowToPlayButton","SettingsButton","QuitButton"};
        var tabs=new Plate[5];
        for(int i=0;i<tabs.Length;i++)tabs[i]=new Plate(labels[i],i);
        var pic=new Texture2D(1280,720,TextureFormat.RGB24,false);
        int[] order={0,1,2,3,4,1,0};
        for(int mode=0;mode<2;mode++)
        {
            string tag=mode==0?"A":"B";
            for(int k=0;k<288;k++)
            {
                int which=order[Math.Min(6,k/41)];
                if(k==0 || k%41==0) MenuFocusOutline.Select(tabs[which].button);
                for(int i=0;i<tabs.Length;i++) tabs[i].Tick(i==which,(mode*288+k)/48f,mode==1);
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach(var tab in tabs)tab.Verify();
                cam.Render();
                var previous=RenderTexture.active;
                RenderTexture.active=rt;
                pic.ReadPixels(new Rect(0,0,1280,720),0,0,false);
                RenderTexture.active=previous;
                File.WriteAllBytes(Path.Combine(Folder,$"{tag}{k:D3}.jpg"),pic.EncodeToJPG(96));
                if(k%41==0) Debug.Log($"Motion {tag} {k} {which}");
            }
        }
        Debug.Log("MOTION PASS 576 frames, left edge, label location, label scale, hit area and spacing");
        EditorApplication.Exit(0);
    }
}
#endif
