using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Newtonsoft.Json;

namespace Oxide.Plugins
{
    [Info("RECinematicStudio", "Rust Empires", "0.1.3")]
    [Description("Experimental scene timeline runner for the Rust creative server.")]
    public class RECinematicStudio : RustPlugin
    {
        private class Settings
        {
            public Dictionary<string, Marker> markers = new Dictionary<string, Marker>();
            [JsonProperty(ObjectCreationHandling = ObjectCreationHandling.Replace)]
            public List<Scene> scenes = new List<Scene>();
        }
        private class Marker
        {
            public float x, y, z;
        }
        private class Scene
        {
            public string id = "scene";
            public float duration = 45;
            public List<Cue> cues = new List<Cue>();
        }
        private class Cue
        {
            public float at;
            public string type = "note";
            public string label = "";
            public int frequency;
            public float seconds = 1;
            public string marker = "";
            public string prefab = "";
        }
        private const string AdminPermission = "recinematicstudio.admin";
        private Settings settings;
        private BaseEntity transmitter;
        private IRFObject radio;
        private readonly HashSet<int> active = new HashSet<int>();
        private int generation;
        private bool running;
        private bool ready;

        protected override void LoadDefaultConfig()
        {
            var defaults = new Settings();
            defaults.scenes.Add(new Scene
            {
                id = "lamp-test", duration = 5,
                cues = new List<Cue> {
                    new Cue { at = 1, type = "rf", frequency = 7301, seconds = 2, label = "Test lamp" }
                }
            });
            Config.WriteObject(defaults, true);
        }

        private void RemoveIdenticalSceneDuplicates()
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var unique = new List<Scene>();
            foreach (var scene in settings.scenes)
            {
                // Preserve null entries and conflicting IDs for explicit validation.
                if (scene == null || seen.Add(JsonConvert.SerializeObject(scene)))
                    unique.Add(scene);
            }
            int removed = settings.scenes.Count - unique.Count;
            if (removed == 0) return;
            settings.scenes = unique;
            Config.WriteObject(settings, true);
            Puts("Removed " + removed + " identical duplicate scene definition(s).");
        }

        private void Init()
        {
            permission.RegisterPermission(AdminPermission, this);
            try {
                settings = Config.ReadObject<Settings>();
                if (settings == null || settings.markers == null || settings.scenes == null)
                    throw new Exception("Missing markers or scenes.");
                RemoveIdenticalSceneDuplicates();
                ready = true;
                Puts("Scene runtime ready. Commands: /scene and /rescene.");
            } catch (Exception e) { PrintError("Invalid config: " + e.Message); }
        }

        private void Unload() { Stop(); }

        private void Stop()
        {
            generation++;
            running = false;
            foreach (var frequency in active.ToArray())
            {
                try { if (radio != null) RFManager.RemoveBroadcaster(frequency, radio); }
                catch (Exception e) { PrintError("RF cleanup " + frequency + ": " + e.Message); }
                finally { active.Remove(frequency); }
            }
        }
        private bool Finite(float v) { return !float.IsNaN(v) && !float.IsInfinity(v); }

        private string Validate(Scene s, bool live)
        {
            if (!Finite(s.duration) || s.duration <= 0 || s.duration > 600 || s.cues == null || s.cues.Count > 200)
                return "Duration must be 0–600 seconds; maximum 200 cues.";
            foreach (var c in s.cues)
            {
                if (c == null || !Finite(c.at) || c.at < 0 || c.at >= s.duration) return "Cue outside timeline.";
                if (c.type == "rf")
                {
                    if (c.frequency < 1 || c.frequency > 9999 || !Finite(c.seconds) || c.seconds < 0.2f || c.at + c.seconds >= s.duration)
                        return "Invalid RF pulse or pulse extends to scene end.";
                    if (live && (transmitter == null || transmitter.IsDestroyed || radio == null))
                        return "Bind a dedicated unpowered RF broadcaster before live mode.";
                    if (s.cues.Any(o => o != null && o != c && o.type == "rf" && o.frequency == c.frequency && o.at <= c.at + c.seconds && c.at <= o.at + o.seconds))
                        return "Overlapping pulses on the same frequency.";
                }
                else if (c.type == "effect")
                {
                    if (string.IsNullOrEmpty(c.marker) || !settings.markers.ContainsKey(c.marker))
                        return "Unknown marker: " + c.marker;
                    if (string.IsNullOrEmpty(c.prefab) || !c.prefab.StartsWith("assets/", StringComparison.Ordinal) || !c.prefab.EndsWith(".prefab", StringComparison.Ordinal))
                        return "Enter a complete Rust effect prefab path.";
                }
                else if (c.type != "note") return "Unsupported cue: " + c.type;
            }
            return null;
        }

        private void Start(Scene s, bool live)
        {
            var run = ++generation;
            running = true;
            Puts("Scene " + s.id + " started (" + (live ? "LIVE" : "DRY") + ")");
            foreach (var cue in s.cues.OrderBy(c => c.at))
            {
                var c = cue;
                timer.Once(Math.Max(0.001f, c.at), () => {
                    if (!running || run != generation) return;
                    try
                    {
                        Puts("[" + s.id + " +" + c.at.ToString("F3") + "s] " + c.type + " " + c.label);
                        if (!live) return;
                        if (c.type == "effect")
                            { var m = settings.markers[c.marker]; Effect.server.Run(c.prefab, new Vector3(m.x, m.y, m.z), Vector3.up); }
                        if (c.type == "rf")
                        {
                            if (transmitter == null || transmitter.IsDestroyed || radio == null) throw new Exception("RF source lost.");
                            active.Add(c.frequency);
                            RFManager.AddBroadcaster(c.frequency, radio);
                            timer.Once(c.seconds, () => {
                                if (run != generation || !active.Contains(c.frequency)) return;
                                try { RFManager.RemoveBroadcaster(c.frequency, radio); active.Remove(c.frequency); }
                                catch (Exception e) { PrintError(e.Message); Stop(); }
                            });
                        }
                    }
                    catch (Exception e) { PrintError("Scene stopped: " + e.Message); Stop(); }
                });
            }
            timer.Once(s.duration, () => {
                if (run != generation) return;
                Stop();
                Puts("Scene " + s.id + " finished.");
            });
        }

        [ChatCommand("rescene")]
        private void CmdAlias(BasePlayer player, string command, string[] args)
        {
            Cmd(player, command, args);
        }

        [ChatCommand("scene")]
        private void Cmd(BasePlayer player, string command, string[] args)
        {
            if (player == null) return;
            if (!player.IsAdmin && !permission.UserHasPermission(player.UserIDString, AdminPermission))
            {
                SendReply(player, "Cinematic Studio: administrator access required.");
                return;
            }
            if (args.Length == 0) {
                SendReply(player, "/scene list | mark <name> | bindrf | dry <scene> | live <scene> CONFIRM | stop");
                return;
            }
            if (args[0] == "stop") { Stop(); SendReply(player, "Stopped."); return; }
            if (!ready) { SendReply(player, "Invalid scene config; check server console."); return; }
            if (args[0] == "list") {
                SendReply(player, string.Join(", ", settings.scenes.Where(s => s != null).Select(s => s.id).ToArray()));
                return;
            }
            if (running) { SendReply(player, "Stop the current scene first."); return; }
            if (args[0] == "mark" && args.Length == 2) {
                var pos = player.transform.position;
                settings.markers[args[1]] = new Marker { x = pos.x, y = pos.y, z = pos.z };
                Config.WriteObject(settings, true);
                SendReply(player, "Marker saved: " + args[1]);
                return;
            }
            if (args[0] == "bindrf") {
                RaycastHit hit;
                if (!Physics.Raycast(player.eyes.HeadRay(), out hit, 8f)) { SendReply(player, "Look directly at the dedicated RF broadcaster."); return; }
                var entity = hit.GetEntity();
                var candidate = (object)entity as IRFObject;
                if (entity == null || candidate == null || entity.ShortPrefabName.IndexOf("broadcaster", StringComparison.OrdinalIgnoreCase) < 0) {
                    SendReply(player, "Not a compatible RF broadcaster."); return;
                }
                transmitter = entity;
                radio = candidate;
                SendReply(player, "RF source bound for this plugin session. Keep it unpowered.");
                return;
            }
            if ((args[0] == "dry" && args.Length == 2) || (args[0] == "live" && args.Length == 3 && args[2] == "CONFIRM")) {
                var matches = settings.scenes.Where(s => s != null && s.id == args[1]).ToList();
                if (matches.Count != 1) { SendReply(player, "Scene ID missing or duplicated."); return; }
                var live = args[0] == "live";
                var error = Validate(matches[0], live);
                if (error != null) { SendReply(player, error); return; }
                Start(matches[0], live);
                SendReply(player, live ? "Live scene started." : "Dry run started; inspect server console.");
                return;
            }
            SendReply(player, "Unknown command. Use /scene.");
        }
    }
}
