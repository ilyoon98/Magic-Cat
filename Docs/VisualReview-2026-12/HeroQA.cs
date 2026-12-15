using System;
using System.Collections;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
public static class HeroQA
{
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static HeroQA()
    {
        EditorApplication.playModeStateChanged += s => {
            if(s!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool("HeroQA",false))return;
            SessionState.EraseBool("HeroQA");
            GameManager.Instance.StartCoroutine(RunTests());
        };
    }
    public static void Run()
    {
        if (PlayerSettings.productName != "MoonlitReview") throw new Exception("Use the isolated review project");
        EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
        SessionState.SetBool("HeroQA",true);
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
        Debug.Log("[HeroQA] PASS");
        EditorApplication.Exit(0);
    }
    static void Assert(bool ok,string label){if(!ok)throw new Exception("[HeroQA] "+label);}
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
    static UnityEngine.UI.Image Image(string field) =>
        (UnityEngine.UI.Image)typeof(PortraitPanel).GetField(field,Private).GetValue(PortraitPanel.Instance);
    static IEnumerator Check()
    {
        yield return null;
        TitleScreen.Instance.Hide();
        Directory.CreateDirectory("NoxReel");
        cam=Camera.main;
        canvas=GameUI.Instance.GetComponent<Canvas>();
        var game=GameManager.Instance;
        CombatPresentationSettings.Density=1;
        UnityEngine.Random.InitState(131);
        for(int stage=1;stage<=3;stage++)
        {
            game.StartGame(stage);
            yield return new WaitForSecondsRealtime(1.2f);
            Setup(1280,720);yield return null;
            var player=TurnManager.Instance.GetPlayer();
            var portrait=Image("bigPortraitImage");
            var ring=Image("portraitRing");
            var healthy=ring.sprite;
            string prefix="Stage"+stage+"_";
            Assert(portrait.sprite.name.StartsWith(prefix+"HP3_Idle")&&player.currentHp==3,"HP3");
            var anchor=portrait.rectTransform.anchoredPosition;
            var size=portrait.rectTransform.sizeDelta;
            var original=portrait.sprite.texture;
            Capture(prefix+"HP3");
            for(int hp=2;hp>=1;hp--)
            {
                var before=ring.sprite;
                player.TakeDamage(1);
                Assert(player.currentHp==hp&&ring.sprite==before,"hearts on hit, keep ring");
                var frames=new System.Collections.Generic.HashSet<string>();
                float started=Time.unscaledTime;
                while(Time.unscaledTime-started<.55f){
                    string name=portrait.sprite.name;
                    if(name.StartsWith(prefix+"Hit_")){
                        frames.Add(name);
                        Assert(ring.sprite==before,"early ring switch");
                    }else if(name.StartsWith(prefix+"HP"+hp+"_Idle")) break;
                    yield return null;
                }
                float duration=Time.unscaledTime-started;
                Assert(frames.Count==3&&portrait.sprite.name.StartsWith(prefix+"HP"+hp+"_Idle"),
                    "missing hit or wrong idle "+portrait.sprite.name+" "+frames.Count);
                Assert(ring.sprite.texture.name=="PortraitSeals"&&ring.sprite.rect.x==192*((stage-1)*2+2-hp),
                    "wrong health emblem "+hp);
                Assert(ring.rectTransform.localRotation==Quaternion.identity,"unstable ring");
                Assert(size==portrait.rectTransform.sizeDelta&&anchor==portrait.rectTransform.anchoredPosition&&
                       original==portrait.sprite.texture,"changed portrait pose or source");
                Debug.Log($"[HeroQA] {prefix}{hp+1} -> Hit x {frames.Count} ({duration:F3}s) -> {portrait.sprite.name}");
                yield return new WaitForSecondsRealtime(.56f);
                Capture(prefix+"HP"+hp);
            }
            player.Heal(1);yield return null;
            Assert(portrait.sprite.name.StartsWith(prefix+"HP2_Idle")&&ring.sprite.texture.name=="PortraitSeals","heal to 2");
            player.Heal(1);yield return null;
            Assert(portrait.sprite.name.StartsWith(prefix+"HP3_Idle")&&ring.sprite==healthy,"heal to 3");
            player.TakeDamage(2);
            yield return new WaitForSecondsRealtime(.45f);
            Assert(portrait.sprite.name.StartsWith(prefix+"HP1_Idle"),"2 damage");
            player.Heal(2);yield return null;
            Assert(ring.sprite==healthy,"restore");
            game.ReturnToIdle();yield return null;yield return null;
        }
    }
}
