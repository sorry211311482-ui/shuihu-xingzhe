using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Xingzhe.ZishiCase.Editor
{
    [InitializeOnLoad]
    public static class CaseMenuSmoke
    {
        const string Key = "ZishiCase.QA.MenuPhase";
        const string Started = "ZishiCase.QA.Started";
        const string SceneFile = "Assets/_Project/ZishiCase/ZishiMenuSmokeOnly.unity";
        static CaseMenuSmoke() => EditorApplication.update += Check;

        public static void Run()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("QA 原场景标记");
            if (!EditorSceneManager.SaveScene(scene, SceneFile)) throw new InvalidOperationException("无法保存临时验证场景");
            SessionState.SetFloat(Started, (float)EditorApplication.timeSinceStartup);
            SessionState.SetInt(Key, 1);
            if (!EditorApplication.ExecuteMenuItem(CasePreviewMenu.MenuPath)) Fail("菜单无法执行");
        }

        static void Check()
        {
            var phase = SessionState.GetInt(Key, 0);
            if (phase == 0) return;
            if (EditorApplication.timeSinceStartup - SessionState.GetFloat(Started, 0f) > 45)
            {
                Fail("菜单进入、退出或恢复超时，阶段 " + phase);
                return;
            }
            if (phase == 1 && EditorApplication.isPlaying)
            {
                var preview = UnityEngine.Object.FindFirstObjectByType<CasePreview>();
                if (!preview) return;
                if (SceneManager.GetActiveScene().path == SceneFile || GameObject.Find("QA 原场景标记"))
                {
                    Fail("原场景进入了独立 Play");
                    return;
                }
                preview.Process(new CaseInput { StartDelivered = true }, .02f);
                if (preview.Session == null || !preview.Session.CakeDelivered || !File.Exists(CaseSave.EditorProjectFile))
                {
                    Fail("入口无法创建隔离的预览档");
                    return;
                }
                Debug.Log("[ZishiCase Menu QA] menu started independent Play scene and wrote project-local preview checkpoint");
                SessionState.SetInt(Key, 2);
                EditorApplication.ExitPlaymode();
                return;
            }
            if ((phase == 2 || phase == 4) && !EditorApplication.isPlayingOrWillChangePlaymode &&
                SceneManager.GetActiveScene().path == SceneFile && GameObject.Find("QA 原场景标记"))
            {
                if (phase == 2)
                {
                    Debug.Log("[ZishiCase Menu QA] initial scene restored after stopping Play");
                    SessionState.SetInt(Key, 3);
                    EditorApplication.delayCall += () =>
                    {
                        if (!EditorApplication.ExecuteMenuItem(CasePreviewMenu.MenuPath)) Fail("重进菜单无法执行");
                    };
                    return;
                }
                SessionState.EraseInt(Key);
                Debug.Log("[ZishiCase Menu QA] PASS: second Play restored checkpoint and restored the original editor scene");
                EditorApplication.Exit(0);
            }
            if (phase == 3 && EditorApplication.isPlaying)
            {
                var preview = UnityEngine.Object.FindFirstObjectByType<CasePreview>();
                if (!preview) return;
                if (!preview.CanResume)
                {
                    Fail("第二次菜单启动无法找到独立预览档");
                    return;
                }
                preview.Process(new CaseInput { Resume = true }, .02f);
                if (preview.Session?.Travel != CaseTravel.TokyoDesk || !preview.Session.CakeDelivered)
                {
                    Fail("重进恢复的送饼状态或东京进度不符");
                    return;
                }
                SessionState.SetInt(Key, 4);
                EditorApplication.ExitPlaymode();
            }
        }

        static void Fail(string text)
        {
            SessionState.EraseInt(Key);
            Debug.LogError("[ZishiCase Menu QA] " + text);
            EditorApplication.Exit(1);
        }
    }
}
