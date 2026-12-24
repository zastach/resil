using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Oxide.Core;
using Oxide.Core.Configuration;
using Oxide.Core.Plugins;
using Oxide.Game.Rust.Cui;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using VLB;

namespace Oxide.Plugins
{
    [Info("TalkingNpc", "Razor/S0N_0F_BISCUIT", "1.5.28")]
    [Description("Adds talking npc to your server")]
    public class TalkingNpc : RustPlugin
    {
        [PluginReference]
        private Plugin CustomVendingSetup, Economics, ServerRewards, SpawnModularCar, Kits, MarkerManager;

        public static TalkingNpc Instance;

        TalkerSpawns TalkerSpawnsData;
        PlayerCooldowns PlayerCooldownsData;
        GlobalCooldowns GlobalCooldownsData;
        DynamicConfigFile TalkerSpawnsFile;
        DynamicConfigFile PlayerCooldownsFile;
        DynamicConfigFile GlobalCooldownsFile;

        Dictionary<ulong, ConversationHandler> PlayerConversations = new Dictionary<ulong, ConversationHandler>();
        Dictionary<InvisibleVendingMachine, string> VendingMachineConfigurations = new Dictionary<InvisibleVendingMachine, string>();
        Dictionary<string, Dictionary<string, object>> VendingMachineDataProviders = new Dictionary<string, Dictionary<string, object>>();
        Dictionary<ulong, EditorSession> EditorSessions = new Dictionary<ulong, EditorSession>();
        ulong EditorSecret;

        #region Class Definitions

        static class Commands
        {
            public const string UiAction = "TalkingNpcUIHandler";
            public const string EditorAction = "talkingnpc.editor";
            public const string EditorInput = "talkingnpc.editorinput";
            public class UiActions
            {
                public const string OnResponseClicked = "OnResponseClicked";
            }

            public const string ManageNpc = "talking_npc";
            public static class ManageArguments
            {
                public const string Add = "add";
                public const string Monument = "monument";
                public const string Remove = "remove";
            }
            public static class ManageArgumentsHelp
            {
                public const string Add = "<color=#FFFF00>/talking_npc add <Name> <ConversationFile> <true/false></color> - Adds NPC.\n";
                public const string Remove = "<color=#FFFF00>/talking_npc remove <Name> </color> - Removes NPC.\n";
            }

            public const string SpawnVehicle = "talking_npc vehicle spawn";
        }

        static class TalkingNpcHooks
        {
            public const string OnCommand = "OnTalkingNpcCommand";
            public const string OnCommandSpawn = "OnTalkingNpcSpawnCheck";

        }

        static class Permissions
        {
            public const string Admin = "talkingnpc.admin";
        }

        class EditorSession
        {
            public string SelectedNpc;
            public string ConversationFile;
            public uint MessageId;
            public int ResponseIndex = -1;
            public string NewNpcName = string.Empty;
            public string NewNpcConversation = string.Empty;
            public string CloneConversationName = string.Empty;
            public bool EditingSpawn;
            public string SpawnName = string.Empty;
            public string SpawnKit = string.Empty;
            public string SpawnUseCommands = string.Empty;
            public string SpawnVendingMachines = string.Empty;
            public bool SpawnCallOnUse;
            public bool SpawnCommandCloses;
            public bool CloneConversationForNewNpc;
            public string PendingConversationFile;
            public bool PendingConversationForExistingNpc;
            public string ConversationNameInput = string.Empty;
            public bool ConversationNameForClone;
            public bool SpawnAtMonument;
            public bool NewNpcIsVehicle;
            public string VehicleType = "copter";
            public int VehicleFuelAmount;
            public bool VehicleTeamLock;
            public string VehicleSkinId = "0";
            public bool VehicleCodeLock;
            public bool VehicleKeyLock;
            public int VehicleEnginePartsTier = 1;
            public int VehicleFreshWaterAmount;
            public bool VehiclePlacementPending;
            public VehicleInfo OriginalVehicleInfo;
            public Vector3 OriginalNpcPosition;
            public Vector3 OriginalNpcRotation;
            public string OriginalNpcMonument;
            public ConversationTree Conversation;
        }

        #region User Interface
        public static class Ui
        {
            public const string Editor = "TalkingNpc.Editor";
            public const string EditorContent = "TalkingNpc.Editor.Content";
            public const string EditorNpcList = "TalkingNpc.Editor.NpcList";
            public const string EditorConversationList = "TalkingNpc.Editor.ConversationList";
            public const string EditorMessageList = "TalkingNpc.Editor.MessageList";
            public const string EditorConversationPicker = "TalkingNpc.Editor.ConversationPicker";
            public const string EditorCommandHelp = "TalkingNpc.Editor.CommandHelp";
            public const string EditorWarning = "TalkingNpc.Editor.Warning";
            public static class Anchors
            {
#pragma warning disable IDE0051 // Remove unused private members
                public const string LowerLeft = "0 0";
                public const string UpperLeft = "0 1";
                public const string Center = "0.5 0.5";
                public const string LowerRight = "1 0";
                public const string UpperRight = "1 1";
#pragma warning restore IDE0051 // Remove unused private members
            }

            public static class Colors
            {
                public const string Black = "0 0 0 1";
                public const string Blanc = "0.851 0.820 0.776 1";
                public const string Cloudy = "0.678 0.647 0.620 1";
                public const string DarkGray = "0.12 0.12 0.12 1";
                public const string DarkGreen = "0.145 0.255 0.09 1";
                public const string DarkRed = "0.8 0 0 1";
                public const string DimGray = "0.33 0.33 0.33 1";
                public const string Karaka = "0.16 0.16 0.13 1";
                public const string LightGreen = "0.365 0.447 0.220 1";
                public const string White = "1 1 1 1";

                public static class Transparent
                {
                    public const string Black90 = "0 0 0 0.90";
                    public const string DimGray90 = "0.33 0.33 0.33 0.90";
                    public const string Clear = "0 0 0 0";
                }
            }

            public static class Overlay
            {
                public const string Panel = "Overlay";

                public static class TalkScreen
                {
                    public const string Panel = "TalkingNpc.TalkScreen";
                    public const string TopLetterbox = "TalkingNpc.TalkScreen.TopLetterBox";
                    public const string BottomLetterbox = "TalkingNpc.TalkScreen.BottomLetterBox";

                    public static class Dialog
                    {
                        public const string Panel = "TalkingNpc.TalkScreen.Dialog";
                        public const string CloseButton = "TalkingNpc.TalkScreen.Dialog.CloseButton";

                        public static class Nametag
                        {
                            public const string Panel = "TalkingNpc.TalkScreen.Dialog.Nametag";
                            public const string Text = "TalkingNpc.TalkScreen.Dialog.Nametag.Text";
                        }

                        public static class Message
                        {
                            public const string Panel = "TalkingNpc.TalkScreen.Dialog.Message";
                            public const string Text = "TalkingNpc.TalkScreen.Dialog.Message.Text";
                        }

                        public static class Responses
                        {
                            public const string Panel = "TalkingNpc.TalkScreen.Dialog.Responses";

                            public static class Response
                            {
                                public const string Panel = "TalkingNpc.TalkScreen.Dialog.Response";
                                public const string Text = "TalkingNpc.TalkScreen.Dialog.Response.Text";
                                public const string Button = "TalkingNpc.TalkScreen.Dialog.Response.Button";

                                public static class Number
                                {
                                    public const string Panel = "TalkingNpc.TalkScreen.Dialog.Response.Number";
                                    public const string Text = "TalkingNpc.TalkScreen.Dialog.Response.Number.Text";
                                }
                            }
                        }
                    }
                }
            }

            public class OnResponseClickedCommand
            {
                public string Conversation { get; }
                public uint MessageId { get; }
                public int ResponseIndex { get; }
                private readonly string token;

                public OnResponseClickedCommand(string conversation, uint messageId, int responseIndex, string token = null)
                {
                    Conversation = conversation;
                    MessageId = messageId;
                    ResponseIndex = responseIndex;
                    this.token = token;
                }

                public override string ToString() => $"{Commands.UiAction} {Commands.UiActions.OnResponseClicked} {Uri.EscapeDataString(Conversation)} {MessageId} {ResponseIndex}" +
                    (token == null ? string.Empty : " " + token);
            }
        }

        #endregion

        #region Configuration
        [JsonObject(MemberSerialization.OptIn)]
        class ConfigData
        {
            [JsonProperty(PropertyName = "Settings")]
            public Settings settings { get; set; } = new Settings();

            public class Settings
            {
                public string StudioRuntimeToken { get; set; } = "";

                [JsonProperty("Admin Permission")]
                public string PermissionUse { get; set; } = Permissions.Admin;

                [JsonProperty("Auto-Close Dialog Distance")]
                public float AutoCloseDialogDistance { get; set; } = 2.6f;
            }

            [JsonProperty(PropertyName = "Version")]
            public VersionNumber Version { get; set; } = Instance.Version;

            public VersionNumber LastBreakingChange { get; private set; } = new VersionNumber(1, 1, 2);
        }
        #endregion

        #region Data

        #region Quest investigation prototype
        private const string QuestWitnessName = "QuestTestWitness";
        private const string QuestWitnessFile = "re-quest-test-witness-v1";
        private const string QuestDispatcherName = "NightDispatcher";
        private const string QuestDispatcherFile = "re-quest-test-dispatcher-v1";
        private const string QuestWitnessClue = "witness.dispatch-ledger";
        private const string QuestClueData = "QuestCluesV1";
        private Dictionary<ulong, HashSet<string>> questClues;
        private readonly Dictionary<ulong, QuestDialogueFrame> questFrames = new Dictionary<ulong, QuestDialogueFrame>();
        private ulong questFrameSequence;

        private sealed class QuestDialogueFrame
        {
            public ConversationHandler Handler;
            public string ConversationFile;
            public uint MessageId;
            public string Token;
            public readonly HashSet<int> Offered = new HashSet<int>();
        }

        private bool IsQuestDialogue(string file)
        {
            if (string.Equals(file, QuestWitnessFile, StringComparison.Ordinal) ||
                string.Equals(file, QuestDispatcherFile, StringComparison.Ordinal))
                return true;
            if (string.IsNullOrEmpty(file) || !file.StartsWith("studio-", StringComparison.Ordinal))
                return false;
            var tree = GetConversation(file);
            return tree != null && tree.Values.Any(node => node?.Responses != null &&
                node.Responses.Any(reply => reply != null &&
                    (!string.IsNullOrEmpty(reply.NeedsQuestClue) || !string.IsNullOrEmpty(reply.GrantsQuestClue) ||
                     !string.IsNullOrEmpty(reply.HideWithQuestClue) || !string.IsNullOrEmpty(reply.ObjectiveQuestId) || reply.ObjectiveStep.HasValue)));
        }

        private string QuestConversationForHandler(ConversationHandler handler)
        {
            if (handler == null || handler.NpcTalker == null)
                return null;
            var name = handler.NpcTalker.displayName;
            if (string.IsNullOrEmpty(name) || !TalkerSpawnsData.TryGetValue(name.ToLowerInvariant(), out var placed) ||
                placed?.Instances == null || !placed.Instances.Contains(handler.NpcTalker.net.ID.Value))
                return null;
            return IsQuestDialogue(placed.ConversationFile) ? placed.ConversationFile : null;
        }

        private static bool IsValidClueId(string clue) => string.IsNullOrEmpty(clue) ||
            (!clue.StartsWith("quest-progress.", StringComparison.Ordinal) &&
             System.Text.RegularExpressions.Regex.IsMatch(clue, @"\A[a-z0-9][a-z0-9._-]{0,79}\z"));

        private void LoadQuestClues()
        {
            try
            {
                questClues = DataFileExists(QuestClueData)
                    ? GetDataFile(QuestClueData).ReadObject<Dictionary<ulong, HashSet<string>>>()
                    : new Dictionary<ulong, HashSet<string>>();
                if (questClues == null || questClues.Values.Any(clues => clues == null))
                    throw new InvalidDataException("Quest clue data is empty or invalid.");
            }
            catch (Exception ex)
            {
                questClues = null;
                PrintError("Quest test disabled to protect its saved progress: " + ex.Message);
            }
        }

        private bool HasQuestClue(ulong playerId, string clue) =>
            questClues != null && questClues.TryGetValue(playerId, out var clues) && clues.Contains(clue);

        private sealed class PublishedQuest
        {
            public string Id;
            public string Title;
            public List<string> Objectives;
            public List<QuestInspection> Inspections = new List<QuestInspection>();
        }

        private sealed class QuestInspection
        {
            public int Step;
            public string Discovery;
        }

        private sealed class QuestContainerBinding
        {
            public string QuestId;
            public int Step;
            public string Prefab;
            public float X;
            public float Y;
            public float Z;
        }

        private const string QuestContainerData = "QuestContainersV1";
        private Dictionary<ulong, QuestContainerBinding> questContainers;

        private void LoadQuestContainers()
        {
            try
            {
                questContainers = DataFileExists(QuestContainerData)
                    ? GetDataFile(QuestContainerData).ReadObject<Dictionary<ulong, QuestContainerBinding>>()
                    : new Dictionary<ulong, QuestContainerBinding>();
                if (questContainers == null || questContainers.Values.Any(binding => binding == null))
                    throw new InvalidDataException("Invalid quest container bindings.");
            }
            catch (Exception ex)
            {
                questContainers = null;
                PrintError("Quest container bindings could not be loaded: " + ex.Message);
            }
        }

        private bool TrySaveQuestContainers(Dictionary<ulong, QuestContainerBinding> next)
        {
            try
            {
                GetDataFile(QuestContainerData).WriteObject(next);
                questContainers = next;
                return true;
            }
            catch (Exception ex)
            {
                PrintError("Quest container bindings could not be saved: " + ex.Message);
                return false;
            }
        }

        private void OnNewSave(string filename)
        {
            // Container IDs and positions from a previous world are never valid after a wipe.
            questContainers = null;
            TrySaveQuestContainers(new Dictionary<ulong, QuestContainerBinding>());
        }

        private void BindQuestContainer(BasePlayer player, string questId, string number)
        {
            if (questContainers == null)
            {
                player.ChatMessage("Container bindings are unavailable. Check the server log.");
                return;
            }
            var quest = FindPublishedQuest(questId);
            if (quest == null || !int.TryParse(number, out var objective) || objective < 1 ||
                !quest.Inspections.Any(search => search.Step == objective - 1))
            {
                player.ChatMessage("Choose a published container-search objective. Run /queststudio sync first.");
                return;
            }
            if (!Physics.Raycast(player.eyes.HeadRay(), out var hit, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                player.ChatMessage("Look directly at a permanent storage box within 3 metres.");
                return;
            }

            var target = hit.collider.GetComponentInParent<StorageContainer>();
            if (target == null || target.IsDestroyed || target.net == null || !target.enableSaving || target is LootContainer)
            {
                player.ChatMessage("Use a permanent storage box, not a loot spawn or a dropped container.");
                return;
            }

            var entityId = target.net.ID.Value;
            if (questContainers.TryGetValue(entityId, out var existing) &&
                (existing.QuestId != questId || existing.Step != objective - 1))
            {
                player.ChatMessage("This box is already assigned to another quest objective.");
                return;
            }
            var next = new Dictionary<ulong, QuestContainerBinding>(questContainers);
            foreach (var old in next.Where(entry => entry.Value.QuestId == questId && entry.Value.Step == objective - 1).ToArray())
                next.Remove(old.Key);
            var position = target.transform.position;
            next[entityId] = new QuestContainerBinding
            {
                QuestId = questId, Step = objective - 1, Prefab = target.PrefabName,
                X = position.x, Y = position.y, Z = position.z
            };
            player.ChatMessage(TrySaveQuestContainers(next)
                ? "Bound " + quest.Title + " — " + quest.Objectives[objective - 1] + " to this storage box."
                : "Could not save the binding. Check the server log.");
        }

        private void UnbindQuestContainer(BasePlayer player, string questId, string number)
        {
            if (questContainers == null || !int.TryParse(number, out var objective) || objective < 1)
            {
                player.ChatMessage("Usage: /queststudio unbind <quest ID> <objective number>");
                return;
            }
            var keys = questContainers.Where(entry => entry.Value.QuestId == questId &&
                entry.Value.Step == objective - 1).Select(entry => entry.Key).ToArray();
            if (keys.Length == 0)
            {
                player.ChatMessage("No box is bound to that objective.");
                return;
            }
            var next = new Dictionary<ulong, QuestContainerBinding>(questContainers);
            foreach (var key in keys) next.Remove(key);
            player.ChatMessage(TrySaveQuestContainers(next) ? "Box unbound." : "Could not save the binding.");
        }

        private void OnLootEntity(BasePlayer player, BaseEntity entity)
        {
            if (player == null || !player.IsConnected || player.IsSleeping() || player.IsNpc ||
                !(entity is StorageContainer) || entity.IsDestroyed || entity.net == null ||
                questClues == null || questContainers == null ||
                !questContainers.TryGetValue(entity.net.ID.Value, out var binding) ||
                !string.Equals(entity.PrefabName, binding.Prefab, StringComparison.Ordinal))
                return;
            var boundPosition = new Vector3(binding.X, binding.Y, binding.Z);
            if ((entity.transform.position - boundPosition).sqrMagnitude > 0.0625f ||
                (player.transform.position - boundPosition).sqrMagnitude > 16f)
                return;
            var quest = FindPublishedQuest(binding.QuestId);
            var search = quest?.Inspections.Find(candidate => candidate.Step == binding.Step);
            if (search == null || CurrentObjective(player.userID, quest) != search.Step)
                return;
            if (!TryGrantQuestClue(player, ObjectiveProgressId(quest.Id, search.Step)))
                return;
            player.ChatMessage("Evidence found: " + search.Discovery);
            TellQuestProgress(player, quest, search.Step);
            Interface.CallHook("OnREQuestObjective", player, quest.Id, search.Step + 1);
        }

        private static string ObjectiveProgressId(string questId, int step) =>
            "quest-progress." + questId + "." + step.ToString(CultureInfo.InvariantCulture);

        private PublishedQuest FindPublishedQuest(string id) =>
            definitions?.Quests?.Find(quest => string.Equals(quest.Id, id, StringComparison.Ordinal));

        private int CurrentObjective(ulong playerId, PublishedQuest quest)
        {
            int step = 0;
            while (step < quest.Objectives.Count && HasQuestClue(playerId, ObjectiveProgressId(quest.Id, step)))
                step++;
            return step;
        }

        private bool IsCurrentObjective(BasePlayer player, Response response)
        {
            if (string.IsNullOrEmpty(response.ObjectiveQuestId)) return !response.ObjectiveStep.HasValue;
            var quest = FindPublishedQuest(response.ObjectiveQuestId);
            return quest != null && response.ObjectiveStep.HasValue &&
                response.ObjectiveStep.Value >= 0 && response.ObjectiveStep.Value < quest.Objectives.Count &&
                !quest.Inspections.Any(search => search.Step == response.ObjectiveStep.Value) &&
                CurrentObjective(player.userID, quest) == response.ObjectiveStep.Value;
        }

        private bool TryCompleteQuestResponse(BasePlayer player, Response response)
        {
            if (string.IsNullOrEmpty(response.ObjectiveQuestId))
                return IsValidClueId(response.GrantsQuestClue) && TryGrantQuestClue(player, response.GrantsQuestClue);
            if (!IsCurrentObjective(player, response) || !string.IsNullOrEmpty(response.GrantsQuestClue))
                return false;
            var quest = FindPublishedQuest(response.ObjectiveQuestId);
            int step = response.ObjectiveStep.Value;
            if (!TryGrantQuestClue(player, ObjectiveProgressId(quest.Id, step))) return false;
            TellQuestProgress(player, quest, step);
            Interface.CallHook("OnREQuestObjective", player, quest.Id, step + 1);
            return true;
        }

        private void TellQuestProgress(BasePlayer player, PublishedQuest quest, int step) =>
            player.ChatMessage(step + 1 < quest.Objectives.Count
                ? quest.Title + " — Next: " + quest.Objectives[step + 1]
                : "Quest completed: " + quest.Title);

        // Cinematics reuse the voice helper without registering a dialogue session.
        private int PrepareSceneMusic(BasePlayer listener, List<string> encoded)
        {
            if (voiceUnloading || listener == null || !listener.IsConnected || encoded == null ||
                encoded.Count < 1 || encoded.Count > 1201 || talkingSources.ContainsKey(listener.userID)) return 0;
            var packets = new List<byte[]>(encoded.Count);
            foreach (var frame in encoded)
            {
                if (string.IsNullOrEmpty(frame) || frame.Length > 1500) return 0;
                byte[] packet;
                try { packet = Convert.FromBase64String(frame); } catch (FormatException) { return 0; }
                if (!SetGeneratedVoiceIdentity(packet,listener.userID)) return 0;
                packets.Add(packet);
            }
            StopVoice(listener);
            var speaker = GetStudioSpeaker(listener, listener, false, StudioSpeakerStartupDelay);
            if (speaker == null) return 0;
            var id = listener.userID;
            int ticket = playbackGeneration[id];
            scenePackets[id] = packets;
            timer.Once(3f, () => {
                if (scenePackets.TryGetValue(id,out var queued) && ReferenceEquals(queued,packets))
                    EndSceneMusic(id,ticket);
            });
            return ticket;
        }
        private readonly Dictionary<ulong,List<byte[]>> scenePackets = new Dictionary<ulong,List<byte[]>>();
        private void EndSceneMusic(ulong id, int ticket)
        {
            if (!playbackGeneration.TryGetValue(id,out var g) || g != ticket) return;
            scenePackets.Remove(id);
            RemoveStudioSpeaker(id);
        }
        private bool BeginSceneMusic(BasePlayer listener, int ticket)
        {
            if (listener == null || !listener.IsConnected) return false;
            var id = listener.userID;
            if (!playbackGeneration.TryGetValue(id,out var g) || g != ticket ||
                !studioSpeakers.TryGetValue(id,out var speaker) || speaker == null || speaker.IsDestroyed ||
                speaker.net == null || !scenePackets.TryGetValue(id,out var packets)) return false;
            scenePackets.Remove(id);
            int index = 0;
            Oxide.Plugins.Timer ticker = null;
            Action emit = () =>
            {
                if (listener == null || !listener.IsConnected || speaker == null || speaker.IsDestroyed ||
                    speaker.net == null || !playbackGeneration.TryGetValue(id,out var active) || active != ticket ||
                    !studioSpeakers.TryGetValue(id,out var helper) || helper != speaker)
                {
                    if (ticker != null) ticker.Destroy();
                    EndSceneMusic(id,ticket);
                    return;
                }
                try
                {
                    var writer = Network.Net.sv.StartWrite();
                    writer.PacketID(Network.Message.Type.VoiceData);
                    writer.EntityID(speaker.net.ID);
                    writer.BytesWithSize(packets[index++]);
                    writer.Send(new Network.SendInfo(listener.Connection) { priority = Network.Priority.Immediate });
                    if (index == packets.Count) timer.Once(0.6f,()=>EndSceneMusic(id,ticket));
                }
                catch (Exception err)
                {
                    if (ticker != null) ticker.Destroy();
                    EndSceneMusic(id,ticket);
                    PrintWarning("Cinematic sound failed: " + err.Message);
                }
            };
            emit();
            if (index == 0 || !studioSpeakers.ContainsKey(id)) return false;
            if (packets.Count > 1) ticker = timer.Repeat(0.1f,packets.Count-1,emit);
            return true;
        }

        private bool FetchPublishedCinematic(string id, System.Action<int,string> completed)
        {
            if (completed == null || string.IsNullOrEmpty(id) ||
                !System.Text.RegularExpressions.Regex.IsMatch(id, @"^[A-Za-z0-9_-]{1,120}$") ||
                string.IsNullOrWhiteSpace(configData.settings.StudioRuntimeToken) ||
                configData.settings.StudioRuntimeToken.Length < 32) return false;
            var headers = new Dictionary<string,string> {{"Authorization","Bearer " + configData.settings.StudioRuntimeToken}};
            webrequest.Enqueue("https://resil.me/api/devtools/npcs/runtime/cinematics/" + id, null,
                (status, body) => completed(status,body), this, Oxide.Core.Libraries.RequestMethod.GET, headers);
            return true;
        }

        [ChatCommand("quest")]
        private void QuestJournalCommand(BasePlayer player, string command, string[] args)
        {
            if (player == null) return;
            if (questClues == null)
            {
                player.ChatMessage("Quest progress is temporarily unavailable.");
                return;
            }
            var lines = new List<string>();
            if (definitions?.Quests != null)
                foreach (var quest in definitions.Quests)
                {
                    int step = CurrentObjective(player.userID, quest);
                    if (step == 0) continue;
                    var latest = quest.Inspections.Where(search => search.Step < step).OrderByDescending(search => search.Step).FirstOrDefault();
                    lines.Add(quest.Title + " — " + (step == quest.Objectives.Count ? "Completed" : quest.Objectives[step]) +
                        (latest == null ? string.Empty : "\nEvidence: " + latest.Discovery));
                }
            if (lines.Count == 0) player.ChatMessage("No quests started yet.");
            else player.ChatMessage(string.Join("\n", lines.Take(15)));
            if (lines.Count > 15) player.ChatMessage("Showing up to 15 quests.");
        }

        [ChatCommand("queststudio")]
        private void QuestStudioCommand(BasePlayer player, string command, string[] args)
        {
            if (player == null || !(player.IsAdmin || CanUseEditor(player))) return;
            if (args.Length == 1 && args[0] == "sync")
                SyncStudio(player, true);
            else if (args.Length == 3 && args[0] == "bind")
                BindQuestContainer(player, args[1], args[2]);
            else if (args.Length == 3 && args[0] == "unbind")
                UnbindQuestContainer(player, args[1], args[2]);
            else
                player.ChatMessage("Usage: /queststudio sync | bind <quest ID> <objective number> | unbind <quest ID> <objective number>");
        }

        private bool QuestResponseVisible(BasePlayer player, Response response) =>
            response != null && questClues != null && IsCurrentObjective(player, response) &&
            (string.IsNullOrEmpty(response.NeedsQuestClue) || HasQuestClue(player.userID, response.NeedsQuestClue)) &&
            (string.IsNullOrEmpty(response.HideWithQuestClue) || !HasQuestClue(player.userID, response.HideWithQuestClue));

        private bool TryGrantQuestClue(BasePlayer player, string clue)
        {
            if (string.IsNullOrEmpty(clue)) return true;
            if (questClues == null) return false;
            if (HasQuestClue(player.userID, clue)) return true;
            var next = new Dictionary<ulong, HashSet<string>>(questClues);
            var updated = next.TryGetValue(player.userID, out var current)
                ? new HashSet<string>(current, StringComparer.Ordinal)
                : new HashSet<string>(StringComparer.Ordinal);
            updated.Add(clue);
            next[player.userID] = updated;
            return TrySaveQuestClues(player, next);
        }

        private bool TrySaveQuestClues(BasePlayer player, Dictionary<ulong, HashSet<string>> next)
        {
            try
            {
                GetDataFile(QuestClueData).WriteObject(next);
                questClues = next;
                return true;
            }
            catch (Exception ex)
            {
                PrintError("Could not save quest clue data: " + ex.Message);
                player.ChatMessage("Quest progress could not be saved. Check the server log.");
                return false;
            }
        }

        private void ResetOwnQuestTestClue(BasePlayer player)
        {
            if (questClues == null)
            {
                player.ChatMessage("Quest test is disabled. Check the server log.");
                return;
            }
            if (HasQuestClue(player.userID, QuestWitnessClue))
            {
                var next = new Dictionary<ulong, HashSet<string>>(questClues);
                var updated = new HashSet<string>(next[player.userID], StringComparer.Ordinal);
                updated.Remove(QuestWitnessClue);
                if (updated.Count == 0)
                    next.Remove(player.userID);
                else
                    next[player.userID] = updated;
                if (!TrySaveQuestClues(player, next))
                    return;
            }
            if (questFrames.ContainsKey(player.userID))
                DestroyTalkScreen(player);
            player.ChatMessage("Your ledger clue was cleared. No other players were changed.");
        }

        private ConversationTree MakeQuestWitnessConversation() => new ConversationTree
        {
            [0] = new Dialogue
            {
                Message = "If you're here about the missed delivery, I've still got the dispatch ledger.",
                Responses = new List<Response>
                {
                    new Response { Message = "Let me see the dispatch ledger.", GrantsQuestClue = QuestWitnessClue,
                        HideWithQuestClue = QuestWitnessClue, NextMessage = 1 },
                    new Response { Message = "Who signed for the missing crate?", NeedsQuestClue = QuestWitnessClue, NextMessage = 2 },
                    new Response { Message = "I'll come back later." }
                }
            },
            [1] = new Dialogue
            {
                Message = "Here. The shipment was marked received, but somebody scratched out the signature.",
                Responses = new List<Response>
                {
                    new Response { Message = "Who signed for the missing crate?", NeedsQuestClue = QuestWitnessClue, NextMessage = 2 },
                    new Response { Message = "That's all for now." }
                }
            },
            [2] = new Dialogue
            {
                Message = "Nobody on my shift. Try the night dispatcher. They keep their own copy.",
                Responses = new List<Response>
                {
                    new Response { Message = "I'll look into it." }
                }
            }
        };

        private ConversationTree MakeQuestDispatcherConversation() => new ConversationTree
        {
            [0] = new Dialogue
            {
                Message = "Night dispatch. If you've got a delivery question, show me something I can check.",
                Responses = new List<Response>
                {
                    new Response { Message = "Show the dispatch ledger with the scratched-out signature.",
                        NeedsQuestClue = QuestWitnessClue, NextMessage = 1 },
                    new Response { Message = "I'll come back later." }
                }
            },
            [1] = new Dialogue
            {
                Message = "That's my shift. It wasn't signed out to a person. The transfer slip says Hold Three.",
                Responses = new List<Response>
                {
                    new Response { Message = "Hold Three. Got it." }
                }
            }
        };

        [ChatCommand("questtest")]
        private void QuestTestCommand(BasePlayer player, string command, string[] args)
        {
            if (player == null || !player.IsAdmin) return;
            if (args.Length == 1 && args[0] == "resetme")
            {
                ResetOwnQuestTestClue(player);
                return;
            }
            if (args.Length < 1 || args.Length > 2 ||
                (args[0] != "spawn" && args[0] != "remove") ||
                (args.Length == 2 && args[1] != "witness" && args[1] != "dispatcher"))
            {
                player.ChatMessage("Usage: /questtest spawn|remove [witness|dispatcher] | /questtest resetme");
                return;
            }

            var dispatcher = args.Length == 2 && args[1] == "dispatcher";
            var label = dispatcher ? "night dispatcher" : "quest test witness";
            var name = dispatcher ? QuestDispatcherName : QuestWitnessName;
            var file = dispatcher ? QuestDispatcherFile : QuestWitnessFile;
            var key = name.ToLowerInvariant();
            if (args[0] == "remove")
            {
                if (!TalkerSpawnsData.TryGetValue(key, out var placed) || !string.Equals(placed.ConversationFile, file, StringComparison.Ordinal))
                {
                    player.ChatMessage("No " + label + " to remove.");
                    return;
                }
                KillTalkingNpc(placed);
                TalkerSpawnsData.Remove(key);
                SaveTalkerSpawns();
                player.ChatMessage("Removed the " + label + ". Player clues were kept.");
                return;
            }

            if (questClues == null)
            {
                player.ChatMessage("Quest test is disabled. Check the server log.");
                return;
            }
            if (TalkerSpawnsData.ContainsKey(key))
            {
                player.ChatMessage("That NPC name is already in use.");
                return;
            }
            if (!ConversationDataFileExists(file))
                SaveConversation(file, dispatcher ? MakeQuestDispatcherConversation() : MakeQuestWitnessConversation());
            var talker = CreateTalker(name, player.transform.position, player.viewAngles, file);
            if (talker == null || SpawnTalkingNpc(talker, name) == null)
            {
                player.ChatMessage("NPC spawn failed. Check the server log.");
                return;
            }
            TalkerSpawnsData.Add(key, talker);
            SaveTalkerSpawns();
            player.ChatMessage("Placed the " + label + ". Press E to interview.");
        }
        #endregion

        #region Conversations
        class Currency
        {
            [JsonProperty("Item ID")]
            public int ItemId { get; set; } = -932201673;

            [JsonProperty("Skin ID")]
            public ulong SkinId { get; set; } = 0;
        }

        class Response
        {
            [JsonProperty("Message")]
            public string Message { get; set; }

            [JsonProperty("Needs Permission (null = No)")]
            public string Permission { get; set; }

            [JsonProperty("Player Commands")]
            public List<string> PlayerCommands { get; set; } = new List<string>();

            [JsonProperty("Server Commands")]
            public List<string> ServerCommands { get; set; } = new List<string>();

            [JsonProperty("Next Message (null = Close UI)")]
            public uint? NextMessage { get; set; } = null;

            [JsonProperty("Price")]
            public int Price { get; set; } = 0;

            [JsonProperty("Currency")]
            public Currency Currency { get; set; } = new Currency();

            [JsonProperty("Insufficient Funds Message (null = Close UI)")]
            public uint? InsufficientFundsMessage { get; set; } = null;

            [JsonProperty("Cooldown")]
            public int Cooldown { get; set; } = 0;

            [JsonProperty("Server Wide Cooldown")]
            public bool gCooldown { get; set; } = false;

            [JsonProperty("Requires Quest Clue", NullValueHandling = NullValueHandling.Ignore)]
            public string NeedsQuestClue { get; set; }

            [JsonProperty("Grant Quest Clue", NullValueHandling = NullValueHandling.Ignore)]
            public string GrantsQuestClue { get; set; }

            [JsonProperty("Hide With Quest Clue", NullValueHandling = NullValueHandling.Ignore)]
            public string HideWithQuestClue { get; set; }

            [JsonProperty("Objective Quest ID", NullValueHandling = NullValueHandling.Ignore)]
            public string ObjectiveQuestId { get; set; }

            [JsonProperty("Objective Step", NullValueHandling = NullValueHandling.Ignore)]
            public int? ObjectiveStep { get; set; }
        }

        class Dialogue
        {
            [JsonProperty("Message")]
            public string Message { get; set; }

            [JsonProperty("Message Display Time (seconds) - Only used if there are no responses")]
            public float MessageDisplayTime { get; set; } = 2f;

            [JsonProperty("Responses")]
            public List<Response> Responses { get; set; } = new List<Response>();
        }

        class ConversationTree : Dictionary<uint, Dialogue> { }

        Dictionary<string, ConversationTree> Conversations = new Dictionary<string, ConversationTree>();

        class ConversationHandler : FacepunchBehaviour
        {
            public NPCTalking NpcTalker { get; private set; } = null;
            public Dictionary<string, InvisibleVendingMachine> VendingMachines { get; private set; } = new Dictionary<string, InvisibleVendingMachine>();

            Dictionary<ulong, BasePlayer> ActiveConversations = new Dictionary<ulong, BasePlayer>();

            private void Awake()
            {
                NpcTalker = GetComponent<NPCTalking>();
            }

            private void OnDestroy()
            {
                List<BasePlayer> list = Facepunch.Pool.Get<List<BasePlayer>>();
                list.AddRange(ActiveConversations.Values);

                foreach (var player in list)
                    EndConversation(player);

                foreach (var vendingMachine in VendingMachines)
                {
                    Instance.VendingMachineConfigurations.Remove(vendingMachine.Value);
                    if (!vendingMachine.Value.IsDestroyed)
                        vendingMachine.Value.Kill();
                }
                VendingMachines.Clear();
                Facepunch.Pool.FreeUnmanaged<BasePlayer>(ref list);
            }

            private void CheckPlayersWalkAway()
            {
                // Entries for players whose BasePlayer was destroyed (e.g. sleeper killed) would
                // throw on player.transform every 0.2s - drop them by key.
                foreach (ulong id in ActiveConversations.Where(kv => kv.Value == null || kv.Value.IsDestroyed).Select(kv => kv.Key).ToList())
                    RemovePlayer(id);

                List<BasePlayer> list = Facepunch.Pool.Get<List<BasePlayer>>();
                list.AddRange(ActiveConversations.Values);
                foreach (var player in list)
                {
                    try
                    {
                        if (NpcTalker == null || NpcTalker.IsDestroyed ||
                            Vector3.Distance(NpcTalker.transform.position, player.transform.position) > Instance.configData.settings.AutoCloseDialogDistance ||
                            !player.IsConnected || player.IsSleeping())
                            EndConversation(player);
                    }
                    catch (Exception ex)
                    {
                        // Never let one bad entry throw on every tick: drop it and move on.
                        RemovePlayer(player.userID);
                        Instance.PrintWarning($"Dropped a broken NPC conversation entry for {player.displayName}: {ex.Message}");
                    }
                }

                if (ActiveConversations.Count == 0)
                    CancelInvoke(CheckPlayersWalkAway);

                Facepunch.Pool.FreeUnmanaged<BasePlayer>(ref list);
            }

            public void AddVendingMachine(string name, InvisibleVendingMachine vendingMachine) => VendingMachines[name] = vendingMachine;

            public void StartConversation(BasePlayer player, bool walaAway = false)
            {
                if (player == null) return;

                // Talking to a second NPC without leaving the first used to leave the player in the
                // first NPC's list while PlayerConversations pointed here. When this conversation
                // ended the entry was removed, and the first NPC's walk-away check then threw
                // KeyNotFoundException every 0.2s until the plugin was reloaded.
                if (Instance.PlayerConversations.TryGetValue(player.userID, out ConversationHandler previous) && previous != null && previous != this)
                    previous.EndConversation(player);

                ActiveConversations[player.userID] = player;
                Instance.PlayerConversations[player.userID] = this;

                if (!walaAway && !IsInvoking(CheckPlayersWalkAway))
                    InvokeRepeating(CheckPlayersWalkAway, 0.2f, 0.2f);
            }

            public void EndConversation(BasePlayer player, bool endConversation = true)
            {
                if (player == null) return;

                CuiHelper.DestroyUi(player, Ui.Overlay.TalkScreen.Panel);

                if (endConversation)
                {
                    // Uses this handler's NPC: the old lookup through PlayerConversations threw
                    // when the entry was missing, *before* the player was removed from this
                    // handler - so the same failure repeated on every walk-away tick.
                    RemovePlayer(player.userID);
                    Instance.EndStudioVoice(NpcTalker, player);
                    Interface.CallHook("OnNpcConversationEnded", NpcTalker, player);
                }
            }

            private void RemovePlayer(ulong userId)
            {
                ActiveConversations.Remove(userId);

                // Only clear the global entry if it points at this NPC - the player may already be
                // talking to someone else.
                if (Instance.PlayerConversations.TryGetValue(userId, out ConversationHandler current) && (current == this || current == null))
                {
                    Instance.questFrames.Remove(userId);
                    Instance.PlayerConversations.Remove(userId);
                }

                if (ActiveConversations.Count == 0)
                    CancelInvoke(CheckPlayersWalkAway);
            }
        }
        #endregion

        #region Cooldowns
        class PlayerCooldowns : Dictionary<ulong, ConversationCooldowns> { }

        class GlobalCooldowns : Dictionary<ulong, ConversationCooldowns> { }

        class ConversationCooldowns : Dictionary<string, MessageCooldowns> { }

        class MessageCooldowns : Dictionary<uint, ResponseCooldowns> { }

        class ResponseCooldowns : Dictionary<int, DateTime> { }
        #endregion

        #region Talker Spawns
        public class TalkerSpawns : Dictionary<string, SavedTalker> { }

        [JsonObject(MemberSerialization.OptIn)]
        public class SavedTalker
        {
            [JsonProperty("Conversation File")]
            public string ConversationFile { get; set; } = "default";

            [JsonProperty("dataFile")]
            private string _ConversationFile { set { ConversationFile = value; } }

            [JsonProperty("Position")]
            public Vector3 Position { get; set; }

            [JsonProperty("position")]
            private Vector3 _Position { set { Position = value; } }

            [JsonProperty("Rotation")]
            public Vector3 Rotation { get; set; }

            [JsonProperty("rotation")]
            private Vector3 _Rotation { set { Rotation = value; } }

            [JsonProperty("Name")]
            public string Name { get; set; }

            [JsonProperty("name")]
            private string _Name { set { Name = value; } }

            [JsonProperty("Kit")]
            public string Kit { get; set; }

            [JsonProperty("NpcUserID")]
            public ulong NpcUserID { get; set; }

            [JsonProperty("CallOnUseNpc")]
            public bool CallOnUseNpc { get; set; }

            [JsonProperty("UseCommand on dialog open closes dialog")]
            public bool useCommandClose { get; set; }

            [JsonProperty("UseCommand on dialog open")]
            public List<string> useCommand { get; set; }

            [JsonProperty("Monument", DefaultValueHandling = DefaultValueHandling.Ignore)]
            public string Monument { get; set; }

            [JsonProperty("monument")]
            private string _Monument { set { Monument = value; } }

            [JsonProperty("Vending Machine Configuration Files")]
            public HashSet<string> VendingMachines { get; set; } = new HashSet<string>();

            [JsonProperty("Umod Marker Manager")]
            public markerInfo UmodMarkersManager { get; set; } = new markerInfo();

            // Optional local displacement for the standard-player audio helper.
            [JsonProperty("Studio Voice Anchor Offset", NullValueHandling = NullValueHandling.Ignore)]
            public Vector3? StudioVoiceAnchorOffset { get; set; }
            public bool StudioDirectVoice { get; set; }

            public HashSet<ulong> Instances { get; set; } = new HashSet<ulong>();
        }

        public class markerInfo
        {
            public bool enabled = false;
            public string displayName { get; set; } = "newNpc";
            public float radius { get; set; } = 0.4f;
            public string colorMarker { get; set; } = "00FFFF";
            public string colorOutline { get; set; } = "00FFFFFF";
        }
        #endregion

        #endregion

        #endregion

        #region Configuration Handling
        private ConfigData configData;

        protected override void LoadConfig()
        {
            Instance = this;

            base.LoadConfig();
            try
            {
                configData = Config.ReadObject<ConfigData>();
                if (configData == null)
                    LoadDefaultConfig();
                UpdateConfigVersion();
            }
            catch
            {
                PrintError("Your configuration file is invalid");
                UpdateConfig();
                return;
            }
            SaveConfig();
        }

        protected override void LoadDefaultConfig() => configData = new ConfigData();

        protected override void SaveConfig() => Config.WriteObject(configData, true);

        private void UpdateConfig()
        {
            PrintWarning("Invalid config file detected! Backing up current and creating new config...");
            var outdatedConfig = Config.ReadObject<object>();
            Config.WriteObject(outdatedConfig, filename: $"{Name}.Backup");
            LoadDefaultConfig();
            PrintWarning("Config update completed!");
        }

        void UpdateConfigVersion() => configData.Version = Version;
        #endregion

        #region Data Handling
        bool DataFileExists(string path)
        {
            return Interface.Oxide.DataFileSystem.ExistsDatafile($"{Name}/{path}");
        }
        bool ConversationDataFileExists(string path) => DataFileExists($"Conversations/{path}");
        bool VendingMachineDataFileExists(string path) => DataFileExists($"VendingMachines/{path}");

        DynamicConfigFile GetDataFile(string path)
        {
            return Interface.Oxide.DataFileSystem.GetFile($"{Name}/{path}");
        }
        DynamicConfigFile GetConversationDataFile(string path) => GetDataFile($"Conversations/{path}");
        DynamicConfigFile GetVendingMachineDataFile(string path) => GetDataFile($"VendingMachines/{path}");

        bool TryLoadConversation(string filename, out ConversationTree data)
        {
            if (ConversationDataFileExists(filename))
            {
                var file = GetConversationDataFile(filename);
                try
                {
                    data = file.ReadObject<ConversationTree>();
                    return true;
                }
                catch (Exception ex)
                {
                    PrintError($"Error reading data from {file.Filename}: ${ex.Message}");
                }
            }
            data = new ConversationTree();
            return false;
        }

        bool TryLoadVendingMachine(string filename, out JObject data)
        {
            if (VendingMachineDataFileExists(filename))
            {
                var file = GetVendingMachineDataFile(filename);
                try
                {
                    data = file.ReadObject<JObject>();
                    return true;
                }
                catch (Exception ex)
                {
                    PrintError($"Error reading data from {file.Filename}: {ex.Message}");
                }
            }

            data = new JObject();
            return false;
        }

        void SaveConversation(string filename, ConversationTree data)
        {
            GetConversationDataFile(filename).WriteObject(data);
            Conversations[filename] = data;
        }

        void SaveVendingMachine(string filename, JObject vendingMachine)
        {
            GetVendingMachineDataFile(filename).WriteObject(vendingMachine);
        }

        ConversationTree GetConversation(string conversationFile)
        {
            ConversationTree conversation = null;
            if (!Conversations.TryGetValue(conversationFile, out conversation))
                return null;
            return conversation;
        }

        JObject GetVendingMachine(string vendingMachineFile)
        {
            JObject data = new JObject();
            if (!TryLoadVendingMachine(vendingMachineFile, out data))
                return null;
            return data;
        }

        void GenerateDefaultConversation()
        {
            ConversationTree conversation = null;

            if (!TryLoadConversation("default", out conversation))
            {
                if (!ConversationDataFileExists("default"))
                {
                    PrintInfo("Generating default conversation...");

                    conversation.Add(0, new Dialogue()
                    {
                        Message = "Welcome to my shop $displayName. How can I help you?",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "I would like to know how you are doing.",
                                NextMessage = 1
                            },
                            new Response()
                            {
                                Message = "I am just saying hi.",
                                NextMessage = 5
                            }
                        }
                    });
                    conversation.Add(1, new Dialogue()
                    {
                        Message = "Im doing good how about you?",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "I am ok today.",
                                NextMessage = 2
                            },
                            new Response()
                            {
                                Message = "i dont know.",
                                NextMessage = 3
                            },
                            new Response()
                            {
                                Message = "Life stinks.",
                                NextMessage = 4
                            }
                        }
                    });
                    conversation.Add(2, new Dialogue()
                    {
                        Message = "That is a nice to hear?",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "I Will talk to you later",
                                NextMessage = 5
                            }
                        }
                    });
                    conversation.Add(3, new Dialogue()
                    {
                        Message = "Sorry to hear that?",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "I guess i will talk to you later.",
                                NextMessage = 5
                            }
                        }
                    });
                    conversation.Add(4, new Dialogue()
                    {
                        Message = "That to bad i hope you day gets better?",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "Thank you i will see you later.",
                                NextMessage = 5
                            }
                        }
                    });
                    conversation.Add(5, new Dialogue()
                    {
                        Message = "Let me know if there's anything I can do to help!"
                    });
                    conversation.Add(6, new Dialogue()
                    {
                        Message = "Go get your ride before someone steals it and please stop by again.",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "See you later."
                            }
                        }
                    });
                    conversation.Add(7, new Dialogue()
                    {
                        Message = "I am sorry you do not have enough scrap.",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "I will come back later."
                            }
                        }
                    });

                    SaveConversation("default", conversation);
                }
            }
            else
                SaveConversation("default", conversation);
        }

        public void GenerateModularCarConversation(string convoName = "modularcar")
        {
            ConversationTree conversation = null;

            if (!TryLoadConversation(convoName, out conversation))
            {
                if (!ConversationDataFileExists(convoName))
                {
                    PrintInfo($"Generating {convoName} conversation...");

                    conversation.Add(0, new Dialogue()
                    {
                        Message = "Welcome to my shop $displayName. How can I help you?",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "I would like to buy a car.",
                                NextMessage = 1
                            },
                            new Response()
                            {
                                Message = "I am just browsing.",
                                NextMessage = 5
                            }
                        }
                    });
                    conversation.Add(1, new Dialogue()
                    {
                        Message = "A ride you say. Which style ride would you like?",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "I would like a small car.",
                                NextMessage = 2
                            },
                            new Response()
                            {
                                Message = "I would like a medium car.",
                                NextMessage = 3
                            },
                            new Response()
                            {
                                Message = "I would like a large car.",
                                NextMessage = 4
                            }
                        }
                    });
                    conversation.Add(2, new Dialogue()
                    {
                        Message = "That is a nice choice. Do you want to buy this ride?",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "Here is my 250 scrap.",
                                PlayerCommands = new List<string>()
                                {
                                    $"{Commands.SpawnVehicle} 1 $npcName"
                                },
                                NextMessage = 6,
                                Price = 250,
                                InsufficientFundsMessage = 7
                            },
                            new Response()
                            {
                                Message = "I changed my mind.",
                                NextMessage = 5
                            }
                        }
                    });
                    conversation.Add(3, new Dialogue()
                    {
                        Message = "That is a nice choice. Do you want to buy this ride?",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "Here is my 350 scrap.",
                                PlayerCommands = new List<string>()
                                {
                                    $"{Commands.SpawnVehicle} 2 $npcName"
                                },
                                NextMessage = 6,
                                Price = 350,
                                InsufficientFundsMessage = 7
                            },
                            new Response()
                            {
                                Message = "I changed my mind.",
                                NextMessage = 5
                            }
                        }
                    });
                    conversation.Add(4, new Dialogue()
                    {
                        Message = "That is a nice choice. Do you want to buy this ride?",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "Here is my 500 scrap.",
                                PlayerCommands = new List<string>()
                                {
                                    $"{Commands.SpawnVehicle} 3 $npcName"
                                },
                                NextMessage = 6,
                                Price = 500,
                                InsufficientFundsMessage = 7
                            },
                            new Response()
                            {
                                Message = "I changed my mind.",
                                NextMessage = 5
                            }
                        }
                    });
                    conversation.Add(5, new Dialogue()
                    {
                        Message = "Let me know if there's anything I can do to help!"
                    });
                    conversation.Add(6, new Dialogue()
                    {
                        Message = "Go get your ride before someone steals it and please stop by again.",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "See you later."
                            }
                        }
                    });
                    conversation.Add(7, new Dialogue()
                    {
                        Message = "I am sorry you do not have enough scrap.",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "I will come back later."
                            }
                        }
                    });

                    SaveConversation(convoName, conversation);
                }
            }
            else
                SaveConversation(convoName, conversation);
        }

        public void GenerateCopterConversation(string convoName = "copterDefault")
        {
            ConversationTree conversation = null;

            if (!TryLoadConversation(convoName, out conversation))
            {
                if (!ConversationDataFileExists(convoName))
                {
                    PrintInfo($"Generating {convoName} conversation...");

                    conversation.Add(0, new Dialogue()
                    {
                        Message = "Welcome to my shop $displayName. How can I help you?",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "I would like to buy a copter.",
                                NextMessage = 1
                            },
                            new Response()
                            {
                                Message = "I am just browsing.",
                                NextMessage = 5
                            }
                        }
                    });
                    conversation.Add(1, new Dialogue()
                    {
                        Message = "A copter you say. Which style copter would you like?",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "I would like a minicopter.",
                                NextMessage = 2
                            },
                            new Response()
                            {
                                Message = "I would like a scrapcopter.",
                                NextMessage = 3
                            },
                            new Response()
                            {
                                Message = "I would like a attackcopter.",
                                NextMessage = 4
                            },
                        }
                    });
                    conversation.Add(2, new Dialogue()
                    {
                        Message = "That is a nice choice. Do you want to buy this minicopter?",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "Here is my 250 scrap.",
                                PlayerCommands = new List<string>()
                                {
                                    $"{Commands.SpawnVehicle} minicopter $npcName"
                                },
                                NextMessage = 6,
                                Price = 250,
                                InsufficientFundsMessage = 7
                            },
                            new Response()
                            {
                                Message = "I changed my mind.",
                                NextMessage = 6
                            }
                        }
                    });
                    conversation.Add(3, new Dialogue()
                    {
                        Message = "That is a nice choice. Do you want to buy this scrapcopter?",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "Here is my 350 scrap.",
                                PlayerCommands = new List<string>()
                                {
                                    $"{Commands.SpawnVehicle} scraptransporthelicopter $npcName"
                                },
                                NextMessage = 6,
                                Price = 350,
                                InsufficientFundsMessage = 7
                            },
                            new Response()
                            {
                                Message = "I changed my mind.",
                                NextMessage = 5
                            }
                        }
                    });
                    conversation.Add(4, new Dialogue() //new
                    {
                        Message = "That is a nice choice. Do you want to buy this attackcopter?",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "Here is my 1000 scrap.",
                                PlayerCommands = new List<string>()
                                {
                                    $"{Commands.SpawnVehicle} attackcopter $npcName"
                                },
                                NextMessage = 6,
                                Price = 1000,
                                InsufficientFundsMessage = 7
                            },
                            new Response()
                            {
                                Message = "I changed my mind.",
                                NextMessage = 5
                            }
                        }
                    });

                    conversation.Add(5, new Dialogue()
                    {
                        Message = "Let me know if there's anything I can do to help!"
                    });
                    conversation.Add(6, new Dialogue()
                    {
                        Message = "Go get your ride before someone steals it and please stop by again.",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "See you later."
                            }
                        }
                    });
                    conversation.Add(7, new Dialogue()
                    {
                        Message = "I am sorry you do not have enough scrap.",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "I will come back later."
                            }
                        }
                    });

                    SaveConversation(convoName, conversation);
                }
            }
            else
                SaveConversation(convoName, conversation);
        }

        public void GenerateSnowMobileConversation(string convoName = "defaultsnowmobile")
        {
            ConversationTree conversation = null;

            if (!TryLoadConversation(convoName, out conversation))
            {
                if (!ConversationDataFileExists(convoName))
                {
                    PrintInfo($"Generating {convoName} conversation...");

                    conversation.Add(0, new Dialogue()
                    {
                        Message = "Welcome to my shop $displayName. How can I help you?",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "I would like to buy a snowmobile.",
                                NextMessage = 1
                            },
                            new Response()
                            {
                                Message = "I am just browsing.",
                                NextMessage = 4
                            }
                        }
                    });
                    conversation.Add(1, new Dialogue()
                    {
                        Message = "A snowmobile you say. Which style snowmobile would you like?",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "I would like a standard.",
                                NextMessage = 2
                            },
                            new Response()
                            {
                                Message = "I would like a Tomaha.",
                                NextMessage = 3
                            },
                        }
                    });
                    conversation.Add(2, new Dialogue()
                    {
                        Message = "That is a nice choice. Do you want to buy this standard snowmobile?",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "Here is my 250 scrap.",
                                PlayerCommands = new List<string>()
                                {
                                    $"{Commands.SpawnVehicle} snow $npcName"
                                },
                                NextMessage = 5,
                                Price = 250,
                                InsufficientFundsMessage = 6
                            },
                            new Response()
                            {
                                Message = "I changed my mind.",
                                NextMessage = 5
                            }
                        }
                    });
                    conversation.Add(3, new Dialogue()
                    {
                        Message = "That is a nice choice. Do you want to buy this Tomaha snowmobile?",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "Here is my 350 scrap.",
                                PlayerCommands = new List<string>()
                                {
                                    $"{Commands.SpawnVehicle} tomaha $npcName"
                                },
                                NextMessage = 5,
                                Price = 350,
                                InsufficientFundsMessage = 6
                            },
                            new Response()
                            {
                                Message = "I changed my mind.",
                                NextMessage = 4
                            }
                        }
                    });

                    conversation.Add(4, new Dialogue()
                    {
                        Message = "Let me know if there's anything I can do to help!"
                    });
                    conversation.Add(5, new Dialogue()
                    {
                        Message = "Go get your ride before someone steals it and please stop by again.",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "See you later."
                            }
                        }
                    });
                    conversation.Add(6, new Dialogue()
                    {
                        Message = "I am sorry you do not have enough scrap.",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "I will come back later."
                            }
                        }
                    });

                    SaveConversation(convoName, conversation);
                }
            }
            else
                SaveConversation(convoName, conversation);
        }

        public void GenerateBoatConversation(string convoName = "defaultboats")
        {
            ConversationTree conversation = null;

            if (!TryLoadConversation(convoName, out conversation))
            {
                if (!ConversationDataFileExists(convoName))
                {
                    PrintInfo($"Generating {convoName} conversation...");

                    conversation.Add(0, new Dialogue()
                    {
                        Message = "Welcome to my shop $displayName. How can I help you?",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "I would like to buy a boat.",
                                NextMessage = 1
                            },
                            new Response()
                            {
                                Message = "I am just browsing.",
                                NextMessage = 4
                            }
                        }
                    });
                    conversation.Add(1, new Dialogue()
                    {
                        Message = "A boat you say. Which style boat would you like?",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "I would like a Rowboat.",
                                NextMessage = 2
                            },
                            new Response()
                            {
                                Message = "I would like a RHIB.",
                                NextMessage = 3
                            },
                            new Response()
                            {
                                Message = "I would like a TugBoat.",
                                NextMessage = 7
                            },
                        }
                    });
                    conversation.Add(2, new Dialogue()
                    {
                        Message = "That is a nice choice. Do you want to buy this roawboat?",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "Here is my 250 scrap.",
                                PlayerCommands = new List<string>()
                                {
                                    $"{Commands.SpawnVehicle} rowboat $npcName"
                                },
                                NextMessage = 5,
                                Price = 250,
                                InsufficientFundsMessage = 6
                            },
                            new Response()
                            {
                                Message = "I changed my mind.",
                                NextMessage = 5
                            }
                        }
                    });
                    conversation.Add(3, new Dialogue()
                    {
                        Message = "That is a nice choice. Do you want to buy this rhib?",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "Here is my 350 scrap.",
                                PlayerCommands = new List<string>()
                                {
                                    $"{Commands.SpawnVehicle} rhib $npcName"
                                },
                                NextMessage = 5,
                                Price = 350,
                                InsufficientFundsMessage = 6
                            },
                            new Response()
                            {
                                Message = "I changed my mind.",
                                NextMessage = 4
                            }
                        }
                    });

                    conversation.Add(4, new Dialogue()
                    {
                        Message = "Let me know if there's anything I can do to help!"
                    });
                    conversation.Add(5, new Dialogue()
                    {
                        Message = "Go get your ride before someone steals it and please stop by again.",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "See you later."
                            }
                        }
                    });

                    conversation.Add(6, new Dialogue()
                    {
                        Message = "I am sorry you do not have enough scrap.",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "I will come back later."
                            }
                        }
                    });

                    conversation.Add(7, new Dialogue()
                    {
                        Message = "That is a nice choice. Do you want to buy this TugBoat?",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "Here is my 500 scrap.",
                                PlayerCommands = new List<string>()
                                {
                                    $"{Commands.SpawnVehicle} tugboat $npcName"
                                },
                                NextMessage = 5,
                                Price = 500,
                                InsufficientFundsMessage = 6
                            },
                            new Response()
                            {
                                Message = "I changed my mind.",
                                NextMessage = 5
                            }
                        }
                    });

                    SaveConversation(convoName, conversation);
                }
            }
            else
                SaveConversation(convoName, conversation);
        }

        public void GenerateBikeConversation(string convoName = "defaultbikes")
        {
            ConversationTree conversation = null;

            if (!TryLoadConversation(convoName, out conversation))
            {
                if (!ConversationDataFileExists(convoName))
                {
                    PrintInfo($"Generating {convoName} conversation...");

                    conversation.Add(0, new Dialogue()
                    {
                        Message = "Welcome to my shop $displayName. How can I help you?",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "I would like to buy a bike.",
                                NextMessage = 1
                            },
                            new Response()
                            {
                                Message = "I am just browsing.",
                                NextMessage = 4
                            }
                        }
                    });
                    conversation.Add(1, new Dialogue()
                    {
                        Message = "A bike you say. Which style bike would you like?",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "I would like a pedal trike.",
                                NextMessage = 2
                            },
                            new Response()
                            {
                                Message = "I would like a motorbike.",
                                NextMessage = 3
                            },
                            new Response()
                            {
                                Message = "I would like a motorbike with sidecar.",
                                NextMessage = 7
                            },
                            new Response()
                            {
                                Message = "I would like a pedal bike.",
                                NextMessage = 8
                            },
                        }
                    });
                    conversation.Add(2, new Dialogue()
                    {
                        Message = "That is a nice choice. Do you want to buy this pedal trike?",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "Here is my 250 scrap.",
                                PlayerCommands = new List<string>()
                                {
                                    $"{Commands.SpawnVehicle} pedaltrike $npcName"
                                },
                                NextMessage = 5,
                                Price = 250,
                                InsufficientFundsMessage = 6
                            },
                            new Response()
                            {
                                Message = "I changed my mind.",
                                NextMessage = 5
                            }
                        }
                    });
                    conversation.Add(3, new Dialogue()
                    {
                        Message = "That is a nice choice. Do you want to buy this motorbike?",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "Here is my 350 scrap.",
                                PlayerCommands = new List<string>()
                                {
                                    $"{Commands.SpawnVehicle} motorbike $npcName"
                                },
                                NextMessage = 5,
                                Price = 350,
                                InsufficientFundsMessage = 6
                            },
                            new Response()
                            {
                                Message = "I changed my mind.",
                                NextMessage = 4
                            }
                        }
                    });

                    conversation.Add(4, new Dialogue()
                    {
                        Message = "Let me know if there's anything I can do to help!"
                    });
                    conversation.Add(5, new Dialogue()
                    {
                        Message = "Go get your ride before someone steals it and please stop by again.",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "See you later."
                            }
                        }
                    });

                    conversation.Add(6, new Dialogue()
                    {
                        Message = "I am sorry you do not have enough scrap.",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "I will come back later."
                            }
                        }
                    });

                    conversation.Add(7, new Dialogue()
                    {
                        Message = "That is a nice choice. Do you want to buy this motorbike with sidecar?",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "Here is my 500 scrap.",
                                PlayerCommands = new List<string>()
                                {
                                    $"{Commands.SpawnVehicle} motorbike_sidecar $npcName"
                                },
                                NextMessage = 5,
                                Price = 500,
                                InsufficientFundsMessage = 6
                            },
                            new Response()
                            {
                                Message = "I changed my mind.",
                                NextMessage = 5
                            }
                        }
                    });

                    conversation.Add(8, new Dialogue()
                    {
                        Message = "That is a nice choice. Do you want to buy this pedal bike?",
                        Responses = new List<Response>()
                        {
                            new Response()
                            {
                                Message = "Here is my 250 scrap.",
                                PlayerCommands = new List<string>()
                                {
                                    $"{Commands.SpawnVehicle} pedalbike $npcName"
                                },
                                NextMessage = 5,
                                Price = 250,
                                InsufficientFundsMessage = 6
                            },
                            new Response()
                            {
                                Message = "I changed my mind.",
                                NextMessage = 5
                            }
                        }
                    });

                    SaveConversation(convoName, conversation);
                }
            }
            else
                SaveConversation(convoName, conversation);
        }

        void LoadData()
        {
            try
            {
                TalkerSpawnsData = Interface.Oxide.DataFileSystem.ReadObject<TalkerSpawns>(Name + "/TalkerSpawns");
            }
            catch
            {
                try // Check if legacy data
                {
                    TalkerSpawnsData = Interface.Oxide.DataFileSystem.ReadObject<KeyValuePair<string, TalkerSpawns>>(Name + "/TalkerSpawns").Value;
                }
                catch
                {
                    PrintWarning("Couldn't load NpcInfo data, Creating new NpcInfo Data save file");
                    TalkerSpawnsData = new TalkerSpawns();
                }
            }

            try
            {
                PlayerCooldownsData = Interface.Oxide.DataFileSystem.ReadObject<PlayerCooldowns>(Name + "/PlayerCooldown");
            }
            catch
            {
                try // Check if legacy data
                {
                    PlayerCooldownsData = Interface.Oxide.DataFileSystem.ReadObject<KeyValuePair<string, PlayerCooldowns>>(Name + "/PlayerCooldown").Value;
                }
                catch
                {
                    PrintWarning("Couldn't load Cooldown data, Creating new Cooldown Data save file");
                    PlayerCooldownsData = new PlayerCooldowns();
                }
            }
            try
            {
                GlobalCooldownsData = Interface.Oxide.DataFileSystem.ReadObject<GlobalCooldowns>(Name + "/GlobalCooldown");
            }
            catch
            {
                PrintWarning("Couldn't load global Cooldown data, Creating new global Cooldown Data save file");
                GlobalCooldownsData = new GlobalCooldowns();
            }
        }

        void SavePlayerCooldowns()
        {
            PlayerCooldownsFile.WriteObject(PlayerCooldownsData);
        }

        void SaveGlobalCooldowns()
        {
            GlobalCooldownsFile.WriteObject(GlobalCooldownsData);
        }

        DateTime? GetCooldown(BasePlayer player, string conversation, uint messageId, int responseIndex)
        {
            if (PlayerCooldownsData.ContainsKey(player.userID) &&
                PlayerCooldownsData[player.userID].ContainsKey(conversation) &&
                PlayerCooldownsData[player.userID][conversation].ContainsKey(messageId) &&
                PlayerCooldownsData[player.userID][conversation][messageId].ContainsKey(responseIndex))
                return PlayerCooldownsData[player.userID][conversation][messageId][responseIndex];

            return null;
        }

        DateTime? GetGlobalCooldown(ulong npcID, string conversation, uint messageId, int responseIndex)
        {
            if (GlobalCooldownsData.ContainsKey(npcID) &&
                GlobalCooldownsData[npcID].ContainsKey(conversation) &&
                GlobalCooldownsData[npcID][conversation].ContainsKey(messageId) &&
                GlobalCooldownsData[npcID][conversation][messageId].ContainsKey(responseIndex))
                return GlobalCooldownsData[npcID][conversation][messageId][responseIndex];

            return null;
        }

        void SetCooldown(BasePlayer player, string conversation, uint messageId, int responseIndex)
        {
            if (Conversations.ContainsKey(conversation) &&
                Conversations[conversation].ContainsKey(messageId) &&
                Conversations[conversation][messageId].Responses.Count > responseIndex)
            {
                var response = Conversations[conversation][messageId].Responses[responseIndex];

                if (response.Cooldown > 0)
                {
                    var cooldown = DateTime.Now.AddSeconds(response.Cooldown);

                    if (!PlayerCooldownsData.ContainsKey(player.userID))
                    {
                        var responeCooldowns = new ResponseCooldowns() { { responseIndex, cooldown } };
                        var messageCooldowns = new MessageCooldowns() { { messageId, responeCooldowns } };
                        PlayerCooldownsData[player.userID] = new ConversationCooldowns() { { conversation, messageCooldowns } };

                    }
                    else
                    {
                        if (!PlayerCooldownsData[player.userID].ContainsKey(conversation))
                        {
                            var responeCooldowns = new ResponseCooldowns() { { responseIndex, cooldown } };
                            var messageCooldowns = new MessageCooldowns() { { messageId, responeCooldowns } };
                            PlayerCooldownsData[player.userID].Add(conversation, messageCooldowns);
                        }

                        if (!PlayerCooldownsData[player.userID][conversation].ContainsKey(messageId))
                            PlayerCooldownsData[player.userID][conversation].Add(messageId, new ResponseCooldowns() { { responseIndex, cooldown } });

                        PlayerCooldownsData[player.userID][conversation][messageId][responseIndex] = cooldown;
                    }
                    SavePlayerCooldowns();

                }
            }
        }

        void SetGlobalCooldown(ulong npcID, string conversation, uint messageId, int responseIndex)
        {
            if (Conversations.ContainsKey(conversation) &&
                Conversations[conversation].ContainsKey(messageId) &&
                Conversations[conversation][messageId].Responses.Count > responseIndex)
            {
                var response = Conversations[conversation][messageId].Responses[responseIndex];

                if (response.Cooldown > 0)
                {
                    var cooldown = DateTime.Now.AddSeconds(response.Cooldown);

                    if (!GlobalCooldownsData.ContainsKey(npcID))
                    {
                        var responeCooldowns = new ResponseCooldowns() { { responseIndex, cooldown } };
                        var messageCooldowns = new MessageCooldowns() { { messageId, responeCooldowns } };
                        GlobalCooldownsData[npcID] = new ConversationCooldowns() { { conversation, messageCooldowns } };

                    }
                    else
                    {
                        if (!GlobalCooldownsData[npcID].ContainsKey(conversation))
                        {
                            var responeCooldowns = new ResponseCooldowns() { { responseIndex, cooldown } };
                            var messageCooldowns = new MessageCooldowns() { { messageId, responeCooldowns } };
                            GlobalCooldownsData[npcID].Add(conversation, messageCooldowns);
                        }

                        if (!GlobalCooldownsData[npcID][conversation].ContainsKey(messageId))
                            GlobalCooldownsData[npcID][conversation].Add(messageId, new ResponseCooldowns() { { responseIndex, cooldown } });

                        GlobalCooldownsData[npcID][conversation][messageId][responseIndex] = cooldown;
                    }
                    SaveGlobalCooldowns();

                }
            }
        }
        void SaveTalkerSpawns()
        {
            TalkerSpawnsFile.WriteObject(TalkerSpawnsData);
        }
        #endregion

        #region NPC Studio
        [ChatCommand("npcstudio")]
        private void StudioCommand(BasePlayer player, string command, string[] args)
        {
            if (!CanUseEditor(player))
            {
                player.ChatMessage("NPC creation is currently available to server staff.");
                return;
            }

            string action = args.Length > 0 ? args[0].ToLowerInvariant() : "";
            string target = args.Length > 1 ? args[1] : "";
            switch (action)
            {
                case "sync":
                case "definitions":
                case "export":
                {
                    var studioArgs = new List<string> { "studio", action == "definitions" ? "list" : action };
                    if (action == "export" && args.Length == 2) studioArgs.Add(target);
                    CommandSpawn(player, Commands.ManageNpc, studioArgs.ToArray());
                    return;
                }
                case "voicehide":
                    player.ChatMessage("Spectator-based hiding did not work. Use /npcstudio voiceanchor <placed NPC name> instead.");
                    return;
                case "directvoice":
                {
                    bool reset = target.Equals("off", StringComparison.OrdinalIgnoreCase);
                    string name = string.Join(" ", args.Skip(reset ? 2 : 1).ToArray());
                    if (!TalkerSpawnsData.TryGetValue(name.ToLowerInvariant(), out var direct) || !IsStudioTalker(direct))
                    {
                        player.ChatMessage("Usage: /npcstudio directvoice <placed NPC name> | /npcstudio directvoice off <placed NPC name>");
                        return;
                    }
                    direct.StudioDirectVoice = !reset;
                    SaveTalkerSpawns();
                    player.ChatMessage("Direct voice " + (reset ? "disabled" : "enabled (experimental)") + ". Reopen the conversation to test.");
                    return;
                }
                case "voiceanchor":
                {
                    bool reset = target.Equals("reset", StringComparison.OrdinalIgnoreCase);
                    string name = string.Join(" ", args.Skip(reset ? 2 : 1).ToArray());
                    if (string.IsNullOrWhiteSpace(name) ||
                        !TalkerSpawnsData.TryGetValue(name.ToLowerInvariant(), out var talker) ||
                        !IsStudioTalker(talker) || !string.IsNullOrEmpty(talker.Monument))
                    {
                        player.ChatMessage("Usage: /npcstudio voiceanchor <placed NPC name> | /npcstudio voiceanchor reset <placed NPC name>. Use /npcstudio list for names. Only individually placed Studio NPCs are supported.");
                        return;
                    }
                    if (reset)
                    {
                        talker.StudioVoiceAnchorOffset = null;
                        SaveTalkerSpawns();
                        player.ChatMessage("Voice anchor reset for " + talker.Name + ". Reopen the dialogue to test.");
                        return;
                    }
                    var npc = talker.Instances.Select(id => FindEntity(id) as NPCTalking)
                        .FirstOrDefault(entity => entity != null && !entity.IsDestroyed);
                    if (npc == null)
                    {
                        player.ChatMessage("NPC must be spawned before setting its voice anchor.");
                        return;
                    }
                    Vector3 delta = player.transform.position - npc.transform.position;
                    if (delta.sqrMagnitude > 36f || delta.sqrMagnitude < 0.25f)
                    {
                        player.ChatMessage("Stand at a concealed point between 0.5 and 6 metres from the NPC, then run the command again.");
                        return;
                    }
                    talker.StudioVoiceAnchorOffset = Quaternion.Inverse(npc.transform.rotation) * delta;
                    SaveTalkerSpawns();
                    player.ChatMessage("Saved voice anchor for " + talker.Name + " (" + delta.magnitude.ToString("F1") + "m away). Close and reopen the dialogue to test visibility and volume.");
                    return;
                }
                case "voicecache":
                    player.ChatMessage("NPC Studio voice cache: " + remoteVoiceCache.Count + " cached / " +
                        RemoteVoiceCacheLimit + " capacity; " + voiceWarmQueue.Count + " queued; " +
                        remoteVoicePending.Count + " downloading.");
                    return;
                case "apply":
                {
                    if (args.Length != 2 || !System.Text.RegularExpressions.Regex.IsMatch(target, @"\A[a-z0-9][a-z0-9-]*\z"))
                    {
                        player.ChatMessage("Usage: /npcstudio apply <definition-id> (sync first). Updates dialogue only; placed NPCs stay where they are.");
                        return;
                    }
                    ExportTalkingConversation(player, target, true);
                    return;
                }
                case "spawn":
                {
                    var definition = GetDefinition(target);
                    if (definition == null || !System.Text.RegularExpressions.Regex.IsMatch(definition.Id, @"\A[a-z0-9][a-z0-9-]*\z"))
                    {
                        player.ChatMessage("Save the NPC on resil.me, then run /npcstudio sync. Copy its spawn command from the bottom of the website editor or run /npcstudio definitions.");
                        return;
                    }
                    string file = "studio-" + definition.Id;
                    string name = args.Length > 2 ? string.Join(" ", args.Skip(2).ToArray()) : definition.Name;
                    if (TalkerSpawnsData.ContainsKey(name.ToLowerInvariant()))
                    {
                        player.ChatMessage("That TalkingNpc name is already in use. Specify another name after the definition ID.");
                        return;
                    }
                    if (!ConversationDataFileExists(file)) ExportTalkingConversation(player, definition.Id);
                    if (ConversationDataFileExists(file))
                        CommandSpawn(player, Commands.ManageNpc, new[] { "add", name, file, "false" });
                    return;
                }
                case "list":
                {
                    var placed = TalkerSpawnsData.Values.Where(IsStudioTalker)
                        .OrderBy(talker => talker.Name, StringComparer.OrdinalIgnoreCase).ToList();
                    int pages = Math.Max(1, (placed.Count + 9) / 10);
                    int page = 1;
                    if ((args.Length > 1 && !int.TryParse(target, out page)) || page < 1 || page > pages)
                    {
                        player.ChatMessage("Usage: /npcstudio list <page 1–" + pages + ">.");
                        return;
                    }
                    player.ChatMessage(placed.Count == 0 ? "No placed Studio NPCs." :
                        "Placed Studio NPCs (" + placed.Count + ") | Page " + page + "/" + pages + "\n" +
                        string.Join("\n", placed.Skip((page - 1) * 10).Take(10)
                            .Select(talker => talker.Name + " | " + talker.ConversationFile).ToArray()));
                    return;
                }
                case "inspect":
                case "kill":
                case "remove":
                {
                    bool aimed = args.Length == 1;
                    SavedTalker talker;
                    if (aimed)
                        talker = FindAimedStudioTalker(player);
                    else
                        TalkerSpawnsData.TryGetValue(string.Join(" ", args.Skip(1).ToArray()).ToLowerInvariant(), out talker);

                    if (!IsStudioTalker(talker))
                    {
                        player.ChatMessage("Look at a Studio NPC within 3 metres or specify its TalkingNpc name.");
                        return;
                    }
                    if (action == "inspect")
                    {
                        player.ChatMessage(talker.Name + " | " + talker.ConversationFile +
                            "\nPosition: " + GetTalkerWorldPosition(talker).ToString("F1") +
                            " | Active instances: " + talker.Instances.Count);
                        return;
                    }
                    if (aimed && !string.IsNullOrEmpty(talker.Monument))
                    {
                        player.ChatMessage("Removing a monument spawn affects all its instances. Use /npcstudio remove " + talker.Name + " to confirm.");
                        return;
                    }
                    CommandSpawn(player, Commands.ManageNpc, new[] { "remove", talker.Name });
                    return;
                }
                default:
                    player.ChatMessage("Save on resil.me, then run /npcstudio sync. Stand where the NPC should go, face its direction, and use the spawn command shown on the site.\n/npcstudio definitions lists saved IDs. /npcstudio list lists placed NPCs.\n/npcstudio inspect [name] | kill [name] | remove [name] | export <id> | apply <id> | voicecache | voiceanchor <name> | directvoice <name>\nEdit existing conversations with /talking_npc.");
                    return;
            }
        }

        private static bool IsStudioTalker(SavedTalker talker) =>
            talker?.ConversationFile != null && talker.ConversationFile.StartsWith("studio-", StringComparison.Ordinal);

        private SavedTalker FindAimedStudioTalker(BasePlayer player)
        {
            if (!Physics.Raycast(player.eyes.HeadRay(), out var hit, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return null;

            var npc = hit.collider.GetComponentInParent<NPCTalking>();
            if (npc == null || string.IsNullOrEmpty(npc.displayName) ||
                !TalkerSpawnsData.TryGetValue(npc.displayName.ToLowerInvariant(), out var talker))
                return null;

            return talker.Instances.Any(id => FindEntity(id) == npc) ? talker : null;
        }

        private DefinitionFile definitions = new DefinitionFile();
        private const string DefinitionFileName = "TalkingNpc/Studio/Definitions";
        private bool syncInProgress;
        private readonly Dictionary<string, List<string>> voiceClips = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, List<string>> remoteVoiceCache = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        // Uploaded clips are immutable by ID. Warm a bounded cache outside player interaction.
        private const int RemoteVoiceCacheLimit = 256;
        private readonly LinkedList<string> remoteVoiceLru = new LinkedList<string>();
        private readonly Dictionary<string, List<Action<List<string>>>> remoteVoicePending =
            new Dictionary<string, List<Action<List<string>>>>(StringComparer.OrdinalIgnoreCase);
        private readonly Queue<string> voiceWarmQueue = new Queue<string>();
        private bool voiceWarmRunning;
        private bool voiceUnloading;
        private const float StudioSpeakerStartupDelay = 0.5f;

        private int studioVoiceGeneration;
        private readonly Dictionary<ulong, int> playbackGeneration = new Dictionary<ulong, int>();
        private const string VoiceDataFile = "TalkingNpc/Studio/VoiceClips";
        private const int MaxVoiceFrames = 1500; // Preserve compatibility with existing native recordings.
        private const int MaxGeneratedVoicePackets = 301;

        private void LoadVoiceClips()
        {
            try
            {
                var loaded = Interface.Oxide.DataFileSystem.ReadObject<Dictionary<string, List<string>>>(VoiceDataFile);
                voiceClips.Clear();
                if (loaded != null)
                    foreach (var entry in loaded)
                        if (!string.IsNullOrWhiteSpace(entry.Key) && entry.Value != null && entry.Value.Count <= MaxVoiceFrames)
                            voiceClips[entry.Key] = entry.Value;
            }
            catch (Exception ex) { PrintWarning("Could not load recorded voice clips: " + ex.Message); }
        }

        private const string StudioSpeakerPrefab = "assets/prefabs/player/player.prefab";
        private readonly HashSet<ulong> studioOwnedSpeakers = new HashSet<ulong>();
        private readonly Dictionary<ulong, BasePlayer> studioSpeakers = new Dictionary<ulong, BasePlayer>();
        // Case 004 keeps one voice entity per active listener, not per question.
        private readonly Dictionary<ulong, BaseEntity> studioSpeakerSources = new Dictionary<ulong, BaseEntity>();
        private readonly Dictionary<ulong, float> studioSpeakerReadyAt = new Dictionary<ulong, float>();
        private readonly Dictionary<ulong, ushort> studioSpeakerFrame = new Dictionary<ulong, ushort>();

        private void RemoveStudioSpeaker(ulong listenerId)
        {
            scenePackets.Remove(listenerId);
            studioSpeakerSources.Remove(listenerId);
            studioSpeakerReadyAt.Remove(listenerId);
            studioSpeakerFrame.Remove(listenerId);
            bool owned = studioOwnedSpeakers.Remove(listenerId);
            if (!studioSpeakers.TryGetValue(listenerId, out var speaker)) return;
            studioSpeakers.Remove(listenerId);
            if (owned && speaker != null && !speaker.IsDestroyed) speaker.Kill();
        }

        private void StopVoice(BasePlayer listener, bool keepSpeaker = false)
        {
            if (listener == null) return;
            playbackGeneration[listener.userID] = unchecked(++studioVoiceGeneration);
            if (!keepSpeaker) RemoveStudioSpeaker(listener.userID);
        }

        private BasePlayer GetStudioSpeaker(BasePlayer listener, BaseEntity source, bool reuse, float startupDelay)
        {
            if (listener == null || !listener.IsConnected || source == null || source.IsDestroyed) return null;
            var listenerId = listener.userID;
            if (reuse && studioSpeakers.TryGetValue(listenerId, out var existing) &&
                existing != null && !existing.IsDestroyed && existing.net != null &&
                studioSpeakerSources.TryGetValue(listenerId, out var previousSource) && previousSource == source &&
                studioSpeakerReadyAt.ContainsKey(listenerId)) return existing;
            RemoveStudioSpeaker(listenerId);
            // Preserve the proven voice-capable player prefab and its networking.
            // Use the saved local anchor if configured, otherwise the previous 3m offset.
            Vector3 speakerPosition = source.transform.position - Vector3.up * 3f;
            var sourcePlayer = source as BasePlayer;
            if (sourcePlayer != null && sourcePlayer != listener && !string.IsNullOrEmpty(sourcePlayer.displayName) &&
                TalkerSpawnsData.TryGetValue(sourcePlayer.displayName.ToLowerInvariant(), out var direct) &&
                IsStudioTalker(direct) && direct.StudioDirectVoice)
            {
                // Direct mode sends voice to the existing NPC; never kill or modify that NPC on cleanup.
                studioSpeakers[listenerId] = sourcePlayer;
                studioSpeakerSources[listenerId] = source;
                studioSpeakerReadyAt[listenerId] = UnityEngine.Time.realtimeSinceStartup;
                studioSpeakerFrame[listenerId] = 0;
                return sourcePlayer;
            }
            if (sourcePlayer != null && sourcePlayer != listener && !string.IsNullOrEmpty(sourcePlayer.displayName) &&
                TalkerSpawnsData.TryGetValue(sourcePlayer.displayName.ToLowerInvariant(), out var saved) &&
                IsStudioTalker(saved) && string.IsNullOrEmpty(saved.Monument) &&
                saved.StudioVoiceAnchorOffset.HasValue)
            {
                var offset = saved.StudioVoiceAnchorOffset.Value;
                if (offset.sqrMagnitude >= 0.25f && offset.sqrMagnitude <= 36f)
                    speakerPosition = source.transform.position + source.transform.rotation * offset;
            }
            var speaker = GameManager.server.CreateEntity(StudioSpeakerPrefab,
                speakerPosition, source.transform.rotation) as BasePlayer;
            if (speaker == null) return null;
            try
            {
                speaker.enableSaving = false;
                speaker.Spawn();
                speaker.enableSaving = false;
                speaker.currentTeam = ulong.MaxValue;
                // Match the visible outfit if a helper is exposed by a floor or wall.
                try
                {
                    if (sourcePlayer != null && sourcePlayer.inventory?.containerWear != null)
                    {
                        var outfit = sourcePlayer.inventory.containerWear.itemList
                            .Select(item => new Equipment { Shortname = item.info.shortname, SkinId = item.skin }).ToList();
                        Dress(speaker, outfit);
                    }
                }
                catch (Exception ex) { PrintWarning("Voice helper outfit could not be copied: " + ex.Message); }
                studioOwnedSpeakers.Add(listenerId);
                studioSpeakers[listenerId] = speaker;
                studioSpeakerSources[listenerId] = source;
                studioSpeakerReadyAt[listenerId] = UnityEngine.Time.realtimeSinceStartup + startupDelay;
                studioSpeakerFrame[listenerId] = 0;
                return speaker;
            }
            catch (Exception ex)
            {
                RemoveStudioSpeaker(listenerId);
                if (speaker != null && !speaker.IsDestroyed) speaker.Kill();
                PrintWarning("Studio voice source failed to spawn: " + ex.Message);
                return null;
            }
        }

        private readonly Dictionary<ulong, BasePlayer> talkingSources = new Dictionary<ulong, BasePlayer>();

        private void ExportTalkingConversation(BasePlayer player, string id, bool replaceExisting = false)
        {
            var definition = GetDefinition(id);
            if (definition == null || !System.Text.RegularExpressions.Regex.IsMatch(definition.Id, @"\A[a-z0-9][a-z0-9-]*\z"))
            {
                player.ChatMessage("Choose a definition ID from /talking_npc studio list.");
                return;
            }
            string filename = "studio-" + definition.Id;
            string path = "TalkingNpc/Conversations/" + filename;
            var files = Interface.Oxide.DataFileSystem;
            if (files.ExistsDatafile(path) && !replaceExisting)
            {
                player.ChatMessage("Conversation already exists: " + filename);
                return;
            }
            var nodes = new List<DialogueNode>(definition.Dialogue);
            var start = nodes.Find(n => n.Id == "start");
            if (start == null) { player.ChatMessage("Conversation needs a start node."); return; }
            nodes.Remove(start);
            nodes.Insert(0, start);
            var tree = new JObject();
            foreach (var node in nodes)
            {
                var replies = new JArray();
                foreach (var choice in node.Choices)
                {
                    int next = nodes.FindIndex(n => n.Id == choice.Next);
                    replies.Add(new JObject {
                        ["Message"] = choice.Text,
                        ["Next Message (null = Close UI)"] = next < 0 ? JValue.CreateNull() : new JValue(next),
                        ["Requires Quest Clue"] = choice.RequiresClue,
                        ["Grant Quest Clue"] = choice.GrantsClue,
                        ["Hide With Quest Clue"] = choice.HideWithClue,
                        ["Objective Quest ID"] = choice.QuestId,
                        ["Objective Step"] = choice.QuestStep.HasValue ? new JValue(choice.QuestStep.Value) : JValue.CreateNull()
                    });
                }
                tree[nodes.IndexOf(node).ToString()] = new JObject {
                    ["Message"] = node.Text,
                    ["Responses"] = replies,
                    ["Message Display Time (seconds) - Only used if there are no responses"] = 2f
                };
            }
            if (replaceExisting)
            {
                // Convert and validate before touching the current conversation. Do not respawn NPCs.
                var updated = tree.ToObject<ConversationTree>();
                if (updated == null || updated.Count != nodes.Count || !updated.ContainsKey(0))
                {
                    player.ChatMessage("Unable to build the updated conversation.");
                    return;
                }
                // End only conversations on instances which use this definition, before changing node indices.
                foreach (var entry in PlayerConversations.ToArray())
                {
                    var handler = entry.Value;
                    var npc = handler?.NpcTalker;
                    if (npc == null || string.IsNullOrEmpty(npc.displayName)) continue;
                    SavedTalker talker;
                    if (!TalkerSpawnsData.TryGetValue(npc.displayName.ToLowerInvariant(), out talker) ||
                        !string.Equals(talker.ConversationFile, filename, StringComparison.Ordinal)) continue;
                    var listener = BasePlayer.FindByID(entry.Key);
                    if (listener != null) handler.EndConversation(listener);
                }
                SaveConversation(filename, updated);
                player.ChatMessage("Updated dialogue for " + definition.Name + " (" + filename + "). Existing placement and clothing unchanged.");
                return;
            }
            files.WriteObject(path, tree);
            player.ChatMessage("Created " + filename + ". Place with /npcstudio spawn " + definition.Id + " [name]");
        }

        private NpcDefinition TalkingDefinition(string file)
        {
            return file != null && file.StartsWith("studio-", StringComparison.Ordinal) ?
                GetDefinition(file.Substring(7)) : null;
        }

        private void ApplyStudioOutfit(BasePlayer source, string file)
        {
            var definition = TalkingDefinition(file);
            if (source != null && definition != null) Dress(source, definition.Clothing);
        }

        private void PlayStudioLine(BasePlayer listener, BasePlayer source, string file, uint index, string text)
        {
            if (listener == null || source == null) return;
            var definition = TalkingDefinition(file);
            if (definition == null) return;
            talkingSources[listener.userID] = source;
            var nodes = definition.Dialogue;
            DialogueNode node = null;
            if (index == 0) node = nodes.Find(n => n.Id == "start");
            else
            {
                uint position = 0;
                foreach (var candidate in nodes)
                {
                    if (candidate.Id == "start") continue;
                    if (++position == index) { node = candidate; break; }
                }
            }
            // Only these four recorded interviews opt into the persistent helper.
            PlayNodeVoice(listener, source, node != null && node.Text == text ? node : null,
                IsCase004Interview(file));
        }

        private void EndStudioVoice(NPCTalking source, BasePlayer listener)
        {
            BasePlayer active;
            if (listener == null || !talkingSources.TryGetValue(listener.userID, out active) || active != source) return;
            talkingSources.Remove(listener.userID);
            StopVoice(listener);
        }

        private static string StudioRemoteClipId(string reference)
        {
            const string prefix = "/api/devtools/npcs/audio/";
            if (string.IsNullOrWhiteSpace(reference)) return null;
            reference = reference.Trim();
            if (!reference.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return null;
            var id = reference.Substring(prefix.Length).ToLowerInvariant();
            return id.StartsWith("voice-", StringComparison.OrdinalIgnoreCase) && id.Length <= 120 &&
                System.Text.RegularExpressions.Regex.IsMatch(id, "^[A-Za-z0-9_-]+$") ? id : null;
        }

        private bool TryGetRemoteVoice(string id, out List<string> frames)
        {
            if (!remoteVoiceCache.TryGetValue(id, out frames)) return false;
            remoteVoiceLru.Remove(id);
            remoteVoiceLru.AddLast(id);
            return true;
        }

        private void CacheRemoteVoice(string id, List<string> frames)
        {
            if (remoteVoiceCache.ContainsKey(id))
            {
                remoteVoiceCache.Remove(id);
                remoteVoiceLru.Remove(id);
            }
            while (remoteVoiceCache.Count >= RemoteVoiceCacheLimit && remoteVoiceLru.First != null)
            {
                remoteVoiceCache.Remove(remoteVoiceLru.First.Value);
                remoteVoiceLru.RemoveFirst();
            }
            remoteVoiceCache[id] = frames;
            remoteVoiceLru.AddLast(id);
        }

        private void FetchRemoteVoice(string clipId, Action<List<string>> completed)
        {
            if (voiceUnloading) return;
            List<string> cached;
            if (TryGetRemoteVoice(clipId, out cached)) { completed(cached); return; }
            List<Action<List<string>>> pending;
            if (remoteVoicePending.TryGetValue(clipId, out pending))
            {
                pending.Add(completed);
                return;
            }
            if (string.IsNullOrWhiteSpace(configData.settings.StudioRuntimeToken) ||
                configData.settings.StudioRuntimeToken.Length < 32) { completed(null); return; }
            remoteVoicePending[clipId] = new List<Action<List<string>>> { completed };
            var headers = new Dictionary<string, string> { { "Authorization", "Bearer " + configData.settings.StudioRuntimeToken } };
            var url = "https://resil.me/api/devtools/npcs/runtime/audio/" + clipId + "/frames";
            webrequest.Enqueue(url, null, (code, response) =>
            {
                if (voiceUnloading) return;
                List<string> decoded = null;
                try
                {
                    if (code != 200 || string.IsNullOrWhiteSpace(response) || response.Length > 3000000)
                        throw new Exception("HTTP " + code + " or invalid response size");
                    var payload = JObject.Parse(response);
                    if ((int?)payload["version"] != 1 || (string)payload["codec"] != "steam-opus" ||
                        (int?)payload["sampleRate"] != 24000 || (int?)payload["frameDurationMs"] != 100)
                        throw new Exception("unsupported voice format");
                    var packets = payload["frames"] as JArray;
                    if (packets == null || packets.Count == 0 || packets.Count > MaxGeneratedVoicePackets)
                        throw new Exception("invalid packet count");
                    var valid = new List<string>(packets.Count);
                    foreach (var packet in packets)
                    {
                        var encoded = (string)packet;
                        if (string.IsNullOrEmpty(encoded) || encoded.Length > 5500)
                            throw new Exception("invalid packet encoding");
                        var bytes = Convert.FromBase64String(encoded);
                        if (bytes.Length == 0 || bytes.Length > 4096 || !SetGeneratedVoiceIdentity(bytes, 0UL))
                            throw new Exception("invalid generated voice packet");
                        valid.Add(encoded);
                    }
                    CacheRemoteVoice(clipId, valid);
                    decoded = valid;
                }
                catch (Exception ex) { PrintWarning("NPC voice unavailable for " + clipId + ": " + ex.Message); }
                List<Action<List<string>>> callbacks;
                if (!remoteVoicePending.TryGetValue(clipId, out callbacks)) return;
                remoteVoicePending.Remove(clipId);
                foreach (var callback in callbacks)
                {
                    try { callback(decoded); }
                    catch (Exception ex) { PrintWarning("NPC voice callback failed: " + ex.Message); }
                }
            }, this, Oxide.Core.Libraries.RequestMethod.GET, headers);
        }

        private void WarmStudioVoiceCache()
        {
            if (voiceUnloading || string.IsNullOrWhiteSpace(configData.settings.StudioRuntimeToken) ||
                configData.settings.StudioRuntimeToken.Length < 32) return;
            var placed = new HashSet<string>(TalkerSpawnsData.Values.Where(IsStudioTalker)
                .Select(talker => talker.ConversationFile.Substring(7)), StringComparer.OrdinalIgnoreCase);
            var ids = definitions.Npcs.OrderByDescending(npc => placed.Contains(npc.Id))
                .SelectMany(npc => npc.Dialogue).Select(node => StudioRemoteClipId(node.Audio))
                .Where(id => id != null).Distinct(StringComparer.OrdinalIgnoreCase).Take(RemoteVoiceCacheLimit).ToArray();
            voiceWarmQueue.Clear();
            foreach (var id in ids)
            {
                List<string> cached;
                if (!TryGetRemoteVoice(id, out cached)) voiceWarmQueue.Enqueue(id);
            }
            if (voiceWarmQueue.Count > 0)
                Puts("NPC Studio voice cache: preloading " + voiceWarmQueue.Count + " clips.");
            PumpStudioVoiceCache();
        }

        private void PumpStudioVoiceCache()
        {
            if (voiceUnloading || voiceWarmRunning) return;
            while (voiceWarmQueue.Count > 0)
            {
                var id = voiceWarmQueue.Dequeue();
                if (remoteVoiceCache.ContainsKey(id)) continue;
                voiceWarmRunning = true;
                FetchRemoteVoice(id, frames =>
                {
                    voiceWarmRunning = false;
                    // One background fetch at a time; allow gameplay to proceed between requests.
                    if (!voiceUnloading) timer.Once(0.15f, PumpStudioVoiceCache);
                });
                return;
            }
            Puts("NPC Studio voice preload finished: " + remoteVoiceCache.Count + " clips cached.");
        }

        private void PlayNodeVoice(BasePlayer listener, BaseEntity source, DialogueNode node, bool interview = false)
        {
            if (listener == null) return;
            var reference = node?.Audio?.Trim();
            bool reuse = interview && node != null && (string.IsNullOrWhiteSpace(reference) || StudioRemoteClipId(reference) != null);
            StopVoice(listener, reuse);
            if (reuse)
                GetStudioSpeaker(listener, source, true, StudioSpeakerStartupDelay);
            // The silent opening node primes the client before the first question is clicked.
            if (node == null || string.IsNullOrWhiteSpace(reference)) return;
            int generation = playbackGeneration[listener.userID];
            if (reference.StartsWith("clip:", StringComparison.OrdinalIgnoreCase))
            {
                var nativeId = reference.Substring(5);
                List<string> nativeFrames;
                if (voiceClips.TryGetValue(nativeId, out nativeFrames))
                    StartVoicePackets(listener, source, nativeFrames, generation);
                return;
            }
            var clipId = StudioRemoteClipId(reference);
            if (clipId == null) return;
            FetchRemoteVoice(clipId, frames =>
            {
                int current;
                BasePlayer activeSource;
                if (frames == null || !playbackGeneration.TryGetValue(listener.userID, out current) || current != generation ||
                    !listener.IsConnected || !talkingSources.TryGetValue(listener.userID, out activeSource) || activeSource != source ||
                    source == null || source.IsDestroyed || source.net == null) return;
                StartVoicePackets(listener, source, frames, generation, generated: true, reuse: reuse);
            });
        }

        private void StartVoicePackets(BasePlayer listener, BaseEntity source, List<string> frames, int generation, bool generated = false, bool reuse = false)
        {
            if (listener == null || source == null || frames == null || frames.Count == 0 || frames.Count > MaxVoiceFrames) return;
            // Decode and validate before scheduling. A corrupt clip must not leave
            // a repeating timer running or produce partial, unpredictable playback.
            var packets = new List<byte[]>(frames.Count);
            try
            {
                foreach (var encoded in frames)
                {
                    if (string.IsNullOrWhiteSpace(encoded) || encoded.Length > 5500) return;
                    var bytes = Convert.FromBase64String(encoded);
                    if (bytes.Length == 0 || bytes.Length > 4096) return;
                    if (generated && !SetGeneratedVoiceIdentity(bytes, listener.userID)) return;
                    packets.Add(bytes);
                }
            }
            catch (FormatException ex)
            {
                PrintWarning("NPC voice clip has invalid packet encoding: " + ex.Message);
                return;
            }
            int activeGeneration;
            if (!playbackGeneration.TryGetValue(listener.userID, out activeGeneration) || activeGeneration != generation ||
                !listener.IsConnected || source.IsDestroyed || !talkingSources.ContainsKey(listener.userID)) return;
            var speaker = GetStudioSpeaker(listener, source, reuse, generated ? StudioSpeakerStartupDelay : 1f);
            if (speaker == null) return;
            var remaining = Mathf.Max(0f, studioSpeakerReadyAt[listener.userID] - UnityEngine.Time.realtimeSinceStartup);
            // A warmed interview helper is already instantiated on the client.
            // Cold helpers still get the original initialization grace period.
            if (reuse && remaining <= 0f)
                StreamStudioVoice(listener, source, speaker, packets, generation, reuse);
            else
                timer.Once(Mathf.Max(0.01f, remaining), () => StreamStudioVoice(listener, source, speaker, packets, generation, reuse));
        }

        private bool IsCurrentStudioVoice(BasePlayer listener, BaseEntity source, BasePlayer speaker, int generation)
        {
            return listener != null && listener.IsConnected &&
                playbackGeneration.TryGetValue(listener.userID, out var current) && current == generation &&
                talkingSources.TryGetValue(listener.userID, out var activeSource) && activeSource == source &&
                source != null && !source.IsDestroyed && speaker != null && !speaker.IsDestroyed && speaker.net != null &&
                studioSpeakers.TryGetValue(listener.userID, out var activeSpeaker) && activeSpeaker == speaker;
        }

        private void StreamStudioVoice(BasePlayer listener, BaseEntity source, BasePlayer speaker,
            List<byte[]> packets, int generation, bool reuse)
        {
            if (!IsCurrentStudioVoice(listener, source, speaker, generation)) return;
            int index = 0;
            Oxide.Plugins.Timer playbackTimer = null;
            Action sendNext = () =>
            {
                if (!IsCurrentStudioVoice(listener, source, speaker, generation))
                {
                    if (playbackTimer != null) playbackTimer.Destroy();
                    // An old timer must never destroy a helper reused by a newer question.
                    if (listener != null && playbackGeneration.TryGetValue(listener.userID, out var current) && current == generation &&
                        studioSpeakers.TryGetValue(listener.userID, out var active) && active == speaker)
                        RemoveStudioSpeaker(listener.userID);
                    return;
                }
                if (index >= packets.Count) return;
                try
                {
                    var packet = packets[index++];
                    if (reuse)
                    {
                        // Keep Opus frame sequence numbers continuous on the same voice entity.
                        ushort sequence = studioSpeakerFrame[listener.userID];
                        if (!RebaseStudioVoicePacket(packet, listener.userID, ref sequence))
                            throw new Exception("Invalid interview voice frame");
                        studioSpeakerFrame[listener.userID] = sequence;
                    }
                    var writer = Network.Net.sv.StartWrite();
                    writer.PacketID(Network.Message.Type.VoiceData);
                    writer.EntityID(speaker.net.ID);
                    writer.BytesWithSize(packet);
                    writer.Send(new Network.SendInfo(listener.Connection) { priority = Network.Priority.Immediate });
                    if (index == packets.Count && !reuse)
                        timer.Once(1f, () =>
                        {
                            if (playbackGeneration.TryGetValue(listener.userID, out var current) && current == generation &&
                                studioSpeakers.TryGetValue(listener.userID, out var active) && active == speaker)
                                RemoveStudioSpeaker(listener.userID);
                        });
                }
                catch (Exception ex)
                {
                    StopVoice(listener);
                    if (playbackTimer != null) playbackTimer.Destroy();
                    PrintWarning("NPC voice playback failed: " + ex.Message);
                }
            };
            if (reuse)
            {
                // Send the first packet now; subsequent packets retain the proven 100ms cadence.
                sendNext();
                if (packets.Count > 1 && IsCurrentStudioVoice(listener, source, speaker, generation))
                    playbackTimer = timer.Repeat(0.1f, packets.Count - 1, sendNext);
            }
            else playbackTimer = timer.Repeat(0.1f, packets.Count, sendNext);
        }

        private static bool RebaseStudioVoicePacket(byte[] packet, ulong steamId, ref ushort sequence)
        {
            if (packet == null || packet.Length < 23 || packet[8] != 11 || packet[11] != 6 ||
                (packet[12] | packet[13] << 8) != packet.Length - 18) return false;
            int end = packet.Length - 4;
            int offset = 14;
            while (offset < end)
            {
                if (offset + 4 > end) return false;
                int size = packet[offset] | packet[offset + 1] << 8;
                if (size < 1 || offset + 4 + size > end) return false;
                packet[offset + 2] = (byte)(sequence & 0xff);
                packet[offset + 3] = (byte)(sequence >> 8);
                sequence = unchecked((ushort)(sequence + 1));
                offset += 4 + size;
            }
            return offset == end && SetGeneratedVoiceIdentity(packet, steamId);
        }

        // Generated clips use the recipient's Steam identity inside the codec payload,
        // as in the audible diagnostic. The outer Rust packet still identifies the NPC.
        private static bool SetGeneratedVoiceIdentity(byte[] packet, ulong steamId)
        {
            if (packet.Length < 23 || packet[8] != 11 || packet[11] != 6 ||
                (packet[12] | packet[13] << 8) != packet.Length - 18) return false;

            for (int i = 0; i < 8; i++) packet[i] = (byte)((steamId >> (8 * i)) & 0xff);
            int checksumOffset = packet.Length - 4;
            uint crc = 0xffffffffu;
            for (int i = 0; i < checksumOffset; i++)
            {
                crc ^= packet[i];
                for (int bit = 0; bit < 8; bit++)
                    crc = (crc >> 1) ^ ((crc & 1u) != 0 ? 0xedb88320u : 0u);
            }
            crc ^= 0xffffffffu;
            for (int i = 0; i < 4; i++) packet[checksumOffset + i] = (byte)((crc >> (8 * i)) & 0xff);
            return true;
        }

        private class Equipment
        {
            public string Shortname;
            public ulong SkinId;
        }

        private class DefinitionFile
        {
            public int SchemaVersion = 1;
            public List<NpcDefinition> Npcs = new List<NpcDefinition>();
            public List<PublishedQuest> Quests = new List<PublishedQuest>();
        }

        private class NpcDefinition
        {
            public string Id;
            public string Name;
            public int Revision;
            public string ModelSourceId;
            public float Health = 100f;
            public bool Invulnerable = true;
            public bool Repeatable = true;
            public List<Equipment> Clothing = new List<Equipment>();
            public string StartNode = "start";
            public List<DialogueNode> Dialogue = new List<DialogueNode>();
        }

        private class DialogueNode
        {
            public string Id;
            public string Text;
            public string Audio;
            public List<DialogueChoice> Choices = new List<DialogueChoice>();
        }

        private class DialogueChoice
        {
            public string Text;
            public string Next;
            public string RequiresClue;
            public string GrantsClue;
            public string HideWithClue;
            public string QuestId;
            public int? QuestStep;
        }

        private NpcDefinition GetDefinition(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            return definitions.Npcs.Find(n => string.Equals(n.Id, id, StringComparison.OrdinalIgnoreCase));
        }

        private bool ReloadDefinitions(out string message)
        {
            try
            {
                var incoming = Interface.Oxide.DataFileSystem.ReadObject<DefinitionFile>(DefinitionFileName);
                if (incoming == null || incoming.SchemaVersion != 1 || incoming.Npcs == null)
                {
                    message = "Invalid definitions file or unsupported schema version.";
                    return false;
                }
                string validationMessage;
                if (!ValidateDefinitions(incoming, out validationMessage))
                {
                    message = validationMessage;
                    return false;
                }
                definitions = incoming;
                message = "Imported " + definitions.Npcs.Count + " NPC definitions.";
                return true;
            }
            catch (Exception ex)
            {
                message = "Could not read definitions: " + ex.Message;
                return false;
            }
        }

        private bool ValidateDefinitions(DefinitionFile incoming, out string message)
        {
            if (incoming == null || incoming.SchemaVersion != 1 || incoming.Npcs == null)
            {
                message = "Invalid definitions file or unsupported schema version.";
                return false;
            }
                if (incoming.Npcs.Count > 1000)
                {
                    message = "Too many NPC definitions.";
                    return false;
                }
                var quests = new Dictionary<string, int>(StringComparer.Ordinal);
                if (incoming.Quests == null || incoming.Quests.Count > 1000)
                {
                    message = "Invalid quest catalog.";
                    return false;
                }
                var inspections = new HashSet<string>(StringComparer.Ordinal);
                foreach (var quest in incoming.Quests)
                {
                    if (quest == null || string.IsNullOrEmpty(quest.Id) ||
                        !System.Text.RegularExpressions.Regex.IsMatch(quest.Id, @"\A[a-z0-9][a-z0-9-]{0,59}\z") ||
                        quests.ContainsKey(quest.Id) || string.IsNullOrWhiteSpace(quest.Title) || quest.Title.Length > 100 ||
                        quest.Objectives == null || quest.Objectives.Count == 0 || quest.Objectives.Count > 24 ||
                        quest.Objectives.Any(title => string.IsNullOrWhiteSpace(title) || title.Length > 100))
                    {
                        message = "Invalid or duplicate published quest.";
                        return false;
                    }
                    if (quest.Inspections == null || quest.Inspections.Any(search => search == null ||
                        search.Step < 1 || search.Step >= quest.Objectives.Count ||
                        string.IsNullOrWhiteSpace(search.Discovery) || search.Discovery.Length > 240 ||
                        !inspections.Add(ObjectiveProgressId(quest.Id, search.Step))))
                    {
                        message = "Invalid container-search objective in " + quest.Title;
                        return false;
                    }
                    quests.Add(quest.Id, quest.Objectives.Count);
                }
                var bound = new HashSet<string>(StringComparer.Ordinal);
                var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var npc in incoming.Npcs)
                {
                    if (npc == null || string.IsNullOrWhiteSpace(npc.Id) || !ids.Add(npc.Id) ||
                        npc.Health < 1f || float.IsNaN(npc.Health) || float.IsInfinity(npc.Health) ||
                        string.IsNullOrWhiteSpace(npc.Name) || npc.Dialogue == null || npc.Dialogue.Count == 0 || npc.Dialogue.Count > 128 || npc.Clothing == null)
                    {
                        message = "Invalid NPC: missing/duplicate ID, name, clothing, or dialogue.";
                        return false;
                    }
                    if (npc.Clothing.Count > 32)
                    {
                        message = "Too many equipment entries in " + npc.Id;
                        return false;
                    }
                    foreach (var item in npc.Clothing)
                    {
                        if (item == null || string.IsNullOrWhiteSpace(item.Shortname) ||
                            item.Shortname.Length > 100)
                        {
                            message = "Invalid equipment entry in " + npc.Id;
                            return false;
                        }
                    }
                    var nodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var node in npc.Dialogue)
                        if (node == null || string.IsNullOrWhiteSpace(node.Id) ||
                            string.IsNullOrWhiteSpace(node.Text) || !nodes.Add(node.Id) ||
                            node.Choices == null || node.Choices.Count > 4 || (node.Audio != null && node.Audio.Length > 2048) ||
                            node.Text.Length > 4096 || node.Id.Length > 120)
                        {
                            message = "Invalid dialogue node, missing text, or more than four choices in " + npc.Id;
                            return false;
                        }
                    if (npc.Dialogue.Count > 0 && !nodes.Contains(npc.StartNode ?? ""))
                    {
                        message = "Missing start dialogue node for " + npc.Id;
                        return false;
                    }
                    foreach (var node in npc.Dialogue)
                        foreach (var choice in node.Choices)
                            if (choice == null || string.IsNullOrWhiteSpace(choice.Text) ||
                                !IsValidClueId(choice.RequiresClue) || !IsValidClueId(choice.GrantsClue) || !IsValidClueId(choice.HideWithClue) ||
                                (!string.IsNullOrEmpty(choice.RequiresClue) && choice.RequiresClue == choice.HideWithClue) ||
                                (string.IsNullOrEmpty(choice.QuestId) ? choice.QuestStep.HasValue :
                                    !choice.QuestStep.HasValue || choice.QuestStep.Value < 0 ||
                                    !quests.TryGetValue(choice.QuestId, out var count) || choice.QuestStep.Value >= count ||
                                    inspections.Contains(ObjectiveProgressId(choice.QuestId, choice.QuestStep.Value)) ||
                                    !bound.Add(ObjectiveProgressId(choice.QuestId, choice.QuestStep.Value)) ||
                                    !string.IsNullOrEmpty(choice.RequiresClue) || !string.IsNullOrEmpty(choice.GrantsClue) ||
                                    !string.IsNullOrEmpty(choice.HideWithClue)) ||
                                (!string.IsNullOrEmpty(choice.Next) && !nodes.Contains(choice.Next)))
                            {
                                message = "Broken dialogue choice in " + npc.Id + "/" + node.Id;
                                return false;
                            }
                }
            if (bound.Count + inspections.Count != quests.Values.Sum())
            {
                message = "A published quest is missing an NPC objective binding.";
                return false;
            }
            message = "Validated " + incoming.Npcs.Count + " definitions.";
            return true;
        }

        // Explicit remote sync: existing placements are NOT silently respawned.
        // Imported definitions are cached locally for server restart/offline use.
        private void SyncStudio(BasePlayer player, bool applyQuests = false)
        {
            if (syncInProgress)
            {
                if (player != null && player.IsConnected) player.ChatMessage("NPC Studio sync already in progress.");
                return;
            }
            if (string.IsNullOrWhiteSpace(configData.settings.StudioRuntimeToken) || configData.settings.StudioRuntimeToken.Length < 32)
            {
                if (player != null && player.IsConnected) player.ChatMessage("Set StudioRuntimeToken in the TalkingNpc config.");
                return;
            }
            var headers = new Dictionary<string, string> { { "Authorization", "Bearer " + configData.settings.StudioRuntimeToken } };
            syncInProgress = true;
            webrequest.Enqueue("https://resil.me" + "/api/devtools/npcs/runtime?capabilities=quest-inspect-v1", null, (code, body) =>
            {
                syncInProgress = false;
                if (code != 200 || string.IsNullOrEmpty(body))
                {
                    if (player != null && player.IsConnected) player.ChatMessage("NPC Studio sync failed (HTTP " + code + ").");
                    return;
                }
                try
                {
                    if (body.Length > 4000000) throw new Exception("NPC manifest exceeds size limit.");
                    var root = JObject.Parse(body);
                    if ((int?)root["version"] != 1) throw new Exception("Unsupported manifest version");
                    var incoming = new DefinitionFile();
                    if (root["quests"] is JArray published)
                        incoming.Quests = published.ToObject<List<PublishedQuest>>();
                    else if (applyQuests || (definitions.Quests != null && definitions.Quests.Count > 0))
                        throw new Exception("Quest Studio manifest is not available; the existing cache was kept.");
                    var items = root["npcs"] as JArray;
                    if (items == null) throw new Exception("Missing NPC definitions");
                    if (items.Count > 1000) throw new Exception("NPC manifest exceeds 1000 definitions.");
                    if (items.Count == 0 && definitions.Npcs.Count > 0)
                        throw new Exception("Refusing to replace existing definitions with an empty manifest.");
                    foreach (var item in items)
                    {
                        if (item == null || item.Type != JTokenType.Object) throw new Exception("Malformed NPC manifest entry.");
                        var definition = item["definition"] as JObject;
                        if (definition == null) throw new Exception("Manifest contains an NPC without a definition.");
                        var npc = new NpcDefinition();
                        npc.Id = (string)item["id"];
                        npc.Name = (string)item["name"];
                        npc.Revision = (int?)item["revision"] ?? 0;
                        npc.ModelSourceId = (string)definition["modelSourceId"];
                        npc.Invulnerable = !((bool?)definition["killable"] ?? false);
                        npc.Repeatable = (bool?)definition["repeatable"] ?? true;
                        npc.Health = (float?)definition["hp"] ?? 100f;
                        // The editor requires a start node; preserve it as the entry point.
                        npc.StartNode = "start";
                        var clothing = definition["equipment"] as JArray;
                        if (clothing != null) foreach (var piece in clothing)
                        {
                            if (piece == null || piece.Type != JTokenType.Object) throw new Exception("Malformed equipment entry.");
                            var shortname = (string)piece["shortname"];
                            ulong skin;
                            if (string.IsNullOrWhiteSpace(shortname) || !ulong.TryParse((string)piece["skinId"] ?? "0", out skin)) continue;
                            npc.Clothing.Add(new Equipment { Shortname = shortname, SkinId = skin });
                        }
                        var backpack = (string)definition["backpack"];
                        if (backpack == "smallbackpack" || backpack == "largebackpack" || backpack == "kriegbackpack")
                            npc.Clothing.Add(new Equipment { Shortname = backpack });
                        var dialogue = definition["dialogue"] as JArray;
                        if (dialogue != null) foreach (var node in dialogue)
                        {
                            if (node == null || node.Type != JTokenType.Object) throw new Exception("Malformed dialogue node.");
                            var n = new DialogueNode { Id = (string)node["id"], Text = (string)node["text"], Audio = (string)node["audio"] };
                            var choices = node["choices"] as JArray;
                            if (choices != null) foreach (var choice in choices)
                            {
                                if (choice == null || choice.Type != JTokenType.Object) throw new Exception("Malformed dialogue choice.");
                                if (!string.IsNullOrWhiteSpace((string)choice["condition"]))
                                    throw new Exception("NPC " + npc.Id + " uses a legacy condition. Use the clue fields in NPC Studio.");
                                n.Choices.Add(new DialogueChoice
                                {
                                    Text = (string)choice["text"],
                                    Next = (string)choice["next"],
                                    RequiresClue = (string)choice["requiresClue"],
                                    GrantsClue = (string)choice["grantsClue"],
                                    HideWithClue = (string)choice["hideWithClue"],
                                    QuestId = (string)choice["questId"],
                                    QuestStep = (int?)choice["questStep"]
                                });
                            }
                            npc.Dialogue.Add(n);
                        }
                        if (npc.Dialogue.Count > 0)
                            npc.StartNode = npc.Dialogue.Exists(n => n.Id == "start") ? "start" : npc.Dialogue[0].Id;
                        incoming.Npcs.Add(npc);
                    }
                    // Validate in memory before writing to disk, so failed syncs cannot corrupt the cache.
                    string message;
                    if (!ValidateDefinitions(incoming, out message)) throw new Exception(message);
                    Interface.Oxide.DataFileSystem.WriteObject(DefinitionFileName, incoming);
                    definitions = incoming;
                    WarmStudioVoiceCache();
                    if (player != null && player.IsConnected)
                    {
                        if (applyQuests)
                        {
                            var questNpcs = definitions.Npcs.Where(npc => npc.Dialogue.Any(node =>
                                node.Choices.Any(choice => !string.IsNullOrEmpty(choice.QuestId)))).ToList();
                            foreach (var npc in questNpcs)
                            {
                                var file = "studio-" + npc.Id;
                                if (TalkerSpawnsData.Values.Any(talker => talker.ConversationFile == file))
                                    ExportTalkingConversation(player, npc.Id, true);
                                else
                                    player.ChatMessage(npc.Name + " isn't placed yet. /npcstudio spawn " + npc.Id);
                            }
                            player.ChatMessage("Synced " + definitions.Quests.Count + " published quests.");
                        }
                        else
                            player.ChatMessage("Synced " + definitions.Npcs.Count + " definitions. Use /talking_npc studio list to see available definitions.");
                    }
                }
                catch (Exception ex)
                {
                    PrintWarning("NPC Studio sync failed: " + ex.Message);
                    if (player != null && player.IsConnected) player.ChatMessage("NPC Studio sync rejected: " + ex.Message);
                }
            }, this, Oxide.Core.Libraries.RequestMethod.GET, headers);
        }

        private void Dress(BasePlayer npc, List<Equipment> clothing)
        {
            if (npc.inventory == null || npc.inventory.containerWear == null) return;
            npc.inventory.containerWear.Clear();
            if (clothing == null) return;
            foreach (var piece in clothing)
            {
                if (piece == null || string.IsNullOrEmpty(piece.Shortname)) continue;
                var item = ItemManager.CreateByName(piece.Shortname, 1, piece.SkinId);
                if (item == null)
                {
                    PrintWarning("Unknown item: " + piece.Shortname);
                    continue;
                }
                if (!item.MoveToContainer(npc.inventory.containerWear))
                {
                    PrintWarning("Cannot equip: " + piece.Shortname);
                    item.Remove();
                }
            }
            npc.SendNetworkUpdateImmediate();
        }

        #endregion

        #region Initialization/Deinitialization
        void Init()
        {
            if (Interface.Oxide.DataFileSystem.ExistsDatafile(DefinitionFileName) && !ReloadDefinitions(out var reason))
                PrintWarning(reason);
            if (Interface.Oxide.DataFileSystem.ExistsDatafile(VoiceDataFile)) LoadVoiceClips();
            VehiclePlugin = this;
            EditorSecret = GenerateEditorSecret();
            TalkerSpawnsFile = Interface.Oxide.DataFileSystem.GetFile(Name + "/TalkerSpawns");
            PlayerCooldownsFile = Interface.Oxide.DataFileSystem.GetFile(Name + "/PlayerCooldown");
            GlobalCooldownsFile = Interface.Oxide.DataFileSystem.GetFile(Name + "/GlobalCooldown");

            LoadData();
            LoadQuestClues();
            LoadQuestContainers();
            GenerateDefaultConversation();
            GenerateCopterConversation();
            GenerateModularCarConversation();
            GenerateSnowMobileConversation();
            GenerateBoatConversation();
            GenerateBikeConversation();
            RegisterPermissions();
        }

        private void OnServerInitialized()
        {
            foreach (var talkerSpawn in TalkerSpawnsData)
            {
                ConversationTree conversation = null;
                if (!TryLoadConversation(talkerSpawn.Value.ConversationFile, out conversation))
                {
                    PrintError($"Unable to spawn NPC \"{talkerSpawn.Value.Name}\": Invalid conversation file {talkerSpawn.Value.ConversationFile}");
                    continue;
                }
                SaveConversation(talkerSpawn.Value.ConversationFile, conversation);

                if (talkerSpawn.Value.VendingMachines.Count > 0 && !CustomVendingSetup)
                    PrintError($"Missing Dependency CustomVendingSetup: Vending commands disabled for \"{talkerSpawn.Value.Name}\"");

                if (!string.IsNullOrEmpty(talkerSpawn.Value.Monument))
                {
                    foreach (var monument in TerrainMeta.Path.Monuments.Where(m => m != null && GetMonumentName(m, out var monumentName) && monumentName.Contains(talkerSpawn.Value.Monument, CompareOptions.IgnoreCase)))
                    {
                        if (SpawnTalkingNpc(talkerSpawn.Value, talkerSpawn.Key, monument) != null)
                            SaveTalkerSpawns();
                    }
                }
                else if (SpawnTalkingNpc(talkerSpawn.Value, talkerSpawn.Key) != null)
                    SaveTalkerSpawns();
            }

            RegisterDataPermissions();
            WarmStudioVoiceCache();
        }

        void Unload()
        {
            voiceUnloading = true;
            voiceWarmQueue.Clear();
            remoteVoicePending.Clear();
            foreach (var listenerId in studioSpeakers.Keys.ToArray())
                RemoveStudioSpeaker(listenerId);
            foreach (var controller in UnityEngine.Object.FindObjectsOfType<AddVehicleBehavior>())
                UnityEngine.Object.Destroy(controller);

            VehiclePlugin = null;
            foreach (var player in BasePlayer.activePlayerList)
            {
                CuiHelper.DestroyUi(player, Ui.Overlay.TalkScreen.Panel);
                CuiHelper.DestroyUi(player, Ui.Editor);
            }

            EditorSessions.Clear();

            foreach (var talkerSpawn in TalkerSpawnsData.Values)
                KillTalkingNpc(talkerSpawn);
        }

        private void RegisterPermissions()
        {
            permission.RegisterPermission(configData.settings.PermissionUse, this);
        }

        private void RegisterDataPermissions()
        {
            foreach (var response in Conversations.Values.SelectMany(c => c.Values.SelectMany(d => d.Responses).Where(r => !string.IsNullOrEmpty(r.Permission))))
            {
                if (!permission.PermissionExists(response.Permission))
                    permission.RegisterPermission(response.Permission, this);
            }
        }

        private new void LoadDefaultMessages()
        {
            lang.RegisterMessages(new Dictionary<string, string>
            {
                ["Blocked"] = "<color=#ce422b>You can not use this command</color>",
                ["cooldown"] = "Come back in",
                ["itemDrop"] = "Your item was dropped on the ground",
                ["inway"] = "I am sorry $displayName but there is something in the way!",
                ["iwillcheck"] = "I will go check and come back!",
                ["EditorTitle"] = "TALKING NPC EDITOR",
                ["EditorManagerTitle"] = "TALKING NPC MANAGER",
                ["EditorManagerHelp"] = "Select an NPC to edit or teleport to",
                ["EditorExistingNpcs"] = "EDIT EXISTING NPCS",
                ["EditorNpcCount"] = "{0} SAVED  •  WITHIN 20m FIRST",
                ["EditorNoNpcs"] = "No Talking NPCs have been saved.",
                ["EditorConversation"] = "CONVERSATION: {0}",
                ["EditorDistance"] = "{0:0.0}m",
                ["EditorNearbyDistance"] = "NEARBY  {0:0.0}m",
                ["EditorTeleport"] = "TELEPORT",
                ["EditorEdit"] = "EDIT",
                ["EditorEditConversation"] = "CONVERSATION",
                ["EditorEditSpawnTitle"] = "EDIT NPC SPAWN: {0}",
                ["EditorNpcKit"] = "Kit name",
                ["EditorNpcUseCommands"] = "Commands on dialog open separated by |",
                ["EditorNpcVendingMachines"] = "Vending configuration names separated by |",
                ["EditorNpcCallOnUse"] = "Call OnUseNPC hook: {0}",
                ["EditorNpcCommandCloses"] = "Commands close dialog: {0}",
                ["EditorNpcCommandClosesHelp"] = "Closes the dialog after running the commands listed above.",
                ["EditorSetPosition"] = "SET POSITION AND ROTATION HERE",
                ["EditorSpawnMode"] = "SPAWN MODE: {0}",
                ["EditorSpawnModeLocal"] = "LOCAL",
                ["EditorSpawnModeMonument"] = "MONUMENT",
                ["EditorSpawnModeHelp"] = "Changes between a local world position and a position attached to the closest monument.",
                ["EditorSaveNpc"] = "SAVE NPC",
                ["EditorNpcSaved"] = "Saved NPC spawn {0}.",
                ["EditorDeleteNpc"] = "DELETE NPC",
                ["EditorDeleteNpcTitle"] = "DELETE NPC: {0}",
                ["EditorDeleteNpcWarning"] = "Are you sure you want to permanently delete this NPC spawn?",
                ["EditorNpcDeleted"] = "Deleted NPC {0}.",
                ["EditorMessageZeroRequired"] = "Message 0 is required and cannot be deleted.",
                ["EditorBack"] = "BACK",
                ["EditorEditNpcTitle"] = "EDIT NPC: {0}",
                ["EditorCreateNpcTitle"] = "CREATE TALKING NPC",
                ["EditorNpcs"] = "NPCS",
                ["EditorConversations"] = "CONVERSATIONS",
                ["EditorNewNpc"] = "NEW NPC",
                ["EditorNewConversation"] = "NEW CONVERSATION",
                ["EditorUseExistingConversation"] = "USE EXISTING",
                ["EditorCreateNewConversation"] = "CREATE NEW",
                ["EditorCloneExistingConversation"] = "CLONE EXISTING",
                ["EditorChooseExistingConversation"] = "CHOOSE AN EXISTING CONVERSATION",
                ["EditorChooseCloneSource"] = "CHOOSE A CONVERSATION TO CLONE",
                ["EditorConversationCreated"] = "Created conversation {0}.",
                ["EditorEnterCloneName"] = "Enter the new conversation filename before selecting a conversation to clone.",
                ["EditorConversationNameTitle"] = "NEW CONVERSATION FILE",
                ["EditorConversationNamePrompt"] = "Enter a filename for the new conversation.",
                ["EditorSelectedConversation"] = "SELECTED CONVERSATION: {0}",
                ["EditorNoConversationSelected"] = "NONE SELECTED",
                ["EditorSharedConversationTitle"] = "SHARED CONVERSATION FILE",
                ["EditorSharedConversationWarning"] = "Editing this conversation file will change it for every NPC that uses the same conversation file.",
                ["EditorContinue"] = "CONTINUE",
                ["EditorNpcName"] = "NPC name",
                ["EditorConversationFile"] = "Conversation file",
                ["EditorSpawnAtMonument"] = "Spawn at closest monument: {0}",
                ["EditorCreateNpc"] = "CREATE AND SPAWN NPC",
                ["EditorNpcTypeTalking"] = "NPC TYPE: TALKING NPC",
                ["EditorNpcTypeVehicle"] = "NPC TYPE: VEHICLE NPC",
                ["EditorVehicleType"] = "VEHICLE TYPE: {0}",
                ["EditorVehicleTypemodularcar"] = "MODULAR CAR",
                ["EditorVehicleTypecopter"] = "HELICOPTERS",
                ["EditorVehicleTypesnowmobile"] = "SNOWMOBILES",
                ["EditorVehicleTypeboat"] = "BOATS",
                ["EditorVehicleTypebike"] = "BIKES",
                ["EditorVehicleFuel"] = "Fuel amount",
                ["EditorVehicleSkin"] = "Skin ID",
                ["EditorVehicleTeamLock"] = "Team lock: {0}",
                ["EditorVehicleCodeLock"] = "Code lock: {0}",
                ["EditorVehicleKeyLock"] = "Key lock: {0}",
                ["EditorVehicleEngineTier"] = "Engine tier 1-3",
                ["EditorVehicleWater"] = "Fresh water",
                ["EditorVehicleSpawnHelp"] = "After creation, stand at each requested vehicle position and press RELOAD to save its position and rotation.",
                ["EditorCreateVehicleNpc"] = "CREATE NPC AND START SPAWN SETUP",
                ["EditorVehicleSetupStarted"] = "Vehicle NPC created. Follow the on-screen instructions and press RELOAD at each vehicle spawn position.",
                ["EditorVehiclePlacementRestarted"] = "NPC position and rotation saved. Follow the on-screen instructions and press RELOAD at each new vehicle spawn position.",
                ["EditorVehiclePlacementComplete"] = "Vehicle positions recorded. Save the changes or restore the previous NPC and vehicle positions.",
                ["EditorSaveVehiclePlacement"] = "SAVE CHANGES",
                ["EditorCancelVehiclePlacement"] = "CANCEL CHANGES",
                ["EditorVehiclePlacementCancelled"] = "Restored the previous NPC and vehicle positions.",
                ["EditorSave"] = "SAVE",
                ["EditorSelectConversation"] = "SELECT FILE",
                ["EditorSelectConversationTitle"] = "SELECT AN EXISTING CONVERSATION",
                ["EditorUseConversation"] = "USE",
                ["EditorCloneConversation"] = "CLONE CURRENT CONVERSATION",
                ["EditorCloneConversationName"] = "New conversation file name",
                ["EditorCancel"] = "CANCEL",
                ["EditorAddMessage"] = "+ MESSAGE",
                ["EditorAddResponse"] = "+ RESPONSE",
                ["EditorDelete"] = "DELETE",
                ["EditorMessage"] = "Message",
                ["EditorMessageNumber"] = "Message {0}",
                ["EditorResponseNumber"] = "R{0}",
                ["EditorDisplayTime"] = "Display time",
                ["EditorResponse"] = "Response",
                ["EditorNextMessage"] = "Next message (blank closes)",
                ["EditorPermission"] = "Permission (optional)",
                ["EditorPlayerCommands"] = "Player commands separated by |",
                ["EditorServerCommands"] = "Server commands separated by |",
                ["EditorPrice"] = "Price",
                ["EditorItemId"] = "Currency item ID",
                ["EditorSkinId"] = "Currency skin ID",
                ["EditorCooldown"] = "Cooldown seconds",
                ["EditorGlobalCooldown"] = "Server-wide cooldown: {0}",
                ["EditorNoSelection"] = "Select an NPC or conversation from the lists.",
                ["EditorNpcCreated"] = "Created and spawned NPC {0}.",
                ["EditorConversationSaved"] = "Saved conversation {0}.",
                ["EditorConversationAssigned"] = "NPC {0} now uses conversation {1}.",
                ["EditorConversationCloned"] = "Cloned conversation to {0} and assigned it to NPC {1}.",
                ["EditorConversationExists"] = "A conversation file with that name already exists.",
                ["EditorCommandHelp"] = "COMMAND HELP",
                ["EditorCommandHelpTitle"] = "COMMAND EXAMPLES",
                ["EditorCommandHelpUserId"] = "$userID - Will insert players userID",
                ["EditorCommandHelpDisplayName"] = "$displayName - Will insert players display name",
                ["EditorCommandHelpVending"] = "OpenVending <Vending Machine Configuration Files name> - Will open a vending machine",
                ["EditorCommandHelpGiveItem"] = "Giveitem <item id> <amount> <skinID> <item name> - Give Item",
                ["EditorCommandHelpPlayerCommands"] = "PLAYER COMMAND INPUT EXAMPLE",
                ["EditorCommandHelpPlayerExample"] = "chat.say TheCommand arangements",
                ["EditorInvalidName"] = "Enter a valid name using letters, numbers, spaces, hyphens, or underscores.",
                ["EditorNameUsed"] = "That NPC or conversation name is already in use.",
                ["EditorInvalidConversation"] = "The selected conversation is invalid.",
                ["EditorNoMonument"] = "No nearby monument could be found.",
                ["EditorPosition"] = "Position",
                ["EditorMonument"] = "Monument",
                ["EditorNo"] = "No",
                ["EditorClose"] = "X",
                ["inUse"] = "This npc name is in use already!",
                ["dataisThere"] = "This npc name is in use already in vehicles datafolder!",
                ["ConvoExists"] = "This conversation file exists already",
                ["UnknownType"] = "The vehicle type is unknown",
                ["SomthingWrong"] = "Somthing went wrong you must manualy delete the created datafiles",
                ["finished"] = "You have finished creating the npc and spawn points",
                ["goto"] = "Go to",
                ["spawnLocation"] = "vehicel spawn location and press the reload key!",
                ["usages"] = "Vehicle Usage:\n\n <color=#FFFF00>/talking_npc vehicle <type> <Uneek_VendorName> <true/false></color> - Adds vehice npc to location.",
                ["invalidAddon"] = "Tried to spawn invalid addon file {0}",
                ["invalidAddonConfig"] = "Tried to spawn invalid profile in addon file",
                ["NoMonment"] = "Couldn't find closest monument",
                ["vendorexists"] = "This vendor name {0} exists already",
                ["MonumentInfo"] = "Monument Info Nane:\n {0}\nPosition: {1}\nRotation: {2}"

            }, this);
        }
        #endregion

        #region Hooks
        private void GiveItemToPlayer(BasePlayer player, int itemID, int amount = 1, string name = "", ulong skinID = 0)
        {
            if (player == null) return;

            Item item = ItemManager.CreateByItemID(itemID, amount, skinID);
            if (item == null) return;

            if (!string.IsNullOrEmpty(name))
                item.name = name;

            if (skinID != 0)
            {
                BaseEntity heldEntity = item.GetHeldEntity();
                if (heldEntity != null)
                {
                    heldEntity.skinID = skinID;
                }
            }
            if (item.MoveToContainer(player.inventory.containerBelt, -1, true))
            {
                player.Command("note.inv", item.info.itemid, amount);
                return;
            }
            else if (item.MoveToContainer(player.inventory.containerMain, -1, true))
            {
                player.Command("note.inv", item.info.itemid, amount);
                return;
            }

            Vector3 velocity = Vector3.zero;
            item.Drop(player.transform.position + new Vector3(0.5f, 1f, 0), velocity);
            SendReply(player, lang.GetMessage("itemDrop", this));
        }

        private void CreateMarker(BaseEntity entity, string name, int duration = 0, float refreshRate = 3f, float radius = 0.4f, string displayName = "Marker", string colorMarker = "00FFFF", string colorOutline = "00FFFFFF")
        {
            Interface.CallHook("API_CreateMarker", entity, name, duration, refreshRate, radius, displayName, colorMarker, colorOutline);
        }

        private void RemoveMarker(string name)
        {
            Interface.CallHook("API_RemoveMarker", name);
        }

        private string FormatTime(TimeSpan dateDifference)
        {
            var days = dateDifference.Days;
            var hours = dateDifference.Hours;
            hours += (days * 24);
            return string.Format("{0:00}:{1:00}:{2:00}", hours, dateDifference.Minutes, dateDifference.Seconds);
        }

        private object CanHelicopterTarget(PatrolHelicopterAI heliAi, NPCTalking player)
        {
            return false;
        }

        private object CanHelicopterStrafeTarget(PatrolHelicopterAI heliAi, NPCTalking target)
        {
            return false;
        }

        private void OnEntityTakeDamage(NPCTalking entity, HitInfo hitInfo)
        {
            if (entity == null || hitInfo == null || entity.skinID != 5600756007) return;

            var type = hitInfo?.damageTypes?.GetMajorityDamageType() ?? Rust.DamageType.Generic;
            if (type == Rust.DamageType.Suicide) return;

            hitInfo.damageTypes?.ScaleAll(0.0f);
        }

        object OnNpcConversationStart(NPCTalking npcTalking, BasePlayer player, ConversationData conversationData)
        {
            if (npcTalking != null && player != null && !string.IsNullOrEmpty(npcTalking.displayName) && TalkerSpawnsData.ContainsKey(npcTalking.displayName.ToLower()))
            {
                if (TalkerSpawnsData[npcTalking.displayName.ToLower()].CallOnUseNpc)
                {
                    Interface.Oxide.CallHook("OnUseNPC", npcTalking, player);
                    return false;
                }
                object isRewardsNpc = ServerRewards?.Call("IsRegisteredNPC", npcTalking.UserIDString);
                if (isRewardsNpc != null && isRewardsNpc is bool && (bool)isRewardsNpc)
                {
                    Interface.Oxide.CallHook("OnUseNPC", npcTalking, player);
                    return false;
                }

                if (TalkerSpawnsData[npcTalking.displayName.ToLower()].useCommand != null && TalkerSpawnsData[npcTalking.displayName.ToLower()].useCommand.Count > 0)
                {
                    foreach (string comuse in TalkerSpawnsData[npcTalking.displayName.ToLower()].useCommand)
                    {
                        var newCommand = comuse.Replace("playerID", player.UserIDString).Replace("$userID", player.UserIDString).Replace("$displayName", player.displayName).Replace("$npcName", npcTalking.name);

                        if (!newCommand.Contains("chat.say"))
                            rust.RunServerCommand(newCommand);
                        else
                            player.SendConsoleCommand(newCommand);

                    }
                    if (TalkerSpawnsData[npcTalking.displayName.ToLower()].useCommandClose)
                        return false;
                }

                ConversationHandler handler = npcTalking.GetComponent<ConversationHandler>();
                if (handler == null) return null;

                handler.StartConversation(player);

                BuildTalkScreen(player, TalkerSpawnsData[npcTalking.displayName.ToLower()].ConversationFile, TalkerSpawnsData[npcTalking.displayName.ToLower()].Name);
                npcTalking?.CleanupConversingPlayers();
                return false;
            }
            return null;
        }

        Dictionary<string, object> OnCustomVendingSetupDataProvider(InvisibleVendingMachine vendingMachine)
        {
            if (VendingMachineConfigurations.ContainsKey(vendingMachine))
            {
                var vendingMachineFile = VendingMachineConfigurations[vendingMachine];
                Puts("called data");
                Dictionary<string, object> dataProvider;
                if (!VendingMachineDataProviders.TryGetValue(vendingMachineFile, out dataProvider))
                {
                    dataProvider = new Dictionary<string, object>
                    {
                        ["Plugin"] = this,
                        ["GetData"] = new Func<JObject>(() => GetVendingMachine(vendingMachineFile)),
                        ["SaveData"] = new Action<JObject>(data => SaveVendingMachine(vendingMachineFile, data))
                    };
                    VendingMachineDataProviders.Add(vendingMachineFile, dataProvider);
                }

                return dataProvider;
            }

            return null;
        }

        public bool conversationfileExists(string npcname)
        {
            if (TalkerSpawnsData.ContainsKey(npcname.ToLower()))
            {
                return true;
            }
            return false;
        }

        public bool conversationfileCreate(string typeName, string convoName)
        {

            if (typeName == "modularcar" || typeName == "AGD=")
            {
                GenerateModularCarConversation(convoName);
                return true;
            }
            return false;
        }

        #endregion

        #region Commands
        [ConsoleCommand("talkingnpctest")]
        private void CommandViewConversationCounsol(ConsoleSystem.Arg arg)
        {
            BasePlayer player = arg.Player();
            if (player != null)
            {
                if (!arg.HasArgs(2))
                    return;
                BuildTalkScreen(player, arg.GetString(0), arg.GetString(1));
            }
            else if (arg.HasArgs(3))
            {
                var ids = default(ulong);
                if (ulong.TryParse(arg.GetString(0), out ids))
                {
                    BasePlayer TCplayer = BasePlayer.FindByID(ids);
                    if (TCplayer != null)
                        BuildTalkScreen(TCplayer, arg.GetString(1), arg.GetString(2));
                }
            }
        }

        public void CommandSpawnCall(BasePlayer player, string command, string[] args)
        {
            CommandSpawn(player, command, args);
        }

        [ChatCommand(Commands.ManageNpc)]
        void CommandSpawn(BasePlayer player, string command, string[] args)
        {
            if (!permission.UserHasPermission(player.UserIDString, configData.settings.PermissionUse))
            {
                SendReply(player, string.Format(lang.GetMessage("Blocked", this, player.UserIDString)));
                return;
            }

            var operation = args.Length > 0 ? args[0].ToLower() : string.Empty;
            var name = args.Length > 1 ? args[1] : string.Empty;

            if (string.IsNullOrEmpty(operation))
            {
                OpenEditor(player);
                return;
            }

            if (operation == "studio")
            {
                if (name == "sync") SyncStudio(player);
                else if (name == "list")
                {
                    if (definitions.Npcs.Count == 0) player.ChatMessage("No synced NPCs. Save one on resil.me and run /npcstudio sync.");
                    else foreach (var npc in definitions.Npcs)
                        player.ChatMessage(npc.Name + " (" + npc.Id + ") | /npcstudio spawn " + npc.Id);
                }
                else if (name == "export" && args.Length == 3) ExportTalkingConversation(player, args[2]);
                else player.ChatMessage("/talking_npc studio sync | list | export <id>");
                return;
            }

            switch (operation)
            {
                case Commands.ManageArguments.Add:
                    {
                        if (args.Length < 2)
                        {
                            SendReply(player, Commands.ManageArgumentsHelp.Add);
                            return;
                        }

                        if (TalkerSpawnsData.ContainsKey(name.ToLower()))
                        {
                            SendReply(player, "This name is in use already!");
                            return;
                        }

                        string conversationFile = string.Empty;
                        bool monument = false;
                        if (args.Length > 2)
                        {
                            if (!bool.TryParse(args[2], out monument))
                                conversationFile = args[2];
                            if (args.Length > 3 && !bool.TryParse(args[3], out monument))
                            {
                                SendReply(player, Commands.ManageArgumentsHelp.Add);
                                return;
                            }
                        }

                        if (monument)
                        {
                            var closestMonument = GetClosestMonument(player.transform.position);
                            if (closestMonument == null)
                            {
                                SendReply(player, "Couldn't find closest monument!");
                                return;
                            }
                            var talker = CreateTalker(name, player.transform.position, player.viewAngles, conversationFile, closestMonument);
                            SpawnTalkingNpc(talker, name, closestMonument);
                            TalkerSpawnsData.Add(talker.Name.ToLower(), talker);
                            SaveTalkerSpawns();
                            SendReply(player, string.Format($"Added {talker.Name} spawn to monuments {talker.Monument}"));
                        }
                        else
                        {
                            var talker = CreateTalker(name, player.transform.position, player.viewAngles, conversationFile);
                            if (SpawnTalkingNpc(talker, name) == null)
                            {
                                SendReply(player, "NPC spawn failed. Check server console for details.");
                                return;
                            }
                            TalkerSpawnsData.Add(talker.Name.ToLower(), talker);
                            SaveTalkerSpawns();
                            SendReply(player, string.Format($"Added {talker.Name} spawn to local position"));
                        }
                        break;
                    }

                case Commands.ManageArguments.Remove:
                    {
                        if (args.Length < 2)
                        {
                            SendReply(player, Commands.ManageArgumentsHelp.Remove);
                            return;
                        }

                        var key = name.ToLower();
                        if (!TalkerSpawnsData.TryGetValue(key, out var talker))
                        {
                            SendReply(player, "No TalkingNpc named " + name + ".");
                            return;
                        }

                        KillTalkingNpc(talker);
                        TalkerSpawnsData.Remove(key);
                        SaveTalkerSpawns();
                        SendReply(player, string.Format(lang.GetMessage("Removed", this, player.UserIDString)));
                        break;
                    }
                default:
                    if (Interface.Oxide.CallHook(TalkingNpcHooks.OnCommand, player, args) != null)
                        break;
                    SendReply(player, "Usage:\n\n"
                        + $"{Commands.ManageArgumentsHelp.Add}"
                        + $"{Commands.ManageArgumentsHelp.Remove}");
                    break;
            }
        }

        [ConsoleCommand(Commands.UiAction)]
        private void UiActionCommand(ConsoleSystem.Arg arg)
        {
            BasePlayer player = arg.Player();

            if (player == null || !PlayerConversations.ContainsKey(player.userID)) return;

            string[] subs;
            ulong cSkin = 0;
            int cItem = 0;
            int cAmount = 1;
            string last = "";

            switch (arg.GetString(0))
            {
                case Commands.UiActions.OnResponseClicked:
                    {
                        if (arg.HasArgs(1))
                        {
                            if (arg.GetString(1) == "close")
                            {
                                DestroyTalkScreen(player);
                                return;
                            }
                        }
                        if (!arg.HasArgs(4))
                        {
                            PrintError($"Invalid Command - Usage: {Commands.UiAction} {Commands.UiActions.OnResponseClicked} <CONVERSATION_FILE> <MESSAGE_ID> <RESPONSE_INDEX>");
                            return;
                        }

                        var conversationFile = Uri.UnescapeDataString(arg.GetString(1));
                        if (!uint.TryParse(arg.GetString(2), out var messageId) || !int.TryParse(arg.GetString(3), out var responseIndex))
                            return;
                        var isQuest = IsQuestDialogue(conversationFile);
                        questFrames.TryGetValue(player.userID, out var questFrame);
                        var activeHandler = PlayerConversations[player.userID];
                        var activeQuestConversation = QuestConversationForHandler(activeHandler);
                        if (isQuest || questFrame != null || activeQuestConversation != null)
                        {
                            if (!isQuest || questFrame == null ||
                                !string.Equals(activeQuestConversation, conversationFile, StringComparison.Ordinal) ||
                                !string.Equals(questFrame.ConversationFile, conversationFile, StringComparison.Ordinal) ||
                                !ReferenceEquals(questFrame.Handler, activeHandler) ||
                                !player.IsConnected || player.IsSleeping() ||
                                Vector3.Distance(activeHandler.NpcTalker.transform.position, player.transform.position) >
                                    configData.settings.AutoCloseDialogDistance ||
                                questFrame.MessageId != messageId ||
                                !string.Equals(questFrame.Token, arg.GetString(4), StringComparison.Ordinal) ||
                                !questFrame.Offered.Contains(responseIndex))
                                return;
                        }
                        var conversation = GetConversation(conversationFile);

                        if (conversation == null)
                        {
                            PrintError($"Conversation file does not exist: {conversationFile}");
                            return;
                        }
                        if (!conversation.ContainsKey(messageId))
                        {
                            PrintError($"Invalid message ID for {conversationFile}: {messageId}");
                            return;
                        }
                        if (responseIndex < 0 || responseIndex >= conversation[messageId].Responses.Count)
                        {
                            PrintError($"Invalid response index for message {messageId} in {conversationFile}: {responseIndex}");
                            return;
                        }

                        var response = conversation[messageId].Responses[responseIndex];
                        if (isQuest && (!QuestResponseVisible(player, response) ||
                            (!string.IsNullOrEmpty(response.Permission) && !permission.UserHasPermission(player.UserIDString, response.Permission))))
                            return;

                        if (response.Price > 0)
                        {
                            if (response.Currency.ItemId == 0000 || response.Currency.ItemId == 0)
                            {
                                if (ServerRewards == null) return;
                                int PlayerTotal = (int)ServerRewards?.Call("CheckPoints", player.userID.Get());
                                if (PlayerTotal >= response.Price)
                                    ServerRewards?.Call("TakePoints", player.userID.Get(), response.Price);
                                else
                                {
                                    UpdateDialogue(player, conversationFile, response.InsufficientFundsMessage);
                                    return;
                                }
                            }
                            else if (response.Currency.ItemId == 0001 || response.Currency.ItemId == 1)
                            {
                                if (Economics == null) return;
                                var PlayerTotal = (int)(double)Economics.Call("Balance", player.userID.Get());
                                if (PlayerTotal >= response.Price)
                                {
                                    Economics?.Call("Withdraw", player.userID.Get(), Convert.ToDouble(response.Price));
                                }
                                else
                                {
                                    UpdateDialogue(player, conversationFile, response.InsufficientFundsMessage);
                                    return;
                                }
                            }
                            else
                            {
                                int PlayerTotal = GetAmount(player, response.Currency.ItemId, response.Currency.SkinId);
                                if (PlayerTotal >= response.Price)
                                {
                                    Take(player, response.Currency.ItemId, response.Price, response.Currency.SkinId);
                                }
                                else
                                {
                                    UpdateDialogue(player, conversationFile, response.InsufficientFundsMessage);
                                    return;
                                }
                            }
                        }

                        if (isQuest)
                        {
                            if (!TryCompleteQuestResponse(player, response))
                                return;
                            questFrame.Offered.Clear();
                        }

                        var openVendingCommands = new List<string>();
                        openVendingCommands.AddRange(response.PlayerCommands.Where(c => c.Contains("OpenVending", CompareOptions.IgnoreCase)));
                        openVendingCommands.AddRange(response.ServerCommands.Where(c => c.Contains("OpenVending", CompareOptions.IgnoreCase)));

                        if (CustomVendingSetup && openVendingCommands.Count > 0)
                        {
                            if (openVendingCommands.Count > 1)
                                PrintWarning($"Too many OpenVending commands in {conversationFile}:Message {messageId}:Response {responseIndex} - Using first");

                            var vendingMachineFile = openVendingCommands.First().Replace("OpenVending", "", StringComparison.OrdinalIgnoreCase).Trim();

                            InvisibleVendingMachine vendingMachine = null;
                            if (PlayerConversations[player.userID].VendingMachines.TryGetValue(vendingMachineFile, out vendingMachine))
                                OpenVendingMachine(player, vendingMachine);
                            else
                                PrintWarning($"Unable to find vending machine for {PlayerConversations[player.userID].NpcTalker.displayName}: {vendingMachineFile}");
                        }

                        foreach (var command in response.PlayerCommands)
                        {
                            if (command.Contains("OpenVending", CompareOptions.IgnoreCase)) continue;

                            if (command.Contains("OnUseNPC", CompareOptions.IgnoreCase))
                            {
                                Interface.Oxide.CallHook("OnUseNPC", PlayerConversations[player.userID].NpcTalker, player);
                                continue;
                            }


                            if (command.Contains("GiveItem", CompareOptions.IgnoreCase))
                            {
                                subs = command.Split(' ');
                                var foo = command.Split(' ').Skip(4).ToArray();
                                last = string.Join(" ", foo);
                                if (subs.Length < 4 || !int.TryParse(subs[1], out cItem) || !int.TryParse(subs[2], out cAmount) || !ulong.TryParse(subs[3], out cSkin))
                                   continue;
                                else
                                    GiveItemToPlayer(player, cItem, cAmount, last, cSkin);
                                    continue;
                            }

                            var newCommand = command.Replace("playerID", player.UserIDString).Replace("$userID", player.UserIDString).Replace("$displayName", player.displayName).Replace("$npcName", conversationFile);

                            if (newCommand.Contains(Commands.ManageNpc, CompareOptions.IgnoreCase))
                                Interface.Oxide.CallHook(TalkingNpcHooks.OnCommand, player, newCommand.Split());

                            player.SendConsoleCommand(newCommand);
                        }

                        foreach (var command in response.ServerCommands)
                        {
                            if (command.Contains("OpenVending", CompareOptions.IgnoreCase)) continue;

                            if (command.Contains("OnUseNPC", CompareOptions.IgnoreCase))
                            {
                                Interface.Oxide.CallHook("OnUseNPC", PlayerConversations[player.userID].NpcTalker, player);
                                continue;
                            }

                            if (command.Contains("GiveItem", CompareOptions.IgnoreCase))
                            {
                                subs = command.Split(' ');
                                var foo = command.Split(' ').Skip(4).ToArray();
                                last = string.Join(" ", foo);
                                if (subs.Length < 4 || !int.TryParse(subs[1], out cItem) || !int.TryParse(subs[2], out cAmount) || !ulong.TryParse(subs[3], out cSkin))
                                    continue;
                                else
                                    GiveItemToPlayer(player, cItem, cAmount, last, cSkin);
                                continue;
                            }

                            var newCommand = command.Replace("playerID", player.UserIDString).Replace("$userID", player.UserIDString).Replace("$displayName", player.displayName).Replace("$npcName", conversationFile);

                            if (newCommand.Contains(Commands.ManageNpc, CompareOptions.IgnoreCase))
                                Interface.Oxide.CallHook(TalkingNpcHooks.OnCommand, player, newCommand.Split());

                            rust.RunServerCommand(newCommand);
                        }

                        UpdateDialogue(player, conversationFile, response.NextMessage);

                        if (response.Cooldown > 0)
                        {
                            if (response.gCooldown != null && response.gCooldown)
                            {
                                if (PlayerConversations.ContainsKey(player.userID))
                                {
                                    ulong userID = PlayerConversations[player.userID].NpcTalker.userID;
                                    SetGlobalCooldown(userID, conversationFile, messageId, responseIndex);
                                }
                            }
                            else
                                SetCooldown(player, conversationFile, messageId, responseIndex);
                        }

                        return;
                    }
                default:
                    PrintWarning($"Unknown command: {arg.FullString}");
                    return;
            }
        }
        #endregion

        #region Editor UI
        private ulong GenerateEditorSecret()
        {
            var bytes = new byte[8];
            using (var random = RandomNumberGenerator.Create())
                random.GetBytes(bytes);
            return BitConverter.ToUInt64(bytes, 0);
        }

        private string Lang(string key, BasePlayer player, params object[] args)
        {
            return string.Format(lang.GetMessage(key, this, player.UserIDString), args);
        }

        private bool CanUseEditor(BasePlayer player)
        {
            return player != null && permission.UserHasPermission(player.UserIDString, configData.settings.PermissionUse);
        }

        private void OpenEditor(BasePlayer player)
        {
            if (!CanUseEditor(player))
                return;

            EditorSessions[player.userID] = new EditorSession();
            DrawEditor(player);
        }

        private void OnPlayerDisconnected(BasePlayer player)
        {
            questFrames.Remove(player.userID);
            talkingSources.Remove(player.userID);
            RemoveStudioSpeaker(player.userID);
            playbackGeneration.Remove(player.userID);
            EditorSessions.Remove(player.userID);
        }

        [ConsoleCommand(Commands.EditorAction)]
        private void EditorActionCommand(ConsoleSystem.Arg arg)
        {
            var player = arg.Player();
            if (!CanUseEditor(player) || !arg.HasArgs(2) || arg.GetString(0) != EditorSecret.ToString())
                return;

            if (!EditorSessions.TryGetValue(player.userID, out var editor))
                return;

            var action = arg.GetString(1);
            switch (action)
            {
                case "close":
                    EditorSessions.Remove(player.userID);
                    CuiHelper.DestroyUi(player, Ui.Editor);
                    return;
                case "back":
                    editor.EditingSpawn = false;
                    editor.SelectedNpc = null;
                    editor.ConversationFile = null;
                    editor.Conversation = null;
                    editor.ResponseIndex = -1;
                    DrawEditor(player);
                    return;
                case "newnpc":
                    editor.SelectedNpc = null;
                    editor.ConversationFile = null;
                    editor.Conversation = null;
                    DrawNpcConversationEditor(player);
                    return;
                case "newnpcexisting":
                    editor.CloneConversationForNewNpc = false;
                    DrawNewNpcConversationPicker(player, editor);
                    return;
                case "newnpcconversation":
                    editor.ConversationNameForClone = false;
                    editor.ConversationNameInput = string.Empty;
                    DrawConversationNamePrompt(player, editor);
                    return;
                case "newnpcclone":
                    editor.ConversationNameForClone = true;
                    editor.ConversationNameInput = string.Empty;
                    DrawConversationNamePrompt(player, editor);
                    return;
                case "submitconversationname":
                    SubmitConversationName(player, editor);
                    return;
                case "closeconversationname":
                    CuiHelper.DestroyUi(player, Ui.EditorWarning);
                    return;
                case "selectnewnpcconversation":
                    SelectNewNpcConversation(player, editor, arg.GetInt(2));
                    return;
                case "confirmnewnpcconversation":
                    ConfirmNewNpcConversation(player, editor);
                    return;
                case "closenewnpcwarning":
                    editor.PendingConversationFile = null;
                    editor.PendingConversationForExistingNpc = false;
                    CuiHelper.DestroyUi(player, Ui.EditorWarning);
                    return;
                case "editnpc":
                    EditNpc(player, editor, arg.GetInt(2));
                    return;
                case "editspawn":
                    EditNpcSpawn(player, editor, arg.GetInt(2));
                    return;
                case "teleportnpc":
                    TeleportToNpc(player, arg.GetInt(2));
                    return;
                case "newconversation":
                    editor.SelectedNpc = null;
                    editor.ConversationFile = string.Empty;
                    editor.Conversation = new ConversationTree { [0] = new Dialogue { Message = string.Empty } };
                    editor.MessageId = 0;
                    editor.ResponseIndex = -1;
                    DrawNpcConversationEditor(player);
                    return;
                case "conversation":
                    SelectConversation(player, editor, arg.GetInt(2));
                    return;
                case "message":
                    editor.MessageId = arg.GetUInt(2);
                    editor.ResponseIndex = -1;
                    DrawEditorContent(player, editor);
                    return;
                case "response":
                    editor.ResponseIndex = arg.GetInt(2);
                    DrawEditorContent(player, editor);
                    return;
                case "closeresponse":
                    editor.ResponseIndex = -1;
                    DrawEditorContent(player, editor);
                    return;
                case "commandhelp":
                    DrawCommandHelp(player);
                    return;
                case "closecommandhelp":
                    CuiHelper.DestroyUi(player, Ui.EditorCommandHelp);
                    return;
                case "togglemonument":
                    editor.SpawnAtMonument = !editor.SpawnAtMonument;
                    DrawEditorContent(player, editor);
                    return;
                case "togglenpcvehicle":
                    editor.NewNpcIsVehicle = !editor.NewNpcIsVehicle;
                    DrawEditorContent(player, editor);
                    return;
                case "cyclevehicletype":
                    CycleEditorVehicleType(editor);
                    DrawEditorContent(player, editor);
                    return;
                case "toggleteamlock":
                    editor.VehicleTeamLock = !editor.VehicleTeamLock;
                    DrawEditorContent(player, editor);
                    return;
                case "togglevehiclecodelock":
                    editor.VehicleCodeLock = !editor.VehicleCodeLock;
                    DrawEditorContent(player, editor);
                    return;
                case "togglevehiclekeylock":
                    editor.VehicleKeyLock = !editor.VehicleKeyLock;
                    DrawEditorContent(player, editor);
                    return;
                case "createnpc":
                    CreateNpcFromEditor(player, editor);
                    return;
                case "saveconversation":
                    SaveConversationFromEditor(player, editor);
                    return;
                case "togglespawncallonuse":
                    editor.SpawnCallOnUse = !editor.SpawnCallOnUse;
                    DrawEditorContent(player, editor);
                    return;
                case "togglespawncommandclose":
                    editor.SpawnCommandCloses = !editor.SpawnCommandCloses;
                    DrawEditorContent(player, editor);
                    return;
                case "setspawnposition":
                    SetNpcSpawnPosition(player, editor);
                    return;
                case "savevehicleplacement":
                    SaveVehiclePlacement(player, editor);
                    return;
                case "cancelvehicleplacement":
                    CancelVehiclePlacement(player, editor);
                    return;
                case "togglespawnmode":
                    ToggleNpcSpawnMode(player, editor);
                    return;
                case "savespawn":
                    SaveNpcSpawnFromEditor(player, editor);
                    return;
                case "deletenpc":
                    DrawDeleteNpcWarning(player, editor);
                    return;
                case "confirmdeletenpc":
                    DeleteNpcFromEditor(player, editor);
                    return;
                case "closedeletenpc":
                    CuiHelper.DestroyUi(player, Ui.EditorWarning);
                    return;
                case "chooseconversation":
                    DrawConversationPicker(player, editor);
                    return;
                case "closeconversationpicker":
                    CuiHelper.DestroyUi(player, Ui.EditorConversationPicker);
                    return;
                case "assignconversation":
                    AssignConversationFromEditor(player, editor, arg.GetInt(2));
                    return;
                case "cloneconversation":
                    CloneConversationFromEditor(player, editor);
                    return;
                case "addmessage":
                    AddEditorMessage(player, editor);
                    return;
                case "deletemessage":
                    DeleteEditorMessage(player, editor);
                    return;
                case "addresponse":
                    AddEditorResponse(player, editor);
                    return;
                case "deleteresponse":
                    DeleteEditorResponse(player, editor);
                    return;
                case "toggleglobal":
                    ToggleEditorGlobalCooldown(player, editor);
                    return;
            }
        }

        [ConsoleCommand(Commands.EditorInput)]
        private void EditorInputCommand(ConsoleSystem.Arg arg)
        {
            var player = arg.Player();
            if (!CanUseEditor(player) || !arg.HasArgs(2) || arg.GetString(0) != EditorSecret.ToString())
                return;

            if (!EditorSessions.TryGetValue(player.userID, out var editor))
                return;

            var field = arg.GetString(1);
            var value = GetArgText(arg, 2);
            switch (field)
            {
                case "npcname":
                    editor.NewNpcName = value;
                    return;
                case "npcconversation":
                    editor.NewNpcConversation = value;
                    return;
                case "conversationname":
                    editor.ConversationFile = value;
                    return;
                case "cloneconversationname":
                    editor.CloneConversationName = value;
                    return;
                case "spawnname":
                    editor.SpawnName = value;
                    return;
                case "spawnkit":
                    editor.SpawnKit = value;
                    return;
                case "spawnusecommands":
                    editor.SpawnUseCommands = value;
                    return;
                case "spawnvendingmachines":
                    editor.SpawnVendingMachines = value;
                    return;
                case "newconversationfilename":
                    editor.ConversationNameInput = value;
                    return;
                case "vehiclefuel":
                    if (int.TryParse(value, out var fuelAmount))
                        editor.VehicleFuelAmount = Mathf.Max(0, fuelAmount);
                    return;
                case "vehicleskinid":
                    editor.VehicleSkinId = value;
                    return;
                case "vehicleenginetier":
                    if (int.TryParse(value, out var engineTier))
                        editor.VehicleEnginePartsTier = Mathf.Clamp(engineTier, 1, 3);
                    return;
                case "vehiclewater":
                    if (int.TryParse(value, out var waterAmount))
                        editor.VehicleFreshWaterAmount = Mathf.Max(0, waterAmount);
                    return;
            }

            if (editor.Conversation == null || !editor.Conversation.TryGetValue(editor.MessageId, out var dialogue))
                return;

            switch (field)
            {
                case "message":
                    dialogue.Message = value;
                    return;
                case "displaytime":
                    if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var displayTime))
                        dialogue.MessageDisplayTime = Mathf.Max(0, displayTime);
                    return;
            }

            if (editor.ResponseIndex < 0 || editor.ResponseIndex >= dialogue.Responses.Count)
                return;

            var response = dialogue.Responses[editor.ResponseIndex];
            switch (field)
            {
                case "responsemessage":
                    response.Message = value;
                    return;
                case "nextmessage":
                    response.NextMessage = uint.TryParse(value, out var nextMessage) ? nextMessage : (uint?)null;
                    return;
                case "permission":
                    response.Permission = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
                    return;
                case "playercommands":
                    response.PlayerCommands = SplitEditorCommands(value);
                    return;
                case "servercommands":
                    response.ServerCommands = SplitEditorCommands(value);
                    return;
                case "price":
                    if (int.TryParse(value, out var price))
                        response.Price = Mathf.Max(0, price);
                    return;
                case "itemid":
                    if (int.TryParse(value, out var itemId))
                        response.Currency.ItemId = itemId;
                    return;
                case "skinid":
                    if (ulong.TryParse(value, out var skinId))
                        response.Currency.SkinId = skinId;
                    return;
                case "cooldown":
                    if (int.TryParse(value, out var cooldown))
                        response.Cooldown = Mathf.Max(0, cooldown);
                    return;
            }
        }

        private string GetArgText(ConsoleSystem.Arg arg, int start)
        {
            if (arg.Args == null || arg.Args.Length <= start)
                return string.Empty;

            var values = new List<string>();
            for (var index = start; index < arg.Args.Length; index++)
                values.Add(arg.GetString(index));
            return string.Join(" ", values);
        }

        private List<string> SplitEditorCommands(string value)
        {
            return value.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries).Select(command => command.Trim()).Where(command => command.Length > 0).ToList();
        }

        private void EditNpc(BasePlayer player, EditorSession editor, int index)
        {
            var keys = GetSortedNpcKeys(player);
            if (index < 0 || index >= keys.Count)
                return;

            var key = keys[index];
            var talker = TalkerSpawnsData[key];
            editor.EditingSpawn = false;
            editor.SelectedNpc = key;
            editor.NewNpcName = talker.Name;
            editor.NewNpcConversation = talker.ConversationFile;
            editor.ConversationFile = talker.ConversationFile;
            if (TryLoadConversation(talker.ConversationFile, out var conversation))
            {
                editor.Conversation = CloneConversation(conversation);
                editor.MessageId = editor.Conversation.Keys.OrderBy(id => id).FirstOrDefault();
                editor.ResponseIndex = -1;
            }
            DrawNpcConversationEditor(player);
        }

        private void EditNpcSpawn(BasePlayer player, EditorSession editor, int index)
        {
            var keys = GetSortedNpcKeys(player);
            if (index < 0 || index >= keys.Count)
                return;

            var key = keys[index];
            var talker = TalkerSpawnsData[key];
            editor.SelectedNpc = key;
            editor.EditingSpawn = true;
            editor.Conversation = null;
            editor.SpawnName = talker.Name;
            editor.SpawnKit = talker.Kit ?? string.Empty;
            editor.SpawnUseCommands = string.Join(" | ", talker.useCommand ?? new List<string>());
            editor.SpawnVendingMachines = string.Join(" | ", talker.VendingMachines ?? new HashSet<string>());
            editor.SpawnCallOnUse = talker.CallOnUseNpc;
            editor.SpawnCommandCloses = talker.useCommandClose;
            DrawNpcConversationEditor(player);
        }

        private void SetNpcSpawnPosition(BasePlayer player, EditorSession editor)
        {
            if (string.IsNullOrEmpty(editor.SelectedNpc) || !TalkerSpawnsData.TryGetValue(editor.SelectedNpc, out var talker))
                return;

            var originalPosition = talker.Position;
            var originalRotation = talker.Rotation;
            var originalMonument = talker.Monument;
            talker.Position = GetSavedNpcPosition(player, talker);
            talker.Rotation = GetSavedNpcRotation(player, talker);
            SaveTalkerSpawns();
            if (TryStartVehiclePlacementSetup(player, editor, talker))
            {
                editor.OriginalNpcPosition = originalPosition;
                editor.OriginalNpcRotation = originalRotation;
                editor.OriginalNpcMonument = originalMonument;
                editor.VehiclePlacementPending = true;
                player.ChatMessage(Lang("EditorVehiclePlacementRestarted", player));
                CuiHelper.DestroyUi(player, Ui.Editor);
                return;
            }
            DrawEditorContent(player, editor);
        }

        private bool TryStartVehiclePlacementSetup(BasePlayer player, EditorSession editor, SavedTalker talker)
        {
            var addonName = editor.SelectedNpc;
            if (!VehicleAddonDataFileExists(addonName) || !LoadOrCreateVehicles(addonName, out var vehicles) || vehicles.Count == 0)
                return false;
            var firstProfile = vehicles.Values.FirstOrDefault(profile => profile != null);
            if (firstProfile == null)
                return false;
            var vehicleType = GetVehicleType(vehicles);
            if (string.IsNullOrEmpty(vehicleType))
                return false;
            editor.OriginalVehicleInfo = JsonConvert.DeserializeObject<VehicleInfo>(JsonConvert.SerializeObject(vehicles));
            var monument = string.IsNullOrEmpty(talker.Monument) ? null : GetSavedNpcMonument(talker);
            player.gameObject.AddComponent<AddVehicleBehavior>().StartCreateConvo(player, addonName, vehicleType, 3, monument == null ? "false" : "true", monument, firstProfile.fuleAmount, firstProfile.teamlock, firstProfile.skinID, firstProfile.presets, false);
            return true;
        }

        private void CompleteVehiclePlacement(BasePlayer player, string addonName)
        {
            if (player == null || !EditorSessions.TryGetValue(player.userID, out var editor) || editor.SelectedNpc != addonName || !editor.VehiclePlacementPending)
                return;
            DrawNpcConversationEditor(player);
        }

        private void SaveVehiclePlacement(BasePlayer player, EditorSession editor)
        {
            editor.VehiclePlacementPending = false;
            editor.OriginalVehicleInfo = null;
            SaveNpcSpawnFromEditor(player, editor);
        }

        private void CancelVehiclePlacement(BasePlayer player, EditorSession editor)
        {
            if (string.IsNullOrEmpty(editor.SelectedNpc) || !TalkerSpawnsData.TryGetValue(editor.SelectedNpc, out var talker))
                return;
            talker.Position = editor.OriginalNpcPosition;
            talker.Rotation = editor.OriginalNpcRotation;
            talker.Monument = editor.OriginalNpcMonument;
            SaveTalkerSpawns();
            if (editor.OriginalVehicleInfo != null)
                SaveVehicles(editor.SelectedNpc, editor.OriginalVehicleInfo);
            editor.VehiclePlacementPending = false;
            editor.OriginalVehicleInfo = null;
            player.ChatMessage(Lang("EditorVehiclePlacementCancelled", player));
            DrawNpcConversationEditor(player);
        }

        private string GetVehicleType(VehicleInfo vehicles)
        {
            if (vehicles.ContainsKey("minicopter"))
                return "copter";
            if (vehicles.ContainsKey("snow"))
                return "snowmobile";
            if (vehicles.ContainsKey("rowboat"))
                return "boat";
            if (vehicles.ContainsKey("pedaltrike"))
                return "bike";
            if (vehicles.Keys.Any(key => int.TryParse(key, out var number)))
                return "modularcar";
            return string.Empty;
        }

        private void ToggleNpcSpawnMode(BasePlayer player, EditorSession editor)
        {
            if (string.IsNullOrEmpty(editor.SelectedNpc) || !TalkerSpawnsData.TryGetValue(editor.SelectedNpc, out var talker))
                return;

            var worldPosition = GetTalkerWorldPosition(talker);
            if (string.IsNullOrEmpty(talker.Monument))
            {
                var monument = GetClosestMonument(worldPosition);
                if (monument == null || !GetMonumentName(monument, out var monumentName) || string.IsNullOrEmpty(monumentName))
                {
                    player.ChatMessage(Lang("EditorNoMonument", player));
                    return;
                }

                talker.Position = monument.transform.InverseTransformPoint(worldPosition);
                talker.Rotation = new Vector3(0, (talker.Rotation.y - monument.transform.rotation.eulerAngles.y + 360) % 360, 0);
                talker.Monument = monumentName;
            }
            else
            {
                var monument = GetSavedNpcMonument(talker);
                if (monument != null)
                    talker.Rotation = (monument.transform.rotation * Quaternion.Euler(talker.Rotation)).eulerAngles;
                talker.Position = worldPosition;
                talker.Monument = string.Empty;
            }

            SaveTalkerSpawns();
            DrawEditorContent(player, editor);
        }

        private Vector3 GetSavedNpcPosition(BasePlayer player, SavedTalker talker)
        {
            if (string.IsNullOrEmpty(talker.Monument))
                return player.transform.position;

            foreach (var monument in TerrainMeta.Path.Monuments)
            {
                if (monument != null && GetMonumentName(monument, out var monumentName) && monumentName.Contains(talker.Monument, CompareOptions.IgnoreCase))
                    return monument.transform.InverseTransformPoint(player.transform.position);
            }
            return player.transform.position;
        }

        private Vector3 GetSavedNpcRotation(BasePlayer player, SavedTalker talker)
        {
            if (string.IsNullOrEmpty(talker.Monument))
                return new Vector3(0, player.viewAngles.y, 0);

            foreach (var monument in TerrainMeta.Path.Monuments)
            {
                if (monument != null && GetMonumentName(monument, out var monumentName) && monumentName.Contains(talker.Monument, CompareOptions.IgnoreCase))
                    return new Vector3(0, (player.viewAngles.y - monument.transform.rotation.eulerAngles.y + 360) % 360, 0);
            }
            return new Vector3(0, player.viewAngles.y, 0);
        }

        private void SaveNpcSpawnFromEditor(BasePlayer player, EditorSession editor)
        {
            if (string.IsNullOrEmpty(editor.SelectedNpc) || !TalkerSpawnsData.TryGetValue(editor.SelectedNpc, out var talker))
                return;

            var name = editor.SpawnName?.Trim();
            if (!IsValidEditorName(name))
            {
                player.ChatMessage(Lang("EditorInvalidName", player));
                return;
            }

            var newKey = name.ToLower();
            if (newKey != editor.SelectedNpc && TalkerSpawnsData.ContainsKey(newKey))
            {
                player.ChatMessage(Lang("EditorNameUsed", player));
                return;
            }

            KillTalkingNpc(talker);
            talker.Name = name;
            talker.Kit = editor.SpawnKit?.Trim() ?? string.Empty;
            talker.useCommand = SplitEditorCommands(editor.SpawnUseCommands ?? string.Empty);
            talker.VendingMachines = new HashSet<string>(SplitEditorCommands(editor.SpawnVendingMachines ?? string.Empty), StringComparer.OrdinalIgnoreCase);
            talker.CallOnUseNpc = editor.SpawnCallOnUse;
            talker.useCommandClose = editor.SpawnCommandCloses;
            if (newKey != editor.SelectedNpc)
                TalkerSpawnsData.Remove(editor.SelectedNpc);
            TalkerSpawnsData[newKey] = talker;
            editor.SelectedNpc = newKey;
            SpawnTalkingNpc(talker, name, GetSavedNpcMonument(talker));
            SaveTalkerSpawns();
            player.ChatMessage(Lang("EditorNpcSaved", player, name));
            DrawEditor(player);
        }

        private void DeleteNpcFromEditor(BasePlayer player, EditorSession editor)
        {
            if (string.IsNullOrEmpty(editor.SelectedNpc) || !TalkerSpawnsData.TryGetValue(editor.SelectedNpc, out var talker))
                return;

            var name = talker.Name;
            KillTalkingNpc(talker);
            TalkerSpawnsData.Remove(editor.SelectedNpc);
            SaveTalkerSpawns();
            editor.SelectedNpc = null;
            editor.EditingSpawn = false;
            CuiHelper.DestroyUi(player, Ui.EditorWarning);
            player.ChatMessage(Lang("EditorNpcDeleted", player, name));
            DrawEditor(player);
        }

        private MonumentInfo GetSavedNpcMonument(SavedTalker talker)
        {
            if (string.IsNullOrEmpty(talker.Monument))
                return null;

            foreach (var monument in TerrainMeta.Path.Monuments)
            {
                if (monument != null && GetMonumentName(monument, out var monumentName) && monumentName.Contains(talker.Monument, CompareOptions.IgnoreCase))
                    return monument;
            }
            return null;
        }

        private void TeleportToNpc(BasePlayer player, int index)
        {
            var keys = GetSortedNpcKeys(player);
            if (index < 0 || index >= keys.Count)
                return;

            player.Teleport(GetTalkerWorldPosition(TalkerSpawnsData[keys[index]]) + Vector3.up);
            CuiHelper.DestroyUi(player, Ui.Editor);
            EditorSessions.Remove(player.userID);
        }

        private List<string> GetSortedNpcKeys(BasePlayer player)
        {
            return TalkerSpawnsData.Keys.OrderBy(key => Vector3.Distance(player.transform.position, GetTalkerWorldPosition(TalkerSpawnsData[key])) <= 20f ? 0 : 1).ThenBy(key => Vector3.Distance(player.transform.position, GetTalkerWorldPosition(TalkerSpawnsData[key]))).ThenBy(key => TalkerSpawnsData[key].Name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private Vector3 GetTalkerWorldPosition(SavedTalker talker)
        {
            foreach (var instance in talker.Instances)
            {
                var npc = FindEntity(instance) as NPCTalking;
                if (npc != null && !npc.IsDestroyed)
                    return npc.transform.position;
            }

            if (!string.IsNullOrEmpty(talker.Monument))
            {
                foreach (var monument in TerrainMeta.Path.Monuments)
                {
                    if (monument != null && GetMonumentName(monument, out var monumentName) && monumentName.Contains(talker.Monument, CompareOptions.IgnoreCase))
                        return monument.transform.TransformPoint(talker.Position);
                }
            }
            return talker.Position;
        }

        private void SelectConversation(BasePlayer player, EditorSession editor, int index)
        {
            var names = GetConversationNames();
            if (index < 0 || index >= names.Count)
                return;

            if (!TryLoadConversation(names[index], out var conversation))
            {
                player.ChatMessage(Lang("EditorInvalidConversation", player));
                return;
            }

            editor.SelectedNpc = null;
            editor.ConversationFile = names[index];
            editor.Conversation = CloneConversation(conversation);
            editor.MessageId = editor.Conversation.Keys.OrderBy(id => id).FirstOrDefault();
            editor.ResponseIndex = -1;
            DrawEditorContent(player, editor);
        }

        private void CreateNewNpcConversation(BasePlayer player, EditorSession editor)
        {
            var name = editor.ConversationNameInput?.Trim();
            if (!IsValidEditorName(name))
            {
                player.ChatMessage(Lang("EditorInvalidName", player));
                return;
            }

            if (GetConversationNames().Any(conversationName => conversationName.Equals(name, StringComparison.OrdinalIgnoreCase)))
            {
                player.ChatMessage(Lang("EditorConversationExists", player));
                return;
            }

            SaveConversation(name, new ConversationTree { [0] = new Dialogue { Message = string.Empty } });
            editor.NewNpcConversation = name;
            editor.ConversationNameInput = string.Empty;
            CuiHelper.DestroyUi(player, Ui.EditorWarning);
            player.ChatMessage(Lang("EditorConversationCreated", player, name));
            DrawEditorContent(player, editor);
        }

        private void SubmitConversationName(BasePlayer player, EditorSession editor)
        {
            var name = editor.ConversationNameInput?.Trim();
            if (!IsValidEditorName(name))
            {
                player.ChatMessage(Lang("EditorInvalidName", player));
                return;
            }

            if (GetConversationNames().Any(conversationName => conversationName.Equals(name, StringComparison.OrdinalIgnoreCase)))
            {
                player.ChatMessage(Lang("EditorConversationExists", player));
                return;
            }

            if (!editor.ConversationNameForClone)
            {
                CreateNewNpcConversation(player, editor);
                return;
            }

            editor.NewNpcConversation = name;
            editor.CloneConversationForNewNpc = true;
            CuiHelper.DestroyUi(player, Ui.EditorWarning);
            DrawNewNpcConversationPicker(player, editor);
        }

        private void SelectNewNpcConversation(BasePlayer player, EditorSession editor, int index)
        {
            var names = GetConversationNames();
            if (index < 0 || index >= names.Count)
                return;

            var sourceName = names[index];
            if (!editor.CloneConversationForNewNpc)
            {
                editor.PendingConversationFile = sourceName;
                editor.PendingConversationForExistingNpc = false;
                DrawSharedConversationWarning(player, editor);
                return;
            }

            var cloneName = editor.NewNpcConversation?.Trim();
            if (!IsValidEditorName(cloneName))
            {
                player.ChatMessage(Lang("EditorEnterCloneName", player));
                return;
            }

            if (GetConversationNames().Any(conversationName => conversationName.Equals(cloneName, StringComparison.OrdinalIgnoreCase)))
            {
                player.ChatMessage(Lang("EditorConversationExists", player));
                return;
            }

            if (!TryLoadConversation(sourceName, out var conversation))
            {
                player.ChatMessage(Lang("EditorInvalidConversation", player));
                return;
            }

            SaveConversation(cloneName, CloneConversation(conversation));
            editor.CloneConversationForNewNpc = false;
            CuiHelper.DestroyUi(player, Ui.EditorConversationPicker);
            player.ChatMessage(Lang("EditorConversationCreated", player, cloneName));
            DrawEditorContent(player, editor);
        }

        private void ConfirmNewNpcConversation(BasePlayer player, EditorSession editor)
        {
            if (string.IsNullOrEmpty(editor.PendingConversationFile))
                return;

            if (editor.PendingConversationForExistingNpc)
            {
                ApplyConversationFromEditor(player, editor, editor.PendingConversationFile);
                editor.PendingConversationFile = null;
                editor.PendingConversationForExistingNpc = false;
                CuiHelper.DestroyUi(player, Ui.EditorWarning);
                return;
            }

            editor.NewNpcConversation = editor.PendingConversationFile;
            editor.PendingConversationFile = null;
            CuiHelper.DestroyUi(player, Ui.EditorWarning);
            CuiHelper.DestroyUi(player, Ui.EditorConversationPicker);
            DrawEditorContent(player, editor);
        }

        private ConversationTree CloneConversation(ConversationTree source)
        {
            var copy = new ConversationTree();
            foreach (var pair in source)
            {
                var dialogue = new Dialogue { Message = pair.Value.Message, MessageDisplayTime = pair.Value.MessageDisplayTime };
                foreach (var sourceResponse in pair.Value.Responses)
                {
                    dialogue.Responses.Add(new Response
                    {
                        Message = sourceResponse.Message,
                        Permission = sourceResponse.Permission,
                        PlayerCommands = new List<string>(sourceResponse.PlayerCommands ?? new List<string>()),
                        ServerCommands = new List<string>(sourceResponse.ServerCommands ?? new List<string>()),
                        NextMessage = sourceResponse.NextMessage,
                        Price = sourceResponse.Price,
                        Currency = new Currency { ItemId = sourceResponse.Currency?.ItemId ?? -932201673, SkinId = sourceResponse.Currency?.SkinId ?? 0 },
                        InsufficientFundsMessage = sourceResponse.InsufficientFundsMessage,
                        Cooldown = sourceResponse.Cooldown,
                        gCooldown = sourceResponse.gCooldown,
                        NeedsQuestClue = sourceResponse.NeedsQuestClue,
                        GrantsQuestClue = sourceResponse.GrantsQuestClue,
                        HideWithQuestClue = sourceResponse.HideWithQuestClue,
                        ObjectiveQuestId = sourceResponse.ObjectiveQuestId,
                        ObjectiveStep = sourceResponse.ObjectiveStep
                    });
                }
                copy[pair.Key] = dialogue;
            }
            return copy;
        }

        private List<string> GetConversationNames()
        {
            var names = new HashSet<string>(Conversations.Keys, StringComparer.OrdinalIgnoreCase);
            foreach (var talker in TalkerSpawnsData.Values)
            {
                if (!string.IsNullOrWhiteSpace(talker.ConversationFile))
                    names.Add(talker.ConversationFile);
            }

            var directory = Path.Combine(Interface.Oxide.DataDirectory, Name, "Conversations");
            if (Directory.Exists(directory))
            {
                foreach (var file in Directory.GetFiles(directory, "*.json"))
                    names.Add(Path.GetFileNameWithoutExtension(file));
            }
            return names.OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private bool IsValidEditorName(string value)
        {
            return !string.IsNullOrWhiteSpace(value) && value.All(character => char.IsLetterOrDigit(character) || character == ' ' || character == '-' || character == '_');
        }

        private void CycleEditorVehicleType(EditorSession editor)
        {
            var index = vehiclestypes.IndexOf(editor.VehicleType);
            editor.VehicleType = vehiclestypes[(index + 1) % vehiclestypes.Count];
        }

        private void CreateNpcFromEditor(BasePlayer player, EditorSession editor)
        {
            var name = editor.NewNpcName?.Trim();
            var conversationFile = editor.NewNpcConversation?.Trim();
            if (editor.NewNpcIsVehicle)
            {
                CreateVehicleNpcFromEditor(player, editor, name);
                return;
            }
            if (!IsValidEditorName(name) || !IsValidEditorName(conversationFile))
            {
                player.ChatMessage(Lang("EditorInvalidName", player));
                return;
            }
            if (TalkerSpawnsData.ContainsKey(name.ToLower()))
            {
                player.ChatMessage(Lang("EditorNameUsed", player));
                return;
            }
            if (!TryLoadConversation(conversationFile, out var conversation))
            {
                player.ChatMessage(Lang("EditorInvalidConversation", player));
                return;
            }

            MonumentInfo monument = null;
            if (editor.SpawnAtMonument)
            {
                monument = GetClosestMonument(player.transform.position);
                if (monument == null)
                {
                    player.ChatMessage(Lang("EditorNoMonument", player));
                    return;
                }
            }

            var talker = CreateTalker(name, player.transform.position, player.viewAngles, conversationFile, monument);
            if (talker == null)
                return;

            TalkerSpawnsData.Add(name.ToLower(), talker);
            SpawnTalkingNpc(talker, name, monument);
            SaveTalkerSpawns();
            SaveConversation(conversationFile, conversation);
            editor.SelectedNpc = name.ToLower();
            editor.NewNpcName = string.Empty;
            editor.NewNpcConversation = string.Empty;
            player.ChatMessage(Lang("EditorNpcCreated", player, name));
            DrawEditor(player);
        }

        private void CreateVehicleNpcFromEditor(BasePlayer player, EditorSession editor, string name)
        {
            if (!IsValidEditorName(name))
            {
                player.ChatMessage(Lang("EditorInvalidName", player));
                return;
            }
            var key = name.ToLower();
            if (TalkerSpawnsData.ContainsKey(key) || VehicleAddonDataFileExists(key) || ConvoFileExists(key))
            {
                player.ChatMessage(Lang("EditorNameUsed", player));
                return;
            }
            MonumentInfo monument = null;
            if (editor.SpawnAtMonument)
            {
                monument = GetClosestMonument(player.transform.position);
                if (monument == null)
                {
                    player.ChatMessage(Lang("EditorNoMonument", player));
                    return;
                }
            }
            var preset = editor.VehicleType == "modularcar" ? new CarPreset { CodeLock = editor.VehicleCodeLock, KeyLock = editor.VehicleKeyLock, EnginePartsTier = editor.VehicleEnginePartsTier, FreshWaterAmount = editor.VehicleFreshWaterAmount } : null;
            if (!checkInfo(player, key, editor.VehicleType, 3, editor.SpawnAtMonument.ToString().ToLower(), monument, editor.VehicleFuelAmount, editor.VehicleTeamLock, editor.VehicleSkinId, preset))
                return;
            player.ChatMessage(Lang("EditorVehicleSetupStarted", player));
            CuiHelper.DestroyUi(player, Ui.Editor);
            EditorSessions.Remove(player.userID);
        }

        private void SaveConversationFromEditor(BasePlayer player, EditorSession editor)
        {
            var name = editor.ConversationFile?.Trim();
            if (!IsValidEditorName(name) || editor.Conversation == null || editor.Conversation.Count == 0)
            {
                player.ChatMessage(Lang("EditorInvalidName", player));
                return;
            }

            SaveConversation(name, editor.Conversation);
            RegisterDataPermissions();
            editor.ConversationFile = name;
            AssignConversationToSelectedNpc(editor, name);
            player.ChatMessage(Lang("EditorConversationSaved", player, name));
            DrawNpcConversationEditor(player);
        }

        private void AssignConversationFromEditor(BasePlayer player, EditorSession editor, int index)
        {
            var names = GetConversationNames();
            if (index < 0 || index >= names.Count)
                return;

            editor.PendingConversationFile = names[index];
            editor.PendingConversationForExistingNpc = true;
            DrawSharedConversationWarning(player, editor);
        }

        private void ApplyConversationFromEditor(BasePlayer player, EditorSession editor, string name)
        {
            if (!TryLoadConversation(name, out var conversation))
            {
                player.ChatMessage(Lang("EditorInvalidConversation", player));
                return;
            }

            if (!AssignConversationToSelectedNpc(editor, name))
                return;

            editor.ConversationFile = name;
            editor.NewNpcConversation = name;
            editor.Conversation = CloneConversation(conversation);
            editor.MessageId = editor.Conversation.Keys.OrderBy(id => id).FirstOrDefault();
            editor.ResponseIndex = -1;
            editor.CloneConversationName = string.Empty;
            CuiHelper.DestroyUi(player, Ui.EditorConversationPicker);
            player.ChatMessage(Lang("EditorConversationAssigned", player, TalkerSpawnsData[editor.SelectedNpc].Name, name));
            DrawEditorContent(player, editor);
        }

        private void CloneConversationFromEditor(BasePlayer player, EditorSession editor)
        {
            var name = editor.CloneConversationName?.Trim();
            if (!IsValidEditorName(name) || editor.Conversation == null || editor.Conversation.Count == 0)
            {
                player.ChatMessage(Lang("EditorInvalidName", player));
                return;
            }

            if (GetConversationNames().Any(conversationName => conversationName.Equals(name, StringComparison.OrdinalIgnoreCase)))
            {
                player.ChatMessage(Lang("EditorConversationExists", player));
                return;
            }

            var conversation = CloneConversation(editor.Conversation);
            SaveConversation(name, conversation);
            RegisterDataPermissions();
            if (!AssignConversationToSelectedNpc(editor, name))
                return;

            var npcName = TalkerSpawnsData[editor.SelectedNpc].Name;
            editor.ConversationFile = name;
            editor.NewNpcConversation = name;
            editor.Conversation = conversation;
            editor.MessageId = editor.Conversation.Keys.OrderBy(id => id).FirstOrDefault();
            editor.ResponseIndex = -1;
            editor.CloneConversationName = string.Empty;
            CuiHelper.DestroyUi(player, Ui.EditorConversationPicker);
            player.ChatMessage(Lang("EditorConversationCloned", player, name, npcName));
            DrawEditorContent(player, editor);
        }

        private bool AssignConversationToSelectedNpc(EditorSession editor, string conversationFile)
        {
            if (string.IsNullOrEmpty(editor.SelectedNpc) || !TalkerSpawnsData.TryGetValue(editor.SelectedNpc, out var talker))
                return false;

            talker.ConversationFile = conversationFile;
            SaveTalkerSpawns();
            return true;
        }

        private void AddEditorMessage(BasePlayer player, EditorSession editor)
        {
            if (editor.Conversation == null)
                return;

            var messageId = editor.Conversation.Count == 0 ? 0 : editor.Conversation.Keys.Max() + 1;
            editor.Conversation[messageId] = new Dialogue { Message = string.Empty };
            editor.MessageId = messageId;
            editor.ResponseIndex = -1;
            DrawEditorContent(player, editor);
        }

        private void DeleteEditorMessage(BasePlayer player, EditorSession editor)
        {
            if (editor.MessageId == 0)
            {
                player.ChatMessage(Lang("EditorMessageZeroRequired", player));
                return;
            }

            if (editor.Conversation == null || editor.Conversation.Count <= 1)
                return;

            editor.Conversation.Remove(editor.MessageId);
            editor.MessageId = editor.Conversation.Keys.OrderBy(id => id).First();
            editor.ResponseIndex = -1;
            DrawEditorContent(player, editor);
        }

        private void AddEditorResponse(BasePlayer player, EditorSession editor)
        {
            if (editor.Conversation == null || !editor.Conversation.TryGetValue(editor.MessageId, out var dialogue))
                return;

            dialogue.Responses.Add(new Response { Message = string.Empty });
            editor.ResponseIndex = dialogue.Responses.Count - 1;
            DrawEditorContent(player, editor);
        }

        private void DeleteEditorResponse(BasePlayer player, EditorSession editor)
        {
            if (editor.Conversation == null || !editor.Conversation.TryGetValue(editor.MessageId, out var dialogue) || editor.ResponseIndex < 0 || editor.ResponseIndex >= dialogue.Responses.Count)
                return;

            dialogue.Responses.RemoveAt(editor.ResponseIndex);
            editor.ResponseIndex = -1;
            DrawEditorContent(player, editor);
        }

        private void ToggleEditorGlobalCooldown(BasePlayer player, EditorSession editor)
        {
            if (editor.Conversation == null || !editor.Conversation.TryGetValue(editor.MessageId, out var dialogue) || editor.ResponseIndex < 0 || editor.ResponseIndex >= dialogue.Responses.Count)
                return;

            dialogue.Responses[editor.ResponseIndex].gCooldown = !dialogue.Responses[editor.ResponseIndex].gCooldown;
            DrawEditorContent(player, editor);
        }

        private string EditorCommand(string action, string argument = null)
        {
            return string.IsNullOrEmpty(argument) ? $"{Commands.EditorAction} {EditorSecret} {action}" : $"{Commands.EditorAction} {EditorSecret} {action} {argument}";
        }

        private string EditorInputCommand(string field)
        {
            return $"{Commands.EditorInput} {EditorSecret} {field}";
        }

        private void DrawEditor(BasePlayer player)
        {
            if (!EditorSessions.ContainsKey(player.userID))
                return;

            CuiHelper.DestroyUi(player, Ui.Editor);
            var container = new CuiElementContainer();
            AddEditorPanel(container, "Overlay", Ui.Editor, "0 0 0 0.72", "0 0", "1 1", true);
            AddEditorPanel(container, Ui.Editor, $"{Ui.Editor}.Window", "0.075 0.086 0.105 0.98", "0.16 0.11", "0.84 0.89");
            AddEditorPanel(container, $"{Ui.Editor}.Window", $"{Ui.Editor}.Header", "0.055 0.149 0.196 1", "0 0.91", "1 1");
            AddEditorPanel(container, $"{Ui.Editor}.Window", $"{Ui.Editor}.Border", "0.12 0.55 0.72 0.9", "0 0", "1 0.006");
            AddEditorLabel(container, $"{Ui.Editor}.Header", Lang("EditorManagerTitle", player), 22, "0.035 0", "0.65 1", TextAnchor.MiddleLeft);
            AddEditorLabel(container, $"{Ui.Editor}.Header", Lang("EditorManagerHelp", player), 12, "0.60 0", "0.90 1", TextAnchor.MiddleRight);
            AddEditorButton(container, $"{Ui.Editor}.Header", "✕", EditorCommand("close"), "0.93 0.20", "0.98 0.80", "0.75 0.16 0.18 0.85");

            var keys = GetSortedNpcKeys(player);
            AddEditorLabel(container, $"{Ui.Editor}.Window", Lang("EditorExistingNpcs", player), 19, "0.05 0.82", "0.38 0.90", TextAnchor.MiddleLeft);
            AddEditorLabel(container, $"{Ui.Editor}.Window", Lang("EditorNpcCount", player, keys.Count), 12, "0.36 0.82", "0.76 0.90", TextAnchor.MiddleRight);
            AddEditorButton(container, $"{Ui.Editor}.Window", $"+ {Lang("EditorNewNpc", player)}", EditorCommand("newnpc"), "0.79 0.83", "0.95 0.895", "0.18 0.62 0.38 0.95");

            if (keys.Count == 0)
            {
                AddEditorLabel(container, $"{Ui.Editor}.Window", Lang("EditorNoNpcs", player), 18, "0.10 0.35", "0.90 0.70", TextAnchor.MiddleCenter);
                CuiHelper.AddUi(player, container);
                return;
            }

            AddEditorScrollView(container, $"{Ui.Editor}.Window", Ui.EditorNpcList, Mathf.Max(480, keys.Count * 58 + 12), "0.03 0.04", "0.97 0.80");
            for (var index = 0; index < keys.Count; index++)
            {
                var talker = TalkerSpawnsData[keys[index]];
                var distance = Vector3.Distance(player.transform.position, GetTalkerWorldPosition(talker));
                var top = -10 - index * 58;
                var bottom = top - 48;
                var row = $"{Ui.EditorNpcList}.Row.{index}";
                var rowColor = distance <= 20 ? "0.08 0.27 0.34 0.96" : index % 2 == 0 ? "0.10 0.12 0.15 0.96" : "0.075 0.09 0.115 0.96";
                AddEditorPanelOffset(container, Ui.EditorNpcList, row, rowColor, $"12 {bottom}", $"-38 {top}");
                AddEditorLabel(container, row, talker.Name, 15, "0.025 0.50", "0.34 1", TextAnchor.MiddleLeft);
                AddEditorLabel(container, row, Lang("EditorConversation", player, talker.ConversationFile), 10, "0.025 0", "0.48 0.50", TextAnchor.MiddleLeft);
                AddEditorLabel(container, row, distance <= 20 ? Lang("EditorNearbyDistance", player, distance) : Lang("EditorDistance", player, distance), 12, "0.47 0", "0.61 1", TextAnchor.MiddleCenter);
                AddEditorButton(container, row, Lang("EditorTeleport", player), EditorCommand("teleportnpc", index.ToString()), "0.62 0.14", "0.74 0.86", "0.12 0.45 0.66 0.95");
                AddEditorButton(container, row, Lang("EditorEditConversation", player), EditorCommand("editnpc", index.ToString()), "0.75 0.14", "0.88 0.86", "0.12 0.45 0.66 0.95");
                AddEditorButton(container, row, Lang("EditorEdit", player), EditorCommand("editspawn", index.ToString()), "0.89 0.14", "0.99 0.86", "0.18 0.62 0.38 0.95");
            }
            CuiHelper.AddUi(player, container);
        }

        private void DrawNpcConversationEditor(BasePlayer player)
        {
            if (!EditorSessions.TryGetValue(player.userID, out var editor))
                return;

            CuiHelper.DestroyUi(player, Ui.Editor);
            var container = new CuiElementContainer();
            AddEditorPanel(container, "Overlay", Ui.Editor, "0 0 0 0.86", "0 0", "1 1", true);
            AddEditorPanel(container, Ui.Editor, $"{Ui.Editor}.Window", "0.075 0.086 0.105 0.98", "0.16 0.11", "0.84 0.89");
            AddEditorPanel(container, $"{Ui.Editor}.Window", $"{Ui.Editor}.Header", "0.055 0.149 0.196 1", "0 0.91", "1 1");
            AddEditorPanel(container, $"{Ui.Editor}.Window", $"{Ui.Editor}.Border", "0.12 0.55 0.72 0.9", "0 0", "1 0.006");
            var title = !string.IsNullOrEmpty(editor.SelectedNpc) && TalkerSpawnsData.TryGetValue(editor.SelectedNpc, out var selectedTalker) ? editor.EditingSpawn ? Lang("EditorEditSpawnTitle", player, selectedTalker.Name) : Lang("EditorEditNpcTitle", player, selectedTalker.Name) : Lang("EditorCreateNpcTitle", player);
            AddEditorLabel(container, $"{Ui.Editor}.Header", title, 22, "0.035 0", "0.70 1", TextAnchor.MiddleLeft);
            AddEditorButton(container, $"{Ui.Editor}.Header", Lang("EditorBack", player), EditorCommand("back"), "0.75 0.20", "0.88 0.80", "0.12 0.45 0.66 0.95");
            AddEditorButton(container, $"{Ui.Editor}.Header", Lang("EditorClose", player), EditorCommand("close"), "0.94 0.18", "0.985 0.82", "0.68 0.08 0.10 1");
            if (editor.Conversation == null)
                AddEditorButton(container, $"{Ui.Editor}.Window", Lang("EditorNewConversation", player), EditorCommand("newconversation"), "0.73 0.82", "0.97 0.885", "0.12 0.45 0.66 0.95");
            AddEditorPanel(container, $"{Ui.Editor}.Window", Ui.EditorContent, "0.10 0.12 0.15 1", "0.03 0.04", "0.97 0.89");
            CuiHelper.AddUi(player, container);
            DrawEditorContent(player, editor);
        }

        private void DrawEditorContent(BasePlayer player, EditorSession editor)
        {
            CuiHelper.DestroyUi(player, Ui.EditorContent);
            var container = new CuiElementContainer();
            AddEditorPanel(container, $"{Ui.Editor}.Window", Ui.EditorContent, "0.10 0.12 0.15 1", "0.03 0.04", "0.97 0.89");
            if (editor.EditingSpawn && !string.IsNullOrEmpty(editor.SelectedNpc) && TalkerSpawnsData.TryGetValue(editor.SelectedNpc, out var spawnTalker))
                DrawNpcSpawnEditor(container, player, editor, spawnTalker);
            else if (editor.Conversation != null)
                DrawConversationEditor(container, player, editor);
            else if (!string.IsNullOrEmpty(editor.SelectedNpc) && TalkerSpawnsData.TryGetValue(editor.SelectedNpc, out var talker))
                DrawSelectedNpc(container, player, talker);
            else
                DrawNewNpcEditor(container, player, editor);
            CuiHelper.AddUi(player, container);
        }

        private void DrawNewNpcEditor(CuiElementContainer container, BasePlayer player, EditorSession editor)
        {
            AddEditorLabel(container, Ui.EditorContent, Lang("EditorNewNpc", player), 18, "0.05 0.90", "0.95 0.98", TextAnchor.MiddleLeft);
            AddEditorInput(container, Ui.EditorContent, $"{Ui.EditorContent}.NpcName", editor.NewNpcName, Lang("EditorNpcName", player), EditorInputCommand("npcname"), "0.05 0.76", "0.95 0.84");
            AddEditorButton(container, Ui.EditorContent, Lang(editor.NewNpcIsVehicle ? "EditorNpcTypeVehicle" : "EditorNpcTypeTalking", player), EditorCommand("togglenpcvehicle"), "0.05 0.66", "0.95 0.73", editor.NewNpcIsVehicle ? "0.18 0.58 0.34 1" : "0.25 0.28 0.31 1");
            if (editor.NewNpcIsVehicle)
            {
                DrawNewVehicleNpcEditor(container, player, editor);
                return;
            }
            AddEditorPanel(container, Ui.EditorContent, $"{Ui.EditorContent}.NpcConversation", "0.22 0.25 0.28 1", "0.05 0.55", "0.95 0.63");
            AddEditorLabel(container, $"{Ui.EditorContent}.NpcConversation", Lang("EditorSelectedConversation", player, string.IsNullOrEmpty(editor.NewNpcConversation) ? Lang("EditorNoConversationSelected", player) : editor.NewNpcConversation), 12, "0.03 0", "0.97 1", TextAnchor.MiddleLeft);
            AddEditorButton(container, Ui.EditorContent, Lang("EditorUseExistingConversation", player), EditorCommand("newnpcexisting"), "0.05 0.44", "0.34 0.51", "0.12 0.45 0.66 0.95");
            AddEditorButton(container, Ui.EditorContent, Lang("EditorCreateNewConversation", player), EditorCommand("newnpcconversation"), "0.355 0.44", "0.645 0.51", "0.12 0.45 0.66 0.95");
            AddEditorButton(container, Ui.EditorContent, Lang("EditorCloneExistingConversation", player), EditorCommand("newnpcclone"), "0.66 0.44", "0.95 0.51", "0.12 0.45 0.66 0.95");
            AddEditorButton(container, Ui.EditorContent, Lang("EditorSpawnAtMonument", player, editor.SpawnAtMonument), EditorCommand("togglemonument"), "0.05 0.33", "0.95 0.40", editor.SpawnAtMonument ? "0.18 0.58 0.34 1" : "0.25 0.28 0.31 1");
            AddEditorButton(container, Ui.EditorContent, Lang("EditorCreateNpc", player), EditorCommand("createnpc"), "0.05 0.20", "0.95 0.29", "0.18 0.58 0.34 1");
        }

        private void DrawNewVehicleNpcEditor(CuiElementContainer container, BasePlayer player, EditorSession editor)
        {
            AddEditorButton(container, Ui.EditorContent, Lang("EditorVehicleType", player, Lang($"EditorVehicleType{editor.VehicleType}", player)), EditorCommand("cyclevehicletype"), "0.05 0.56", "0.48 0.63", "0.12 0.45 0.66 0.95");
            AddEditorButton(container, Ui.EditorContent, Lang("EditorSpawnAtMonument", player, editor.SpawnAtMonument), EditorCommand("togglemonument"), "0.52 0.56", "0.95 0.63", editor.SpawnAtMonument ? "0.18 0.58 0.34 1" : "0.25 0.28 0.31 1");
            AddEditorInput(container, Ui.EditorContent, $"{Ui.EditorContent}.VehicleFuel", editor.VehicleFuelAmount.ToString(), Lang("EditorVehicleFuel", player), EditorInputCommand("vehiclefuel"), "0.05 0.45", "0.34 0.52");
            AddEditorInput(container, Ui.EditorContent, $"{Ui.EditorContent}.VehicleSkin", editor.VehicleSkinId, Lang("EditorVehicleSkin", player), EditorInputCommand("vehicleskinid"), "0.36 0.45", "0.66 0.52");
            AddEditorButton(container, Ui.EditorContent, Lang("EditorVehicleTeamLock", player, editor.VehicleTeamLock), EditorCommand("toggleteamlock"), "0.68 0.45", "0.95 0.52", editor.VehicleTeamLock ? "0.18 0.58 0.34 1" : "0.25 0.28 0.31 1");
            if (editor.VehicleType == "modularcar")
            {
                AddEditorButton(container, Ui.EditorContent, Lang("EditorVehicleCodeLock", player, editor.VehicleCodeLock), EditorCommand("togglevehiclecodelock"), "0.05 0.35", "0.28 0.42", editor.VehicleCodeLock ? "0.18 0.58 0.34 1" : "0.25 0.28 0.31 1");
                AddEditorButton(container, Ui.EditorContent, Lang("EditorVehicleKeyLock", player, editor.VehicleKeyLock), EditorCommand("togglevehiclekeylock"), "0.30 0.35", "0.53 0.42", editor.VehicleKeyLock ? "0.18 0.58 0.34 1" : "0.25 0.28 0.31 1");
                AddEditorInput(container, Ui.EditorContent, $"{Ui.EditorContent}.VehicleTier", editor.VehicleEnginePartsTier.ToString(), Lang("EditorVehicleEngineTier", player), EditorInputCommand("vehicleenginetier"), "0.55 0.35", "0.74 0.42");
                AddEditorInput(container, Ui.EditorContent, $"{Ui.EditorContent}.VehicleWater", editor.VehicleFreshWaterAmount.ToString(), Lang("EditorVehicleWater", player), EditorInputCommand("vehiclewater"), "0.76 0.35", "0.95 0.42");
            }
            AddEditorLabel(container, Ui.EditorContent, Lang("EditorVehicleSpawnHelp", player), 12, "0.05 0.23", "0.95 0.32", TextAnchor.MiddleCenter);
            AddEditorButton(container, Ui.EditorContent, Lang("EditorCreateVehicleNpc", player), EditorCommand("createnpc"), "0.05 0.10", "0.95 0.19", "0.18 0.58 0.34 1");
        }

        private void DrawSelectedNpc(CuiElementContainer container, BasePlayer player, SavedTalker talker)
        {
            AddEditorLabel(container, Ui.EditorContent, talker.Name, 20, "0.05 0.88", "0.95 0.98", TextAnchor.MiddleLeft);
            AddEditorLabel(container, Ui.EditorContent, $"{Lang("EditorConversationFile", player)}: {talker.ConversationFile}", 13, "0.05 0.77", "0.95 0.85", TextAnchor.MiddleLeft);
            AddEditorLabel(container, Ui.EditorContent, $"{Lang("EditorPosition", player)}: {talker.Position}", 12, "0.05 0.67", "0.95 0.75", TextAnchor.MiddleLeft);
            AddEditorLabel(container, Ui.EditorContent, $"{Lang("EditorMonument", player)}: {(string.IsNullOrEmpty(talker.Monument) ? Lang("EditorNo", player) : talker.Monument)}", 12, "0.05 0.53", "0.95 0.65", TextAnchor.UpperLeft);
        }

        private void DrawNpcSpawnEditor(CuiElementContainer container, BasePlayer player, EditorSession editor, SavedTalker talker)
        {
            AddEditorInput(container, Ui.EditorContent, $"{Ui.EditorContent}.SpawnName", editor.SpawnName, Lang("EditorNpcName", player), EditorInputCommand("spawnname"), "0.03 0.86", "0.48 0.95");
            AddEditorInput(container, Ui.EditorContent, $"{Ui.EditorContent}.SpawnKit", editor.SpawnKit, Lang("EditorNpcKit", player), EditorInputCommand("spawnkit"), "0.52 0.86", "0.97 0.95");
            AddEditorInput(container, Ui.EditorContent, $"{Ui.EditorContent}.SpawnCommands", editor.SpawnUseCommands, Lang("EditorNpcUseCommands", player), EditorInputCommand("spawnusecommands"), "0.03 0.72", "0.97 0.81");
            AddEditorInput(container, Ui.EditorContent, $"{Ui.EditorContent}.SpawnVending", editor.SpawnVendingMachines, Lang("EditorNpcVendingMachines", player), EditorInputCommand("spawnvendingmachines"), "0.03 0.58", "0.97 0.67");
            AddEditorButton(container, Ui.EditorContent, Lang("EditorNpcCallOnUse", player, editor.SpawnCallOnUse), EditorCommand("togglespawncallonuse"), "0.03 0.45", "0.48 0.53", editor.SpawnCallOnUse ? "0.18 0.58 0.34 1" : "0.25 0.28 0.31 1");
            var commandCloseButton = $"{Ui.EditorContent}.CommandClose";
            AddEditorButton(container, Ui.EditorContent, commandCloseButton, Lang("EditorNpcCommandCloses", player, editor.SpawnCommandCloses), EditorCommand("togglespawncommandclose"), "0.52 0.45", "0.97 0.53", editor.SpawnCommandCloses ? "0.18 0.58 0.34 1" : "0.25 0.28 0.31 1");
            AddTooltip(container, commandCloseButton, Lang("EditorNpcCommandClosesHelp", player));
            AddEditorLabel(container, Ui.EditorContent, $"{Lang("EditorPosition", player)}: {talker.Position}", 12, "0.03 0.35", "0.48 0.42", TextAnchor.MiddleLeft);
            var spawnModeButton = $"{Ui.EditorContent}.SpawnMode";
            AddEditorButton(container, Ui.EditorContent, spawnModeButton, Lang("EditorSpawnMode", player, string.IsNullOrEmpty(talker.Monument) ? Lang("EditorSpawnModeLocal", player) : Lang("EditorSpawnModeMonument", player)), EditorCommand("togglespawnmode"), "0.52 0.34", "0.97 0.42", string.IsNullOrEmpty(talker.Monument) ? "0.25 0.28 0.31 1" : "0.18 0.58 0.34 1");
            AddTooltip(container, spawnModeButton, Lang("EditorSpawnModeHelp", player));
            AddEditorButton(container, Ui.EditorContent, Lang("EditorSetPosition", player), EditorCommand("setspawnposition"), "0.03 0.23", "0.97 0.31", "0.12 0.45 0.66 0.95");
            if (editor.VehiclePlacementPending)
            {
                AddEditorLabel(container, Ui.EditorContent, Lang("EditorVehiclePlacementComplete", player), 12, "0.03 0.16", "0.97 0.22", TextAnchor.MiddleCenter);
                AddEditorButton(container, Ui.EditorContent, Lang("EditorSaveVehiclePlacement", player), EditorCommand("savevehicleplacement"), "0.03 0.06", "0.62 0.14", "0.18 0.58 0.34 1");
                AddEditorButton(container, Ui.EditorContent, Lang("EditorCancelVehiclePlacement", player), EditorCommand("cancelvehicleplacement"), "0.64 0.06", "0.97 0.14", "0.68 0.08 0.10 1");
            }
            else
            {
                AddEditorButton(container, Ui.EditorContent, Lang("EditorSaveNpc", player), EditorCommand("savespawn"), "0.03 0.08", "0.72 0.18", "0.18 0.58 0.34 1");
                AddEditorButton(container, Ui.EditorContent, Lang("EditorDeleteNpc", player), EditorCommand("deletenpc"), "0.74 0.08", "0.97 0.18", "0.68 0.08 0.10 1");
            }
        }

        private void DrawConversationEditor(CuiElementContainer container, BasePlayer player, EditorSession editor)
        {
            AddEditorInput(container, Ui.EditorContent, $"{Ui.EditorContent}.ConversationName", editor.ConversationFile, Lang("EditorConversationFile", player), EditorInputCommand("conversationname"), "0.03 0.90", "0.53 0.98");
            if (!string.IsNullOrEmpty(editor.SelectedNpc))
                AddEditorButton(container, Ui.EditorContent, Lang("EditorSelectConversation", player), EditorCommand("chooseconversation"), "0.55 0.90", "0.72 0.98", "0.12 0.45 0.66 0.95");
            AddEditorButton(container, Ui.EditorContent, Lang("EditorSave", player), EditorCommand("saveconversation"), "0.74 0.90", "0.97 0.98", "0.18 0.58 0.34 1");

            var messageIds = editor.Conversation.Keys.OrderBy(id => id).ToList();
            AddEditorScrollView(container, Ui.EditorContent, Ui.EditorMessageList, Mathf.Max(240, messageIds.Count * 42 + 6), "0.03 0.60", "0.25 0.87");
            for (var index = 0; index < messageIds.Count; index++)
                AddEditorScrollButton(container, Ui.EditorMessageList, $"{Ui.EditorMessageList}.{index}", Lang("EditorMessageNumber", player, messageIds[index]), string.Empty, EditorCommand("message", messageIds[index].ToString()), index, editor.MessageId == messageIds[index], 40);
            AddEditorButton(container, Ui.EditorContent, Lang("EditorAddMessage", player), EditorCommand("addmessage"), "0.03 0.535", "0.25 0.585", "0.16 0.43 0.56 1");

            if (!editor.Conversation.TryGetValue(editor.MessageId, out var dialogue))
                return;

            AddEditorInput(container, Ui.EditorContent, $"{Ui.EditorContent}.Message", dialogue.Message, Lang("EditorMessage", player), EditorInputCommand("message"), "0.28 0.77", "0.97 0.87", 0.16f);
            AddEditorInput(container, Ui.EditorContent, $"{Ui.EditorContent}.Display", dialogue.MessageDisplayTime.ToString(CultureInfo.InvariantCulture), Lang("EditorDisplayTime", player), EditorInputCommand("displaytime"), "0.28 0.68", "0.62 0.75");
            if (editor.MessageId != 0)
                AddEditorButton(container, Ui.EditorContent, Lang("EditorDelete", player), EditorCommand("deletemessage"), "0.66 0.68", "0.97 0.75", "0.68 0.08 0.10 1");

            for (var index = 0; index < dialogue.Responses.Count; index++)
            {
                var left = 0.28f + index * 0.17f;
                if (left > 0.80f)
                    break;
                AddEditorButton(container, Ui.EditorContent, Lang("EditorResponseNumber", player, index + 1), EditorCommand("response", index.ToString()), $"{left.ToString("0.###", CultureInfo.InvariantCulture)} 0.60", $"{(left + 0.15f).ToString("0.###", CultureInfo.InvariantCulture)} 0.66", editor.ResponseIndex == index ? "0.10 0.48 0.68 1" : "0.25 0.28 0.31 1");
            }
            if (dialogue.Responses.Count < 4)
                AddEditorButton(container, Ui.EditorContent, Lang("EditorAddResponse", player), EditorCommand("addresponse"), "0.28 0.53", "0.62 0.59", "0.16 0.43 0.56 1");

            if (editor.ResponseIndex >= 0 && editor.ResponseIndex < dialogue.Responses.Count)
                DrawResponseEditor(container, player, editor, dialogue.Responses[editor.ResponseIndex]);
        }

        private void DrawConversationPicker(BasePlayer player, EditorSession editor)
        {
            if (string.IsNullOrEmpty(editor.SelectedNpc) || editor.Conversation == null)
                return;

            CuiHelper.DestroyUi(player, Ui.EditorConversationPicker);
            var container = new CuiElementContainer();
            AddEditorPanel(container, $"{Ui.Editor}.Window", Ui.EditorConversationPicker, "0.055 0.065 0.075 0.99", "0.08 0.08", "0.92 0.90");
            AddEditorPanel(container, Ui.EditorConversationPicker, $"{Ui.EditorConversationPicker}.Header", "0.055 0.149 0.196 1", "0 0.88", "1 1");
            AddEditorLabel(container, $"{Ui.EditorConversationPicker}.Header", Lang("EditorSelectConversationTitle", player), 18, "0.04 0", "0.80 1", TextAnchor.MiddleLeft);
            AddEditorButton(container, $"{Ui.EditorConversationPicker}.Header", Lang("EditorCancel", player), EditorCommand("closeconversationpicker"), "0.82 0.20", "0.97 0.80", "0.68 0.08 0.10 1");
            AddEditorInput(container, Ui.EditorConversationPicker, $"{Ui.EditorConversationPicker}.CloneName", editor.CloneConversationName, Lang("EditorCloneConversationName", player), EditorInputCommand("cloneconversationname"), "0.04 0.76", "0.64 0.84");
            AddEditorButton(container, Ui.EditorConversationPicker, Lang("EditorCloneConversation", player), EditorCommand("cloneconversation"), "0.66 0.76", "0.96 0.84", "0.18 0.62 0.38 0.95");
            var names = GetConversationNames();
            AddEditorScrollView(container, Ui.EditorConversationPicker, $"{Ui.EditorConversationPicker}.List", Mathf.Max(400, names.Count * 58 + 8), "0.04 0.05", "0.96 0.72");
            for (var index = 0; index < names.Count; index++)
                AddEditorScrollButton(container, $"{Ui.EditorConversationPicker}.List", $"{Ui.EditorConversationPicker}.List.{index}", names[index], Lang("EditorUseConversation", player), EditorCommand("assignconversation", index.ToString()), index, names[index].Equals(editor.ConversationFile, StringComparison.OrdinalIgnoreCase), 56);
            CuiHelper.AddUi(player, container);
        }

        private void DrawNewNpcConversationPicker(BasePlayer player, EditorSession editor)
        {
            if (editor.CloneConversationForNewNpc && !IsValidEditorName(editor.NewNpcConversation?.Trim()))
            {
                player.ChatMessage(Lang("EditorEnterCloneName", player));
                return;
            }

            CuiHelper.DestroyUi(player, Ui.EditorConversationPicker);
            var container = new CuiElementContainer();
            AddEditorPanel(container, $"{Ui.Editor}.Window", Ui.EditorConversationPicker, "0.055 0.065 0.075 0.99", "0.16 0.12", "0.84 0.88");
            AddEditorPanel(container, Ui.EditorConversationPicker, $"{Ui.EditorConversationPicker}.Header", "0.055 0.149 0.196 1", "0 0.86", "1 1");
            AddEditorLabel(container, $"{Ui.EditorConversationPicker}.Header", editor.CloneConversationForNewNpc ? Lang("EditorChooseCloneSource", player) : Lang("EditorChooseExistingConversation", player), 17, "0.04 0", "0.80 1", TextAnchor.MiddleLeft);
            AddEditorButton(container, $"{Ui.EditorConversationPicker}.Header", Lang("EditorCancel", player), EditorCommand("closeconversationpicker"), "0.82 0.20", "0.97 0.80", "0.68 0.08 0.10 1");
            var names = GetConversationNames();
            AddEditorScrollView(container, Ui.EditorConversationPicker, $"{Ui.EditorConversationPicker}.List", Mathf.Max(400, names.Count * 58 + 8), "0.04 0.05", "0.96 0.82");
            for (var index = 0; index < names.Count; index++)
                AddEditorScrollButton(container, $"{Ui.EditorConversationPicker}.List", $"{Ui.EditorConversationPicker}.List.{index}", names[index], editor.CloneConversationForNewNpc ? Lang("EditorCloneConversation", player) : Lang("EditorUseConversation", player), EditorCommand("selectnewnpcconversation", index.ToString()), index, false, 56);
            CuiHelper.AddUi(player, container);
        }

        private void DrawSharedConversationWarning(BasePlayer player, EditorSession editor)
        {
            CuiHelper.DestroyUi(player, Ui.EditorWarning);
            var container = new CuiElementContainer();
            AddEditorPanel(container, $"{Ui.Editor}.Window", Ui.EditorWarning, "0.12 0.55 0.72 1", "0.25 0.30", "0.75 0.70");
            AddEditorPanel(container, Ui.EditorWarning, $"{Ui.EditorWarning}.Inner", "0.075 0.086 0.105 1", "0.005 0.01", "0.995 0.99");
            AddEditorPanel(container, $"{Ui.EditorWarning}.Inner", $"{Ui.EditorWarning}.Header", "0.055 0.149 0.196 1", "0 0.76", "1 1");
            AddEditorLabel(container, $"{Ui.EditorWarning}.Header", Lang("EditorSharedConversationTitle", player), 17, "0.05 0", "0.95 1", TextAnchor.MiddleLeft);
            AddEditorLabel(container, $"{Ui.EditorWarning}.Inner", Lang("EditorSharedConversationWarning", player), 13, "0.07 0.42", "0.93 0.69", TextAnchor.MiddleCenter);
            AddEditorButton(container, $"{Ui.EditorWarning}.Inner", Lang("EditorCancel", player), EditorCommand("closenewnpcwarning"), "0.07 0.12", "0.46 0.31", "0.68 0.08 0.10 1");
            AddEditorButton(container, $"{Ui.EditorWarning}.Inner", Lang("EditorContinue", player), EditorCommand("confirmnewnpcconversation"), "0.54 0.12", "0.93 0.31", "0.18 0.58 0.34 1");
            CuiHelper.AddUi(player, container);
        }

        private void DrawConversationNamePrompt(BasePlayer player, EditorSession editor)
        {
            CuiHelper.DestroyUi(player, Ui.EditorWarning);
            var container = new CuiElementContainer();
            AddEditorPanel(container, $"{Ui.Editor}.Window", Ui.EditorWarning, "0.12 0.55 0.72 1", "0.25 0.31", "0.75 0.69");
            AddEditorPanel(container, Ui.EditorWarning, $"{Ui.EditorWarning}.Inner", "0.075 0.086 0.105 1", "0.005 0.01", "0.995 0.99");
            AddEditorPanel(container, $"{Ui.EditorWarning}.Inner", $"{Ui.EditorWarning}.Header", "0.055 0.149 0.196 1", "0 0.74", "1 1");
            AddEditorLabel(container, $"{Ui.EditorWarning}.Header", Lang("EditorConversationNameTitle", player), 17, "0.05 0", "0.95 1", TextAnchor.MiddleLeft);
            AddEditorLabel(container, $"{Ui.EditorWarning}.Inner", Lang("EditorConversationNamePrompt", player), 12, "0.07 0.56", "0.93 0.70", TextAnchor.MiddleLeft);
            AddEditorInput(container, $"{Ui.EditorWarning}.Inner", $"{Ui.EditorWarning}.Name", editor.ConversationNameInput, Lang("EditorConversationFile", player), EditorInputCommand("newconversationfilename"), "0.07 0.36", "0.93 0.54", 0.30f);
            AddEditorButton(container, $"{Ui.EditorWarning}.Inner", Lang("EditorCancel", player), EditorCommand("closeconversationname"), "0.07 0.10", "0.46 0.27", "0.68 0.08 0.10 1");
            AddEditorButton(container, $"{Ui.EditorWarning}.Inner", editor.ConversationNameForClone ? Lang("EditorCloneExistingConversation", player) : Lang("EditorCreateNewConversation", player), EditorCommand("submitconversationname"), "0.54 0.10", "0.93 0.27", "0.18 0.58 0.34 1");
            CuiHelper.AddUi(player, container);
        }

        private void DrawDeleteNpcWarning(BasePlayer player, EditorSession editor)
        {
            if (string.IsNullOrEmpty(editor.SelectedNpc) || !TalkerSpawnsData.TryGetValue(editor.SelectedNpc, out var talker))
                return;

            CuiHelper.DestroyUi(player, Ui.EditorWarning);
            var container = new CuiElementContainer();
            AddEditorPanel(container, $"{Ui.Editor}.Window", Ui.EditorWarning, "0.68 0.08 0.10 1", "0.25 0.30", "0.75 0.70");
            AddEditorPanel(container, Ui.EditorWarning, $"{Ui.EditorWarning}.Inner", "0.075 0.086 0.105 1", "0.005 0.01", "0.995 0.99");
            AddEditorPanel(container, $"{Ui.EditorWarning}.Inner", $"{Ui.EditorWarning}.Header", "0.32 0.04 0.05 1", "0 0.76", "1 1");
            AddEditorLabel(container, $"{Ui.EditorWarning}.Header", Lang("EditorDeleteNpcTitle", player, talker.Name), 17, "0.05 0", "0.95 1", TextAnchor.MiddleLeft);
            AddEditorLabel(container, $"{Ui.EditorWarning}.Inner", Lang("EditorDeleteNpcWarning", player), 14, "0.07 0.42", "0.93 0.69", TextAnchor.MiddleCenter);
            AddEditorButton(container, $"{Ui.EditorWarning}.Inner", Lang("EditorCancel", player), EditorCommand("closedeletenpc"), "0.07 0.12", "0.46 0.31", "0.25 0.28 0.31 1");
            AddEditorButton(container, $"{Ui.EditorWarning}.Inner", Lang("EditorDeleteNpc", player), EditorCommand("confirmdeletenpc"), "0.54 0.12", "0.93 0.31", "0.68 0.08 0.10 1");
            CuiHelper.AddUi(player, container);
        }

        private void DrawResponseEditor(CuiElementContainer container, BasePlayer player, EditorSession editor, Response response)
        {
            var panel = $"{Ui.EditorContent}.ResponsePanel";
            AddEditorPanel(container, Ui.EditorContent, panel, "0.12 0.55 0.72 1", "0.03 0.015", "0.97 0.505");
            AddEditorPanel(container, panel, $"{panel}.Inner", "0.075 0.086 0.105 1", "0.003 0.006", "0.997 0.994");
            AddEditorPanel(container, $"{panel}.Inner", $"{panel}.Header", "0.055 0.149 0.196 1", "0 0.87", "1 1");
            AddEditorLabel(container, $"{panel}.Header", Lang("EditorResponseNumber", player, editor.ResponseIndex + 1), 14, "0.03 0", "0.82 1", TextAnchor.MiddleLeft);
            AddEditorButton(container, $"{panel}.Header", Lang("EditorCommandHelp", player), EditorCommand("commandhelp"), "0.68 0.16", "0.88 0.84", "0.12 0.45 0.66 0.95");
            AddEditorButton(container, $"{panel}.Header", Lang("EditorClose", player), EditorCommand("closeresponse"), "0.90 0.16", "0.98 0.84", "0.68 0.08 0.10 1");
            AddEditorInput(container, $"{panel}.Inner", $"{panel}.ResponseMessage", response.Message, Lang("EditorResponse", player), EditorInputCommand("responsemessage"), "0.025 0.73", "0.975 0.84", 0.16f);
            AddEditorInput(container, $"{panel}.Inner", $"{panel}.Next", response.NextMessage?.ToString() ?? string.Empty, Lang("EditorNextMessage", player), EditorInputCommand("nextmessage"), "0.025 0.59", "0.31 0.70");
            AddEditorInput(container, $"{panel}.Inner", $"{panel}.Permission", response.Permission, Lang("EditorPermission", player), EditorInputCommand("permission"), "0.325 0.59", "0.69 0.70");
            AddEditorInput(container, $"{panel}.Inner", $"{panel}.Cooldown", response.Cooldown.ToString(), Lang("EditorCooldown", player), EditorInputCommand("cooldown"), "0.705 0.59", "0.975 0.70");
            AddEditorInput(container, $"{panel}.Inner", $"{panel}.PlayerCommands", string.Join(" | ", response.PlayerCommands), Lang("EditorPlayerCommands", player), EditorInputCommand("playercommands"), "0.025 0.45", "0.975 0.56");
            AddEditorInput(container, $"{panel}.Inner", $"{panel}.ServerCommands", string.Join(" | ", response.ServerCommands), Lang("EditorServerCommands", player), EditorInputCommand("servercommands"), "0.025 0.31", "0.975 0.42");
            AddEditorInput(container, $"{panel}.Inner", $"{panel}.Price", response.Price.ToString(), Lang("EditorPrice", player), EditorInputCommand("price"), "0.025 0.12", "0.19 0.25");
            AddEditorInput(container, $"{panel}.Inner", $"{panel}.ItemId", response.Currency.ItemId.ToString(), Lang("EditorItemId", player), EditorInputCommand("itemid"), "0.205 0.12", "0.44 0.25");
            AddEditorInput(container, $"{panel}.Inner", $"{panel}.SkinId", response.Currency.SkinId.ToString(), Lang("EditorSkinId", player), EditorInputCommand("skinid"), "0.455 0.12", "0.69 0.25");
            AddEditorButton(container, $"{panel}.Inner", Lang("EditorGlobalCooldown", player, response.gCooldown), EditorCommand("toggleglobal"), "0.705 0.12", "0.86 0.25", response.gCooldown ? "0.18 0.58 0.34 1" : "0.25 0.28 0.31 1");
            AddEditorButton(container, $"{panel}.Inner", Lang("EditorDelete", player), EditorCommand("deleteresponse"), "0.875 0.12", "0.975 0.25", "0.68 0.08 0.10 1");
        }

        private void DrawCommandHelp(BasePlayer player)
        {
            CuiHelper.DestroyUi(player, Ui.EditorCommandHelp);
            var container = new CuiElementContainer();
            AddEditorPanel(container, $"{Ui.Editor}.Window", Ui.EditorCommandHelp, "0.12 0.55 0.72 1", "0.16 0.19", "0.84 0.78");
            AddEditorPanel(container, Ui.EditorCommandHelp, $"{Ui.EditorCommandHelp}.Inner", "0.075 0.086 0.105 1", "0.004 0.007", "0.996 0.993");
            AddEditorPanel(container, $"{Ui.EditorCommandHelp}.Inner", $"{Ui.EditorCommandHelp}.Header", "0.055 0.149 0.196 1", "0 0.84", "1 1");
            AddEditorLabel(container, $"{Ui.EditorCommandHelp}.Header", Lang("EditorCommandHelpTitle", player), 18, "0.04 0", "0.82 1", TextAnchor.MiddleLeft);
            AddEditorButton(container, $"{Ui.EditorCommandHelp}.Header", Lang("EditorClose", player), EditorCommand("closecommandhelp"), "0.90 0.16", "0.98 0.84", "0.68 0.08 0.10 1");
            AddEditorLabel(container, $"{Ui.EditorCommandHelp}.Inner", Lang("EditorCommandHelpUserId", player), 13, "0.05 0.70", "0.95 0.79", TextAnchor.MiddleLeft);
            AddEditorLabel(container, $"{Ui.EditorCommandHelp}.Inner", Lang("EditorCommandHelpDisplayName", player), 13, "0.05 0.59", "0.95 0.68", TextAnchor.MiddleLeft);
            AddEditorLabel(container, $"{Ui.EditorCommandHelp}.Inner", Lang("EditorCommandHelpVending", player), 12, "0.05 0.48", "0.95 0.57", TextAnchor.MiddleLeft);
            AddEditorLabel(container, $"{Ui.EditorCommandHelp}.Inner", Lang("EditorCommandHelpGiveItem", player), 12, "0.05 0.37", "0.95 0.46", TextAnchor.MiddleLeft);
            AddEditorLabel(container, $"{Ui.EditorCommandHelp}.Inner", Lang("EditorCommandHelpPlayerCommands", player), 13, "0.05 0.25", "0.95 0.34", TextAnchor.MiddleLeft);
            AddEditorPanel(container, $"{Ui.EditorCommandHelp}.Inner", $"{Ui.EditorCommandHelp}.Example", "0.04 0.05 0.06 1", "0.05 0.08", "0.95 0.23");
            AddEditorLabel(container, $"{Ui.EditorCommandHelp}.Example", Lang("EditorCommandHelpPlayerExample", player), 13, "0.03 0", "0.97 1", TextAnchor.MiddleLeft);
            CuiHelper.AddUi(player, container);
        }

        private void AddEditorPanel(CuiElementContainer container, string parent, string name, string color, string anchorMin, string anchorMax, bool cursor = false)
        {
            container.Add(new CuiPanel { Image = { Color = color }, RectTransform = { AnchorMin = anchorMin, AnchorMax = anchorMax }, CursorEnabled = cursor }, parent, name);
        }

        private void AddEditorPanelOffset(CuiElementContainer container, string parent, string name, string color, string offsetMin, string offsetMax)
        {
            container.Add(new CuiPanel { Image = { Color = color }, RectTransform = { AnchorMin = "0 1", AnchorMax = "1 1", OffsetMin = offsetMin, OffsetMax = offsetMax } }, parent, name);
        }

        private void AddEditorLabel(CuiElementContainer container, string parent, string text, int fontSize, string anchorMin, string anchorMax, TextAnchor align)
        {
            container.Add(new CuiLabel { Text = { Text = text ?? string.Empty, FontSize = fontSize, Align = align, Color = Ui.Colors.White }, RectTransform = { AnchorMin = anchorMin, AnchorMax = anchorMax } }, parent);
        }

        private void AddEditorButton(CuiElementContainer container, string parent, string text, string command, string anchorMin, string anchorMax, string color)
        {
            container.Add(new CuiButton { Text = { Text = text ?? string.Empty, FontSize = 11, Align = TextAnchor.MiddleCenter, Color = Ui.Colors.White }, Button = { Command = command, Color = color }, RectTransform = { AnchorMin = anchorMin, AnchorMax = anchorMax } }, parent);
        }

        private void AddEditorButton(CuiElementContainer container, string parent, string name, string text, string command, string anchorMin, string anchorMax, string color)
        {
            container.Add(new CuiButton { Text = { Text = text ?? string.Empty, FontSize = 11, Align = TextAnchor.MiddleCenter, Color = Ui.Colors.White }, Button = { Command = command, Color = color }, RectTransform = { AnchorMin = anchorMin, AnchorMax = anchorMax } }, parent, name);
        }

        private class CuiTooltipComponent : ICuiComponent
        {
            public string Type => "Tooltip";
            [JsonProperty(PropertyName = "text")]
            public string Text;
            [JsonProperty(PropertyName = "tooltipType")]
            public string TooltipType = "AlwaysOnTop";
            [JsonProperty(PropertyName = "delay")]
            public string Delay = "Short";
            [JsonProperty(PropertyName = "position")]
            public string Position = "Auto";
            [JsonProperty(PropertyName = "offset")]
            public string Offset = "8 8";
        }

        private static void AddTooltip(CuiElementContainer container, string name, string text)
        {
            CuiElement element = container.FirstOrDefault(value => value.Name == name);
            if (element != null)
                element.Components.Add(new CuiTooltipComponent { Text = text });
        }

        private void AddEditorInput(CuiElementContainer container, string parent, string name, string value, string placeholder, string command, string anchorMin, string anchorMax, float labelWidth = 0.34f)
        {
            AddEditorPanel(container, parent, name, "0.22 0.25 0.28 1", anchorMin, anchorMax);
            var inputStart = labelWidth + 0.01f;
            AddEditorLabel(container, name, placeholder, 10, "0.025 0", $"{labelWidth.ToString(CultureInfo.InvariantCulture)} 1", TextAnchor.MiddleLeft);
            AddEditorPanel(container, name, $"{name}.InputBorder", "0.12 0.55 0.72 1", $"{inputStart.ToString(CultureInfo.InvariantCulture)} 0.12", "0.985 0.88");
            AddEditorPanel(container, $"{name}.InputBorder", $"{name}.InputArea", "0.075 0.09 0.11 1", "0.004 0.06", "0.996 0.94");
            container.Add(new CuiElement
            {
                Name = $"{name}.Input",
                Parent = $"{name}.InputArea",
                Components =
                {
                    new CuiInputFieldComponent { Text = value ?? string.Empty, Command = command, CharsLimit = 500, FontSize = 11, Align = TextAnchor.MiddleLeft, Color = Ui.Colors.White, NeedsKeyboard = true },
                    new CuiRectTransformComponent { AnchorMin = "0 0", AnchorMax = "1 1", OffsetMin = "8 0", OffsetMax = "-8 0" }
                }
            });
        }

        private void AddEditorScrollView(CuiElementContainer container, string parent, string name, float contentHeight, string anchorMin, string anchorMax)
        {
            container.Add(new CuiElement
            {
                Name = name,
                Parent = parent,
                Components =
                {
                    new CuiImageComponent { Color = "0.04 0.05 0.06 1" },
                    new CuiScrollViewComponent
                    {
                        Vertical = true,
                        Horizontal = false,
                        MovementType = ScrollRect.MovementType.Clamped,
                        Inertia = true,
                        DecelerationRate = 0.135f,
                        ScrollSensitivity = 20f,
                        ContentTransform = new CuiRectTransform { AnchorMin = "0 1", AnchorMax = "1 1", OffsetMin = $"0 -{contentHeight.ToString(CultureInfo.InvariantCulture)}", OffsetMax = "0 0", Pivot = "0.5 1" },
                        VerticalScrollbar = new CuiScrollbar { Invert = false, Size = 7f, TrackColor = "0.03 0.04 0.05 0.8", HandleColor = "0.12 0.55 0.72 0.8", HighlightColor = "0.16 0.66 0.86 0.9", PressedColor = "0.08 0.42 0.58 1" }
                    },
                    new CuiRectTransformComponent { AnchorMin = anchorMin, AnchorMax = anchorMax }
                }
            });
        }

        private void AddEditorScrollButton(CuiElementContainer container, string parent, string name, string title, string subtitle, string command, int index, bool selected, int height = 46)
        {
            var top = -4 - index * (height + 2);
            var bottom = top - height;
            container.Add(new CuiPanel { Image = { Color = selected ? "0.10 0.42 0.56 1" : "0.14 0.16 0.18 1" }, RectTransform = { AnchorMin = "0 1", AnchorMax = "1 1", OffsetMin = $"4 {bottom}", OffsetMax = $"-11 {top}" } }, parent, name);
            AddEditorLabel(container, name, title, 12, "0.04 0.42", "0.96 0.96", TextAnchor.MiddleLeft);
            if (!string.IsNullOrEmpty(subtitle))
                AddEditorLabel(container, name, subtitle, 9, "0.04 0.04", "0.96 0.43", TextAnchor.MiddleLeft);
            AddEditorButton(container, name, string.Empty, command, "0 0", "1 1", "0 0 0 0");
        }
        #endregion

        #region Functionality
        private void OpenVendingMachine(BasePlayer player, InvisibleVendingMachine vendingMachine)
        {
            vendingMachine.onlyOneUser = false;
            vendingMachine.SendSellOrders(player);
            vendingMachine.PlayerOpenLoot(player, "vendingmachine.customer", false);
            Interface.CallHook("OnVendingShopOpened", vendingMachine, player);
        }

        public bool GetMonumentName(MonumentInfo monument, out string monumentName)
        {
            monumentName = string.Empty;

            if (monument?.gameObject == null)
                return false;

            var gameObject = monument.gameObject;

            // Walk up the hierarchy until we hit a parent that looks like a root asset
            while (!string.IsNullOrEmpty(gameObject?.name) && !gameObject.name.StartsWith("assets/") && gameObject.transform?.parent != null)
            {
                gameObject = gameObject.transform.parent?.gameObject;
            }

            if (gameObject != null)
                monumentName = gameObject.name;

            if (string.IsNullOrEmpty(gameObject?.name) || gameObject.name.Contains("monument_marker.prefab"))
            {
                gameObject = monument.gameObject;

                if (gameObject == null)
                    return false;

                foreach (KeyValuePair<string, HashSet<GameObject>> spawnedPrefab in World.SpawnedPrefabs)
                {
                    string str = "";
                    HashSet<GameObject> gameObjectSet = new HashSet<GameObject>();
                    spawnedPrefab.Deconstruct(out str, out gameObjectSet);
                    string fallbackName50 = str;
                    if (gameObjectSet.Contains(gameObject))
                    {
                        monumentName = fallbackName50;
                        return true;
                    }
                }
                return false;
            }
            return true;
        }

        public static string GetCustomMarkerName(Transform t)
        {
            GameObject gameObject = t.gameObject;
            foreach (KeyValuePair<string, HashSet<GameObject>> spawnedPrefab in World.SpawnedPrefabs)
            {
                string str = "";
                HashSet<GameObject> gameObjectSet = new HashSet<GameObject>();
                spawnedPrefab.Deconstruct(out str, out gameObjectSet);
                string fallbackName50 = str;
                if (gameObjectSet.Contains(gameObject))
                    return fallbackName50;
            }
            return t.name;
        }

        MonumentInfo GetClosestMonument(Vector3 position)
        {
            float minDistance = float.MaxValue;
            MonumentInfo closestMonument = null;
            foreach (var monument in TerrainMeta.Path.Monuments)
            {
                if (!GetMonumentName(monument, out var monumentName) || monumentName.Contains("substation")) continue;
                var distance = Vector3.Distance(position, monument.transform.position);
                if (distance < minDistance)
                {
                    minDistance = distance;
                    closestMonument = monument;
                }
            }

            return closestMonument;
        }

        SavedTalker CreateTalker(string name, Vector3 position, Vector3 rotation, string conversationFile, MonumentInfo monument = null)
        {
            rotation = new Vector3(0, rotation.y, 0);
            string monumentName = "";
            if (monument != null)
            {
                if (!GetMonumentName(monument, out monumentName) || string.IsNullOrEmpty(monumentName))
                    return null;

                position = monument.transform.InverseTransformPoint(position);

                var localY = rotation.y - monument.transform.rotation.eulerAngles.y;
                rotation = new Vector3(0, (localY + 360) % 360, 0);
            }

            var newTalker = new SavedTalker()
            {
                Name = name,
                Position = position,
                Rotation = rotation,
                Monument = monumentName,
                Kit = "",
                useCommand = new List<string>()
            };

            if (!string.IsNullOrEmpty(conversationFile))
                newTalker.ConversationFile = conversationFile;

            return newTalker;
        }

        private void GetTalkerUserID(SavedTalker talker)
        {
            ulong newId = (ulong)UnityEngine.Random.Range(100000000000, 999999999999);
            talker.NpcUserID = newId;
            SaveTalkerSpawns();
        }

        // Case 004 actors have male recorded voices. Select a matching native model seed
        // before spawning, never change a live entity's network identity.
        private static bool RequiresCase004MaleModel(SavedTalker talker)
        {
            switch (talker.ConversationFile)
            {
                case "studio-dn-ia004-subject-1":
                case "studio-dn-ia004-subject-2":
                case "studio-dn-ia004-subject-3":
                case "studio-dn-ia004-subject-4":
                    return true;
                default:
                    return false;
            }
        }

        private static bool IsMaleModelSeed(ulong id)
        {
            // Rust's deterministic gender roll; restore Unity's RNG state afterwards.
            var previous = UnityEngine.Random.state;
            try
            {
                UnityEngine.Random.InitState(unchecked((int)(id + 4332UL)));
                return UnityEngine.Random.Range(0f, 1f) <= 0.5f;
            }
            finally
            {
                UnityEngine.Random.state = previous;
            }
        }

        private bool EnsureCase004MaleModel(SavedTalker talker)
        {
            if (!RequiresCase004MaleModel(talker)) return true;
            const ulong minId = 100000000000UL;
            const ulong maxId = 999999999999UL;
            ulong oldId = talker.NpcUserID;
            if (oldId >= minId && oldId <= maxId && IsMaleModelSeed(oldId)) return true;

            ulong candidate = oldId >= minId && oldId < maxId
                ? oldId + 1UL
                : minId + (ulong)UnityEngine.Random.Range(100000000, 999999999);
            for (int attempt = 0; attempt < 1024; attempt++)
            {
                if (candidate > maxId) candidate = minId;
                if (IsMaleModelSeed(candidate) &&
                    !TalkerSpawnsData.Values.Any(other => !ReferenceEquals(other, talker) && other.NpcUserID == candidate) &&
                    BasePlayer.FindByID(candidate) == null)
                {
                    talker.NpcUserID = candidate;
                    SaveTalkerSpawns();
                    Puts("Case 004: selected male model seed for " + talker.Name);
                    return true;
                }
                candidate++;
            }
            PrintWarning("Case 004: could not allocate a unique male model seed for " + talker.Name);
            return false;
        }

        // Distinct network identities with the same low 32-bit deterministic model seed.
        // Rust's gender roll uses this seed; full facial/body parity needs client validation.
        private bool EnsureStudioCloneModel(SavedTalker talker)
        {
            var definition = TalkingDefinition(talker.ConversationFile);
            if (definition == null || talker.NpcUserID != 0) return true;
            bool explicitClone = !string.IsNullOrWhiteSpace(definition.ModelSourceId);
            var sourceFile = explicitClone ? "studio-" + definition.ModelSourceId : talker.ConversationFile;
            var original = TalkerSpawnsData.Values.FirstOrDefault(other => !ReferenceEquals(other, talker) &&
                other.ConversationFile == sourceFile && other.NpcUserID != 0);
            if (original == null)
            {
                if (!explicitClone) return true;
                PrintWarning("NPC Studio: place the original NPC before spawning its clone: " + definition.ModelSourceId);
                return false;
            }
            const ulong step = 4294967296UL;
            const ulong min = 100000000000UL;
            const ulong max = 999999999999UL;
            ulong low = original.NpcUserID & 0xffffffffUL;
            for (ulong high = min / step; high <= max / step; high++)
            {
                ulong candidate = high * step + low;
                if (candidate < min || candidate > max || candidate == original.NpcUserID ||
                    TalkerSpawnsData.Values.Any(other => !ReferenceEquals(other, talker) && other.NpcUserID == candidate) ||
                    BasePlayer.FindByID(candidate) != null) continue;
                talker.NpcUserID = candidate;
                SaveTalkerSpawns();
                return true;
            }
            PrintWarning("NPC Studio: no unused matching model seed for " + talker.Name);
            return false;
        }

        NPCTalking SpawnTalkingNpc(SavedTalker talker, string nameconfig, MonumentInfo monument = null)
        {
            var spawnPosition = monument == null ? talker.Position : monument.transform.TransformPoint(new Vector3(-107.3504f, 12.1489f, -107.7641f));
            spawnPosition = monument == null ? talker.Position : monument.transform.TransformPoint(talker.Position);
            var uprightRotation = new Vector3(0, talker.Rotation.y, 0);
            var spawnRotation = monument == null ? Quaternion.Euler(uprightRotation) : monument.transform.rotation * Quaternion.Euler(uprightRotation);

            ConversationTree conversation = null;
            if (!TryLoadConversation(talker.ConversationFile, out conversation))
            {
                PrintError($"Unable to spawn Talking NPC {talker.Name} - Invalid conversation file: {talker.ConversationFile}");
                return null;
            }
            SaveConversation(talker.ConversationFile, conversation);

            if (!EnsureStudioCloneModel(talker) || !EnsureCase004MaleModel(talker)) return null;

            var talkerNpc = GameManager.server.CreateEntity("assets/prefabs/npc/bandit/shopkeepers/bandit_conversationalist.prefab", spawnPosition, spawnRotation) as NPCTalking;

            if (talkerNpc != null)
            {
                talkerNpc.enableSaving = false;
                if (talker.NpcUserID == 0)
                    GetTalkerUserID(talker);
                if (talker.NpcUserID != 0)
                {
                    talkerNpc.userID = talker.NpcUserID;
                    talkerNpc.UserIDString = talker.NpcUserID.ToString();
                }
                talkerNpc.Spawn();
                talkerNpc.skinID = 5600756007;
                talkerNpc.displayName = nameconfig;
                if (talker.Kit == null)
                    talker.Kit = "";
                if (talker.useCommand == null)
                    talker.useCommand = new List<string>();

                timer.Once(1f, () =>
                {
                    if (talkerNpc == null) return;

                    if (!string.IsNullOrEmpty(talker.Kit))
                    {
                        talkerNpc.inventory.Strip();
                        NextTick(() =>
                        {
                            if (talkerNpc == null) return;
                            Kits?.Call("GiveKit", talkerNpc, talker.Kit);
                        });
                    }

                    if (string.IsNullOrEmpty(talker.Kit) && talker.ConversationFile != null &&
                        talker.ConversationFile.StartsWith("studio-", StringComparison.Ordinal))
                        ApplyStudioOutfit(talkerNpc, talker.ConversationFile);

                    if (talker.UmodMarkersManager == null)
                    {
                        TalkerSpawnsData[nameconfig.ToLower()].UmodMarkersManager = new markerInfo();
                        SaveTalkerSpawns();
                    }
                    else if (talker.UmodMarkersManager.enabled)
                    {
                        CreateMarker(talkerNpc, talker.Name.ToLower(), 0, 3600f, talker.UmodMarkersManager.radius, talker.UmodMarkersManager.displayName, talker.UmodMarkersManager.colorMarker, talker.UmodMarkersManager.colorOutline);
                    }

                    talkerNpc.displayName = nameconfig;
                    talkerNpc.SendNetworkUpdateImmediate();
                });
                var conversationHandler = talkerNpc.GetOrAddComponent<ConversationHandler>();

                if (CustomVendingSetup)
                {
                    foreach (var vendingMachine in talker.VendingMachines)
                    {
                        var vendingMachineInstance = SpawnVendingMachine(spawnPosition, spawnRotation, talkerNpc);
                        if (vendingMachineInstance != null)
                        {
                            conversationHandler.AddVendingMachine(vendingMachine, vendingMachineInstance);
                            VendingMachineConfigurations[vendingMachineInstance] = vendingMachine;
                        }
                    }
                }

                talker.Instances.Add(talkerNpc.net.ID.Value);
            }

            return talkerNpc;
        }

        public BaseNetworkable FindEntity(ulong netID)
        {
            return BaseNetworkable.serverEntities.Find(new NetworkableId(netID));
        }

        private void KillTalkingNpc(SavedTalker talker)
        {
            foreach (var instance in talker.Instances)
            {
                var talkingNpc = FindEntity(instance) as NPCTalking;

                if (talkingNpc != null)
                    talkingNpc.Kill();
            }
        }

        InvisibleVendingMachine SpawnVendingMachine(Vector3 position, Quaternion rotation, NPCTalking npc)
        {
            if (!CustomVendingSetup) return null;

            var vendingMachine = GameManager.server.CreateEntity("assets/prefabs/deployable/vendingmachine/npcvendingmachines/shopkeeper_vm_invis.prefab", position, rotation) as InvisibleVendingMachine;

            if (vendingMachine != null)
            {
                vendingMachine.EnableSaving(false);
                vendingMachine.SetFlagLocal(BaseEntity.Flags.Reserved6, true);
                vendingMachine.Spawn();
                vendingMachine.onlyOneUser = false;
                vendingMachine.SetAttachedNPC(npc);
            }

            return vendingMachine;
        }

        public int GetAmount(BasePlayer player, int itemid, ulong skin)
        {
            int num = 0;
            foreach (Item obj in player.inventory.containerMain.itemList)
            {
                if (obj.info.itemid == itemid && obj.skin == skin)
                    num += obj.amount;
            }
            foreach (Item obj in player.inventory.containerBelt.itemList)
            {
                if (obj.info.itemid == itemid && obj.skin == skin)
                    num += obj.amount;
            }
            return num;
        }

        public int Take(BasePlayer player, int itemid, int iAmount, ulong skin)
        {
            int num1 = 0;
            if (iAmount == 0)
                return num1;
            List<Item> list = Facepunch.Pool.Get<List<Item>>();
            foreach (Item obj in player.inventory.containerMain.itemList)
            {
                if (obj.info.itemid == itemid && obj.skin == skin)
                {
                    int num2 = iAmount - num1;
                    if (num2 > 0)
                    {
                        if (obj.amount > num2)
                        {
                            obj.MarkDirty();
                            obj.amount -= num2;
                            num1 += num2;
                            Item byItemId = ItemManager.CreateByItemID(itemid);
                            byItemId.amount = num2;
                            byItemId.CollectedForCrafting(player);
                            break;
                        }
                        if (obj.amount <= num2)
                        {
                            num1 += obj.amount;
                            list.Add(obj);
                        }
                        if (num1 == iAmount)
                            break;
                    }
                }
            }

            foreach (Item obj in player.inventory.containerBelt.itemList)
            {
                if (obj.info.itemid == itemid && obj.skin == skin)
                {
                    int num2 = iAmount - num1;
                    if (num2 > 0)
                    {
                        if (obj.amount > num2)
                        {
                            obj.MarkDirty();
                            obj.amount -= num2;
                            num1 += num2;
                            Item byItemId = ItemManager.CreateByItemID(itemid);
                            byItemId.amount = num2;
                            byItemId.CollectedForCrafting(player);
                            break;
                        }
                        if (obj.amount <= num2)
                        {
                            num1 += obj.amount;
                            list.Add(obj);
                        }
                        if (num1 == iAmount)
                            break;
                    }
                }
            }

            foreach (Item obj in list)
                obj.RemoveFromContainer();
            Facepunch.Pool.FreeUnmanaged<Item>(ref list);
            return num1;
        }

        void PrintInfo(string message) => Puts(message);
        #endregion

        #region User Interface
        void DestroyTalkScreen(BasePlayer player, bool endConversation = true)
        {
            if (PlayerConversations.ContainsKey(player.userID))
                PlayerConversations[player.userID].EndConversation(player, endConversation);
        }

        private void BuildTalkScreen(BasePlayer player, string conversationFile, string name)
        {
            var activeQuestConversation = PlayerConversations.TryGetValue(player.userID, out var currentHandler)
                ? QuestConversationForHandler(currentHandler) : null;
            if ((IsQuestDialogue(conversationFile) || activeQuestConversation != null) &&
                !string.Equals(conversationFile, activeQuestConversation, StringComparison.Ordinal))
                return;

            DestroyTalkScreen(player, false);

            var conversation = GetConversation(conversationFile);

            if (conversation == null)
            {
                PrintError($"Invalid conversation file: {conversationFile}");
                return;
            }

            if (conversation.Count == 0)
            {
                PrintError($"There are no messages in conversation: {conversationFile}");
                return;
            }

            var container = new CuiElementContainer();

            container.Add(new CuiPanel
            {
                CursorEnabled = true,
                Image = { Color = Ui.Colors.Transparent.Clear },
                RectTransform = { AnchorMin = Ui.Anchors.LowerLeft, AnchorMax = Ui.Anchors.UpperRight }
            }, Ui.Overlay.Panel, Ui.Overlay.TalkScreen.Panel);

            #region Letterbox
            container.Add(new CuiPanel
            {
                Image = { Color = Ui.Colors.Black },
                RectTransform = { AnchorMin = Ui.Anchors.UpperLeft, AnchorMax = Ui.Anchors.UpperRight, OffsetMin = "0 -100", OffsetMax = "0 0" }
            }, Ui.Overlay.TalkScreen.Panel, Ui.Overlay.TalkScreen.TopLetterbox);

            container.Add(new CuiPanel
            {
                Image = { Color = Ui.Colors.Black },
                RectTransform = { AnchorMin = Ui.Anchors.LowerLeft, AnchorMax = Ui.Anchors.LowerRight, OffsetMin = "0 0", OffsetMax = "0 100" }
            }, Ui.Overlay.TalkScreen.Panel, Ui.Overlay.TalkScreen.BottomLetterbox);
            #endregion

            #region Add Dialog
            bool caseInterview = IsCase004Interview(conversationFile) || IsQuestDialogue(conversationFile);
            container.Add(new CuiPanel
            {
                Image = { Color = Ui.Colors.Transparent.Black90 },
                RectTransform = { AnchorMin = Ui.Anchors.Center, AnchorMax = Ui.Anchors.Center, OffsetMin = "136 -121", OffsetMax = "435 103" }
            }, Ui.Overlay.TalkScreen.Panel, Ui.Overlay.TalkScreen.Dialog.Panel);

            // Close Button
            container.Add(new CuiButton
            {
                Text = { Text = "X", FontSize = 12, Color = Ui.Colors.Blanc, Align = TextAnchor.MiddleCenter },
                Button = { Color = Ui.Colors.DarkRed, Close = Ui.Overlay.TalkScreen.Panel,
                    Command = caseInterview ? new Ui.OnResponseClickedCommand("close", 0, 0).ToString() : "" },
                RectTransform = { AnchorMin = Ui.Anchors.UpperRight, AnchorMax = Ui.Anchors.UpperRight, OffsetMin = "-20 -20", OffsetMax = "0 0" }
            }, Ui.Overlay.TalkScreen.Dialog.Panel, Ui.Overlay.TalkScreen.Dialog.CloseButton);

            // Nametag
            container.Add(new CuiPanel
            {
                Image = { Color = Ui.Colors.Transparent.DimGray90 },
                RectTransform = { AnchorMin = Ui.Anchors.UpperLeft, AnchorMax = Ui.Anchors.UpperLeft, OffsetMin = "10 -30", OffsetMax = "110 -10" }
            }, Ui.Overlay.TalkScreen.Dialog.Panel, Ui.Overlay.TalkScreen.Dialog.Nametag.Panel);

            container.Add(new CuiLabel
            {
                Text = { Text = name, FontSize = 12, Align = TextAnchor.MiddleCenter, Color = Ui.Colors.Blanc },
                RectTransform = { AnchorMin = Ui.Anchors.LowerLeft, AnchorMax = Ui.Anchors.UpperRight }
            }, Ui.Overlay.TalkScreen.Dialog.Nametag.Panel, Ui.Overlay.TalkScreen.Dialog.Nametag.Text);

            // Message Panel
            container.Add(new CuiPanel
            {
                Image = { Color = Ui.Colors.Transparent.DimGray90 },
                RectTransform = { AnchorMin = Ui.Anchors.UpperLeft, AnchorMax = Ui.Anchors.UpperRight, OffsetMin = "10 -115", OffsetMax = "-10 -35" }
            }, Ui.Overlay.TalkScreen.Dialog.Panel, Ui.Overlay.TalkScreen.Dialog.Message.Panel);
            #endregion

            CuiHelper.AddUi(player, container);

            UpdateDialogue(player, conversationFile, 0);
        }

        private static bool IsCase004Interview(string file) =>
            file != null && file.StartsWith("studio-dn-ia004-subject-", StringComparison.Ordinal);

        private void UpdateDialogue(BasePlayer player, string conversationFile, uint? messageId)
        {
            if (messageId == null)
            {
                DestroyTalkScreen(player);
                return;
            }

            CuiHelper.DestroyUi(player, Ui.Overlay.TalkScreen.Dialog.Message.Text);
            CuiHelper.DestroyUi(player, Ui.Overlay.TalkScreen.Dialog.Responses.Panel);

            var conversation = GetConversation(conversationFile);

            Dialogue dialogue = null;
            if (!conversation.TryGetValue((uint)messageId, out dialogue))
            {
                PrintError($"Invalid Message ID: Message {messageId} not in {conversationFile}");
                DestroyTalkScreen(player);
                return;
            }

            QuestDialogueFrame questFrame = null;
            if (IsQuestDialogue(conversationFile))
            {
                if (questClues == null || !PlayerConversations.TryGetValue(player.userID, out var questHandler) ||
                    !string.Equals(QuestConversationForHandler(questHandler), conversationFile, StringComparison.Ordinal))
                {
                    player.ChatMessage("The quest NPC is unavailable right now.");
                    DestroyTalkScreen(player);
                    return;
                }
                questFrame = new QuestDialogueFrame
                {
                    Handler = questHandler,
                    ConversationFile = conversationFile,
                    MessageId = messageId.Value,
                    Token = (++questFrameSequence).ToString(CultureInfo.InvariantCulture)
                };
                questFrames[player.userID] = questFrame;
            }
            else
                questFrames.Remove(player.userID);

            var container = new CuiElementContainer();

            var fadeIn = 0.1f;
            var newMessage = dialogue.Message.Replace("playerID", player.UserIDString).Replace("$userID", player.UserIDString).Replace("$displayName", player.displayName);

            container.Add(new CuiElement
            {
                Parent = Ui.Overlay.TalkScreen.Dialog.Message.Panel,
                Name = Ui.Overlay.TalkScreen.Dialog.Message.Text,
                Components =
                {
                    new CuiTextComponent { Text = newMessage, Color = Ui.Colors.Cloudy, Align = TextAnchor.UpperLeft, FontSize = 10, FadeIn = fadeIn },
                    new CuiRectTransformComponent { AnchorMin = Ui.Anchors.LowerLeft, AnchorMax = Ui.Anchors.UpperRight, OffsetMin = "5 5", OffsetMax = "-5 -5" }
                }
            });

            CuiHelper.AddUi(player, container);

            timer.Once(fadeIn, () =>
            {
                if (questFrame != null &&
                    (!questFrames.TryGetValue(player.userID, out var activeFrame) || !ReferenceEquals(activeFrame, questFrame)))
                    return;
                UpdateResponses(player, conversationFile, messageId, questFrame);
            });

            if (conversationFile.StartsWith("studio-", StringComparison.Ordinal) &&
                PlayerConversations.TryGetValue(player.userID, out var handler))
                PlayStudioLine(player, handler.NpcTalker, conversationFile, messageId.Value, dialogue.Message);
        }

        private void UpdateDialogueInWay(BasePlayer player)
        {
            CuiHelper.DestroyUi(player, Ui.Overlay.TalkScreen.Dialog.Message.Text);
            CuiHelper.DestroyUi(player, Ui.Overlay.TalkScreen.Dialog.Responses.Panel);

            var container = new CuiElementContainer();

            var fadeIn = 0.1f;
            var newMessage = lang.GetMessage("inway", this);
            newMessage = newMessage.Replace("playerID", player.UserIDString).Replace("$userID", player.UserIDString).Replace("$displayName", player.displayName);

            container.Add(new CuiElement
            {
                Parent = Ui.Overlay.TalkScreen.Dialog.Message.Panel,
                Name = Ui.Overlay.TalkScreen.Dialog.Message.Text,
                Components =
                {
                    new CuiTextComponent { Text = newMessage, Color = Ui.Colors.Cloudy, Align = TextAnchor.UpperLeft, FontSize = 10, FadeIn = fadeIn },
                    new CuiRectTransformComponent { AnchorMin = Ui.Anchors.LowerLeft, AnchorMax = Ui.Anchors.UpperRight, OffsetMin = "5 5", OffsetMax = "-5 -5" }
                }
            });

            CuiHelper.AddUi(player, container);

            timer.Once(fadeIn, () =>
            {
               UpdateResponsesInWay(player);
            });
        }

        private void UpdateResponsesInWay(BasePlayer player)
        {
            CuiHelper.DestroyUi(player, Ui.Overlay.TalkScreen.Dialog.Responses.Panel);

            var container = new CuiElementContainer();

            container.Add(new CuiPanel
            {
                Image = { Color = Ui.Colors.Transparent.Clear },
                RectTransform = { AnchorMin = Ui.Anchors.LowerLeft, AnchorMax = Ui.Anchors.UpperRight, OffsetMin = "10 10", OffsetMax = "-10 -120" }
            }, Ui.Overlay.TalkScreen.Dialog.Panel, Ui.Overlay.TalkScreen.Dialog.Responses.Panel);

            var newMessage = lang.GetMessage("iwillcheck", this);
            newMessage = newMessage.Replace("playerID", player.UserIDString).Replace("$userID", player.UserIDString).Replace("$displayName", player.displayName);

            AddResponse(player, container, 0, newMessage, new Ui.OnResponseClickedCommand("close", (uint)0, 0), DateTime.Now);

            CuiHelper.AddUi(player, container);

        }

        private void UpdateResponses(BasePlayer player, string conversationFile, uint? messageId, QuestDialogueFrame questFrame)
        {
            CuiHelper.DestroyUi(player, Ui.Overlay.TalkScreen.Dialog.Responses.Panel);

            var conversation = GetConversation(conversationFile);

            Dialogue dialogue = null;
            if (!conversation.TryGetValue((uint)messageId, out dialogue))
            {
                PrintError($"Invalid Message ID: Message {messageId} not in {conversationFile}");
                DestroyTalkScreen(player);
                return;
            }

            var responses = dialogue.Responses;

            if (responses.Count > 4)
                PrintWarning($"Message {messageId} in {conversationFile} has too many responses. Displaying first 4.");

            if (responses.Count == 0 || (questFrame != null && !responses.Take(4).Any(response =>
                QuestResponseVisible(player, response) &&
                (string.IsNullOrEmpty(response.Permission) || permission.UserHasPermission(player.UserIDString, response.Permission)))))
            {
                timer.Once(dialogue.MessageDisplayTime, () =>
                {
                    if (questFrame == null ||
                        (questFrames.TryGetValue(player.userID, out var activeFrame) && ReferenceEquals(questFrame, activeFrame)))
                        DestroyTalkScreen(player);
                });
            }
            else // Add response buttons
            {
                var container = new CuiElementContainer();

                container.Add(new CuiPanel
                {
                    Image = { Color = Ui.Colors.Transparent.Clear },
                    RectTransform = { AnchorMin = Ui.Anchors.LowerLeft, AnchorMax = Ui.Anchors.UpperRight, OffsetMin = "10 10", OffsetMax = "-10 -120" }
                }, Ui.Overlay.TalkScreen.Dialog.Panel, Ui.Overlay.TalkScreen.Dialog.Responses.Panel);

                var responseIndex = 0;
                var displayIndex = 0u;

                foreach (var response in responses.GetRange(0, responses.Count > 4 ? 4 : responses.Count))
                {
                    bool ignoreResponce = false;

                    if ((questFrame == null || QuestResponseVisible(player, response)) &&
                        (string.IsNullOrEmpty(response.Permission) || permission.UserHasPermission(player.UserIDString, response.Permission)))
                    {
                        foreach (var commands in response.PlayerCommands)
                        {
                            if (commands.Contains("talking_npc vehicle spawn"))
                            {
                                var newCommand = commands.ToLower().Replace("$npcname", conversationFile);
                                if (Interface.Oxide.CallHook(TalkingNpcHooks.OnCommandSpawn, player, newCommand.Split()) != null)
                                {
                                    ignoreResponce = true;
                                    break;
                                }
                            }
                        }

                        foreach (var commands in response.ServerCommands)
                        {
                            if (commands.Contains("talking_npc vehicle spawn"))
                            {
                                var newCommand = commands.ToLower().Replace("$npcname", conversationFile);
                                if (Interface.Oxide.CallHook(TalkingNpcHooks.OnCommandSpawn, player, newCommand.Split()) != null)
                                {
                                    ignoreResponce = true;
                                    break;
                                }
                            }
                        }

                        DateTime? cooldown = GetCooldown(player, conversationFile, (uint)messageId, responseIndex);
                        if (response.gCooldown != null && response.gCooldown)
                        {
                            if (PlayerConversations.ContainsKey(player.userID))
                            {
                                ulong userID = PlayerConversations[player.userID].NpcTalker.userID;
                                cooldown = GetGlobalCooldown(userID, conversationFile, (uint)messageId, responseIndex);
                            }
                        }

                        if (!ignoreResponce)
                        {
                            if (questFrame != null && (!cooldown.HasValue || cooldown.Value <= DateTime.Now))
                                questFrame.Offered.Add(responseIndex);
                            AddResponse(player, container, displayIndex, response.Message,
                                new Ui.OnResponseClickedCommand(conversationFile, (uint)messageId, responseIndex, questFrame?.Token), cooldown);
                            displayIndex++;
                        }
                        else
                        {
                            UpdateDialogueInWay(player);
                            displayIndex++;
                            return;
                        }
                    }
                        responseIndex++;
                }

                CuiHelper.AddUi(player, container);
            }
        }

        private void AddResponse(BasePlayer player, CuiElementContainer container, uint displayIndex, string response, Ui.OnResponseClickedCommand command, DateTime? cooldown = null)
        {
            string cooldownTime = "";
            var spacing = 5;
            var height = 20;
            var top = -height * (float)displayIndex - spacing * (float)displayIndex;
            var bottom = top - height;

            var cooldownActive = cooldown != null && cooldown > DateTime.Now;
            if (cooldown != null)
                cooldownTime = FormatTime((cooldown.Value - DateTime.Now));

            var responsePanel = $"{Ui.Overlay.TalkScreen.Dialog.Responses.Response.Panel}_{displayIndex}";

            container.Add(new CuiPanel
            {
                Image = { Color = Ui.Colors.Karaka },
                RectTransform = { AnchorMin = Ui.Anchors.UpperLeft, AnchorMax = Ui.Anchors.UpperRight, OffsetMin = $"0 {bottom}", OffsetMax = $"0 {top}" }
            }, Ui.Overlay.TalkScreen.Dialog.Responses.Panel, responsePanel);

            var numberPanel = $"{Ui.Overlay.TalkScreen.Dialog.Responses.Response.Number.Panel}_{displayIndex}";

            container.Add(new CuiPanel
            {
                Image = { Color = cooldownActive ? Ui.Colors.DarkRed : Ui.Colors.LightGreen },
                RectTransform = { AnchorMin = Ui.Anchors.LowerLeft, AnchorMax = Ui.Anchors.UpperLeft, OffsetMin = $"5 3", OffsetMax = $"20 -3" }
            }, responsePanel, numberPanel);

            container.Add(new CuiLabel
            {
                Text = { Text = $"{displayIndex + 1}", FontSize = 10, Align = TextAnchor.MiddleCenter, Color = Ui.Colors.Blanc },
                RectTransform = { AnchorMin = Ui.Anchors.LowerLeft, AnchorMax = Ui.Anchors.UpperRight }
            }, numberPanel, Ui.Overlay.TalkScreen.Dialog.Responses.Response.Number.Text);

            var newMessage = response.Replace("playerID", player.UserIDString).Replace("$userID", player.UserIDString).Replace("$displayName", player.displayName);

            container.Add(new CuiLabel
            {
                Text = { Text = $"{newMessage}{(cooldownActive ? $" (Cooldown: {cooldownTime})" : string.Empty)}", FontSize = 10, Align = TextAnchor.MiddleLeft, Color = Ui.Colors.Cloudy },
                RectTransform = { AnchorMin = Ui.Anchors.LowerLeft, AnchorMax = Ui.Anchors.UpperRight, OffsetMin = $"25 0", OffsetMax = $"-5 0" }
            }, responsePanel, Ui.Overlay.TalkScreen.Dialog.Responses.Response.Text);

            if (!cooldownActive)
            {
                container.Add(new CuiButton
                {
                    Text = { Text = "" },
                    Button = { Color = Ui.Colors.Transparent.Clear, Command = command.ToString() == null ? "" : command.ToString() },
                    RectTransform = { AnchorMin = Ui.Anchors.LowerLeft, AnchorMax = Ui.Anchors.UpperRight }
                }, responsePanel, Ui.Overlay.TalkScreen.Dialog.Responses.Response.Button);
            }
        }
        #region Talking NPC Vehicles
        private static TalkingNpc VehiclePlugin;
        private List<string> vehiclestypes = new List<string>() { "modularcar", "copter", "snowmobile", "boat", "bike" };

        #region Data Handling
        bool VehicleAddonDataFileExists(string path)
        {
            return Interface.Oxide.DataFileSystem.ExistsDatafile($"TalkingNpc/Addons/{path}");
        }

        bool VehicleDataFileExists(string path) => VehicleAddonDataFileExists(path);

        public bool ConvoFileExists(string name)
        {
            return Interface.Oxide.DataFileSystem.ExistsDatafile($"TalkingNpc/Conversations/{name}");
        }

        DynamicConfigFile GetVehicleAddonDataFile(string path)
        {
            return Interface.Oxide.DataFileSystem.GetFile($"TalkingNpc/Addons/{path}");
        }

        private static void LoadData<T>(out T data, string filename) =>
            data = Interface.Oxide.DataFileSystem.ReadObject<T>($"TalkingNpc/Addons/{filename}");

        DynamicConfigFile GetVehicleDataFile(string path) => GetVehicleAddonDataFile(path);

        bool LoadOrCreateVehicles(string filename, out VehicleInfo data)
        {
            if (VehicleDataFileExists(filename))
            {
                var file = GetVehicleDataFile(filename);
                try
                {
                    data = file.ReadObject<VehicleInfo>();
                    return true;
                }
                catch (Exception ex)
                {
                    PrintError($"Error reading data from {file.Filename}: ${ex.Message}");
                    data = new VehicleInfo();
                    return false;
                }
            }
            else
            {
                data = new VehicleInfo();
                SaveVehicles(filename, data);
                return true;
            }
        }

        void SaveVehicles(string filename, VehicleInfo data)
        {
            GetVehicleDataFile(filename).WriteObject(data);
        }

        public class VehicleInfo : Dictionary<string, SpawnInfo> { }

        public class SpawnInfo
        {
            public string prefab;
            public Vector3 position;
            public Vector3 rotation;
            public string monument;
            public int fuleAmount;
            public bool teamlock;
            public string skinID;
            [JsonProperty(PropertyName = "presets", DefaultValueHandling = DefaultValueHandling.Ignore)]
            public CarPreset presets = null;

            public SpawnInfo(Vector3 position, Vector3 rotation, string prefab, CarPreset preset = null, string monument = "")
            {
                this.prefab = prefab;
                this.position = position;
                this.rotation = rotation;
                this.monument = monument;
                this.presets = preset;
            }
        }

        public class CarPreset
        {
            public bool CodeLock = false;
            public bool KeyLock = false;
            public int EnginePartsTier = 1;
            public int FreshWaterAmount = 0;
            public string[] Modules = null;

            public CarPreset(bool initialize = false)
            {
                Modules = new string[]
                {
                    "vehicle.1mod.cockpit.with.engine",
                    "vehicle.1mod.flatbed"
                };
            }
        }
        #endregion

        #region MonoAddVehicle
        private bool checkInfo(BasePlayer player, string npcname, string vehiceltype, int points, string atMonument, MonumentInfo monument = null, int fuelAmount = 0, bool teamLock = false, string skinId = "0", CarPreset preset = null)
        {
            if (Instance.conversationfileExists(npcname.ToLower()))
                        {
                SendReply(player, lang.GetMessage("inUse", this));
                return false;
            }

            if (VehicleAddonDataFileExists(npcname.ToLower()))
            {
                SendReply(player, lang.GetMessage("dataisThere", this));
                return false;
            }

            if (VehiclePlugin.ConvoFileExists(npcname))
            {
                SendReply(player, lang.GetMessage("ConvoExists", this));
                return false;
            }
            else if (!vehiclestypes.Contains(vehiceltype))
            {
                SendReply(player, lang.GetMessage("UnknownType", this));
                return false;
            }

            player.gameObject.AddComponent<AddVehicleBehavior>().StartCreateConvo(player, npcname.ToLower(), vehiceltype, points, atMonument, monument, fuelAmount, teamLock, skinId, preset);
            return true;
        }

        class AddVehicleBehavior : FacepunchBehaviour
        {
            private BasePlayer player { get; set; }
            private bool finished { get; set; }
            private string NpcName { get; set; }
            private int pointsNeeded { get; set; }
            private int currentPoint { get; set; }
            private bool active { get; set; }
            private float nextPressTime { get; set; }
            private DateTime autoDestroy { get; set; }
            private MonumentInfo monument { get; set; }
            private string monumentName { get; set; } = "";
            private CarPreset presets { get; set; }
            private string prefabName { get; set; }
            private VehicleInfo vInfo = null;
            private string vehiceltype { get; set; }
            private string messageVehicleName { get; set; }
            private int fuelAmount { get; set; }
            private bool teamLock { get; set; }
            private string skinId { get; set; }

            private void Awake()
            {
                autoDestroy = DateTime.Now.AddSeconds(320);
                player = GetComponent<BasePlayer>();
                finished = false;
            }

            public void StartCreateConvo(BasePlayer player, string npcname, string vehiceltype1, int points, string atMonument, MonumentInfo monum, int vehicleFuelAmount = 0, bool vehicleTeamLock = false, string vehicleSkinId = "0", CarPreset preset = null, bool createNpc = true)
            {
                monument = monum;
                NpcName = npcname;
                pointsNeeded = points;
                vehiceltype = vehiceltype1;
                fuelAmount = vehicleFuelAmount;
                teamLock = vehicleTeamLock;
                skinId = vehicleSkinId;

                currentPoint = 0;

                if (monument != null)
                   monumentName = VehiclePlugin.GetMonumentName(monument);

                if (vehiceltype1 == "modularcar")
                {
                    if (createNpc)
                        Instance.GenerateModularCarConversation(npcname);
                    presets = preset ?? new CarPreset();
                    pointsNeeded = 4;
                    currentPoint = 1;
                    messageVehicleName = "car one";
                }
                else if (vehiceltype1 == "copter")
                {
                    if (createNpc)
                        Instance.GenerateCopterConversation(npcname);
                    pointsNeeded = 3;
                    messageVehicleName = "minicopter";
                }
                else if (vehiceltype1 == "snowmobile")
                {
                    if (createNpc)
                        Instance.GenerateSnowMobileConversation(npcname);
                    pointsNeeded = 2;
                    messageVehicleName = "snowmobile";
                }
                else if (vehiceltype1 == "boat")
                {
                    if (createNpc)
                        Instance.GenerateBoatConversation(npcname);
                    pointsNeeded = 3;
                    messageVehicleName = "rowboat";
                }
                else if (vehiceltype1 == "bike")
                {
                    if (createNpc)
                        Instance.GenerateBikeConversation(npcname);
                    pointsNeeded = 4;
                    messageVehicleName = "pedaltrike";
                }
                else
                {
                    Destroy(this);
                }

                if (createNpc)
                {
                    string[] args = { "add", npcname.ToLower(), npcname.ToLower(), atMonument };
                    Instance.CommandSpawnCall(player, "talkingnpc", args);
                }

                GameTips(player, $"{VehiclePlugin.lang.GetMessage("goto", VehiclePlugin)} {messageVehicleName} {VehiclePlugin.lang.GetMessage("spawnLocation", VehiclePlugin)}");
                active = true;
            }

            private void Update()
            {
                if (!active) return;

                if (player == null || !player.IsConnected || autoDestroy < DateTime.Now)
                {
                    Destroy(this);
                    return;
                }

                if (player.serverInput.WasJustPressed(BUTTON.RELOAD))
                {
                    float time = UnityEngine.Time.realtimeSinceStartup;
                    if (nextPressTime < time)
                    {
                        nextPressTime = time + 0.2f;
                        setSpawnLocation(currentPoint);
                        currentPoint++;
                    }
                }
                if (currentPoint >= pointsNeeded)
                {
                    finished = true;
                    Destroy(this);
                }
            }

            private void setSpawnLocation(int point)
            {
                string message = "car one";
                if (point == 1)
                    message = "car two";
                if (point == 2)
                    message = "car three";

                string savePoint = point.ToString();

                prefabName = vehiceltype;

                if (vehiceltype.Contains("copter"))
                {
                    prefabName = "assets/content/vehicles/minicopter/minicopter.entity.prefab";
                    savePoint = "minicopter";
                    message = "scraptransporthelicopter";

                    if (point == 1)
                    {
                        prefabName = "assets/content/vehicles/scrap heli carrier/scraptransporthelicopter.prefab";
                        savePoint = "scraptransporthelicopter";
                        message = "attackcopter";
                    }
                    if (point == 2)
                    {
                        prefabName = "assets/content/vehicles/attackhelicopter/attackhelicopter.entity.prefab";
                        savePoint = "attackcopter";
                        message = "attackcopter";
                    }
                }
                else if (vehiceltype.Contains("boat"))
                {
                    prefabName = "assets/content/vehicles/boats/rowboat/rowboat.prefab";
                    savePoint = "rowboat";
                    message = "rhib";

                    if (point == 1)
                    {
                        prefabName = "assets/content/vehicles/boats/rhib/rhib.prefab";
                        savePoint = "rhib";
                        message = "tugboat";
                    }
                    if (point == 2)
                    {
                        prefabName = "assets/content/vehicles/boats/tugboat/tugboat.prefab";
                        savePoint = "tugboat";
                        message = "tugboat";
                    }
                }
                else if (vehiceltype.Contains("bike"))
                {
                    prefabName = "assets/content/vehicles/bikes/pedaltrike.prefab";
                    savePoint = "pedaltrike";
                    message = "motorbike";

                    if (point == 1)
                    {
                        prefabName = "assets/content/vehicles/bikes/motorbike.prefab";
                        savePoint = "motorbike";
                        message = "motorbike_sidecar";
                    }
                    if (point == 2)
                    {
                        prefabName = "assets/content/vehicles/bikes/motorbike_sidecar.prefab";
                        savePoint = "motorbike_sidecar";
                        message = "pedalbike";
                    }
                    if (point == 3)
                    {
                        prefabName = "assets/content/vehicles/bikes/pedalbike.prefab";
                        savePoint = "pedalbike";
                        message = "pedalbike";
                    }
                }
                else if (vehiceltype.Contains("snowmobile"))
                {
                    prefabName = point == 0 ? "assets/content/vehicles/snowmobiles/snowmobile.prefab" : "assets/content/vehicles/snowmobiles/tomahasnowmobile.prefab";
                    savePoint = point == 0 ? "snow" : "tomaha";
                    if (point == 0)
                        message = "tomaha";
                }
                var localEuler = new Vector3(0, player.viewAngles.y, 0);
                var position = player.transform.position;

                if (monument != null)
                {
                    var localY = player.viewAngles.y - monument.transform.rotation.eulerAngles.y;
                    localEuler = new Vector3(0, (localY + 360) % 360, 0);
                    position = monument.transform.InverseTransformPoint(player.transform.position);
                }

                if (vInfo == null && !VehiclePlugin.LoadOrCreateVehicles(NpcName, out vInfo))
                {
                    if (!VehiclePlugin.VehicleAddonDataFileExists(NpcName))
                    {
                        VehiclePlugin.PrintWarning($"Creating new datafiles for addon with name {NpcName}");
                    }
                }

                SpawnInfo newInfo = new SpawnInfo(position, localEuler, prefabName, presets, monumentName);
                newInfo.fuleAmount = fuelAmount;
                newInfo.teamlock = teamLock;
                newInfo.skinID = skinId;
                vInfo[savePoint] = newInfo;
                VehiclePlugin.SaveVehicles(NpcName, vInfo);

                GameTips(player, $"{VehiclePlugin.lang.GetMessage("goto", VehiclePlugin)} {message} {VehiclePlugin.lang.GetMessage("spawnLocation", VehiclePlugin)}");
            }

            private void OnDestroy()
            {
                player?.SendConsoleCommand("gametip.hidegametip");

                if (finished && VehiclePlugin != null)
                {
                    GameTips(player, $"{VehiclePlugin.lang.GetMessage("finished", VehiclePlugin)}", 2f);
                    VehiclePlugin.NextTick(() => VehiclePlugin.CompleteVehiclePlacement(player, NpcName));
                }
                else if (VehiclePlugin != null)
                    GameTips(player, $"{VehiclePlugin.lang.GetMessage("SomthingWrong", VehiclePlugin)} {NpcName}", 3f);
            }
        }

        public static void GameTips(BasePlayer player, string message, float destroytime = 0)
        {
            if (player != null)
            {
                player.ShowToast(GameTip.Styles.Server_Event, message, false);
            }
        }
        #endregion

        #region CommandHooks
        private object OnTalkingNpcSpawnCheck(BasePlayer player, string[] args)
        {
            if (player == null || args.Length < 5 || args[1].ToLower() != "vehicle" || args[2].ToLower() != "spawn") return true;

            var addonName = string.Join(" ", args.Skip(4)).ToLower();
            if (!VehicleAddonDataFileExists(addonName))
                return true;

            VehicleInfo theData = null;
            LoadData(out theData, addonName);

            if (theData == null) { PrintWarning($"{lang.GetMessage("invalidAddon", this)} {addonName}"); return true; }

            SpawnInfo profile = theData[args[3].ToLower()];

            if (profile == null) { PrintWarning($"{lang.GetMessage("invalidAddonConfig", this)} {args[3].ToLower()}"); return true; }

            if (!string.IsNullOrEmpty(profile.monument))
            {
                foreach (var monument in TerrainMeta.Path.Monuments.Where(m => m != null && GetMonumentName(m).ToLower().Contains(profile.monument, CompareOptions.IgnoreCase)))
                {
                    var spawnPosition = monument.transform.TransformPoint(profile.position);
                    if (Vector3.Distance(player.transform.position, spawnPosition) > 75f)
                        continue;
                    return GetNearbyEntity(spawnPosition, addonName, args[3]);
                }
            }
            else
            {
                return GetNearbyEntity(profile.position, addonName, args[3]);
            }

            return null;
        }

        private object GetNearbyEntity(Vector3 position, string addonName, string spawnName)
        {
            float distance = 2f;
            var hitColliders = Physics.OverlapSphere(position, distance);
            for (int i = 0; i < hitColliders.Length; i++)
            {
                var col = hitColliders[i];
                var ent = col.ToBaseEntity();
                if (ent == null || ent.net == null || ent is BasePlayer || ent is BuildingBlock)
                    continue;

                if (ent is BaseModularVehicle || ent is PlayerHelicopter || ent is BaseVehicle)
                {
                    Puts($"Vehicle spawn blocked: Addon={addonName}, Spawn={spawnName}, Entity={ent.GetType().Name}, Prefab={ent.ShortPrefabName}, NetID={ent.net.ID}, Position={ent.transform.position}, Distance={Vector3.Distance(position, ent.transform.position):0.00}, Collider={col.name}, Layer={LayerMask.LayerToName(col.gameObject.layer)}");
                    return true;
                }
            }

            return null;
        }

        private object OnTalkingNpcCommand(BasePlayer player, string[] args)
        {
            string colorCode = "#FFFF00";
            CarPreset presets = null;
            float lowestDist = float.MaxValue;
            MonumentInfo closestMonument = null;

            var primaryCommand = args.Length > 0 ? args[0].ToLower() : string.Empty;
            switch (primaryCommand)
            {
                case "vehicle":
                    var SecindaryCommand = args.Length > 1 ? args[1].ToLower() : string.Empty;

                    switch (SecindaryCommand)
                    {
                        case "location":
                            foreach (var monument in TerrainMeta.Path.Monuments)
                            {
                                if (GetMonumentName(monument) == null || GetMonumentName(monument).Contains("substation")) continue;
                                float dist = Vector3.Distance(player.transform.position, monument.transform.position);
                                if (dist < lowestDist)
                                {
                                    lowestDist = dist;
                                    closestMonument = monument;
                                }
                            }

                            if (closestMonument == null)
                                return true;

                            var monumentNamey = GetMonumentName(closestMonument);
                            if (string.IsNullOrEmpty(monumentNamey))
                            {
                                SendReply(player, lang.GetMessage("NoMonment", this));
                                return true;
                            }

                            var localYy = player.viewAngles.y - closestMonument.transform.rotation.eulerAngles.y;
                            var localEulery = new Vector3(0, (localYy + 360) % 360, 0);
                            var positiony = closestMonument.transform.InverseTransformPoint(player.transform.position);

                            SendReply(player, lang.GetMessage("MonumentInfo", this), monumentNamey, positiony, localEulery);
                            PrintWarning(string.Format(lang.GetMessage("MonumentInfo", this), monumentNamey, positiony, localEulery));
                            return true;

                        case "rhib":
                        case "boat":
                        case "bike":
                        case "copter":
                        case "snowmobile":
                        case "modularcar":
                            if (args.Length < 3)
                            {
                                SendReply(player, lang.GetMessage("usages", this));
                                return true;
                            }

                            if (VehicleAddonDataFileExists(args[2].ToLower()))
                            {
                                SendReply(player, lang.GetMessage("vendorexists", this), args[2].ToLower());
                                return true;
                            }

                            string prefabName = SecindaryCommand;

                            if (prefabName == "modularcar")
                                presets = new CarPreset();

                            if (args.Length == 4 && args[3].ToLower() == "true")
                            {
                                foreach (var monument in TerrainMeta.Path.Monuments)
                                {
                                    if (GetMonumentName(monument) == null || GetMonumentName(monument).Contains("substation")) continue;
                                    float dist = Vector3.Distance(player.transform.position, monument.transform.position);
                                    if (dist < lowestDist)
                                    {
                                        lowestDist = dist;
                                        closestMonument = monument;
                                    }
                                }

                                var monumentName = GetMonumentName(closestMonument);
                                if (string.IsNullOrEmpty(monumentName))
                                {
                                    SendReply(player, lang.GetMessage("NoMonment", this));
                                    return true;
                                }

                                var localY = player.viewAngles.y - closestMonument.transform.rotation.eulerAngles.y;
                                var localEuler = new Vector3(0, (localY + 360) % 360, 0);

                                if (checkInfo(player, args[2].ToLower(), SecindaryCommand, 3, "true", closestMonument))
                                {

                                }
                            }
                            else
                            {
                                if (checkInfo(player, args[2].ToLower(), SecindaryCommand, 3, "false", null))
                                {

                                }
                            }
                            return true;

                        default:
                            NextTick(() =>
                            {
                                SendReply(player, lang.GetMessage("usages", this));
                            });
                            break;
                    }
                    return true;

                case "talking_npc":
                    if (player == null || args.Length < 5 || args[1].ToLower() != "vehicle" || args[2].ToLower() != "spawn") return true;

                    var addonName = string.Join(" ", args.Skip(4)).ToLower();
                    if (!VehicleAddonDataFileExists(addonName))
                        return true;

                    VehicleInfo theData = null;
                    LoadData(out theData, addonName);

                    if (theData == null) { PrintWarning($"{lang.GetMessage("invalidAddon", this)} {addonName}"); return true; }

                    SpawnInfo profile = theData[args[3].ToLower()];

                    if (profile == null) { PrintWarning($"{lang.GetMessage("invalidAddonConfig", this)} {args[3].ToLower()}"); return true; }

                    if (!string.IsNullOrEmpty(profile.monument))
                    {
                        foreach (var monument in TerrainMeta.Path.Monuments.Where(m => m != null && GetMonumentName(m).ToLower().Contains(profile.monument, CompareOptions.IgnoreCase)))
                        {
                            spawnEntity(player, profile, true, monument);
                        }
                    }
                    else
                    {
                        spawnEntity(player, profile);
                    }

                    return true;

                default:
                    NextTick(() =>
                    {
                        SendReply(player, lang.GetMessage("usages", this));
                    });
                    break;
            }
            return null;
        }
        #endregion

        #region Function
        private void SpawnCars(BasePlayer player, SpawnInfo profile, Vector3 position, Quaternion rotation)
        {
            Dictionary<string, object> options = new Dictionary<string, object>
            {
                ["CodeLock"] = profile.presets.CodeLock,
                ["KeyLock"] = profile.presets.KeyLock,
                ["EnginePartsTier"] = profile.presets.EnginePartsTier,
                ["FreshWaterAmount"] = profile.presets.FreshWaterAmount,
                ["FuelAmount"] = profile.fuleAmount,
                ["Modules"] = profile.presets.Modules
            };
            SpawnModularCar?.Call("API_SpawnPreset", options, player, position, rotation);
        }

        public string GetMonumentName(MonumentInfo monument)
        {
            var monumentName = string.Empty;

            if (monument?.gameObject == null)
                return monumentName;

            var gameObject = monument.gameObject;

            // Walk up the hierarchy until we hit a parent that looks like a root asset
            while (!string.IsNullOrEmpty(gameObject?.name) && !gameObject.name.StartsWith("assets/") && gameObject.transform?.parent != null)
            {
                gameObject = gameObject.transform.parent?.gameObject;
            }

            if (gameObject != null)
                monumentName = gameObject.name;

            if (string.IsNullOrEmpty(gameObject?.name) || gameObject.name.Contains("monument_marker.prefab"))
            {
                gameObject = monument.gameObject;

                if (gameObject == null)
                    return monumentName;

                foreach (KeyValuePair<string, HashSet<GameObject>> spawnedPrefab in World.SpawnedPrefabs)
                {
                    string str = "";
                    HashSet<GameObject> gameObjectSet = new HashSet<GameObject>();
                    spawnedPrefab.Deconstruct(out str, out gameObjectSet);
                    string fallbackName50 = str;
                    if (gameObjectSet.Contains(gameObject))
                    {
                        monumentName = fallbackName50;
                        return monumentName;
                    }
                }
                return monumentName;
            }
            return monumentName;
        }

        private void spawnEntity(BasePlayer player, SpawnInfo profile, bool monumentTest = false, MonumentInfo monument = null)
        {
            if (monumentTest && monument == null) { PrintWarning("Monument not found"); return; }

            StorageContainer fuelContainer = null;
            var spawnPosition = monument == null ? profile.position : monument.transform.TransformPoint(profile.position);
            var spawnRotation = monument == null ? Quaternion.Euler(profile.rotation) : monument.transform.rotation * Quaternion.Euler(profile.rotation);

            if (Vector3.Distance(player.transform.position, spawnPosition) > 75f) return;

            if (profile.prefab == "modularcar")
            {
                SpawnCars(player, profile, spawnPosition, spawnRotation);
                return;
            }
            var spawnObject = GameManager.server.CreateEntity(profile.prefab, spawnPosition, spawnRotation);
            if (spawnObject == null) { PrintWarning($"Failed to spawn {profile.prefab.ToString()}"); return; }

            spawnObject.Spawn();

            if (profile != null)
            {
                if (profile != null && spawnObject is BaseVehicle bv)
                {
                    if (profile.fuleAmount > 0)
                    {
                        bv?.GetFuelSystem()?.AddFuel(profile.fuleAmount);
                    }

                    if (profile.teamlock)
                    {
                        bv.SetupOwner(player, spawnPosition, 5f);
                    }
                }
                else if (spawnObject is PlayerHelicopter)
                {
                    if (profile.fuleAmount > 0)
                    {
                        (spawnObject as PlayerHelicopter)?.GetFuelSystem()?.AddFuel(profile.fuleAmount);
                    }
                    if (profile.teamlock)
                        (spawnObject as PlayerHelicopter).SetupOwner(player, spawnPosition, 100f);
                }
                else if (spawnObject is Snowmobile)
                {
                    if (profile.fuleAmount > 0)
                    {
                        (spawnObject as Snowmobile)?.GetFuelSystem()?.AddFuel(profile.fuleAmount);
                    }
                    if (profile.teamlock)
                        (spawnObject as Snowmobile).SetupOwner(player, spawnPosition, 100f);
                }
                else if (spawnObject is MotorRowboat)
                {
                    if (profile.fuleAmount > 0)
                    {
                        (spawnObject as MotorRowboat)?.GetFuelSystem()?.AddFuel(profile.fuleAmount);
                    }
                    if (profile.teamlock)
                        (spawnObject as MotorRowboat).SetupOwner(player, spawnPosition, 100f);
                }
                else if (spawnObject is Bike)
                {
                    if (profile.fuleAmount > 0)
                    {
                        (spawnObject as MotorRowboat)?.GetFuelSystem()?.AddFuel(profile.fuleAmount);
                    }
                    if (profile.teamlock)
                        (spawnObject as MotorRowboat).SetupOwner(player, spawnPosition, 100f);
                }
            }
        }
        #endregion
        #endregion

        #endregion
    }
}
