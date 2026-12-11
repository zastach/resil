# RE Item Studio V1 staging guide

Item Studio lives at `/dashboard/item-studio` on the Resil branch containing NPC Studio and Raid Center. It uses the existing Resil session, policy middleware, PostgreSQL-compatible migration runner, native folders, and Rust/Oxide framework. The standalone REItemStudio plugin registers commands and listens for crafts, placements and camera captures. Existing NPC and raid plugins require no replacement.

## Install on an isolated staging pair

1. Start from the supplied feature branch or apply the patch to commit `0820019` of `zastach/resil`. Use an independent Resil instance, database, upload storage and test Rust save. Keep a database backup, Rust save and copy of the Oxide config/data directories together.
2. Build the branch with its existing Dockerfile, for example `docker build -t resil:item-studio-staging .`. Retain the normal Resil settings, including Discord OAuth and the staging callback URL. The image includes ffmpeg. Standalone installations need ffmpeg with libvorbis on PATH. Use a fresh secret generated with `openssl rand -hex 32`. Set it as `RESIL_ITEM_RUNTIME_TOKEN` on the staging site. Start the site using its normal service entry point. Startup applies the additive Drizzle migration in `drizzle/20261129040000_item_studio_links`. Never edit migration history to force a retry.
3. Install `rust-plugin/REItemStudio.cs` as `oxide/plugins/REItemStudio.cs` on the test server. An initial load creates `oxide/config/REItemStudio.json`. Set the values below, run `oxide.reload REItemStudio` and check the Oxide log for compile errors or command conflicts.
4. Open Item Studio while signed into staging. Select **Create link code**, paste the complete command in your Rust F1 console and refresh the site. Codes expire in ten minutes. Generating another invalidates the first. Each Steam account can link to one Resil account. A linked account sees the studio tabs.
5. Perform the consolidated tests below before any production decision. Enabling production requires a separate release authorization.

## Configuration

| Setting | Location | Meaning |
|---|---|---|
| RESIL_ITEM_RUNTIME_TOKEN | Site environment | Shared staging secret, at least 32 characters. Rotate the plugin and site values together. |
| RESIL_ITEM_KEY_LIMIT | Site environment | Concurrent IDs per regular player, default 10. Supports 1–99,999. |
| RESIL_ITEM_MEDIA_MIB | Site environment | Separate Item Studio media allowance per owner. Defaults to 64 MiB and accepts 1–1,024. Media bytes are held in the database. Include them in backups. |
| RESIL_ITEM_DIRECTORY_WEBHOOK | Site environment | Optional Discord webhook URL. A player with a published listing must explicitly request an announcement. Each line permits one attempt per hour. |
| SiteOrigin | Plugin JSON | HTTPS origin of the staging site. Use the hostname with no path, credentials, query, or fragment. |
| ServerId | Plugin JSON | Stable, distinct identifier per Rust server, up to 100 characters. Preserve across reloads and wipes. |
| RuntimeToken | Plugin JSON | Same value as the site runtime secret. |
| RequireUsePermission | Plugin JSON | Defaults to false. When true, ordinary players need the Oxide permission reitemstudio.use for runtime requests. |
| CopyCooldownSeconds | Plugin JSON | Physical media reproduction cooldown, default 3 seconds, clamped to 0.5–300 seconds. |

Example plugin config:

```json
{
  "ServerId": "re-build-staging",
  "SiteOrigin": "https://your-staging-host.example",
  "RuntimeToken": "replace-with-the-generated-staging-secret",
  "RequireUsePermission": true,
  "CopyCooldownSeconds": 3
}
```

Grant a tester access with `oxide.grant user <Steam64> reitemstudio.use`. Web administration requires SUPERADMIN. In-game collection distribution and exact phone overrides also require Rust administrator access. A local admin can inspect a phone without contacting the site.

## Commands and player workflows

| Command | Where and when |
|---|---|
| reitem.link CODE | F1 console, while connected. Copy the private command from Item Studio. |
| /phone redeem TOKEN | Copy the token from your desk or mobile reservation. Issues one device of that type per server wipe. Lost or stolen devices do not reset the allowance. A player can craft a replacement mobile and move their existing number to it. |
| /phone set home | Look directly at your eligible placed desk phone within three meters. The desk alias also works. |
| /phone set mobile | Hold the eligible mobile phone in your active slot. |
| /phone replace mobile | Hold a mobile handset you crafted after installing v0.1.2. Run the command, then run `/phone replace mobile confirm` within 60 seconds with the same handset equipped. The old verified handset receives a fresh number. |
| /phone admin inspect | Aim at a desk phone or hold a mobile. Displays its number, network entity and owner. |
| /phone admin recover | Aim at an already placed desk phone and restore a missing placement record for its native owner. Rust administrators should verify the phone was crafted or redeemed by its placer first. |
| /phone admin set NUMBER | Assign an exact native number to the selected phone. Requires linked SUPERADMIN authorization and a free live number. |
| /rekey make ID | Create a native door key from your reserved ID. |
| /rekey set ID | Look directly at a key lock you placed. Multiple locks can share the same ID. Existing physical keys retain their original ID. |
| /tape redeem ID | Select one empty cassette of the required length and redeem your recording. The plugin writes the recording onto that physical blank. |
| /photo save | Select a photograph you took with the Rust camera to archive it. |
| /rephoto capture | Archive the next instant-camera photograph during your current connection. The native photo still exists if archiving fails. |
| /photo redeem ID | Reproduce a photograph from your album. No blank material is required. |
| /reitem copy ID | Shared copy command for either type of personally owned media. |
| /recollection ID STEAM64 [START] | Deliver a saved collection to an online player. START is a one-based item position. Each successful item has its own progress message. |

**Phones.** Choose from randomized offers for separate home/business and mobile reservations. Reservations are free and persist across wipes. Publishing a Yellow Pages listing is optional. Clear the listing to remove it. Releasing a number removes the reservation and listing. A physical device retains its native number until reassigned or removed. Live registry collisions prevent overwriting another phone. Player assignment checks provenance recorded while the plugin was loaded. Pre-install devices without a craft or issuance record require an admin override.

**Lost mobile.** Update the Rust plugin, craft a new handset, and use the replacement commands above. The reserved number follows the replacement. If the number is occupied, the plugin checks that the registered device is the recorded handset. It can also identify an older handset through the craft or redemption records kept by earlier plugin versions. If it finds an unrelated device or an active call, the transfer stops. If a previously bound old handset is offline, the plugin records its retirement and renumbers it when Rust loads it again. Keep the `PhoneOrigins.json` data file when reloading or updating the plugin.

**Keys.** Give a reservation a name on the site. Only administrators can request an exact ID. Assign the ID to personally placed locks and reproduce the matching keys. The reservation is account-bound. Ordinary Rust physical key sharing and naturally occurring collisions still apply.

**Audio.** Select an audio file, set a title and choose start/end times. Save a segment of up to 30 seconds. Use **Save segment and select next segment** to split longer recordings. The site selects the smallest 10-, 20- or 30-second cassette that fits. Open a saved recording in the editor to save a new cut. Preview the result in the site before using the chat command. Players can trade recorded physical tapes while the recording ID remains bound to its owner.

**Photos.** The first saved picture creates a private Photographs folder. Create subfolders, rename, move, download and reproduce images. Player ingestion comes from the server. Administrators have a separate external-image import. Sharing generates a revocable image URL and a copyable /sil command. Revocation affects future fetches. A sign that already downloaded pixels and a physical photograph both retain their copies.

**Administration.** The Administration tab supports exact reservations for linked players, blocking eight-position phone number patterns with X wildcards, reusable collections of phones, keys and owned media, and recent audit records. A one-item collection serves as a reusable individual definition. Save a new collection to revise a kit. Delete the old collection when it is no longer needed. A media item referenced by a collection is protected from deletion. Admin cassette distribution creates the recorded tape without consuming a recipient's blank. Collection issuance is sequential, and intentional reruns can distribute another set.

**Enlarged Deployables preview.** In Item Studio, choose a size multiplier from 1.01× to 6× for a
Connected Speaker. On the creative server, use a linked account, equip a single speaker, and paste the
generated `/reitem speaker <size>` command in chat. Enable `EnableEnlargedDeployables` in the Rust plugin
config on that server. The selected size belongs to the equipped item. Preserve
`oxide/data/REItemStudio/EnlargedSpeakers.json` with the matching Rust save to retain inventory and
pickup metadata.

Before enabling this on a live server, test two different sizes with two clients. Check wall clearance,
wiring and playback. Attempt a blocked placement and verify the item stays in inventory. Pick it up, verify that it stays separate from normal speakers, and redeploy it. Restart and check the
model, wiring and size again. The Rust placement ghost shows the standard speaker. The plugin checks clearance for the selected size when placing.

## Data, recovery and rollback

Reservations, links, media, shares, collections, audits and per-wipe receipts are stored in the site database. Craft provenance and the local phone-delivery journal live in `oxide/data/REItemStudio/PhoneOrigins.json`. Preserve this file together with the Rust save. The wipe identifier derives from Rust's save creation time. A genuine new save starts fresh physical-device allowances and local provenance.

A phone claim receives one durable receipt for the account, server, wipe and kind. Repeating an interrupted request returns that receipt until delivery is confirmed. The game records dispatch before handing over the item. If confirmation fails after delivery, re-entering the command can acknowledge it. An interruption during dispatch requires owner review of the receipt, inventory, local journal and save. Do not clear the journal to retry a single claim. For collections, verify the last delivered item before resuming from START. The collection audit records authorization per item, while the Rust progress message confirms the local handoff.

To back out, unload REItemStudio and revert the staging site image. Retain the additive tables and data for investigation or resumption. Restore a matched database/Rust snapshot only in a planned recovery. Rotate the staging token if it was exposed. Webhook delivery failures leave the local directory listing available.

## Consolidated in-game acceptance test

Use two ordinary linked accounts A and B, one linked site/Rust administrator, a staging wipe with a backup, and a second disposable save. Record the Rust build, Oxide build, plugin log, and result of each row. Restore the first save when finished.

| Test | Expected result |
|---|---|
| Link A, replace an unused code, reuse a consumed code and attempt to link A's Steam account to B | Only the current unused code succeeds. Both sides show the intended association. |
| Enable use permission and test a regular player before and after grant | Denied requests create no game items. Grant permits normal operation. |
| Reserve a desk and mobile number, refresh and try another player's token | Independent stable numbers. Foreign token rejected. |
| Redeem each device twice, reconnect and reload the plugin | One physical device of each type. Subsequent attempts cannot issue another. |
| Craft, deploy and assign a desk phone. Hold and assign a mobile. Try an unequipped mobile, looted phone, another player's desk phone and an occupied number | Valid craft or issue provenance succeeds. Invalid ownership, targets and collisions leave the existing phone unchanged. |
| Give a bound mobile to a second player, craft a replacement, then confirm replacement with the new handset held | The original handset receives a different, dialable number. The replacement rings at the reserved number. The free redemption stays consumed. |
| Try replacing with the wrong handset, an expired confirmation, an occupied unrelated number, or either phone on a call | Each case stops before renumbering either handset. |
| Restart with both handsets present, then test a replacement with the old handset missing | The reserved number stays with the replacement. A retired handset that reappears receives an unused number. |
| Dial both numbers from another phone, answer, hang up, restart the Rust server and dial again | Native ringing, two-way voice and saved registry state work. Test both directions. |
| Publish and remove a listing, opt in to a staging webhook, try an administrative blocked pattern, then release and reselect | Directory reflects consent. Only the explicit announcement reaches staging Discord. Forbidden player numbers cannot be claimed. |
| Reserve two keys, assign one ID to two locks, test both keys as a non-owner, trade a physical key and reload | Matching physical keys open the intended locks, other keys fail, and reservation ownership persists. |
| Upload 9-, 15-, 22- and over-30-second samples, trim/split and redeem | Short, medium and long sizes match. Longer input can be split. A 22-second selection requires a long blank. |
| Try a recorded tape, incorrect blank, stacked blanks, another account's recording ID and switching active items during redemption | Existing recordings are preserved. No free player tape appears. A correct single blank plays in native cassette equipment and remains playable after trade and restart. |
| Save a camera photograph, use capture-next, disconnect before capture, try another player's original, then reproduce twice | The correct owner's album updates. Copies are free, and reproduced images display in Rust after restart. |
| Create a subfolder, move/rename a photo, open My Folders, download it, share to /sil on a staging sign and revoke | Correct thumbnails, folder placement and sign pixels. New requests to the revoked URL fail. |
| Run admin exact-number assignment, external photo import and a collection containing each kind. Test a non-admin actor and a disconnected recipient | Privileged actions have the expected scope. Recipient obtains the intended items. Inspect audit entries and per-item delivery messages. |
| Disconnect a recipient halfway through a collection and resume at the displayed index | Previously delivered items remain. Use the verified next index to complete the collection. |
| Interrupt a phone claim before the response and after delivery. Retry after reconnecting | No second phone. Review ambiguous dispatch receipts manually. |
| Disable the staging web service, reload the plugin, then restore connectivity | Native items, existing conversations, raids, phone calls and normal crafting continue. Studio requests time out cleanly. |
| Boot a new staging wipe, keeping the server ID and site database | Reservation numbers, key IDs, album and recordings persist. One new desk and one new mobile claim are available. |
| Run existing NPC interactions, Raid Center operations and a normal /sil upload | Existing plugin and site workflows continue to work alongside Item Studio. |

## Verification scope

The regression test in `tests/item-studio.ts` uses Fastify requests, test session fixtures, a fresh PGlite database, the migration and real Item Studio authorization checks. It covers ownership, replay, concurrent phone receipts, media processing, photo revocation and collection authorization. Run `pnpm test` and `pnpm exec tsc`. The real Discord OAuth callback, Discord webhook delivery, in-game inventory persistence, native playback, dialing and sign rendering require the staging pair above. A compiler pass against game assembly references verifies signatures but cannot verify hook timing or multiplayer behavior.
