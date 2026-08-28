using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>F12로 게임 화면만 PNG로 저장한다.</summary>
public sealed class ScreenshotManager : MonoBehaviour
{
    public static ScreenshotManager Instance { get; private set; }

    private bool isCapturing;

    public string ScreenshotFolder { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        ScreenshotFolder = ResolveScreenshotFolder();
        try
        {
            Directory.CreateDirectory(ScreenshotFolder);
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[Screenshot] 폴더를 미리 만들지 못했습니다: {ex.Message}");
        }
    }

    private void Update()
    {
        if (!isCapturing && Keyboard.current != null && Keyboard.current.f12Key.wasPressedThisFrame)
            StartCoroutine(CaptureAtEndOfFrame());
    }

    private IEnumerator CaptureAtEndOfFrame()
    {
        isCapturing = true;
        yield return new WaitForEndOfFrame();

        Texture2D screenshot = null;
        try
        {
            Directory.CreateDirectory(ScreenshotFolder);
            string fileName = $"MagicCats_{DateTime.Now:yyyy-MM-dd_HH-mm-ss-fff}.png";
            string fullPath = Path.Combine(ScreenshotFolder, fileName);

            screenshot = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            screenshot.ReadPixels(new Rect(0f, 0f, Screen.width, Screen.height), 0, 0);
            screenshot.Apply(false);
            File.WriteAllBytes(fullPath, screenshot.EncodeToPNG());

            Debug.Log($"[Screenshot] 저장 완료: {fullPath}");
            GameUI.Instance?.ShowNotify($"스크린샷 저장 완료  ·  {fileName}", 1.6f);
        }
        catch (Exception ex)
        {
            Debug.LogError($"[Screenshot] 저장 실패: {ex.Message}");
            GameUI.Instance?.ShowNotify("스크린샷 저장에 실패했습니다.", 1.6f);
        }
        finally
        {
            if (screenshot != null) Destroy(screenshot);
            isCapturing = false;
        }
    }

    private static string ResolveScreenshotFolder()
    {
        // 에디터에서는 Unity 프로젝트 최상위, 빌드에서는 실행 파일 옆에 저장한다.
        DirectoryInfo root = Directory.GetParent(Application.dataPath);
        if (root != null)
            return Path.Combine(root.FullName, "Screenshots");

        return Path.Combine(Application.persistentDataPath, "Screenshots");
    }
}
