using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
public static class StarQA
{
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static StarQA()
    {
        EditorApplication.playModeStateChanged += s => {
            if(s!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool("StarQA",false))return;
            SessionState.EraseBool("StarQA");
            GameManager.Instance.StartCoroutine(RunTests());
        };
    }
    public static void Run()
    {
        if (PlayerSettings.productName != "MoonlitReview") throw new Exception("Use the isolated review project");
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        SessionState.SetBool("StarQA",true);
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
        Debug.Log("[StarQA] PASS");
        EditorApplication.Exit(0);
    }
    static void Assert(bool ok,string label){if(!ok)throw new Exception("[StarQA] "+label);}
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

    const BindingFlags Static=BindingFlags.NonPublic|BindingFlags.Static;
    static void Select(int index){
        typeof(PlayerInputController).GetMethod("SelectFromHud",Static).Invoke(null,new object[]{index});
    }
    static int Selected => (int)typeof(PlayerInputController).GetProperty("SelectedSkill",Static).GetValue(null);
    static Material Material => (Material)typeof(BoardBackground).GetField("motionMaterial",Private).GetValue(BoardBackground.Instance);
    static SpriteRenderer Backdrop => (SpriteRenderer)typeof(BoardBackground).GetField("sr",Private).GetValue(BoardBackground.Instance);
    static int Frame => Material.GetInt("_MotionFrame");
    static IEnumerator Check(){
        yield return null;TitleScreen.Instance.Hide();
        Directory.CreateDirectory("NoxReel");
        var gm=GameManager.Instance;var sm=StageManager.Instance;
        cam=Camera.main;canvas=GameUI.Instance.GetComponent<Canvas>();
        CombatPresentationSettings.Density=1;
        UnityEngine.Random.InitState(85);
        gm.StartGame(3);
        yield return new WaitForSecondsRealtime(1.9f);
        Setup(1280,720);
        yield return null;
        Assert(Backdrop.sprite.texture.name=="Arena3","source");
        Assert(Material!=null&&Material.shader.isSupported,"material");
        var atlas=(Texture2D)Material.GetTexture("_MotionAtlas");
        Assert(atlas.name=="StarlightCitadelMotion"&&atlas.width==4096&&atlas.height==1576&&atlas.filterMode==FilterMode.Point&&atlas.mipmapCount==1,"atlas");
        int playing=Frame;
        yield return new WaitForSeconds(.25f);Assert(playing!=Frame,"play");
        gm.Pause();yield return null;int frozen=Frame;
        yield return new WaitForSecondsRealtime(.18f);Assert(Frame==frozen,"pause");gm.Resume();
        yield return null;
        CombatPresentationSettings.Density=0;yield return null;yield return null;
        Assert(Backdrop.sharedMaterial!=Material,"static fallback");Capture("StarStill");
        CombatPresentationSettings.Density=2;yield return null;yield return null;
        Assert(Backdrop.sharedMaterial==Material,"rich");
        CombatPresentationSettings.Density=1;
        var hero=TurnManager.Instance.GetPlayer();
        var at=hero.GridPos;
        Time.captureDeltaTime=1f/30f;
        bool record=Array.IndexOf(Environment.GetCommandLineArgs(),"-magicReel")>=0;
        using(var stream=record?File.Create("NoxReel/star.rgb"):null){
            for(int n=0;n<240;n++){
                if(n==48||n==125)Select(1);
                if(n==143||n==205)Select(2);
                if(n==55||n==150)Assert(Selected==(n==55?1:2),"aim "+n+" "+Selected+" "+gm.CurrentState);
                if(n==136||n==212)Assert(Selected==0&&hero.GridPos==at&&hero.ActionsUsed==0,"cancel");
                yield return null;
                string label=n==90?"StarQ":n==185?"StarE":n==220?"StarIdle":null;
                if(label!=null||record)Capture(label);
                if(record){var bytes=tex.GetRawTextureData();stream.Write(bytes,0,bytes.Length);}
            }
        }
        Time.captureDeltaTime=0;
        Debug.Log("[StarQA] Q/E preview, cancel, settings, pause, loop PASS");
        for(int map=2;map<=3;map++){
            sm.AdvanceMap();yield return new WaitForSecondsRealtime(2.6f);
            Assert(sm.CurrentMap==map&&Material.GetTexture("_MotionAtlas")==atlas&&Backdrop.sharedMaterial==Material,"map "+map);
            Capture("StarMap"+map);
        }
        gm.Pause();yield return null;Assert(gm.TryRetryCurrentMap(),"retry");
        yield return new WaitForSecondsRealtime(2.5f);
        Assert(Material!=null&&Backdrop.sharedMaterial==Material&&Material.GetTexture("_MotionAtlas")==atlas,"retry material");
        gm.ReturnToIdle();yield return null;yield return null;
        yield return new WaitForSecondsRealtime(.35f);
        // An editor asset reference may still compare non-null after UnloadAsset.
        bool loaded=false;
        foreach(var tex in Resources.FindObjectsOfTypeAll<Texture2D>())
            if(tex.name=="StarlightCitadelMotion")loaded=true;
        Debug.Log($"[StarQA] cleared material={Material==null} atlas loaded={loaded} managed reference={atlas!=null}");
        Assert(Material==null&&!loaded,"release");
    }
}
