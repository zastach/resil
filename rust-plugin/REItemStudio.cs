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
[Info("REItemStudio", "Rust Empires", "0.2.1")]
[Description("Links an authenticated Rust player to their Resil Item Studio account.")]
public class REItemStudio : RustPlugin
{
    private class Settings
    {
        public float CopyCooldownSeconds = 3f;
        public bool RequireUsePermission = false;
        public bool EnableEnlargedDeployables = false;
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
        public HashSet<string> CraftedMobiles = new HashSet<string>();
        public Dictionary<ulong, MobileBinding> MobileBindings = new Dictionary<ulong, MobileBinding>();
        public Dictionary<string, HashSet<int>> RetiredMobileNumbers = new Dictionary<string, HashSet<int>>();
    }
    private class MobileBinding
    {
        public string ItemId;
        public int Number;
    }
    private class MobileReplacement : MobileBinding
    {
        public float ExpiresAt;
    }
    private readonly Dictionary<ulong, MobileReplacement> mobileReplacements =
        new Dictionary<ulong, MobileReplacement>();
    private bool phoneRegistryReady;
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
        LoadDeployableTools(wipe);
        phoneRegistryReady = true;
        if (provenance.RetiredMobileNumbers.Count == 0)
            return;

        // Old and new handsets may load in either order. Release retired numbers before
        // restoring a replacement whose saved number was already in the registry.
        var phones = new Dictionary<string, MobilePhone>();
        foreach (var entity in BaseNetworkable.serverEntities)
        {
            var phone = entity as MobilePhone;
            if (phone == null || phone.Controller == null)
                continue;
            ReconcileRetiredMobile(phone);
            phones[phone.ownerItemUID.ToString()] = phone;
        }
        foreach (var binding in provenance.MobileBindings.Values)
        {
            MobilePhone phone;
            if (phones.TryGetValue(binding.ItemId, out phone) && phone.Controller.PhoneNumber == binding.Number &&
                !TelephoneManager.IsNumberInUse(binding.Number))
                TelephoneManager.RegisterTelephone(phone.Controller, false);
        }
    }

    private void OnEntitySpawned(MobilePhone phone)
    {
        if (phoneRegistryReady && provenance.RetiredMobileNumbers.Count != 0)
            NextTick(() => ReconcileRetiredMobile(phone));
    }

    private void ReconcileRetiredMobile(MobilePhone phone)
    {
        if (phone == null || phone.IsDestroyed || phone.Controller == null)
            return;
        HashSet<int> retired;
        if (!provenance.RetiredMobileNumbers.TryGetValue(phone.ownerItemUID.ToString(), out retired) ||
            !retired.Contains(phone.Controller.PhoneNumber))
            return;

        var fresh = FindFreshPhoneNumber(phone.Controller.PhoneNumber);
        if (fresh == 0)
        {
            PrintWarning("Could not allocate a new number for a retired mobile handset.");
            return;
        }

        if (phone.Controller.serverState != Telephone.CallState.Idle)
            phone.Controller.ServerHangUp();
        ChangePhoneNumber(phone, phone.Controller, fresh);
    }

    private int FindFreshPhoneNumber(int excluded)
    {
        for (int attempt = 0; attempt < 8; attempt++)
        {
            int number = TelephoneManager.GetUnusedTelephoneNumber();
            if (number == excluded || number < TelephoneManager.MinPhoneNumber || number > TelephoneManager.MaxPhoneNumber ||
                TelephoneManager.IsNumberInUse(number))
                continue;
            bool reserved = false;
            foreach (var binding in provenance.MobileBindings.Values)
            {
                if (binding.Number != number)
                    continue;
                reserved = true;
                break;
            }
            if (!reserved)
                return number;
        }
        return 0;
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
        if (item.info.shortname == "mobilephone")
            provenance.CraftedMobiles.Add(item.uid.ToString());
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
        if ((args.Length == 2 || (args.Length == 3 && args[2] == "confirm")) &&
            args[0] == "replace" && args[1] == "mobile")
        {
            ReplaceMobile(player, args.Length == 3);
            return;
        }
        if (args.Length == 2 && args[1] == "home")
            args[1] = "desk";
        if (args.Length != 2 || args[0] != "set" || (args[1] != "desk" && args[1] != "mobile"))
        {
            SendReply(player, "Use /phone redeem <token>, /phone set home, /phone set mobile, or /phone replace mobile.");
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
                    int number = JObject.Parse(response).Value<int>("number");
                    if (isMobile)
                        SetMobileNumber(player, (MobilePhone)target, number, false);
                    else
                        AssignPhone(player, target, ((Telephone)target).Controller, number);
                });
    }

    private void ReplaceMobile(BasePlayer player, bool confirm)
    {
        var phone = player.GetHeldEntity() as MobilePhone;
        if (phone == null || !MayAssign(player, phone, true))
        {
            SendReply(player, "Equip a replacement mobile phone you crafted.");
            return;
        }
        var itemId = player.GetActiveItem().uid.ToString();
        if (!provenance.CraftedMobiles.Contains(itemId))
        {
            SendReply(player, "Craft a new mobile handset after updating Item Studio, then equip it to replace your lost phone.");
            return;
        }
        MobileReplacement confirmation = null;
        if (confirm && (!mobileReplacements.TryGetValue(player.userID, out confirmation) ||
                        confirmation.ItemId != itemId || confirmation.ExpiresAt < UnityEngine.Time.realtimeSinceStartup))
        {
            SendReply(player, "Use /phone replace mobile with this handset first. Confirmation expires after 60 seconds.");
            return;
        }
        mobileReplacements.Remove(player.userID);
        Request(player, "runtime/phone", new { steamId = player.UserIDString, kind = "mobile" },
                (status, response) =>
                {
                    if (status != 200)
                    {
                        SendReply(player, "Could not verify your reserved mobile number.");
                        return;
                    }
                    if (phone == null || phone.IsDestroyed || player.GetHeldEntity() != phone ||
                        !MayAssign(player, phone, true) || player.GetActiveItem().uid.ToString() != itemId)
                    {
                        SendReply(player, "The handset changed. Equip the replacement and start again.");
                        return;
                    }
                    int number = JObject.Parse(response).Value<int>("number");
                    if (confirm)
                    {
                        if (confirmation.Number != number)
                        {
                            SendReply(player, "Your reserved number changed. Start the replacement again.");
                            return;
                        }
                        SetMobileNumber(player, phone, number, true);
                        return;
                    }
                    mobileReplacements[player.userID] = new MobileReplacement
                    {
                        ItemId = itemId, Number = number, ExpiresAt = UnityEngine.Time.realtimeSinceStartup + 60f
                    };
                    SendReply(player, "Move " + number + " to this handset? Any linked old handset will get a new number. " +
                                      "Use /phone replace mobile confirm within 60 seconds.");
                });
    }

    private void SetMobileNumber(BasePlayer player, MobilePhone phone, int number, bool replace)
    {
        var controller = phone.Controller;
        if (controller == null || number < TelephoneManager.MinPhoneNumber || number > TelephoneManager.MaxPhoneNumber ||
            TelephoneManager.GetTelephone(controller.PhoneNumber) != controller)
        {
            SendReply(player, "This handset is not ready in the phone registry. Try again shortly.");
            return;
        }
        var itemId = phone.ownerItemUID.ToString();
        if (player.GetActiveItem().uid.ToString() != itemId)
        {
            SendReply(player, "The held handset could not be verified.");
            return;
        }
        MobileBinding prior;
        provenance.MobileBindings.TryGetValue(player.userID, out prior);
        string oldItem = prior != null && prior.Number == number && prior.ItemId != itemId ? prior.ItemId : null;
        if (oldItem != null && !replace)
        {
            SendReply(player, "This number is linked to another handset. Use /phone replace mobile to move it.");
            return;
        }

        var current = TelephoneManager.GetTelephone(number);
        MobilePhone oldPhone = null;
        int fresh = 0;
        if (current != controller && TelephoneManager.IsNumberInUse(number))
        {
            if (!replace)
            {
                SendReply(player, "That number is in use. For a lost handset, use /phone replace mobile.");
                return;
            }
            oldPhone = current == null ? null : current.ParentEntity as MobilePhone;
            string registeredItem = oldPhone == null ? null : oldPhone.ownerItemUID.ToString();
            ulong issuedTo;
            // Legacy handsets lack a binding. The original craft or redemption journal can
            // prove an existing mobile belongs to this account even after it changes hands.
            if (oldPhone == null || oldPhone.Controller != current || current.PhoneNumber != number ||
                registeredItem == itemId ||
                (oldItem != null ? registeredItem != oldItem
                    : !provenance.Items.TryGetValue(registeredItem, out issuedTo) || issuedTo != player.userID))
            {
                SendReply(player, "That number is registered to an unrelated device. Neither handset was changed.");
                return;
            }
            if (current.serverState != Telephone.CallState.Idle)
            {
                SendReply(player, "The old handset is on a call. Try again once it is idle.");
                return;
            }
            fresh = FindFreshPhoneNumber(number);
            if (fresh == 0)
            {
                SendReply(player, "Rust could not allocate a spare phone number. Neither handset was changed.");
                return;
            }
            oldItem = registeredItem;
        }
        if (current != controller && controller.serverState != Telephone.CallState.Idle)
        {
            SendReply(player, "Hang up your held handset before changing its number.");
            return;
        }

        if (prior == null || prior.ItemId != itemId || prior.Number != number || oldItem != null)
            SaveMobileBinding(player.userID, new MobileBinding { ItemId = itemId, Number = number }, prior, oldItem);
        if (oldPhone != null)
            ChangePhoneNumber(oldPhone, oldPhone.Controller, fresh);
        if (controller.PhoneNumber != number)
            ChangePhoneNumber(phone, controller, number);
        SendReply(player, replace ? "Mobile number moved to this handset: " + number : "Phone number assigned: " + number);
    }

    private void SaveMobileBinding(ulong playerId, MobileBinding binding, MobileBinding prior, string oldItem)
    {
        var retired = provenance.RetiredMobileNumbers;
        HashSet<int> previous;
        bool unretired = retired.TryGetValue(binding.ItemId, out previous) && previous.Remove(binding.Number);
        if (unretired && previous.Count == 0)
            retired.Remove(binding.ItemId);

        HashSet<int> oldNumbers = null;
        if (oldItem != null && !retired.TryGetValue(oldItem, out oldNumbers))
            retired[oldItem] = oldNumbers = new HashSet<int>();
        bool added = oldNumbers != null && oldNumbers.Add(binding.Number);

        provenance.MobileBindings[playerId] = binding;
        try
        {
            SaveOrigins();
        }
        catch
        {
            if (prior == null)
                provenance.MobileBindings.Remove(playerId);
            else
                provenance.MobileBindings[playerId] = prior;
            if (unretired)
            {
                previous.Add(binding.Number);
                retired[binding.ItemId] = previous;
            }
            if (added)
            {
                oldNumbers.Remove(binding.Number);
                if (oldNumbers.Count == 0)
                    retired.Remove(oldItem);
            }
            throw;
        }
    }

    private void ChangePhoneNumber(BaseEntity phone, PhoneController controller, int number)
    {
        if (TelephoneManager.GetTelephone(controller.PhoneNumber) == controller)
            TelephoneManager.DeregisterTelephone(controller);
        controller.PhoneNumber = number;
        TelephoneManager.RegisterTelephone(controller, false);
        phone.SendNetworkUpdate();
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
        ChangePhoneNumber(target, controller, number);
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
        mobileReplacements.Remove(player.userID);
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

    private const float MaxDeployableScale = 6f;
    private const string DeployableScaleFile = "DeployableScales";
    private class DeployableScaleData
    {
        public string Wipe = "";
        public Dictionary<ulong, DeployableScaleRecord> Entities = new Dictionary<ulong, DeployableScaleRecord>();
    }

    private class DeployableScaleRecord
    {
        public string Prefab;
        public ulong Owner;
        public float OriginalX;
        public float OriginalY;
        public float OriginalZ;
        public float Multiplier;
    }

    private DeployableScaleData deployableScales;
    private readonly Dictionary<string, ItemDefinition> deployableCatalog =
        new Dictionary<string, ItemDefinition>(StringComparer.Ordinal);

    private string DeployablePrefab(ItemDefinition item) =>
        item?.GetComponent<ItemModDeployable>()?.entityPrefab?.resourcePath;

    private void LoadDeployableTools(string wipe)
    {
        deployableCatalog.Clear();
        if (settings?.EnableEnlargedDeployables != true) return;
        foreach (var item in ItemManager.GetItemDefinitions())
        {
            if (item == null || string.IsNullOrEmpty(DeployablePrefab(item)) ||
                !Regex.IsMatch(item.shortname ?? "", @"\A[a-z0-9][a-z0-9._-]{0,99}\z"))
                continue;
            deployableCatalog[item.shortname] = item;
        }
        try
        {
            deployableScales = Interface.Oxide.DataFileSystem.ExistsDatafile(Name + "/" + DeployableScaleFile)
                ? Interface.Oxide.DataFileSystem.ReadObject<DeployableScaleData>(Name + "/" + DeployableScaleFile)
                : new DeployableScaleData { Wipe = wipe };
            if (deployableScales == null || deployableScales.Entities == null)
                throw new InvalidOperationException("Invalid scale data.");
            if (deployableScales.Wipe != wipe)
            {
                deployableScales = new DeployableScaleData { Wipe = wipe };
                return;
            }
            foreach (var entity in BaseNetworkable.serverEntities)
            {
                var deployable = entity as BaseEntity;
                if (deployable == null || deployable.net == null) continue;
                if (deployableScales.Entities.TryGetValue(deployable.net.ID.Value, out var scale) &&
                    scale != null && scale.Multiplier >= 1f && scale.Multiplier <= MaxDeployableScale &&
                    scale.Owner == deployable.OwnerID && scale.Prefab == deployable.PrefabName &&
                    scale.OriginalX > 0 && scale.OriginalY > 0 && scale.OriginalZ > 0)
                    SetEntitySize(deployable, ScaleVector(scale) * scale.Multiplier);
            }
        }
        catch (Exception ex)
        {
            deployableScales = null;
            PrintError("Enlarged deployables disabled: " + ex.Message);
        }
    }

    private static Vector3 ScaleVector(DeployableScaleRecord record) =>
        new Vector3(record.OriginalX, record.OriginalY, record.OriginalZ);

    private static void SetEntitySize(BaseEntity item, Vector3 scale)
    {
        item.networkEntityScale = true;
        item.transform.localScale = scale;
        item.SendNetworkUpdateImmediate();
    }

    private bool SaveDeployableScales(Dictionary<ulong, DeployableScaleRecord> entities)
    {
        var next = new DeployableScaleData { Wipe = deployableScales.Wipe, Entities = entities };
        try
        {
            Interface.Oxide.DataFileSystem.WriteObject(Name + "/" + DeployableScaleFile, next);
            deployableScales = next;
            return true;
        }
        catch (Exception ex)
        {
            PrintError("Could not save deployable sizes: " + ex.Message);
            return false;
        }
    }

    private void OnEntityKill(BaseNetworkable entity)
    {
        if (entity == null || entity.net == null || deployableScales == null ||
            !deployableScales.Entities.ContainsKey(entity.net.ID.Value))
            return;
        var next = new Dictionary<ulong, DeployableScaleRecord>(deployableScales.Entities);
        next.Remove(entity.net.ID.Value);
        SaveDeployableScales(next);
    }

    private void ReportDeployableCatalog(BasePlayer player)
    {
        if (string.IsNullOrWhiteSpace(settings.ServerId) || settings.ServerId.Length > 100)
        {
            SendReply(player, "Set ServerId in the REItemStudio configuration first.");
            return;
        }
        var items = new List<object>();
        foreach (var item in deployableCatalog.Values)
        {
            var label = item.displayName?.english;
            if (string.IsNullOrWhiteSpace(label)) label = item.shortname;
            if (label.Length > 120) label = label.Substring(0, 120);
            items.Add(new { shortname = item.shortname, name = label, category = item.category.ToString() });
        }
        if (items.Count == 0 || items.Count > 2400)
        {
            SendReply(player, "No usable deployable list was found. Check the server log.");
            return;
        }
        Request(player, "deployables/runtime", new { serverId = settings.ServerId, items },
            (status, body) => SendReply(player, status == 204
                ? "Item Studio updated with " + items.Count + " deployables."
                : "Could not update the Item Studio deployable catalog (HTTP " + status + ")."));
    }

    private static bool HasScaleClearance(BaseEntity target, float multiplierFromCurrent)
    {
        var t = target.transform;
        var bounds = target.bounds;
        var center = t.TransformPoint(bounds.center * multiplierFromCurrent);
        var worldScale = t.lossyScale;
        worldScale = new Vector3(Mathf.Abs(worldScale.x), Mathf.Abs(worldScale.y), Mathf.Abs(worldScale.z));
        var extents = Vector3.Scale(bounds.extents * multiplierFromCurrent, worldScale);
        if (extents.x <= 0 || extents.y <= 0 || extents.z <= 0)
            return false;
        var inner = Vector3.Max(extents - Vector3.one * 0.025f, Vector3.one * 0.01f);
        var mask = LayerMask.GetMask("Terrain", "World", "Construction", "Deployed", "Default");
        foreach (var collider in Physics.OverlapBox(center, inner, t.rotation, mask, QueryTriggerInteraction.Ignore))
            if (collider != null && !collider.transform.IsChildOf(t)) return false;
        return true;
    }

    private void ResizeDeployable(BasePlayer player, ItemDefinition definition, string raw)
    {
        if (!Regex.IsMatch(raw, @"\A[1-6](?:\.[0-9]{1,2})?\z") ||
            !float.TryParse(raw, System.Globalization.NumberStyles.AllowDecimalPoint,
                System.Globalization.CultureInfo.InvariantCulture, out var scale) || scale < 1f || scale > MaxDeployableScale)
        {
            SendReply(player, "Enter a multiplier from 1 to 6 (up to two decimal places).");
            return;
        }
        var target = LookAt<BaseEntity>(player);
        if (target == null || target.IsDestroyed || target.net == null || !target.enableSaving ||
            target.OwnerID != player.userID || !string.Equals(target.PrefabName, DeployablePrefab(definition), StringComparison.Ordinal))
        {
            SendReply(player, "Look at a matching deployable that you placed.");
            return;
        }
        var entityId = target.net.ID.Value;
        deployableScales.Entities.TryGetValue(entityId, out var saved);
        if (saved != null && (saved.Owner != target.OwnerID || saved.Prefab != target.PrefabName)) saved = null;
        var current = saved?.Multiplier ?? 1f;
        if (Mathf.Approximately(scale, current))
        {
            SendReply(player, "That deployable is already at the requested size.");
            return;
        }
        if (scale > current && !HasScaleClearance(target, scale / current))
        {
            SendReply(player, "Not enough clearance to enlarge that deployable here.");
            return;
        }
        if (saved == null && deployableScales.Entities.Count >= 500)
        {
            SendReply(player, "This server has reached its resized deployable limit.");
            return;
        }
        var original = saved == null ? target.transform.localScale : ScaleVector(saved);
        if (original.x <= 0 || original.y <= 0 || original.z <= 0)
        {
            SendReply(player, "This deployable does not have supported scale information.");
            return;
        }
        var next = new Dictionary<ulong, DeployableScaleRecord>(deployableScales.Entities);
        next[entityId] = new DeployableScaleRecord
        {
            Prefab = target.PrefabName, Owner = target.OwnerID, OriginalX = original.x,
            OriginalY = original.y, OriginalZ = original.z, Multiplier = scale
        };
        if (!SaveDeployableScales(next))
        {
            SendReply(player, "Could not save the new size, so the item was not resized.");
            return;
        }
        SetEntitySize(target, original * scale);
        SendReply(player, definition.displayName.english + " resized to " + raw + "×.");
    }

    private bool HandleDeployablesCommand(BasePlayer player, string[] args)
    {
        if (args.Length == 0 || (args[0] != "catalog" && args[0] != "give" && args[0] != "resize" &&
            args[0] != "speaker"))
            return false;

        if (player == null || !player.IsAdmin || settings?.EnableEnlargedDeployables != true || deployableScales == null)
        {
            if (player != null) SendReply(player, "Enlarged deployables require an admin on an enabled build server.");
            return true;
        }
        if (args[0] == "catalog" && args.Length == 1) ReportDeployableCatalog(player);
        else if (args[0] == "speaker" && args.Length == 2 &&
                 deployableCatalog.TryGetValue("connected.speaker", out var speaker))
            ResizeDeployable(player, speaker, args[1]);
        else if (args[0] == "give" && args.Length == 2 &&
                 deployableCatalog.TryGetValue(args[1], out var toGive))
        {
            var item = ItemManager.CreateByName(toGive.shortname, 1);
            if (item == null) SendReply(player, "Could not create that deployable.");
            else if (!item.MoveToContainer(player.inventory.containerMain))
            {
                item.Remove();
                SendReply(player, "Make room in your inventory and try again.");
            }
            else SendReply(player, "Item added. Place it normally, then look at it to resize.");
        }
        else if (args[0] == "resize" && args.Length == 3 &&
                 deployableCatalog.TryGetValue(args[1], out var toResize))
            ResizeDeployable(player, toResize, args[2]);
        else SendReply(player, "Use /reitem catalog, /reitem give <shortname>, or /reitem resize <shortname> <size>.");
        return true;
    }

    [ChatCommand("reitem")]
    private void Media(BasePlayer player, string command, string[] args)
    {
        if (HandleDeployablesCommand(player, args)) return;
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
