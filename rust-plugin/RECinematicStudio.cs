using System;
using Oxide.Core.Plugins;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Newtonsoft.Json;

namespace Oxide.Plugins
{
    [Info("RECinematicStudio", "Rust Empires", "0.3.15")]
    [Description("Experimental scene timeline runner for the Rust creative server.")]
    public class RECinematicStudio : RustPlugin
    {
        private class Settings
        {
            public Marker oldBaileyRF;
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
            public List<string> music;
            public string quest = "";
            public int step = 1;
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
            public float offsetX, offsetY, offsetZ;
        }
        private const string AdminPermission = "recinematicstudio.admin";
        private Settings settings;
        private BaseEntity transmitter;
        private IRFObject radio;
        private BaseEntity baileyRF;
        private const string Grand = "1812-grand";
        private static bool Broadcaster(BaseEntity e)
        {
            return e != null && !e.IsDestroyed && e is IRFObject &&
                e.ShortPrefabName.IndexOf("broadcaster", StringComparison.OrdinalIgnoreCase) >= 0;
        }
        private bool AtSavedRF(BaseEntity e)
        {
            return settings.oldBaileyRF != null && Broadcaster(e) &&
                Vector3.Distance(e.transform.position, Vec(settings.oldBaileyRF)) < 0.25f;
        }
        private bool SaveBaileyRF(BaseEntity e)
        {
            baileyRF = e;
            settings.oldBaileyRF = AsMarker(e.transform.position);
            try { Config.WriteObject(settings,true); }
            catch(Exception ex) { PrintError("Could not persist Old Bailey RF: " + ex.Message); return false; }
            Puts("Old Bailey RF bound for 1812-grand.");
            return true;
        }
        private void BindBaileyPaste(List<BaseEntity> entities)
        {
            var matches = entities.Where(Broadcaster).Distinct()
                .OrderBy(e => e.transform.position.y).ThenBy(e => e.transform.position.x)
                .ThenBy(e => e.transform.position.z).ToList();
            var pick = matches.FirstOrDefault(AtSavedRF) ?? matches.FirstOrDefault();
            if (pick != null) SaveBaileyRF(pick);
            else Report("No broadcaster in oldbailey paste.");
        }
        private static Vector3 RFPosition(Newtonsoft.Json.Linq.JToken p)
        {
            return new Vector3(TemplateNumber(p["x"]),TemplateNumber(p["y"]),TemplateNumber(p["z"]));
        }
        private void RestoreBaileyRF()
        {
            if (!ready || AtSavedRF(baileyRF)) return;
            baileyRF = null;
            try {
                var sources = new List<BaseEntity>();
                foreach (var obj in BaseNetworkable.serverEntities) {
                    var e = obj as BaseEntity;
                    if (Broadcaster(e)) sources.Add(e);
                }
                baileyRF = sources.FirstOrDefault(AtSavedRF);
                if (baileyRF != null || sources.Count == 0) return;
                var fs = Oxide.Core.Interface.Oxide.DataFileSystem;
                const string path = "copypaste/oldbailey";
                if (!fs.ExistsDatafile(path)) return;
                var doc = fs.ReadObject<Newtonsoft.Json.Linq.JObject>(path);
                var origin = RFPosition(doc["default"]["position"]);
                float yaw = TemplateNumber(doc["default"]["rotationdiff"]) * Mathf.Rad2Deg;
                var points = new List<Vector3>();
                foreach (var entry in doc["entities"]) {
                    if (!((string)entry["prefabname"] ?? "").EndsWith("/rfbroadcaster.prefab",StringComparison.OrdinalIgnoreCase)) continue;
                    var offset = RFPosition(entry["pos"]);
                    points.Add(origin + Quaternion.Euler(0f,yaw,0f) * offset);
                    points.Add(origin + Quaternion.Euler(0f,-yaw,0f) * offset);
                }
                var matches = sources.Where(e => points.Any(p => Vector3.Distance(p,e.transform.position) < 0.25f)).ToList();
                if (matches.Count > 0) BindBaileyPaste(matches);
            } catch(Exception ex) { PrintWarning("Old Bailey RF lookup: " + ex.Message); }
        }
        private void OnServerInitialized() { RestoreBaileyRF(); }
        private BaseEntity SourceFor(Scene s) { return s.id == Grand ? baileyRF : transmitter; }
        private BaseEntity liveSource;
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

        private int musicTicket;
        private ulong musicListener;
        private void Stop()
        {
            foreach(var shell in skyShells.ToArray()) ClearShell(shell);
            if (musicTicket != 0) {
                if (TalkingNpc != null && TalkingNpc.IsLoaded) TalkingNpc.Call("EndSceneMusic",musicListener,musicTicket);
                musicTicket = 0;
            }
            current = "idle"; armed = null;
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
            if (live && stageScene == s.id && tracked.Count == 0) return "Stage not ready. Reset or detach it.";
            if (!Finite(s.duration) || s.duration <= 0 || s.duration > 600 || s.cues == null || s.cues.Count > 200)
                return "Duration must be 0–600 seconds; maximum 200 cues.";
            if (live && s.id == Grand) RestoreBaileyRF();
            foreach (var c in s.cues)
            {
                if (c == null || !Finite(c.at) || c.at < 0 || c.at >= s.duration) return "Cue outside timeline.";
                if (c.type == "rf")
                {
                    if (c.frequency < 1 || c.frequency > 999999 || !Finite(c.seconds) || c.seconds < 0.2f || c.at + c.seconds >= s.duration)
                        return "Invalid RF pulse or pulse extends to scene end.";
                    if (live && !Broadcaster(SourceFor(s)))
                        return s.id == Grand ? "Restore oldbailey or aim at its broadcaster and use /scene bindrf 1812-grand." : "Bind a dedicated unpowered RF broadcaster before live mode.";
                    if (s.cues.Any(o => o != null && o != c && o.type == "rf" && o.frequency == c.frequency && o.at <= c.at + c.seconds && c.at <= o.at + o.seconds))
                        return "Overlapping pulses on the same frequency.";
                }
                else if (c.type == "effect")
                {
                    if (string.IsNullOrEmpty(c.marker) || !settings.markers.ContainsKey(c.marker) || settings.markers[c.marker] == null)
                        return "Unknown marker: " + c.marker;
                    if (string.IsNullOrEmpty(c.prefab) || !c.prefab.StartsWith("assets/", StringComparison.Ordinal) || !c.prefab.EndsWith(".prefab", StringComparison.Ordinal))
                        return "Enter a complete Rust effect prefab path.";
                    if (!Finite(c.offsetX) || !Finite(c.offsetY) || !Finite(c.offsetZ) ||
                        Math.Abs(c.offsetX) > 50f || Math.Abs(c.offsetY) > 50f || Math.Abs(c.offsetZ) > 50f)
                        return "Effect offsets must be within 50 meters per axis.";
                    if (SkyColor(c)==null && StringPool.Get(c.prefab) == 0) return "Unknown effect: " + c.prefab;
                }
                else if (c.type != "note") return "Unsupported cue: " + c.type;
            }
            return null;
        }


        [PluginReference] private Plugin CopyPaste, TalkingNpc;
        private Scene pending, armed;
        private int revision;
        private bool fetching, pasting;
        private BasePlayer owner;
        private string stageFile, stageScene;
        private Vector3 stagePoint, stageOrigin;
        private static bool ReadOffset(string value, out float offset)
        {
            return float.TryParse(value, System.Globalization.NumberStyles.AllowDecimalPoint |
                System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture,
                out offset) && offset >= -5f && offset <= 5f;
        }
        private readonly List<BaseEntity> tracked = new List<BaseEntity>();
        private string npcMarker;
        private string current = "idle";
        private static bool Key(string v) => !string.IsNullOrEmpty(v) && Regex.IsMatch(v, @"^[A-Za-z0-9_-]{1,120}$");
        private void Report(string line)
        {
            Puts(line);
            if (owner != null && owner.IsConnected) SendReply(owner, line);
        }
        private bool Point(string key, out Vector3 position)
        {
            position = Vector3.zero;
            Marker m;
            if (!settings.markers.TryGetValue(key, out m) || m == null || !Finite(m.x) || !Finite(m.y) || !Finite(m.z)) return false;
            position = new Vector3(m.x,m.y,m.z);
            return true;
        }
        private void FetchScene(BasePlayer admin, string id)
        {
            if (fetching || !Key(id)) { SendReply(admin,"Sync busy or invalid scene ID."); return; }
            if (TalkingNpc == null || !TalkingNpc.IsLoaded) { SendReply(admin,"TalkingNpc is required for web sync."); return; }
            pending = null;
            fetching = true;
            Action<int,string> complete = (code,body) => {
                fetching = false;
                if (admin == null || !admin.IsConnected) return;
                if (code != 200 || string.IsNullOrEmpty(body) || body.Length > 1500000) {
                    SendReply(admin,"Sync failed: HTTP " + code + ". Existing scenes unchanged."); return;
                }
                try {
                    var doc = Newtonsoft.Json.Linq.JObject.Parse(body);
                    var s = doc["scene"].ToObject<Scene>();
                    if (s == null || s.id != id) throw new Exception("Scene ID mismatch.");
                    var track = doc["soundtrack"] as Newtonsoft.Json.Linq.JObject;
                    if (track != null) {
                        s.music = track["packets"].ToObject<List<string>>();
                        if (s.music == null || s.music.Count < 1 || s.music.Count > 1201) throw new Exception("Invalid music.");
                    }
                    revision = (int)doc["revision"];
                    pending = s;
                    var issue = Validate(s,false);
                    SendReply(admin,"Staged " + id + " r" + revision + ", " + s.cues.Count + " cues, " + (s.music == null ? "no music. " : "soundtrack ready. ") +
                        (issue ?? "Use /scene apply " + id));
                } catch { pending = null; SendReply(admin,"Invalid scene response."); }
            };
            if (!object.Equals(TalkingNpc.Call("FetchPublishedCinematic",id,complete),true)) {
                fetching = false; SendReply(admin,"Check TalkingNpc version and StudioRuntimeToken.");
            }
        }
        private void Trigger(Scene s, BasePlayer participant)
        {
            if (s == null || running || pasting) return;
            var error = Validate(s,true);
            if (error != null) { Report(error); return; }
            armed = null;
            Start(s,true,false,participant);
        }
        private void OnREQuestObjective(BasePlayer player,string quest,int step)
        {
            if (armed != null && npcMarker == null && armed.quest == quest && armed.step == step) Trigger(armed,player);
        }
        private void OnNpcConversationEnded(BaseEntity npc, BasePlayer player)
        {
            Vector3 point;
            if (armed != null && npcMarker != null && npc != null && player != null && player.IsConnected &&
                Point(npcMarker,out point) && Vector3.Distance(point,npc.transform.position) <= 1.5f &&
                Vector3.Distance(player.transform.position,point) < 5f) Trigger(armed,player);
        }
        private bool StageClear()
        {
            return !BasePlayer.activePlayerList.Any(p => p != null && Vector3.Distance(p.transform.position,stagePoint) < 15f)
                && !BasePlayer.sleepingPlayerList.Any(p => p != null && Vector3.Distance(p.transform.position,stagePoint) < 15f);
        }
        private bool PasteStage()
        {
            if (CopyPaste == null || !CopyPaste.IsLoaded || pasting || !StageClear() || !Oxide.Core.Interface.Oxide.DataFileSystem.ExistsDatafile("copypaste/" + stageFile)) {
                Report("Stage blocked: check CopyPaste, saved template and clear players within 15 m. Use /scene reset CONFIRM to retry."); return false;
            }
            pasting = true;
            try {
                // CopyPaste 4.3.2 checks options and collisions synchronously, then
                // queues spawning for NextTick. Never tear down a rejected stage.
                var prior = tracked.Where(e => e != null && !e.IsDestroyed && !(e is BasePlayer)).ToArray();
                // Existing stage blocks would collide with their own replacements.
                var radius = prior.Length == 0 ? "1" : "0";
                var result = CopyPaste.Call("TryPasteFromVector3", stagePoint, 0f, stageFile,
                    new string[] {"autoheight","false","blockcollision",radius,"inventories","false"});
                if (!(result is bool) || !(bool)result) {
                    pasting = false; Report("Stage paste rejected: " + (result ?? "no response")); return false;
                }
                foreach (var e in prior)
                    if (e != null && !e.IsDestroyed) e.Kill();
                tracked.RemoveAll(e => e == null || e.IsDestroyed || prior.Contains(e));
                if (pasting) Report("Stage paste requested: " + stageFile);
                return true;
            } catch (Exception e) { pasting = false; Report("Stage reset failed: " + e.Message); return false; }
        }
        private void OnPasteFinished(List<BaseEntity> entities, string filename, Oxide.Core.Libraries.Covalence.IPlayer player, Vector3 startPos)
        {
            if (ready && filename == "oldbailey" && entities != null) BindBaileyPaste(entities);
            if (!pasting || filename != stageFile || Vector3.Distance(startPos,stagePoint) > 1f || entities == null) return;
            pasting = false;
            tracked.AddRange(entities.Where(e => e != null && !(e is BasePlayer) && !e.IsDestroyed));
            Report("Stage ready: " + tracked.Count + " tracked entities.");
        }
        private class SetAnchor
        {
            public string file;
            public Marker origin;
            public float rotationCorrection;
            public int entities;
        }
        private class SetSnapshot
        {
            public Marker roof;
            public SetAnchor stage, viewing;
            public Dictionary<string, Marker> offsets = new Dictionary<string, Marker>();
        }
        private readonly Dictionary<ulong,Dictionary<string,SetAnchor>> setDrafts =
            new Dictionary<ulong,Dictionary<string,SetAnchor>>();
        private static Marker AsMarker(Vector3 v) => new Marker { x=v.x, y=v.y, z=v.z };
        private static Vector3 Vec(Marker m) => new Vector3(m.x,m.y,m.z);
        private static float TemplateNumber(Newtonsoft.Json.Linq.JToken token)
        {
            float value;
            if (token == null || !float.TryParse(token.ToString(), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out value) || float.IsNaN(value) || float.IsInfinity(value))
                throw new Exception("Invalid template transform.");
            return value;
        }
        private SetAnchor ReadAnchor(string file, Vector3 roof)
        {
            var fs = Oxide.Core.Interface.Oxide.DataFileSystem;
            var path = "copypaste/" + file;
            if (!fs.ExistsDatafile(path)) throw new Exception("CopyPaste file missing: " + file);
            var doc = fs.ReadObject<Newtonsoft.Json.Linq.JObject>(path);
            var defaults = doc["default"];
            var pos = defaults["position"];
            var entities = doc["entities"] as Newtonsoft.Json.Linq.JArray;
            if (entities == null || entities.Count == 0) throw new Exception("Template is empty.");
            var world = new Vector3(TemplateNumber(pos["x"]),TemplateNumber(pos["y"]),TemplateNumber(pos["z"]));
            return new SetAnchor { file=file, origin=AsMarker(world-roof),
                rotationCorrection=TemplateNumber(defaults["rotationdiff"]), entities=entities.Count };
        }
        private void CaptureSet(BasePlayer p,string[] a)
        {
            Vector3 roof;
            if (!Point("roof",out roof)) { SendReply(p,"Mark the roof center first: /scene mark roof"); return; }
            try {
                Dictionary<string,SetAnchor> draft;
                if (!setDrafts.TryGetValue(p.userID,out draft))
                    setDrafts[p.userID] = draft = new Dictionary<string,SetAnchor>();
                if (a[0]=="anchor") {
                    if (a.Length!=2 || !Key(a[1])) { SendReply(p,"/scene anchor <CopyPaste filename>"); return; }
                    var entry=ReadAnchor(a[1],roof);
                    draft[a[1]]=entry;
                    SendReply(p,"Captured " + entry.file + " (" + entry.entities + " entities). Origin relative to roof: " + Vec(entry.origin).ToString("F2"));
                    return;
                }
                if (a.Length!=2 || a[1]!="set" || !draft.ContainsKey("oldbailey") || !draft.ContainsKey("oldbaileyviewing")) {
                    SendReply(p,"Anchor oldbailey and oldbaileyviewing first, then /scene save set."); return;
                }
                var result = new SetSnapshot { roof=AsMarker(roof) };
                foreach (var key in new[]{"oldbailey","oldbaileyviewing"}) {
                    var fresh=ReadAnchor(key,roof);
                    if (JsonConvert.SerializeObject(fresh)!=JsonConvert.SerializeObject(draft[key])) {
                        SendReply(p,"Template or roof changed. Repeat /scene anchor " + key); return;
                    }
                    if (key=="oldbailey") result.stage=fresh; else result.viewing=fresh;
                }
                foreach (var pair in settings.markers) {
                    Vector3 point;
                    if (Point(pair.Key,out point)) result.offsets[pair.Key]=AsMarker(point-roof);
                }
                Oxide.Core.Interface.Oxide.DataFileSystem.WriteObject("RECinematicStudio/Sets/oldbailey",result);
                SendReply(p,"Saved set: " + result.stage.entities + " stage, " + result.viewing.entities +
                    " viewing, " + result.offsets.Count + " markers. No structures changed.");
            } catch (Exception err) { SendReply(p,"Set capture failed: " + err.Message); }
        }
        private class RoofLink {
            public Marker roof, copyOrigin, roofOffset;
            public string file;
        }
        private const string RoofPath = "RECinematicStudio/Roofs/";
        private void SaveRoofLink(string file,Vector3 origin,Vector3 roof) {
            var link=new RoofLink { file=file,roof=AsMarker(roof),copyOrigin=AsMarker(origin),roofOffset=AsMarker(roof-origin) };
            var fs=Oxide.Core.Interface.Oxide.DataFileSystem;
            if (!fs.ExistsDatafile(RoofPath+file+"-original")) fs.WriteObject(RoofPath+file+"-original",link);
            fs.WriteObject(RoofPath+file,link);
        }
        private void OnCopyFinished(List<object> rawData,string filename,Oxide.Core.Libraries.Covalence.IPlayer player,Vector3 startPos) {
            Vector3 roof;
            if (!ready || filename!="oldbailey" || rawData==null || rawData.Count==0 || !Point("roof",out roof)) return;
            try {
                SaveRoofLink(filename,startPos,roof);
                player?.Reply("Saved roof offset "+(roof-startPos).ToString("F3")+" separately. Marker unchanged.");
            } catch(Exception e){ PrintError("Roof backup failed: "+e.Message); player?.Reply("Copy completed but roof backup failed."); }
        }
        private readonly List<BaseEntity> skyShells=new List<BaseEntity>();
        private static string SkyColor(Cue c) {
            if(c.type!="effect" || c.prefab==null) return null;
            var m=Regex.Match(c.prefab,@"^assets/content/effects/fireworks/pfx fireworks boomer (red|blue|white|violet|golden xl|green|orange) v2\.prefab$");
            return !m.Success?null:m.Groups[1].Value=="golden xl"?"champagne":m.Groups[1].Value;
        }
        private void ClearShell(BaseEntity shell) {
            skyShells.Remove(shell);
            if(shell!=null && !shell.IsDestroyed) shell.Kill();
        }
        private const float SkyLaunchHeight = 45f;
        private string FireSky(string color,Vector3 pos) {
            if(skyShells.Count>=20)throw new Exception("Scene firework limit reached.");
            var def=ItemManager.FindItemDefinition("firework.boomer."+color);
            var mod=def==null?null:def.GetComponent<ItemModDeployable>();
            if(mod==null || mod.entityPrefab==null)throw new Exception("Missing boomer: "+color);
            var shell=GameManager.server.CreateEntity(mod.entityPrefab.resourcePath,pos,Quaternion.identity);
            if(shell==null)throw new Exception("Cannot create boomer.");
            skyShells.Add(shell);
            try {
                shell.enableSaving=false;
                shell.Spawn();
                var methods=shell.GetType().GetMethods(System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
                var ignite=methods.Where(m=>(m.Name=="Ignite" || m.Name=="TryIgnite" || m.Name.EndsWith(".Ignite",StringComparison.Ordinal)) &&
                    !m.ContainsGenericParameters && m.GetParameters().All(x=>x.IsOptional || x.ParameterType==typeof(BasePlayer) || x.ParameterType==typeof(Vector3)))
                    .OrderBy(m=>m.GetParameters().Length).FirstOrDefault();
                if(ignite==null)throw new Exception("No supported ignite method: "+string.Join(", ",methods.Where(m=>m.Name.ToLowerInvariant().Contains("ignit")).Select(m=>m.ToString()).Take(5).ToArray()));
                var result=ignite.Invoke(shell,ignite.GetParameters().Select(x=>x.ParameterType==typeof(Vector3)?(object)shell.transform.position:(x.IsOptional?x.DefaultValue:null)).ToArray());
                if(object.Equals(result,false))throw new Exception("Ignition rejected.");
                timer.Once(18f,()=>ClearShell(shell));
                return color+" via "+ignite.Name;
            } catch {ClearShell(shell);throw;}
        }
        private bool Extra(BasePlayer p,string[] a)
        {
            var cmd = a[0];
            if (cmd == "status") {
                RestoreBaileyRF();
                SendReply(p,Version.ToString() + " · " + current + " | 1812-grand RF " + (Broadcaster(baileyRF) ? "bound" : "unbound") + " | manual RF " + (transmitter != null && !transmitter.IsDestroyed ? "bound":"unbound") +
                  " | armed: " + (armed?.id ?? "none") + " | stage: " + (stageScene ?? "none") + (stageFile == null ? "" : " offset " + (stagePoint.y-stageOrigin.y).ToString("F2") + " m") + (pasting ? " (pasting)" : "") +
                  " | markers: " + string.Join(", ",settings.markers.Keys.Take(20).ToArray())); return true;
            }
            if (running || pasting) { SendReply(p,"Scene or paste in progress."); return true; }
            if(cmd=="roofsave" || cmd=="roofrestore"){
                try {
                    Vector3 roof;
                    if(cmd=="roofsave"){
                        if(!Point("roof",out roof))throw new Exception("No roof marker.");
                        var anchor=ReadAnchor("oldbailey",roof);
                        SaveRoofLink("oldbailey",roof+Vec(anchor.origin),roof);
                        SendReply(p,"Backed up roof "+roof.ToString("F3")+" and its offset from oldbailey. No changes to world.");
                    } else {
                        var fs=Oxide.Core.Interface.Oxide.DataFileSystem;
                        var path=RoofPath+(a.Contains("original")?"oldbailey-original":"oldbailey");
                        if(!fs.ExistsDatafile(path))throw new Exception("No saved roof.");
                        var link=fs.ReadObject<RoofLink>(path);
                        roof=Vec(link.roof);
                        if(a.Contains("relative")){
                            Vector3 origin;
                            if(!Point("copyorigin",out origin))throw new Exception("Missing copyorigin marker for same-orientation paste.");
                            roof=origin+Vec(link.roofOffset);
                        }
                        if(a.Last()!="CONFIRM"){SendReply(p,"Preview roof "+roof.ToString("F3")+"; append CONFIRM to restore marker only.");return true;}
                        var old=settings.markers.ContainsKey("roof")?settings.markers["roof"]:null;
                        settings.markers["roof"]=AsMarker(roof);
                        try{Config.WriteObject(settings,true);}catch{if(old==null)settings.markers.Remove("roof");else settings.markers["roof"]=old;throw;}
                        SendReply(p,"Restored roof marker only.");
                    }
                }catch(Exception e){SendReply(p,e.Message);}
                return true;
            }
            if(cmd=="skytest"){
                Vector3 roof;
                if(!Point("roof",out roof)){SendReply(p,"No roof marker.");return true;}
                try{SendReply(p,"Test launched: "+FireSky("red",roof+Vector3.up*SkyLaunchHeight)+"; time to burst?");}
                catch(Exception e){SendReply(p,"Sky test failed: "+e.GetBaseException().Message);}
                return true;
            }
            if (cmd == "anchor" || cmd == "save") { CaptureSet(p,a); return true; }
            if (cmd == "sync" && a.Length == 2) { FetchScene(p,a[1]); return true; }
            if (cmd == "apply" && a.Length == 2) {
                if (pending == null || pending.id != a[1]) { SendReply(p,"Sync this scene first."); return true; }
                var issue = Validate(pending,false);
                if (issue != null) { SendReply(p,issue); return true; }
                var old = settings.scenes;
                settings.scenes = old.Where(s => s != null && s.id != pending.id).ToList();
                settings.scenes.Add(pending);
                try { Config.WriteObject(settings,true); }
                catch { settings.scenes = old; SendReply(p,"Could not save scene."); return true; }
                armed = null; pending = null; SendReply(p,"Applied " + a[1] + " r" + revision + ". Triggers disarmed."); return true;
            }
            if (cmd == "fx" && (a.Length == 2 || a.Length == 3)) {
                Vector3 pos;
                if (a.Length == 3) {
                    if (!Point(a[2],out pos)) { SendReply(p,"Unknown marker."); return true; }
                } else {
                    RaycastHit hit;
                    if (!Physics.Raycast(p.eyes.HeadRay(),out hit,150f)) { SendReply(p,"Aim at a surface."); return true; }
                    pos = hit.point + hit.normal * 0.15f;
                }
                string path = a[1];
                if (!path.StartsWith("assets/",StringComparison.Ordinal) || !path.EndsWith(".prefab",StringComparison.Ordinal) || path.Contains("..") || StringPool.Get(path) == 0) {
                    SendReply(p,"Unknown prefab. Use /scene fx assets/...prefab [marker]."); return true;
                }
                Effect.server.Run(path,pos,Vector3.up); SendReply(p,"Effect preview sent."); return true;
            }
            if (cmd == "detach" && a.Length == 2 && a[1] == "CONFIRM") { tracked.Clear(); stageFile = stageScene = null; armed = null; SendReply(p,"Stage detached; world left unchanged."); return true; }
            if (cmd == "reset" && (a.Length == 2 || a.Length == 3) && a[a.Length-1] == "CONFIRM") {
                if (stageFile == null) SendReply(p,"No managed stage.");
                else {
                    float height;
                    var before = stagePoint;
                    if (a.Length == 3) {
                        if (!ReadOffset(a[1],out height)) { SendReply(p,"Height is absolute from the marker, -5 to +5 meters."); return true; }
                        stagePoint = stageOrigin + Vector3.up * height;
                    }
                    owner = p; armed = null;
                    if (!PasteStage()) stagePoint = before;
                } return true;
            }
            if (a.Length < 2 || (cmd != "stage" && cmd != "arm" && cmd != "rehearse")) return false;
            var list = settings.scenes.Where(s=>s!=null && s.id==a[1]).ToList();
            if (list.Count != 1) { SendReply(p,"Scene not found or ambiguous."); return true; }
            var scene = list[0];
            owner = p;
            if (cmd == "stage" && (a.Length == 5 || a.Length == 6) && a[a.Length-1] == "CONFIRM") {
                Vector3 pos;
                if (stageFile != null || !Key(a[2]) || !Point(a[3],out pos) || CopyPaste == null) {
                    SendReply(p,"Need CopyPaste, a valid file and marker, and no existing managed stage."); return true;
                }
                float height = 0f;
                if (a.Length == 6 && !ReadOffset(a[4], out height)) { SendReply(p,"Use a height from -5 to +5 meters, e.g. 0.10."); return true; }
                stageOrigin = pos;
                stagePoint = pos + Vector3.up * height;
                if (!StageClear()) { SendReply(p,"Clear players within 15 m first."); return true; }
                stageFile = a[2]; stageScene = scene.id; armed = null; PasteStage();
                if (!pasting && tracked.Count == 0) { stageFile = stageScene = null; SendReply(p,"No stage placed. Retry /scene stage after correcting the issue."); }
                return true;
            }
            var error = Validate(scene,cmd=="arm");
            if (error != null) { SendReply(p,error); return true; }
            if (cmd == "rehearse" && a.Length == 2) { armed = null; Start(scene,false,true); return true; }
            if (cmd == "arm" && (a.Length == 3 || a.Length == 4) && a[a.Length-1]=="CONFIRM") {
                Vector3 pos;
                var key = a.Length == 4 ? a[2] : null;
                if (key == null ? string.IsNullOrEmpty(scene.quest) || scene.step < 1 : !Point(key,out pos)) {
                    SendReply(p,"Set a quest objective or supply an NPC marker."); return true;
                }
                npcMarker = key; armed = scene; SendReply(p,"Armed once: " + scene.id + ". /scene stop to disarm."); return true;
            }
            return false;
        }

        private void Start(Scene s, bool live, bool rehearsal = false, BasePlayer participant = null)
        {
            liveSource = live ? SourceFor(s) : null;
            radio = liveSource as IRFObject;
            var run = ++generation;
            running = true; armed = null;
            current = s.id + (live ? " LIVE" : rehearsal ? " REHEARSAL" : " DRY");
            if (s.music != null && (live || rehearsal)) {
                var listener = participant ?? owner;
                if (listener == null || !listener.IsConnected || TalkingNpc == null || !TalkingNpc.IsLoaded) {
                    Report("Music requires a connected listener and TalkingNpc."); Stop(); return;
                }
                musicListener = listener.userID;
                current = s.id + " · loading music";
                // Let any closing dialogue release its voice source before preparing.
                timer.Once(0.15f, () => {
                    if (!running || run != generation) return;
                    var ticket = TalkingNpc?.Call("PrepareSceneMusic",listener,s.music);
                    if (!(ticket is int) || (int)ticket == 0) {
                        Report("Music not ready. Close NPC dialogue and check TalkingNpc version."); Stop(); return;
                    }
                    musicTicket = (int)ticket;
                    timer.Once(0.65f, () => {
                        if (!running || run != generation) return;
                        if (!object.Equals(TalkingNpc?.Call("BeginSceneMusic",listener,musicTicket),true)) {
                            Report("Music startup failed; no cues fired."); Stop(); return;
                        }
                        BeginTimeline(s,live,rehearsal,run);
                    });
                });
                return;
            }
            BeginTimeline(s,live,rehearsal,run);
        }

        private void BeginTimeline(Scene s,bool live,bool rehearsal,int run)
        {
            current = s.id + (live ? " LIVE" : rehearsal ? " REHEARSAL" : " DRY");
            Report("Scene " + s.id + " started (" + (live ? "LIVE" : rehearsal ? "REHEARSAL" : "DRY") + ")");
            var timeline = new List<Cue>(s.cues);
            bool isGrand = s.id == "1812-grand";
            Vector3 roof;
            if (s.id=="1812-grand" && Mathf.Abs(s.duration-100.588f)<0.01f &&
                !timeline.Any(x=>SkyColor(x)!=null) && Point("roof",out roof))
            {
                var beats=new float[]{94.805f,95.080f,95.575f,95.815f,96.045f,96.685f,97.125f};
                var colors=new[]{"blue","red","violet","white","red","white","golden xl"};
                for(int i=0;i<beats.Length;i++){
                    int count=(i<2?1:(i==4||i==6?3:2));
                    for(int j=0;j<count;j++){
                        string color=j==2?"golden xl":colors[i];
                        timeline.Add(new Cue { type="effect",marker="roof",at=beats[i],label="Outro "+color,
                            offsetX=j==2?0f:((i+j)%2==0?-14f:14f),offsetZ=j==2?-3f:4f,
                            prefab="assets/content/effects/fireworks/pfx fireworks boomer "+color+" v2.prefab" });
                    }
                }
                Report("Using 14 default outro fireworks at +10m above terrain.");
            }
            foreach (var cue in timeline.OrderBy(c => c.at))
            {
                var c = cue;
                var sky=SkyColor(c);
                var beat = sky != null && isGrand ? c.at - 8.5f : c.at;
                timer.Once(Math.Max(0.001f, beat-(sky==null?0f:6.5f)), () => {
                    if (!running || run != generation) return;
                    try
                    {
                        if (s.cues.Count <= 30 || c.type != "effect") Report("[" + s.id + " +" + beat.ToString("F3") + "s] " + c.type + " " + c.label);
                        if (!live && !(rehearsal && c.type == "effect")) return;
                        if(sky!=null){
                            var point=Vec(settings.markers[c.marker])+new Vector3(c.offsetX,SkyLaunchHeight,c.offsetZ);
                            try{
                                if (isGrand) point.y = TerrainMeta.HeightMap.GetHeight(point) + 10f;
                                FireSky(sky,point);
                            }catch(Exception e){Report("Firework failed: "+e.GetBaseException().Message);}
                            return;
                        }
                        if (c.type == "effect")
                            { var m = settings.markers[c.marker]; Effect.server.Run(c.prefab, new Vector3(m.x + c.offsetX, m.y + c.offsetY, m.z + c.offsetZ), Vector3.up); }
                        if (c.type == "rf")
                        {
                            if (liveSource == null || liveSource.IsDestroyed || radio == null) throw new Exception("RF source lost.");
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
                // Allow the last packet to drain at a natural end, but cut longer tracks.
                if (s.music != null && s.music.Count * 0.1f <= s.duration + 0.11f) musicTicket = 0;
                Stop();
                Report("Scene " + s.id + " finished.");
                if (live && stageScene == s.id && stageFile != null && tracked.Count > 0) PasteStage();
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
                SendReply(player, "/scene anchor <file> | save set\n/scene list | status | mark <name> | bindrf [1812-grand] | fx <prefab> [marker]\n/scene sync <id> | apply <id> | dry <id> | rehearse <id> | live <id> CONFIRM | stop\n/scene arm <id> [npcMarker] CONFIRM | stage <id> <file> <marker> [height] CONFIRM | reset [height] CONFIRM | detach CONFIRM");
                return;
            }
            if (args[0] == "stop") { Stop(); SendReply(player, pasting ? "Disarmed. CopyPaste is already running." : "Stopped and disarmed."); return; }
            if (!ready) { SendReply(player, "Invalid scene config; check server console."); return; }
            if (Extra(player,args)) return;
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
                if (args.Length > 1) {
                    if (args.Length != 2 || args[1] != Grand) { SendReply(player,"/scene bindrf [1812-grand]"); return; }
                    if (!SaveBaileyRF(entity)) { SendReply(player,"RF bound for this session only. Check config write error."); return; }
                    SendReply(player,"Saved 1812-grand RF broadcaster. Keep it unpowered."); return;
                }
                transmitter = entity;
                SendReply(player, "RF source bound for this plugin session. Keep it unpowered.");
                return;
            }
            if ((args[0] == "dry" && args.Length == 2) || (args[0] == "live" && args.Length == 3 && args[2] == "CONFIRM")) {
                var matches = settings.scenes.Where(s => s != null && s.id == args[1]).ToList();
                if (matches.Count != 1) { SendReply(player, "Scene ID missing or duplicated."); return; }
                var live = args[0] == "live";
                var error = Validate(matches[0], live);
                if (error != null) { SendReply(player, error); return; }
                owner = player;
                Start(matches[0], live);

                return;
            }
            SendReply(player, "Unknown command. Use /scene.");
        }
    }
}
