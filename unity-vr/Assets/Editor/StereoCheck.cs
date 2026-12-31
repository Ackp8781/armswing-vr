using System.Collections.Generic;
using System.Linq;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;

// Reports which shaders go into the app with the version that draws both eyes at once.
// Without it one eye would stay black.
class StereoCheck : IPreprocessShaders
{
    public int callbackOrder => 9999;
    public void OnProcessShader(Shader shader, ShaderSnippetData part, IList<ShaderCompilerData> data)
    {
        if (!shader.name.StartsWith("Game/") && !shader.name.StartsWith("GUI/")) return;
        int both = data.Count(d => d.shaderKeywordSet.GetShaderKeywords().Any(k => k.name == "STEREO_MULTIVIEW_ON"));
        Debug.Log($"[game] shader {shader.name} {part.shaderType}: {data.Count} versions, {both} for both eyes");
    }
}
