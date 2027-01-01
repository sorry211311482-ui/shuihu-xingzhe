using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;

namespace Xingzhe.Arena
{
    /// <summary>Subset of the Blender exporter's top-level array required by the Unity importer.</summary>
    [DataContract]
    public sealed class BlenderExport
    {
        [DataMember] public string name;
        [DataMember] public string fbx;
        [DataMember] public long fbx_bytes;
        [DataMember] public float width_m;
        [DataMember] public float depth_m;
        [DataMember] public float height_m;

        public bool IsHumanoid => name == "wusong" || name == "jiangmenshen";
        public string AssetPath => BlenderExportManifest.ModelDirectory + name + ".fbx";
    }

    public static class BlenderExportManifest
    {
        public const string ExportDirectory = "blender-assets/exports/";
        public const string ModelDirectory = "Assets/_Project/Models/";

        /// <summary>Validate the whole copy plan before touching the Unity project.</summary>
        public static BlenderExport[] Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json) || !json.TrimStart().StartsWith("[", StringComparison.Ordinal))
                throw new InvalidDataException("Expected a Blender export array.");

            BlenderExport[] entries;
            try
            {
                var reader = new DataContractJsonSerializer(typeof(BlenderExport[]));
                using (var data = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                    entries = (BlenderExport[])reader.ReadObject(data);
            }
            catch (SerializationException error)
            {
                throw new InvalidDataException("Malformed Blender export manifest.", error);
            }

            if (entries == null || entries.Length == 0)
                throw new InvalidDataException("Empty Blender export manifest.");

            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (BlenderExport entry in entries)
            {
                // Requiring a flat, exporter-owned filename also excludes absolute paths and traversal.
                if (entry == null || string.IsNullOrEmpty(entry.name) ||
                    !Regex.IsMatch(entry.name, @"\A[a-z][a-z0-9_]*\z") || !names.Add(entry.name) ||
                    entry.fbx != ExportDirectory + entry.name + ".fbx" || entry.fbx_bytes <= 0 ||
                    !Positive(entry.width_m) || !Positive(entry.depth_m) || !Positive(entry.height_m))
                    throw new InvalidDataException("Invalid or duplicate Blender export: " + entry?.name);
            }
            return entries;
        }

        private static bool Positive(float value) => value > 0f && !float.IsInfinity(value);
    }
}
