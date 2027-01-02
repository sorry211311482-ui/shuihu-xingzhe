using System.IO;
using System.Text;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace Xingzhe.ShizilouStory.Editor
{
    /// <summary>
    /// Imports raw .srt subtitle files as Unity TextAsset objects without altering source bytes on disk,
    /// enabling Resources.Load&lt;TextAsset&gt;("ShizilouStory/临街那桌") in both Editor and Player builds.
    /// </summary>
    [ScriptedImporter(1, "srt")]
    public sealed class SrtTextAssetImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext ctx)
        {
            var rawText = File.ReadAllText(ctx.assetPath, Encoding.UTF8);
            var textAsset = new TextAsset(rawText)
            {
                name = Path.GetFileNameWithoutExtension(ctx.assetPath)
            };
            ctx.AddObjectToAsset("main", textAsset);
            ctx.SetMainObject(textAsset);
        }
    }
}
