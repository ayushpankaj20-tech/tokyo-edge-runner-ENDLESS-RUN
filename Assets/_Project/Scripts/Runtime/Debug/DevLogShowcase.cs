using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Runner
{
    /// <summary>
    /// Dev-log "world building" shots, played in the DevLogShowcase scene:
    ///  • RiseChunk: one street piece assembles itself (road unrolls, buildings rise, lights switch on)
    ///  • ChunkLineup: fly-over of every street variant side by side
    ///  • ObstacleLineup: low dolly past each obstacle type and coin pattern
    /// Call <see cref="Play"/> in Play mode (with a DevLogRecorder on the same camera to capture it).
    /// </summary>
    public class DevLogShowcase : MonoBehaviour
    {
        public enum Mode { RiseChunk, ChunkLineup, ObstacleLineup }

        public Camera cam;
        public TrackChunk riseChunk;
        public TrackChunk[] lineupChunks;
        public GameObject lowBarrier, highBar, wall, van, coin;
        public float showcaseFogDensity = 0.004f;
        public float laneWidth = 2.6f;

        public bool IsPlaying { get; private set; }
        public float Duration { get; private set; }

        readonly List<GameObject> spawned = new List<GameObject>();

        public void Play(Mode mode)
        {
            StopAllCoroutines();
            Clear();
            RenderSettings.fogDensity = showcaseFogDensity;
            StartCoroutine(Run(mode));
        }

        IEnumerator Run(Mode mode)
        {
            IsPlaying = true;
            switch (mode)
            {
                case Mode.RiseChunk: yield return Rise(); break;
                case Mode.ChunkLineup: yield return Lineup(); break;
                default: yield return Obstacles(); break;
            }
            IsPlaying = false;
        }

        void Clear()
        {
            foreach (var g in spawned) if (g) Destroy(g);
            spawned.Clear();
        }

        GameObject Spawn(GameObject prefab, Vector3 pos)
        {
            var g = Instantiate(prefab, pos, Quaternion.identity);
            g.SetActive(true);
            spawned.Add(g);
            return g;
        }

        // ------------------------------------------------------------------ Rise

        IEnumerator Rise()
        {
            Duration = 16f;
            // Four street pieces in a row, seen from the road: each assembles slightly after the one before it.
            var sources = new List<TrackChunk> { riseChunk };
            foreach (var c in lineupChunks) if (c && c != riseChunk && sources.Count < 4) sources.Add(c);

            var perChunk = new List<Dictionary<string, List<MeshRenderer>>>();
            var lights = new List<Light>();
            var intensity = new List<float>();
            for (int i = 0; i < sources.Count; i++)
            {
                var root = Spawn(sources[i].gameObject, new Vector3(0f, 0f, i * 30f)).transform;
                var groups = new Dictionary<string, List<MeshRenderer>>();
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
                {
                    string key = r.sharedMaterial ? r.sharedMaterial.name : "";
                    if (!groups.TryGetValue(key, out var list)) groups[key] = list = new List<MeshRenderer>();
                    list.Add(r);
                    r.enabled = false;
                }
                perChunk.Add(groups);
                foreach (var l in root.GetComponentsInChildren<Light>()) { lights.Add(l); intensity.Add(l.intensity); l.intensity = 0f; }
            }

            List<MeshRenderer> G(int chunk, params string[] names)
            {
                var res = new List<MeshRenderer>();
                foreach (var n in names) if (perChunk[chunk].TryGetValue(n, out var l)) res.AddRange(l);
                return res;
            }

            StartCoroutine(Dolly(new Vector3(0f, 3.2f, -14f), new Vector3(0f, 5.5f, 8f), new Vector3(0f, 6f, 70f), Duration));
            int n = perChunk.Count;
            const float stagger = 0.3f;

            yield return Staggered(n, i => Grow(G(i, "M_Road_Wet", "M_RoadMarking"), 1.0f, true, false), stagger, 1.0f);
            yield return Staggered(n, i => Grow(G(i, "M_Curb", "M_Sidewalk"), 0.7f, true, false), stagger, 0.7f);
            var dark = new MaterialPropertyBlock();
            dark.SetColor("_EmissionColor", Color.black);
            for (int i = 0; i < n; i++)
                foreach (var r in G(i, "M_Building_A", "M_Building_B", "M_Building_C", "M_Building_D")) r.SetPropertyBlock(dark);

            yield return Staggered(n, i => Grow(G(i, "M_Building_A", "M_Building_B", "M_Building_C", "M_Building_D"), 2.0f, false, true), stagger, 2.0f);
            yield return Staggered(n, i => Grow(G(i, "M_DarkMetal"), 0.6f, false, false), stagger * 0.5f, 0.6f);
            yield return Staggered(n, i => Flicker(G(i, "N_WindowWarm", "N_WindowCool"), 0.6f), stagger, 0.0f);
            yield return Staggered(n, i => WindowsOn(G(i, "M_Building_A", "M_Building_B", "M_Building_C", "M_Building_D"), dark), stagger, 0.6f);
            yield return Staggered(n, i => Flicker(G(i, "N_Cyan", "N_Magenta", "N_Amber", "N_Purple", "N_Billboard", "N_BeaconRed"), 0.6f), stagger, 0.6f);

            for (float t = 0f; t < 1f; t += Time.deltaTime)
            {
                for (int i = 0; i < lights.Count; i++) lights[i].intensity = intensity[i] * t;
                yield return null;
            }
            for (int i = 0; i < lights.Count; i++) lights[i].intensity = intensity[i];
            yield return new WaitForSeconds(3f);
        }

        /// <summary>Facade windows (emission maps) flicker on, like a city switching its lights on.</summary>
        IEnumerator WindowsOn(List<MeshRenderer> rs, MaterialPropertyBlock dark)
        {
            float[] pattern = { 0.07f, 0.05f, 0.1f, 0.05f, 0.15f };
            bool on = false;
            foreach (var p in pattern)
            {
                on = !on;
                foreach (var r in rs) r.SetPropertyBlock(on ? null : dark);
                yield return new WaitForSeconds(p);
            }
            foreach (var r in rs) r.SetPropertyBlock(null);
        }

        IEnumerator Staggered(int count, System.Func<int, IEnumerator> step, float delay, float stepSeconds)
        {
            for (int i = 0; i < count; i++)
            {
                StartCoroutine(step(i));
                if (i < count - 1) yield return new WaitForSeconds(delay);
            }
            yield return new WaitForSeconds(stepSeconds);
        }

        IEnumerator Dolly(Vector3 from, Vector3 to, Vector3 lookAt, float seconds)
        {
            for (float t = 0f; t <= seconds; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / seconds);
                cam.transform.position = Vector3.Lerp(from, to, k);
                cam.transform.LookAt(lookAt);
                yield return null;
            }
        }

        static float EaseOut(float k) => 1f - (1f - k) * (1f - k) * (1f - k);
        static float EaseOutBack(float k)
        {
            const float c1 = 1.4f, c3 = c1 + 1f;
            float x = k - 1f;
            return 1f + c3 * x * x * x + c1 * x * x;
        }

        IEnumerator Grow(List<MeshRenderer> rs, float seconds, bool axisZ, bool back)
        {
            foreach (var r in rs) { r.enabled = true; r.transform.localScale = axisZ ? new Vector3(1f, 1f, 0.001f) : new Vector3(1f, 0.001f, 1f); }
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                float k = t / seconds;
                float e = Mathf.Max(0.001f, back ? EaseOutBack(k) : EaseOut(k));
                foreach (var r in rs) r.transform.localScale = axisZ ? new Vector3(1f, 1f, e) : new Vector3(1f, e, 1f);
                yield return null;
            }
            foreach (var r in rs) r.transform.localScale = Vector3.one;
        }

        IEnumerator Flicker(List<MeshRenderer> rs, float seconds)
        {
            float[] pattern = { 0.08f, 0.06f, 0.12f, 0.05f, 0.2f };
            bool on = false;
            float used = 0f;
            foreach (var p in pattern)
            {
                on = !on;
                foreach (var r in rs) r.enabled = on;
                yield return new WaitForSeconds(p);
                used += p;
            }
            foreach (var r in rs) r.enabled = true;
            if (seconds > used) yield return new WaitForSeconds(seconds - used);
        }

        IEnumerator Orbit(Vector3 center, float radius, float height, float fromDeg, float toDeg, float seconds)
        {
            for (float t = 0f; t <= seconds; t += Time.deltaTime)
            {
                float a = Mathf.Lerp(fromDeg, toDeg, Mathf.SmoothStep(0f, 1f, t / seconds)) * Mathf.Deg2Rad;
                cam.transform.position = center + new Vector3(Mathf.Sin(a) * radius, height, -Mathf.Cos(a) * radius);
                cam.transform.LookAt(center + Vector3.up * 6f);
                yield return null;
            }
        }

        // ------------------------------------------------------------------ Lineup

        IEnumerator Lineup()
        {
            Duration = 16f;
            const float spacing = 95f;
            int n = lineupChunks.Length;
            float x0 = -spacing * (n - 1) * 0.5f;
            for (int i = 0; i < n; i++)
            {
                Spawn(lineupChunks[i].gameObject, new Vector3(x0 + i * spacing, 0f, 0f));
                Spawn(lineupChunks[i].gameObject, new Vector3(x0 + i * spacing, 0f, 30f));
            }
            float from = x0 - 40f, to = -x0 + 40f;
            for (float t = 0f; t <= Duration; t += Time.deltaTime)
            {
                float x = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / Duration));
                cam.transform.position = new Vector3(x, 58f, -48f);
                cam.transform.LookAt(new Vector3(x, 0f, 28f));
                yield return null;
            }
        }

        // ------------------------------------------------------------------ Obstacles

        IEnumerator Obstacles()
        {
            Duration = 14f;
            Spawn(riseChunk.gameObject, new Vector3(0f, 0f, 0f));
            Spawn(riseChunk.gameObject, new Vector3(0f, 0f, 30f));
            Spawn(lowBarrier, new Vector3(-laneWidth, 0f, 10f));
            Spawn(highBar, new Vector3(0f, 0f, 18f));
            Spawn(wall, new Vector3(laneWidth, 0f, 26f));
            Spawn(van, new Vector3(-laneWidth, 0f, 40f));
            for (float z = 3f; z <= 21f; z += 2.4f) Spawn(coin, new Vector3(laneWidth, 0.9f, z));
            for (int k = -3; k <= 3; k++)
            {
                float dz = k * 1.5f, t = dz / 4.5f;
                Spawn(coin, new Vector3(-laneWidth, 0.9f + 1.6f * (1f - t * t), 10f + dz));
            }

            for (float t = 0f; t <= Duration; t += Time.deltaTime)
            {
                float z = Mathf.Lerp(-6f, 34f, Mathf.SmoothStep(0f, 1f, t / Duration));
                cam.transform.position = new Vector3(6.5f, 2.4f, z);
                cam.transform.LookAt(new Vector3(-1f, 1.2f, z + 9f));
                yield return null;
            }
        }
    }
}
