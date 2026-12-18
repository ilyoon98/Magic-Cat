using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
public static class HomeMagicQA
{
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static HomeMagicQA()
    {
        EditorApplication.playModeStateChanged += s => {
            if(s!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool("HomeMagicQA",false))return;
            SessionState.EraseBool("HomeMagicQA");
            GameManager.Instance.StartCoroutine(RunTests());
        };
    }
    public static void Run()
    {
        if (PlayerSettings.productName != "MotionReview") throw new Exception("Use the isolated review project");
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        SessionState.SetBool("HomeMagicQA",true);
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
        Debug.Log("[HomeMagicQA] PASS");
        EditorApplication.Exit(0);
    }
    static void Assert(bool ok,string label){if(!ok)throw new Exception("[HomeMagicQA] "+label);}
    static Camera cam;
    static Canvas canvas;
    static Texture2D tex;
    static RenderTexture rt;
    static void Setup(int w,int h){
        if(rt!=null){cam.targetTexture=null;rt.Release();UnityEngine.Object.Destroy(rt);UnityEngine.Object.Destroy(tex);}
        rt=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32);
        tex=new Texture2D(1280,720,TextureFormat.RGB24,false);
        rt.Create();cam.targetTexture=rt;cam.aspect=(float)w/h;
        canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=cam;canvas.planeDistance=1;
        Canvas.ForceUpdateCanvases();
        var layout=canvas.transform.Find("BattleLayout").GetComponent("StarLayout");
        layout.GetType().GetMethod("Fit",Private).Invoke(layout,null);
        Canvas.ForceUpdateCanvases();cam.Render();cam.Render();
    }


    static FileStream stream;
    static string dir="HomeFrames";
    static int pxX,pxY;
    static void Capture(int id,int frame,bool full)
    {
        Canvas.ForceUpdateCanvases();cam.Render();
        var old=RenderTexture.active;RenderTexture.active=rt;
        tex.ReadPixels(new Rect(pxX,pxY,1280,720),0,0,false);
        var raw=tex.GetRawTextureData();stream.Write(raw,0,raw.Length);
        if (full) {
            var large=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            large.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0,false);
            File.WriteAllBytes($"{dir}/full-{id}-{frame}.png",large.EncodeToPNG());
            UnityEngine.Object.Destroy(large);
        }
        RenderTexture.active=old;
    }

    static T Get<T>(object owner,string key)=>(T)owner.GetType().GetField(key,Private).GetValue(owner);
    static void CheckLayers(GameObject panel,int expected){
        int count=0;
        foreach(var image in panel.GetComponentsInChildren<UnityEngine.UI.Image>(true)){
            if(!image.name.StartsWith("Home")||image.name=="Home")continue;
            Assert(!image.raycastTarget,"input obstacle "+image.name);
            if(image.isActiveAndEnabled){
                Assert(image.sprite!=null&&image.sprite.texture.filterMode==FilterMode.Point,"filter "+image.name);
                count++;
            }
        }
        Assert(count==expected,"layers "+count+" expected "+expected);
    }
    static IEnumerator Check(){
        yield return null;Directory.CreateDirectory(dir);
        Assert(Application.companyName=="MagicCatsVisualQA"&&Application.productName=="MotionReview","isolated");
        ProgressManager.ResetAll();
        var title=TitleScreen.Instance;var stage=StageSelectScreen.Instance;
        var home=Get<GameObject>(title,"panel");var select=Get<GameObject>(stage,"panel");
        var start=Get<UnityEngine.UI.Button>(title,"startButton");
        var buttons=Get<UnityEngine.UI.Button[]>(stage,"startBtns");
        cam=Camera.main;canvas=GameUI.Instance.GetComponent<Canvas>();
        Setup(1280,720);yield return null;
        CombatPresentationSettings.Density=1;Time.captureFramerate=24;
        title.Show();
        using(stream=File.Create($"{dir}/menu.rgb")){
            for(int n=0;n<144;n++){
                typeof(TitleScreen).GetField("homeStarted",Private).SetValue(title,Time.unscaledTime-n/24f);
                yield return null;
                bool eventFrame=n==22||n==51||n==71||n==114;
                if(eventFrame&&n!=51)CheckLayers(home,2);
                Capture(1,n,eventFrame);
            }
            ProgressManager.UnlockStage(2);ProgressManager.UnlockStage(3);
            start.onClick.Invoke();
            Assert(!home.activeSelf&&select.activeSelf,"select");
            for(int n=0;n<108;n++){
                if(n==36)buttons[1].Select();
                if(n==72)buttons[2].Select();
                Get<float[]>(stage,"shineAt")[n/36]=Time.unscaledTime-n%36/24f;
                yield return null;bool eventFrame=n%36==15;
                if(eventFrame)CheckLayers(select,1);
                Capture(2,n,eventFrame);
            }
        }
        for(int i=0;i<3;i++)Assert(buttons[i].interactable,"open "+i);
        Get<UnityEngine.UI.Button>(stage,"backButton").onClick.Invoke();yield return null;
        Assert(home.activeSelf&&!select.activeSelf,"return");
        Setup(1920,1080);
        using(stream=File.Create($"{dir}/sample.rgb")){
            foreach(int d in new[]{0,1,2}){
                CombatPresentationSettings.Density=d;
                title.Show();yield return new WaitForSecondsRealtime(.84f);
                CheckLayers(home,d==0?0:2);Capture(3,d,true);
                start.onClick.Invoke();buttons[1].Select();yield return new WaitForSecondsRealtime(.54f);
                CheckLayers(select,d==0?0:1);Capture(4,d,true);
                Get<UnityEngine.UI.Button>(stage,"backButton").onClick.Invoke();yield return null;
            }
            ProgressManager.ResetAll();start.onClick.Invoke();yield return new WaitForSecondsRealtime(.65f);
            Assert(buttons[0].interactable&&!buttons[1].interactable&&!buttons[2].interactable,"locks");
            Capture(5,1,true);
        }
        Debug.Log("[HomeMagicQA] home, all cards, densities, lock, back PASS");
        CombatPresentationSettings.Density=1;Time.captureFramerate=0;
    }
}
