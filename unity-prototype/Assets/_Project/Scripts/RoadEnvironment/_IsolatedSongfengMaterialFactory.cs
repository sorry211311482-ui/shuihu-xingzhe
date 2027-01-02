using System;
using UnityEngine;

namespace Xingzhe.RoadEnvironment
{
    // Isolated project dependency. These factory methods are extracted verbatim.
    static class RoadEnvironmentController
    {
        static Shader RequireShader(string resource)
        {
            var shader = Resources.Load<Shader>("RoadEnvironment/" + resource);
            if (!shader || !shader.isSupported)
                throw new InvalidOperationException("Missing or unsupported road shader " + resource);
            return shader;
        }

        internal static Material NewMaterial(string resource) =>
            new Material(RequireShader(resource)) { name = "Songfeng/" + resource };
    }
}
