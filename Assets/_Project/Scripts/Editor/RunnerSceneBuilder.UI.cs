using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Runner.EditorTools
{
    /// <summary>Day 4: menus/HUD, audio, runner skins and the in-game credits text.</summary>
    public static partial class RunnerSceneBuilder
    {
        const string SfxRoot = Root + "/ThirdParty/Audio/SFX";
        const string MusicRoot = Root + "/ThirdParty/Music";
        const string FontRoot = Root + "/ThirdParty/Fonts/Orbitron/ttf";
        const string SkinDir = Root + "/Prefabs/Skins";
        const string CreditsTextPath = Root + "/Generated/CreditsText.txt";

        static void WireUI(GameObject game, PlayerController player, Palette pal)
        {
            // --- Runner skins: the look is a swappable prefab under Player/Visual ---
            var appearance = player.gameObject.AddComponent<PlayerAppearance>();
            appearance.player = player;
            BuildRunnerSkins(pal, out var skins, out var skinNames);
            appearance.skins = skins;
            appearance.skinNames = skinNames;

            // --- Audio ---
            var audio = game.AddComponent<AudioManager>();
            // Built-in CC0 tracks + your own (UserMusic/Menu, UserMusic/Game): the menu's MUSIC button picks
            // CURRENT or NEW; during a run the tracks take turns (fade out at the end, next one fades in).
            audio.menuMusic = Clip($"{MusicRoot}/space_city_bpm115.ogg", true);
            audio.gameMusic = Clip($"{MusicRoot}/virtual_rush_loop.mp3", true);
            var userMenu = UserTrack("Menu");
            var userGame = UserTrack("Game") ?? userMenu;
            audio.menuMusicNew = userMenu;
            audio.gamePlaylist = userGame ? new[] { audio.gameMusic, userGame } : new[] { audio.gameMusic };
            audio.coin = Clip($"{SfxRoot}/DigitalAudio/pepSound1.ogg");
            audio.jump = Clip($"{SfxRoot}/DigitalAudio/phaseJump1.ogg");
            audio.slide = Clip($"{SfxRoot}/DigitalAudio/phaserDown1.ogg");
            audio.powerUp = Clip($"{SfxRoot}/DigitalAudio/powerUp2.ogg");
            audio.newBest = Clip($"{SfxRoot}/DigitalAudio/threeTone1.ogg");
            audio.click = Clip($"{SfxRoot}/InterfaceSounds/click_002.ogg");
            audio.back = Clip($"{SfxRoot}/InterfaceSounds/back_002.ogg");
            audio.start = Clip($"{SfxRoot}/InterfaceSounds/confirmation_002.ogg");
            audio.lane = Clip($"{SfxRoot}/InterfaceSounds/scroll_002.ogg");
            audio.swipeLeft = Clip($"{SfxRoot}/InterfaceSounds/minimize_003.ogg");  // falling swish
            audio.swipeRight = Clip($"{SfxRoot}/InterfaceSounds/maximize_003.ogg"); // rising swish
            audio.crash = Clip($"{SfxRoot}/SciFiSounds/explosionCrunch_000.ogg");
            audio.shieldBreak = Clip($"{SfxRoot}/ImpactSounds/impactGlass_heavy_000.ogg");
            audio.crashImpact = Clip($"{SfxRoot}/ImpactSounds/impactMetal_heavy_000.ogg");

            // --- UI ---
            var ui = new GameObject("UI").AddComponent<RunnerUI>();
            ui.titleFont = AssetDatabase.LoadAssetAtPath<Font>($"{FontRoot}/Orbitron-Black.ttf");
            ui.bodyFont = AssetDatabase.LoadAssetAtPath<Font>($"{FontRoot}/Orbitron-Medium.ttf");
            if (!ui.titleFont) ui.titleFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (!ui.bodyFont) ui.bodyFont = ui.titleFont;
            ui.panelSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            ui.roundSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            ui.creditsText = BuildCreditsText();
            ui.appearance = appearance;
            ui.input = game.GetComponent<InputReader>();

            // --- Graphics setting: swap between the PC and mobile URP assets ---
            var rq = game.AddComponent<RenderQuality>();
            rq.quality = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.RenderPipelineAsset>(RunnerProjectSetup.PipelinePath);
            rq.performance = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.RenderPipelineAsset>(RunnerProjectSetup.MobilePipelinePath);

            // --- Flow: start on the main menu, real HUD replaces the debug read-outs ---
            game.GetComponent<GameManager>().autoStart = false;
            game.GetComponent<DebugOverlay>().show = false;
            game.GetComponent<RunSession>().allowTapRestart = false;
            var proto = game.GetComponent<ProtoHUD>();
            if (proto) Object.DestroyImmediate(proto);
        }

        // ------------------------------------------------------------------ skins

        static GameObject[] BuildSkins(Palette p)
        {
            RunnerProjectSetup.EnsureFolder(SkinDir);
            var magentaGlow = Unlit("N_PlayerVisor_Magenta", Palette.Magenta, 2.2f);
            return new[]
            {
                Skin("Skin_NeonCyan", p.PlayerSuit, p.PlayerVisor, Palette.Cyan),
                Skin("Skin_NeonMagenta", p.PlayerSuit, magentaGlow, Palette.Magenta),
            };
        }

        /// <summary>The current grey-box runner as a skin prefab (body + visor + spine light + rim light).</summary>
        static GameObject Skin(string name, Material suit, Material glow, Color lightColor)
        {
            var root = new GameObject(name);
            var body = Primitive(PrimitiveType.Capsule, "Body", root.transform, new Vector3(0f, 0.9f, 0f), new Vector3(0.7f, 0.9f, 0.7f), suit);
            body.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
            Primitive(PrimitiveType.Cube, "Visor", root.transform, new Vector3(0f, 1.45f, 0.3f), new Vector3(0.5f, 0.1f, 0.12f), glow);
            Primitive(PrimitiveType.Cube, "SpineLight", root.transform, new Vector3(0f, 1.0f, -0.34f), new Vector3(0.08f, 0.8f, 0.05f), glow);
            var lightGo = new GameObject("RimGlow");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.6f, -0.6f);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = lightColor;
            l.intensity = 2f;
            l.range = 4f;
            l.shadows = LightShadows.None;
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{SkinDir}/{name}.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        // ------------------------------------------------------------------ audio

        const string UserMusicRoot = Root + "/UserMusic";

        /// <summary>First audio file in Assets/_Project/UserMusic/&lt;slot&gt; (mp3, ogg, wav), or null.</summary>
        static AudioClip UserTrack(string slot)
        {
            RunnerProjectSetup.EnsureFolder(UserMusicRoot);
            RunnerProjectSetup.EnsureFolder($"{UserMusicRoot}/{slot}");
            var guid = AssetDatabase.FindAssets("t:AudioClip", new[] { $"{UserMusicRoot}/{slot}" }).FirstOrDefault();
            if (guid == null) return null;
            var path = AssetDatabase.GUIDToAssetPath(guid);
            Debug.Log($"[Runner] {slot} music: {path}");
            return Clip(path, true);
        }

        static AudioClip Clip(string path, bool music = false)
        {
            if (AssetImporter.GetAtPath(path) is AudioImporter ai)
            {
                var s = ai.defaultSampleSettings;
                var load = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
                float quality = music ? 0.5f : 0.7f;
                bool changed = s.loadType != load || s.compressionFormat != AudioCompressionFormat.Vorbis
                               || Mathf.Abs(s.quality - quality) > 0.001f || ai.forceToMono != !music;
                if (changed)
                {
                    s.loadType = load;
                    s.compressionFormat = AudioCompressionFormat.Vorbis;
                    s.quality = quality;
                    ai.defaultSampleSettings = s;
                    ai.forceToMono = !music;
                    ai.loadInBackground = music;
                    ai.SaveAndReimport();
                }
            }
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (!clip) Debug.LogWarning("[Runner] Audio clip missing: " + path);
            return clip;
        }

        // ------------------------------------------------------------------ credits

        /// <summary>CREDITS.md → plain text for the in-game credits screen (only assets marked ✅; ASCII only for the font).</summary>
        static TextAsset BuildCreditsText()
        {
            RunnerProjectSetup.EnsureFolder(Root + "/Generated");
            string md = File.Exists("CREDITS.md") ? File.ReadAllText("CREDITS.md") : "";
            var sb = new StringBuilder();
            foreach (var raw in md.Split('\n'))
            {
                string line = raw.Trim();
                if (line.StartsWith("# ")) continue; // document title
                if (line.StartsWith("### "))
                {
                    sb.Append('\n').Append(line.Substring(4).Replace("★", "").Trim().ToUpperInvariant()).Append('\n');
                    continue;
                }
                if (line.StartsWith("## "))
                {
                    sb.Append("\n<b>").Append(line.Substring(3).ToUpperInvariant()).Append("</b>\n");
                    continue;
                }
                if (line.StartsWith("|"))
                {
                    var cells = line.Trim('|').Split('|').Select(c => c.Trim()).ToArray();
                    if (cells.Length == 2 && cells[0].Length > 0 && !cells[0].StartsWith("---"))
                    {
                        sb.Append(cells[0]).Append(": ").Append(cells[1]).Append('\n'); // key / value table
                        continue;
                    }
                    if (cells.Length < 3 || cells[0].StartsWith("---") || cells[0] == "Status") continue;
                    if (!cells[0].Contains("✅")) continue;
                    sb.Append(string.Join("  -  ", cells.Skip(1).Where(c => c.Length > 0))).Append('\n');
                    continue;
                }
                if (line.Length == 0 || line.StartsWith("Status legend")) continue;
                sb.Append(line).Append('\n');
            }
            string text = Ascii(sb.ToString().Replace("**", "").Replace("`", ""));
            File.WriteAllText(CreditsTextPath, text);
            AssetDatabase.ImportAsset(CreditsTextPath);
            return AssetDatabase.LoadAssetAtPath<TextAsset>(CreditsTextPath);
        }

        static string Ascii(string s)
        {
            var sb = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                if (c == '—' || c == '–' || c == '·') sb.Append('-');
                else if (c == '’' || c == '‘') sb.Append('\'');
                else if (c == '“' || c == '”') sb.Append('"');
                else if (c == '…') sb.Append("...");
                else if (c == '\n' || (c >= 32 && c < 127)) sb.Append(c);
            }
            return sb.ToString();
        }
    }
}
