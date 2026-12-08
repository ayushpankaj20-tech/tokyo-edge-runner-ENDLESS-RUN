using System.Linq;
using UnityEditor;

namespace Runner.EditorTools
{
    /// <summary>
    /// WebGL build fix: Unity's AI Assistant pulls in the App UI package, whose WebGL TextMate library needs
    /// Emscripten's embind and breaks the link step ("undefined symbol: _embind_register_class").
    /// The game never uses it, so that one native library is left out of WebGL builds only.
    /// </summary>
    [InitializeOnLoad]
    static class WebGLPluginFilter
    {
        static WebGLPluginFilter()
        {
            foreach (var importer in PluginImporter.GetAllImporters()
                         .Where(p => p.assetPath.Contains("com.unity.dt.app-ui") && p.assetPath.EndsWith("libAppUITextMateLib.a")))
            {
                importer.SetIncludeInBuildDelegate(_ => EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL);
            }
        }
    }
}
