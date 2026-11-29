using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using Oxide.Core.Libraries;
using Oxide.Core;

namespace Oxide.Plugins
{
[Info("REItemStudio", "Rust Empires", "0.1.1")]
[Description("Links an authenticated Rust player to their Resil Item Studio account.")]
public class REItemStudio : RustPlugin
{
    private class Settings
    {
        public float CopyCooldownSeconds = 3f;
        public bool RequireUsePermission = false;
        public string ServerId = "";
        public string SiteOrigin = "";
        public string RuntimeToken = "";
    }

    private Settings settings;
    private readonly HashSet<ulong> pending = new HashSet<ulong>();
    protected override void LoadDefaultConfig() => Config.WriteObject(new Settings(), true);

    private void Init()
    {
        permission.RegisterPermission("reitemstudio.use", this);
        settings = Config.ReadObject<Settings>();
        provenance = Interface.Oxide.DataFileSystem.ReadObject<PhoneProvenance>(Name + "/PhoneOrigins") ??
                     new PhoneProvenance();
    }

    private class PhoneProvenance
    {
        public Dictionary<string, string> Issues = new Dictionary<string, string>();
        public string Wipe = "";
        public Dictionary<string, ulong> Items = new Dictionary<string, ulong>();
        public Dictionary<string, ulong> Placed = new Dictionary<string, ulong>();
    }
    private PhoneProvenance provenance;
    private void SaveOrigins() => Interface.Oxide.DataFileSystem.WriteObject(Name + "/PhoneOrigins", provenance);
    private void OnServerInitialized()
    {
        var wipe = SaveRestore.SaveCreatedTime.ToUniversalTime().Ticks.ToString();
        if (provenance.Wipe != wipe)
        {
            provenance = new PhoneProvenance { Wipe = wipe };
            SaveOrigins();
        }
    }
    private void RememberPhone(Item item, ulong owner)
    {
        provenance.Items[item.uid.ToString()] = owner;
        SaveOrigins();
    }
    private void OnItemCraftFinished(ItemCraftTask task, Item item, ItemCrafter crafter)
    {
        if (item == null || crafter == null || crafter.owner == null ||
            (item.info.shortname != "telephone" && item.info.shortname != "mobilephone"))
            return;
        RememberPhone(item, crafter.owner.userID);
    }
    private readonly Dictionary<Deployer, ulong> deskPlacements = new Dictionary<Deployer, ulong>();

    private object CanDeployItem(BasePlayer player, Deployer deployer, NetworkableId target)
    {
        if (player == null || deployer == null)
            return null;

        deskPlacements.Remove(deployer);
        var item = player.GetActiveItem();
        ulong owner;
        if (item == null || item.info.shortname != "telephone" || item.GetHeldEntity() != deployer ||
            !provenance.Items.TryGetValue(item.uid.ToString(), out owner))
            return null;

        // Oxide calls OnItemDeployed synchronously if this placement succeeds.
        deskPlacements[deployer] = owner;
        NextTick(() => deskPlacements.Remove(deployer));
        return null;
    }

    private void OnItemDeployed(Deployer deployer, ItemModDeployable mod, BaseEntity entity)
    {
        RecordDeskPlacement(deployer, entity as Telephone);
    }

    private void OnItemDeployed(Deployer deployer, BaseEntity parent, BaseEntity entity)
    {
        RecordDeskPlacement(deployer, entity as Telephone);
    }

    private void RecordDeskPlacement(Deployer deployer, Telephone desk)
    {
        ulong owner;
        if (desk == null || desk.net == null || deployer == null || !deskPlacements.TryGetValue(deployer, out owner))
            return;

        deskPlacements.Remove(deployer);
        provenance.Placed[desk.net.ID.ToString()] = owner;
        SaveOrigins();
    }

    private bool MayAssign(BasePlayer player, BaseEntity target, bool mobile)
    {
        ulong owner;
        if (mobile)
        {
            var active = player.GetActiveItem();
            return active != null && provenance.Items.TryGetValue(active.uid.ToString(), out owner) &&
                   owner == player.userID;
        }
        return target.OwnerID == player.userID && provenance.Placed.TryGetValue(target.net.ID.ToString(), out owner) &&
               owner == player.userID;
    }
    [ConsoleCommand("reitem.link")]
    private void Link(ConsoleSystem.Arg arg)
    {
        var player = arg.Player();
        if (player == null || !player.IsConnected)
            return;
        if (arg.Args == null || arg.Args.Length != 1 || !Regex.IsMatch(arg.Args[0].ToString(), @"\A[a-f0-9]{24}\z"))
        {
            SendReply(player, "Open Item Studio on Resil and copy the link command into F1.");
            return;
        }
        Request(
            player, "runtime/link", new { steamId = player.UserIDString, code = arg.Args[0].ToString() },
            (status, response) => SendReply(
                player,
                status == 204 ? "Player linked. Refresh your Resil Item Studio page."
                : status == 409
                    ? "That code or player is unavailable. Refresh Item Studio to check your link."
                    : "Item Studio could not complete the request. Check your link status on Resil before retrying."));
    }

    private void Request(BasePlayer player, string path, object payload, Action<int, string> complete)
    {
        if (settings != null && settings.RequireUsePermission && !player.IsAdmin &&
            !permission.UserHasPermission(player.UserIDString, "reitemstudio.use"))
        {
            SendReply(player, "Item Studio permission required.");
            return;
        }
        Uri origin;
        if (settings == null || string.IsNullOrEmpty(settings.RuntimeToken) || settings.RuntimeToken.Length < 32 ||
            !Uri.TryCreate(settings.SiteOrigin, UriKind.Absolute, out origin) || origin.Scheme != "https" ||
            origin.UserInfo != "" || origin.AbsolutePath != "/" || origin.Query != "" || origin.Fragment != "")
        {
            SendReply(player, "The server owner must configure the Item Studio connection.");
            return;
        }
        var id = player.userID;
        if (!pending.Add(id))
        {
            SendReply(player, "Your previous Item Studio request is still running.");
            return;
        }
        var body = JsonConvert.SerializeObject(payload);
        var headers = new Dictionary<string, string> { { "Authorization", "Bearer " + settings.RuntimeToken },
                                                       { "Content-Type", "application/json" } };
        webrequest.Enqueue(new Uri(origin, "/api/item-studio/" + path).AbsoluteUri, body,
                           (status, response) =>
                           {
                               pending.Remove(id);
                               if (player == null || !player.IsConnected)
                                   return;
                               try
                               {
                                   complete(status, response);
                               }
                               catch (Exception ex)
                               {
                                   PrintError("Item Studio request handler: " + ex.GetType().Name);
                                   SendReply(player,
                                             "Item Studio could not finish. Check your inventory before retrying.");
                               }
                           },
                           this, RequestMethod.POST, headers, 10f);
    }

    private T LookAt<T>(BasePlayer player)
        where T : BaseEntity
    {
        RaycastHit hit;
        return Physics.Raycast(player.eyes.HeadRay(), out hit, 3f) ? hit.GetEntity() as T : null;
    }

    private Telephone LookAtDeskPhone(BasePlayer player)
    {
        var hits = Physics.RaycastAll(player.eyes.HeadRay(), 3f, Physics.DefaultRaycastLayers,
                                      QueryTriggerInteraction.Collide);
        Array.Sort(hits, (left, right) => left.distance.CompareTo(right.distance));
        foreach (var hit in hits)
        {
            var collider = hit.collider;
            if (collider == null)
                continue;
            var entity = hit.GetEntity();
            if (entity == player)
                continue;
            var phone = entity as Telephone ?? collider.GetComponentInParent<Telephone>();
            if (phone != null)
                return phone;
            if (!collider.isTrigger)
                break;
        }
        return null;
    }

    [ChatCommand("rekey")]
    private void Key(BasePlayer player, string command, string[] args)
    {
        int code;
        if (args.Length != 2 || !int.TryParse(args[1], out code) || code < 1 || code > 99999 ||
            (args[0] != "make" && args[0] != "set"))
        {
            SendReply(player, "Use /rekey make <reserved ID> or look at your lock and use /rekey set <reserved ID>.");
            return;
        }
        var assign = args[0] == "set";
        var target = assign ? LookAt<KeyLock>(player) : null;
        if (assign && (target == null || target.OwnerID != player.userID))
        {
            SendReply(player, "Look directly at a key lock you placed.");
            return;
        }
        Request(player, "keys/runtime", new { steamId = player.UserIDString, code },
                (status, response) =>
                {
                    if (status != 200)
                    {
                        SendReply(player, "Could not verify your reservation.");
                        return;
                    }
                    if (assign)
                    {
                        if (target == null || target.IsDestroyed || LookAt<KeyLock>(player) != target ||
                            target.OwnerID != player.userID)
                        {
                            SendReply(player, "The target changed. Aim at your lock and try again.");
                            return;
                        }
                        target.keyCode = code;
                        target.SendNetworkUpdate();
                        SendReply(player, "Assigned key ID " + code + " to this lock.");
                        return;
                    }
                    var item = ItemManager.CreateByName("door.key", 1);
                    if (item == null)
                    {
                        SendReply(player, "The server could not create a key.");
                        return;
                    }
                    if (item.instanceData == null)
                        item.instanceData = new ProtoBuf.Item.InstanceData();
                    item.instanceData.dataInt = code;
                    item.MarkDirty();
                    player.GiveItem(item);
                    SendReply(player, "Created key " + code + ".");
                });
    }

    [ChatCommand("phone")]
    private void Phone(BasePlayer player, string command, string[] args)
    {
        if (args.Length >= 2 && args[0] == "admin")
        {
            AdminPhone(player, args);
            return;
        }
        if (args.Length == 2 && args[0] == "redeem")
        {
            RedeemPhone(player, args[1]);
            return;
        }
        if (args.Length == 2 && args[1] == "home")
            args[1] = "desk";
        if (args.Length != 2 || args[0] != "set" || (args[1] != "desk" && args[1] != "mobile"))
        {
            SendReply(player, "Use /phone redeem <your Resil token>, /phone set home, or /phone set mobile.");
            return;
        }
        string kind = args[1];
        var isMobile = kind == "mobile";
        BaseEntity target = isMobile ? player.GetHeldEntity() as MobilePhone : (BaseEntity)LookAtDeskPhone(player);
        if (target == null)
        {
            SendReply(player, isMobile ? "Equip your mobile phone." : "Aim at the desk phone from within three meters.");
            return;
        }
        if (!MayAssign(player, target, isMobile))
        {
            SendReply(player, isMobile ? "Equip a mobile phone you crafted or redeemed."
                : target.OwnerID != player.userID ? "You must place the desk phone yourself."
                : "Item Studio has no matching craft or redemption record for this desk phone. Ask an admin to check it.");
            return;
        }
        Request(player, "runtime/phone", new { steamId = player.UserIDString, kind },
                (status, response) =>
                {
                    if (status != 200)
                    {
                        SendReply(player, "Could not verify a reserved number for this phone.");
                        return;
                    }
                    if (target == null || target.IsDestroyed ||
                        (isMobile ? player.GetHeldEntity() != target : LookAtDeskPhone(player) != target) ||
                        !MayAssign(player, target, isMobile))
                    {
                        SendReply(player, "Phone changed. Select it again.");
                        return;
                    }
                    var controller = isMobile ? ((MobilePhone)target).Controller : ((Telephone)target).Controller;
                    int number = JObject.Parse(response).Value<int>("number");
                    AssignPhone(player, target, controller, number);
                });
    }

    private void AssignPhone(BasePlayer player, BaseEntity target, PhoneController controller, int number)
    {
        if (controller == null || number < TelephoneManager.MinPhoneNumber || number > TelephoneManager.MaxPhoneNumber)
        {
            SendReply(player, "Invalid phone or reserved number.");
            return;
        }
        if (controller.PhoneNumber == number)
        {
            SendReply(player, "This number is already assigned.");
            return;
        }
        if (TelephoneManager.IsNumberInUse(number))
        {
            SendReply(player, "That number is in use on this server.");
            return;
        }
        if (TelephoneManager.GetTelephone(controller.PhoneNumber) != controller)
        {
            SendReply(player, "The phone registry is still initializing. Try again shortly.");
            return;
        }
        TelephoneManager.DeregisterTelephone(controller);
        controller.PhoneNumber = number;
        TelephoneManager.RegisterTelephone(controller, true);
        target.SendNetworkUpdate();
        SendReply(player, "Phone number assigned: " + controller.PhoneNumber);
    }

    private void AdminPhone(BasePlayer player, string[] args)
    {
        if (!player.IsAdmin)
        {
            SendReply(player, "Server administrator access required.");
            return;
        }
        var mobile = player.GetHeldEntity() as MobilePhone;
        var desk = LookAtDeskPhone(player);
        BaseEntity target = desk != null ? (BaseEntity)desk : mobile;
        var controller = desk != null ? desk.Controller : mobile != null ? mobile.Controller : null;
        if (controller == null)
        {
            SendReply(player, "Aim at a desk phone or hold a mobile.");
            return;
        }
        if (args.Length == 2 && args[1] == "inspect")
        {
            SendReply(player,
                      "Number " + controller.PhoneNumber + ", entity " + target.net.ID + ", owner " + target.OwnerID);
            return;
        }
        if (args.Length == 2 && args[1] == "recover")
        {
            ulong recordedOwner;
            if (desk == null || desk.net == null || desk.OwnerID == 0)
            {
                SendReply(player, "Aim at a desk phone placed by a player.");
                return;
            }
            var entityId = desk.net.ID.ToString();
            if (provenance.Placed.TryGetValue(entityId, out recordedOwner))
            {
                SendReply(player, recordedOwner == desk.OwnerID ? "This desk phone already has a placement record."
                    : "This desk phone has a record for a different player.");
                return;
            }
            provenance.Placed[entityId] = desk.OwnerID;
            SaveOrigins();
            Puts("Desk phone placement recovered by " + player.UserIDString + " for player " + desk.OwnerID +
                 " (entity " + entityId + ").");
            SendReply(player, "Desk phone placement recovered. Its placer can now use /phone set home.");
            return;
        }
        int number;
        if (args.Length != 3 || args[1] != "set" || !int.TryParse(args[2], out number))
        {
            SendReply(player, "Use /phone admin inspect, /phone admin recover, or /phone admin set <number>.");
            return;
        }
        Request(player, "admin/override",
                new { actor = player.UserIDString, number, entity = target.net.ID.ToString() },
                (status, response) =>
                {
                    if (status != 204 || !player.IsAdmin || target == null || target.IsDestroyed ||
                        (desk != null ? LookAtDeskPhone(player) != target : player.GetHeldEntity() != target))
                    {
                        SendReply(player, "Phone override was unavailable or the target changed.");
                        return;
                    }
                    AssignPhone(player, target, controller, number);
                });
    }

    private void RedeemPhone(BasePlayer player, string token)
    {
        Guid parsed;
        if (!Guid.TryParse(token, out parsed))
        {
            SendReply(player, "Copy the redemption token from your phone reservation.");
            return;
        }
        if (settings == null || string.IsNullOrWhiteSpace(settings.ServerId) || settings.ServerId.Length > 100)
        {
            SendReply(player, "Server identifier is missing or invalid.");
            return;
        }
        Request(player, "runtime/device",
                new { steamId = player.UserIDString, token = parsed.ToString(), server = settings.ServerId,
                      wipe = provenance.Wipe },
                (status, response) =>
                {
                    if (status != 200)
                    {
                        SendReply(player, "Phone claim unavailable. Check your token and this wipe's redemption.");
                        return;
                    }
                    var reply = JObject.Parse(response);
                    var issue = reply.Value<string>("issue_id");
                    var kind = reply.Value<string>("kind");
                    if (!Guid.TryParse(issue, out parsed) || (kind != "desk" && kind != "mobile"))
                        return;
                    string state;
                    if (provenance.Issues.TryGetValue(issue, out state))
                    {
                        if (state == "delivered")
                            ConfirmPhone(player, issue);
                        else
                            SendReply(player,
                                      "This claim was interrupted during delivery. Ask an owner to review receipt " +
                                          issue + ".");
                        return;
                    }
                    var item = ItemManager.CreateByName(kind == "desk" ? "telephone" : "mobilephone", 1);
                    if (item == null)
                    {
                        SendReply(player,
                                  "The server could not create a phone. Retry after the server owner checks the item.");
                        return;
                    }
                    provenance.Issues[issue] = "dispatching";
                    provenance.Items[item.uid.ToString()] = player.userID;
                    SaveOrigins();
                    player.GiveItem(item);
                    provenance.Issues[issue] = "delivered";
                    SaveOrigins();
                    ConfirmPhone(player, issue);
                    SendReply(player,
                              "Phone issued. Deploy your desk phone or equip your mobile, then use /phone set " +
                                  (kind == "desk" ? "home" : "mobile") + ".");
                });
    }
    private void ConfirmPhone(BasePlayer player, string issue)
    {
        Request(player, "runtime/delivered", new { steamId = player.UserIDString, issue },
                (status, response) =>
                {
                    if (status != 204)
                        SendReply(player, "Phone handed out. Re-enter the redemption command to confirm the receipt.");
                });
    }
    [ChatCommand("tape")]
    private void Tape(BasePlayer player, string command, string[] args)
    {
        if (args.Length == 2 && args[0] == "redeem")
        {
            Media(player, command, new[] { "copy", args[1] });
            return;
        }
        SendReply(player, "Use /tape redeem <recording ID> with a blank cassette selected.");
    }
    [ChatCommand("photo")]
    private void PhotoCommand(BasePlayer player, string command, string[] args)
    {
        if (args.Length == 2 && args[0] == "redeem")
        {
            Media(player, command, new[] { "copy", args[1] });
            return;
        }
        if (args.Length != 1 || args[0] != "save")
        {
            SendReply(player, "Select your photograph and use /photo save, or use /photo redeem <photo ID>.");
            return;
        }
        var active = player.GetActiveItem();
        var photo =
            active == null || active.info.shortname != "photo" ? null : ItemModPhoto.GetAssociatedEntity(active, true);
        if (photo == null || photo.PhotographerSteamId != player.userID || photo.ImageCrc == 0)
        {
            SendReply(player, "Select a photograph you took with your camera.");
            return;
        }
        var bytes = FileStorage.server.Get(photo.net.ID, 0, photo.ImageCrc);
        if (bytes == null || bytes.Length == 0 || bytes.Length > 1440000)
        {
            SendReply(player, "Photograph data unavailable.");
            return;
        }
        Request(player, "media/camera",
                new { steamId = player.UserIDString,
                      title = "Camera photo " + DateTime.UtcNow.ToString("yyyy-MM-dd HH-mm"),
                      data = Convert.ToBase64String(bytes) },
                (status, response) =>
                { SendReply(player, status == 201 ? "Saved to Photographs." : "Could not archive your photograph."); });
    }

    private readonly Dictionary<ulong, float> nextCopy = new Dictionary<ulong, float>();
    private readonly HashSet<ulong> cameraReady = new HashSet<ulong>();

    [ChatCommand("rephoto")]
    private void Capture(BasePlayer player, string command, string[] args)
    {
        if (args.Length != 1 || args[0] != "capture")
        {
            SendReply(player, "Use /rephoto capture before taking your next camera picture.");
            return;
        }
        cameraReady.Add(player.userID);
        SendReply(player, "Take your next picture with an instant camera to archive it.");
    }

    private void OnPlayerDisconnected(BasePlayer player, string reason)
    {
        cameraReady.Remove(player.userID);
        nextCopy.Remove(player.userID);
    }

    private void OnPhotoCaptured(PhotoEntity photo, Item camera, BasePlayer player, byte[] image)
    {
        if (player == null || !cameraReady.Remove(player.userID) || image == null || image.Length == 0 ||
            image.Length > 102400)
            return;
        Request(
            player, "media/camera",
            new { steamId = player.UserIDString, title = "Camera photo " + DateTime.UtcNow.ToString("yyyy-MM-dd HH-mm"),
                  data = Convert.ToBase64String(image) },
            (status, response) =>
            {
                SendReply(player, status == 201
                                      ? "Photo archived in your Resil album."
                                      : "Could not archive the photo. Your physical photograph is still available.");
            });
    }

    [ChatCommand("reitem")]
    private void Media(BasePlayer player, string command, string[] args)
    {
        Guid id;
        if (args.Length != 2 || args[0] != "copy" || !Guid.TryParse(args[1], out id))
        {
            SendReply(player, "Copy an item with /reitem copy <ID from Item Studio>.");
            return;
        }
        float next;
        if (nextCopy.TryGetValue(player.userID, out next) && UnityEngine.Time.realtimeSinceStartup < next)
        {
            SendReply(player, "Please wait before making another copy.");
            return;
        }
        nextCopy[player.userID] =
            UnityEngine.Time.realtimeSinceStartup + Mathf.Clamp(settings.CopyCooldownSeconds, 0.5f, 300f);
        var selected = player.GetActiveItem();
        Request(player, "media/runtime", new { steamId = player.UserIDString, id = id.ToString() },
                (status, response) =>
                {
                    if (status != 200)
                    {
                        SendReply(player, "That library item is unavailable.");
                        return;
                    }
                    var message = GiveMedia(player, JObject.Parse(response), selected, false);
                    SendReply(player, message);
                });
    }

    private string GiveMedia(BasePlayer player, JObject asset, Item selected, bool admin)
    {
        var encoded = asset.Value<string>("data");
        if (string.IsNullOrEmpty(encoded) || encoded.Length > 2100000)
            return "Invalid media size.";
        var bytes = Convert.FromBase64String(encoded);
        if (asset.Value<string>("kind") == "photo")
        {
            var item = ItemManager.CreateByName("photo", 1);
            if (item == null)
                return "The server could not create the photograph.";
            var photo = ItemModPhoto.GetAssociatedEntity(item, true);
            if (photo == null)
            {
                item.Remove();
                return "The photograph entity is unavailable.";
            }
            ulong creator;
            ulong.TryParse(asset.Value<string>("creator_steam"), out creator);
            photo.SetImageData(creator, bytes);
            item.MarkDirty();
            player.GiveItem(item);
            return "Photograph reproduced.";
        }
        int seconds = asset.Value<int>("seconds");
        var name = seconds == 10   ? "cassette.short"
                   : seconds == 20 ? "cassette.medium"
                   : seconds == 30 ? "cassette"
                                   : null;
        if (name == null)
            return "Invalid cassette length.";
        if (!admin && (selected == null || selected != player.GetActiveItem() || selected.info.shortname != name ||
                       selected.amount != 1))
            return "Select one blank " + seconds + "-second cassette in your active belt slot.";
        var tape = admin ? ItemManager.CreateByName(name, 1) : selected;
        if (tape == null)
            return "Cassette unavailable.";
        var ent = ItemModCassette.GetAssociatedEntity(tape, true);
        if (ent == null || ent.AudioId != 0 || !Cassette.IsOggValid(bytes, ent))
        {
            if (admin)
                tape.Remove();
            return "A blank cassette and valid recording are required.";
        }
        uint crc = FileStorage.server.Store(ent.net.ID, 0, FileStorage.Type.ogg, bytes);
        ent.SetAudioId(crc, player.userID);
        tape.MarkDirty();
        if (admin)
            player.GiveItem(tape);
        return "Recorded " + seconds + "-second cassette.";
    }

    [ChatCommand("recollection")]
    private void Collection(BasePlayer actor, string command, string[] args)
    {
        Guid id;
        ulong recipient;
        int start = 1;
        if (!actor.IsAdmin)
        {
            SendReply(actor, "Server administrator access required.");
            return;
        }
        if (args.Length < 2 || args.Length > 3 || !Guid.TryParse(args[0], out id) ||
            !ulong.TryParse(args[1], out recipient) ||
            (args.Length == 3 && (!int.TryParse(args[2], out start) || start < 1 || start > 32)))
        {
            SendReply(actor, "Use /recollection <collection ID> <online Steam ID> [starting item].");
            return;
        }
        var target = BasePlayer.FindByID(recipient);
        if (target == null || !target.IsConnected)
        {
            SendReply(actor, "Recipient must be online.");
            return;
        }
        CollectionItem(actor, target, id, start - 1);
    }

    private void CollectionItem(BasePlayer actor, BasePlayer target, Guid id, int index)
    {
        Request(actor, "admin/runtime",
                new { actor = actor.UserIDString, recipient = target.UserIDString, id = id.ToString(), index },
                (status, response) =>
                {
                    if (status != 200 || !actor.IsAdmin || target == null || !target.IsConnected)
                    {
                        SendReply(actor, "Collection stopped before item " + (index + 1) +
                                             ". Check recipient and collection access.");
                        return;
                    }
                    JObject result = JObject.Parse(response);
                    var asset = (JObject)result["item"];
                    var kind = asset.Value<string>("kind");
                    if (kind == "photo" || kind == "tape")
                    {
                        var message = GiveMedia(target, asset, null, true);
                        if (!message.StartsWith("Recorded ", StringComparison.Ordinal) &&
                            message != "Photograph reproduced.")
                        {
                            SendReply(actor, "Stopped at item " + (index + 1) + ": " + message);
                            return;
                        }
                    }
                    else
                    {
                        var shortname = kind == "key"      ? "door.key"
                                        : kind == "desk"   ? "telephone"
                                        : kind == "mobile" ? "mobilephone"
                                                           : null;
                        var item = shortname == null ? null : ItemManager.CreateByName(shortname, 1);
                        if (item == null)
                        {
                            SendReply(actor, "Unable to create collection item " + (index + 1));
                            return;
                        }
                        if (kind == "key")
                        {
                            if (item.instanceData == null)
                                item.instanceData = new ProtoBuf.Item.InstanceData();
                            item.instanceData.dataInt = asset.Value<int>("code");
                            item.MarkDirty();
                        }
                        if (kind == "desk" || kind == "mobile")
                            RememberPhone(item, target.userID);
                        target.GiveItem(item);
                    }
                    SendReply(actor,
                              "Delivered collection item " + (index + 1) + " of " + result.Value<int>("total") + ".");
                    if (index + 1 < result.Value<int>("total"))
                        CollectionItem(actor, target, id, index + 1);
                });
    }
}
}
