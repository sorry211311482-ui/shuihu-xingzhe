#if UNITY_5_3_OR_NEWER
using System;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using Xingzhe.Progression;

namespace Xingzhe.Arena
{
    // The case preview is independently delivered and is optional in the Yanggu project.
    public sealed class YangguChapterLink : MonoBehaviour
    {
        const string PreviewType = "Xingzhe.ZishiCase.CasePreview, Xingzhe.ZishiCase";
        string yanggu;
        string chapters;

        [Serializable]
        sealed class CaseSaveChoice { public bool cake_delivered; }

        public YangguJourney CopyJourney() => YangguJourney.Load(yanggu, PlayerSaveData.FromJson(chapters));

        internal static bool TryEnter(Scene from, YangguMainlineSlot slot, YangguJourney journey,
            GameObject street, GameObject bowl, out string notice)
        {
            var preview = Type.GetType(PreviewType, throwOnError: false);
            var input = preview?.Assembly.GetType("Xingzhe.ZishiCase.CaseInput");
            var initialize = preview?.GetMethod("Initialize", new[] { typeof(string), typeof(GameObject), typeof(GameObject) });
            var process = input == null ? null : preview.GetMethod("Process", new[] { input, typeof(float) });
            var canResume = preview?.GetProperty("CanResume");
            var session = preview?.GetProperty("Session");
            var resume = input?.GetField("Resume");
            var start = input?.GetField(journey.Delivered ? "StartDelivered" : "StartUndelivered");
            var delivered = session?.PropertyType.GetProperty("CakeDelivered");
            if (initialize == null || process == null || canResume == null || resume == null || start == null || delivered == null)
            {
                notice = "待真实接入 · 当前副本缺少兼容的紫石街疑案入口";
                return false;
            }

            bool hasCase = File.Exists(slot.CaseFile);
            if (slot.Handoff == CaseHandoff.Opened && !hasCase)
            {
                notice = "找不到已开启的疑案存档。请恢复原档后重试。";
                return false;
            }

            var oldRoots = from.GetRootGameObjects();
            var scene = SceneManager.CreateScene("紫石街疑案 · 主线");
            SceneManager.SetActiveScene(scene);
            try
            {
                var root = new GameObject("紫石街疑案 · 主线入口");
                var handoff = root.AddComponent<YangguChapterLink>();
                handoff.yanggu = journey.Save();
                handoff.chapters = journey.Chapters.ToJson();
                var instance = root.AddComponent(preview);
                initialize.Invoke(instance, new object[] { slot.CaseFile, street, bowl });
                if (hasCase && !(bool)canResume.GetValue(instance))
                    throw new InvalidDataException("疑案存档读取失败，已保留原档");

                var cake = handoff.CopyJourney().Delivered;
                if (hasCase && JsonUtility.FromJson<CaseSaveChoice>(File.ReadAllText(slot.CaseFile)).cake_delivered != cake)
                    throw new InvalidDataException("疑案存档的送饼选择与主线档不匹配");

                var command = Activator.CreateInstance(input);
                (hasCase ? resume : start).SetValue(command, true);
                process.Invoke(instance, new[] { command, (object)0f });
                var playerCase = session.GetValue(instance);
                if (playerCase == null || (bool)delivered.GetValue(playerCase) != cake)
                    throw new InvalidDataException("疑案存档的送饼选择与主线档不匹配");

                if (slot.Handoff != CaseHandoff.Opened) slot.Write(journey, CaseHandoff.Opened);
                foreach (var oldRoot in oldRoots) oldRoot.SetActive(false);
                Debug.Log("[YangguChapterLink] 紫石街疑案主线入口已开启");
                notice = null;
                return true;
            }
            catch (Exception error) when (error is TargetInvocationException || error is IOException || error is InvalidDataException ||
                                          error is UnauthorizedAccessException || error is ArgumentException)
            {
                SceneManager.SetActiveScene(from);
                SceneManager.UnloadSceneAsync(scene);
                var detail = (error as TargetInvocationException)?.InnerException ?? error;
                notice = "疑案入口未打开 · " + detail.Message;
                return false;
            }
        }
    }
}
#endif
