import { createHash } from 'node:crypto';
import { isAdministrator } from '@/lib/role';
import {
  exactReply,
  missingDeliveryExample,
  MISSING_DELIVERY_TEST_ID,
  publishError,
  QUEST_INSPECT_CAPABILITY,
  QUEST_STAGES_CAPABILITY,
  questFeed,
  questDraft,
  questId,
  type NpcQuestSource,
  type Quest,
  type QuestDraft,
} from '@/lib/quest-studio';
import { definitionUsesQuestClues, QUEST_CLUES_CAPABILITY, validChoiceClues } from '@/lib/npc-quest-clues';
import { validHeldWeapon } from '@/lib/npc-held-weapon';
import { db } from '@/lib/db';
import { encodeVoicePackets } from '@/server/lib/npc-voice';
import { authenticateUser } from '@/server/middleware/user';
import typedPlugin from '@/server/typedPlugin';
import { sql } from 'drizzle-orm';
import z from 'zod';

export const PATH = '/api/devtools/npcs';
const id = z
  .string()
  .min(1)
  .max(120)
  .regex(/^[a-zA-Z0-9_-]+$/);
const folderBody = z.object({
  id: id.optional(),
  name: z.string().trim().min(1).max(100),
  parentId: id.nullable().optional(),
});
const npcBody = z.object({
  id,
  name: z.string().trim().min(1).max(150),
  folderId: id.nullable().optional(),
  expectedRevision: z.number().int().min(0).optional(),
  definition: z.record(z.string(), z.unknown()),
});
const MAX_NPCS = 1000;
const MAX_DEFINITION_BYTES = 64 * 1024;
const audioBody = z.object({
  filename: z.string().min(1).max(200),
  contentType: z.enum(['audio/mpeg', 'audio/mp3', 'audio/wav', 'audio/x-wav', 'audio/ogg']),
  data: z.string().min(1).max(11200000),
});
const guard = async (
  req: Parameters<typeof authenticateUser>[0],
  res: Parameters<typeof authenticateUser>[1],
) => {
  await authenticateUser(req, res);
  if (!isAdministrator(req.user?.role)) return res.code(403).send({ error: 'Administrator access required' });
};
let initialized: Promise<void> | undefined;
function setup() {
  initialized ??= (async () => {
    await db.execute(sql`CREATE TABLE IF NOT EXISTS resil_cinematics (id TEXT PRIMARY KEY, definition JSONB NOT NULL, revision INTEGER NOT NULL DEFAULT 1)`);
    // Retain legacy data solely to identify untouched examples. Never replace an edited scene.
    // Seed once without overwriting edits or an existing scene with this ID.
    await db.execute(sql`ALTER TABLE resil_cinematics ADD COLUMN IF NOT EXISTS soundtrack JSONB`);
    const salvo = {
      "id": "1812-salvo",
      "duration": 44.266,
      "cues": [
        {
          "at": 6.21,
          "type": "effect",
          "label": "First flare",
          "marker": "roof",
          "prefab": "assets/content/effects/explosions/explosion flame.prefab"
        },
        {
          "at": 7.79,
          "type": "effect",
          "label": "Answer",
          "marker": "roof",
          "prefab": "assets/prefabs/npc/m2bradley/effects/bradley_explosion.prefab"
        },
        {
          "at": 11.65,
          "type": "effect",
          "label": "Second flare",
          "marker": "roof",
          "prefab": "assets/content/effects/explosions/explosion flame.prefab"
        },
        {
          "at": 14.36,
          "type": "effect",
          "label": "Downbeat",
          "marker": "roof",
          "prefab": "assets/content/effects/explosions/explosion large.prefab"
        },
        {
          "at": 16.48,
          "type": "effect",
          "label": "Pickup",
          "marker": "roof",
          "prefab": "assets/content/effects/explosions/explosion flame.prefab"
        },
        {
          "at": 18.55,
          "type": "effect",
          "label": "Brass",
          "marker": "roof",
          "prefab": "assets/prefabs/npc/m2bradley/effects/bradley_explosion.prefab"
        },
        {
          "at": 21.59,
          "type": "effect",
          "label": "Call",
          "marker": "roof",
          "prefab": "assets/content/effects/explosions/explosion flame.prefab"
        },
        {
          "at": 22.46,
          "type": "effect",
          "label": "Echo",
          "marker": "roof",
          "prefab": "assets/content/effects/explosions/explosion flame.prefab"
        },
        {
          "at": 23.5,
          "type": "effect",
          "label": "March begins",
          "marker": "roof",
          "prefab": "assets/prefabs/npc/patrol helicopter/effects/heli_explosion.prefab"
        },
        {
          "at": 25.12,
          "type": "effect",
          "label": "March I",
          "marker": "roof",
          "prefab": "assets/content/effects/explosions/explosion flame.prefab"
        },
        {
          "at": 26.73,
          "type": "effect",
          "label": "March II",
          "marker": "roof",
          "prefab": "assets/prefabs/npc/m2bradley/effects/bradley_explosion.prefab"
        },
        {
          "at": 28.05,
          "type": "effect",
          "label": "March III",
          "marker": "roof",
          "prefab": "assets/content/effects/explosions/explosion flame.prefab"
        },
        {
          "at": 29.36,
          "type": "effect",
          "label": "March IV",
          "marker": "roof",
          "prefab": "assets/prefabs/npc/m2bradley/effects/bradley_explosion.prefab"
        },
        {
          "at": 30.61,
          "type": "effect",
          "label": "Rising I",
          "marker": "roof",
          "prefab": "assets/content/effects/explosions/explosion flame.prefab"
        },
        {
          "at": 31.9,
          "type": "effect",
          "label": "Rising II",
          "marker": "roof",
          "prefab": "assets/content/effects/explosions/explosion flame.prefab"
        },
        {
          "at": 33.15,
          "type": "effect",
          "label": "Pickup",
          "marker": "roof",
          "prefab": "assets/content/effects/explosions/explosion flame.prefab"
        },
        {
          "at": 33.82,
          "type": "effect",
          "label": "Double I",
          "marker": "roof",
          "prefab": "assets/prefabs/npc/m2bradley/effects/bradley_explosion.prefab"
        },
        {
          "at": 34.3,
          "type": "effect",
          "label": "Double II",
          "marker": "roof",
          "prefab": "assets/content/effects/explosions/explosion large.prefab"
        },
        {
          "at": 36.21,
          "type": "effect",
          "label": "Afterglow",
          "marker": "roof",
          "prefab": "assets/content/effects/explosions/explosion flame.prefab"
        },
        {
          "at": 38.88,
          "type": "effect",
          "label": "Last call",
          "marker": "roof",
          "prefab": "assets/prefabs/npc/patrol helicopter/effects/heli_explosion.prefab"
        },
        {
          "at": 41.27,
          "type": "effect",
          "label": "Last flare",
          "marker": "roof",
          "prefab": "assets/content/effects/explosions/explosion flame.prefab"
        },
        {
          "at": 43.69,
          "type": "effect",
          "label": "Final chord",
          "marker": "roof",
          "prefab": "assets/content/effects/explosions/explosion large.prefab"
        }
      ]
    };
    await db.execute(sql`INSERT INTO resil_cinematics (id,definition)
      VALUES (${salvo.id},${JSON.stringify(salvo)}::jsonb) ON CONFLICT (id) DO NOTHING`);
    const grand = {
      id: '1812-grand', duration: 44.266,
      cues: [
        {"at":6.21,"type":"effect","label":"Lower arcade 1","marker":"roof","prefab":"assets/prefabs/npc/m2bradley/effects/bradley_explosion.prefab","offsetX":-6.1,"offsetY":-9.5,"offsetZ":-6.1},
        {"at":6.37,"type":"effect","label":"Lower arcade 2","marker":"roof","prefab":"assets/prefabs/npc/m2bradley/effects/bradley_explosion.prefab","offsetX":6.1,"offsetY":-9.5,"offsetZ":-6.1},
        {"at":6.53,"type":"effect","label":"Lower arcade 3","marker":"roof","prefab":"assets/prefabs/npc/m2bradley/effects/bradley_explosion.prefab","offsetX":6.1,"offsetY":-9.5,"offsetZ":6.1},
        {"at":6.69,"type":"effect","label":"Lower arcade 4","marker":"roof","prefab":"assets/prefabs/npc/m2bradley/effects/bradley_explosion.prefab","offsetX":-6.1,"offsetY":-9.5,"offsetZ":6.1},
        {"at":7.79,"type":"effect","label":"Outer walls 1","marker":"roof","prefab":"assets/content/effects/explosions/explosion large.prefab","offsetX":0,"offsetY":-7.5,"offsetZ":-6.3},
        {"at":7.884,"type":"effect","label":"Outer walls 2","marker":"roof","prefab":"assets/content/effects/explosions/explosion large.prefab","offsetX":6.3,"offsetY":-7.5,"offsetZ":0},
        {"at":7.978,"type":"effect","label":"Outer walls 3","marker":"roof","prefab":"assets/content/effects/explosions/explosion large.prefab","offsetX":0,"offsetY":-7.5,"offsetZ":6.3},
        {"at":8.072,"type":"effect","label":"Outer walls 4","marker":"roof","prefab":"assets/content/effects/explosions/explosion large.prefab","offsetX":-6.3,"offsetY":-7.5,"offsetZ":0},
        {"at":11.65,"type":"effect","label":"Middle arcade 1","marker":"roof","prefab":"assets/prefabs/npc/m2bradley/effects/bradley_explosion.prefab","offsetX":-6.1,"offsetY":-5,"offsetZ":-6.1},
        {"at":11.79,"type":"effect","label":"Middle arcade 2","marker":"roof","prefab":"assets/prefabs/npc/m2bradley/effects/bradley_explosion.prefab","offsetX":6.1,"offsetY":-5,"offsetZ":-6.1},
        {"at":11.93,"type":"effect","label":"Middle arcade 3","marker":"roof","prefab":"assets/prefabs/npc/m2bradley/effects/bradley_explosion.prefab","offsetX":6.1,"offsetY":-5,"offsetZ":6.1},
        {"at":12.07,"type":"effect","label":"Middle arcade 4","marker":"roof","prefab":"assets/prefabs/npc/m2bradley/effects/bradley_explosion.prefab","offsetX":-6.1,"offsetY":-5,"offsetZ":6.1},
        {"at":14.36,"type":"effect","label":"Cornice 1","marker":"roof","prefab":"assets/prefabs/npc/patrol helicopter/effects/heli_explosion.prefab","offsetX":0,"offsetY":-2,"offsetZ":-6.3},
        {"at":14.454,"type":"effect","label":"Cornice 2","marker":"roof","prefab":"assets/prefabs/npc/patrol helicopter/effects/heli_explosion.prefab","offsetX":6.3,"offsetY":-2,"offsetZ":0},
        {"at":14.548,"type":"effect","label":"Cornice 3","marker":"roof","prefab":"assets/prefabs/npc/patrol helicopter/effects/heli_explosion.prefab","offsetX":0,"offsetY":-2,"offsetZ":6.3},
        {"at":14.642,"type":"effect","label":"Cornice 4","marker":"roof","prefab":"assets/prefabs/npc/patrol helicopter/effects/heli_explosion.prefab","offsetX":-6.3,"offsetY":-2,"offsetZ":0},
        {"at":14.73,"type":"effect","label":"Roof","marker":"roof","prefab":"assets/content/effects/explosions/explosion large.prefab","offsetX":0,"offsetY":1,"offsetZ":0},
        {"at":16.48,"type":"effect","label":"Return 1","marker":"roof","prefab":"assets/prefabs/npc/m2bradley/effects/bradley_explosion.prefab","offsetX":0,"offsetY":-8,"offsetZ":-6.3},
        {"at":16.65,"type":"effect","label":"Return 2","marker":"roof","prefab":"assets/prefabs/npc/m2bradley/effects/bradley_explosion.prefab","offsetX":6.3,"offsetY":-8,"offsetZ":0},
        {"at":16.82,"type":"effect","label":"Return 3","marker":"roof","prefab":"assets/prefabs/npc/m2bradley/effects/bradley_explosion.prefab","offsetX":0,"offsetY":-8,"offsetZ":6.3},
        {"at":16.99,"type":"effect","label":"Return 4","marker":"roof","prefab":"assets/prefabs/npc/m2bradley/effects/bradley_explosion.prefab","offsetX":-6.3,"offsetY":-8,"offsetZ":0},
        {"at":18.55,"type":"effect","label":"Split 1","marker":"roof","prefab":"assets/content/effects/explosions/explosion large.prefab","offsetX":-6.1,"offsetY":-4.5,"offsetZ":-6.1},
        {"at":18.644,"type":"effect","label":"Split 2","marker":"roof","prefab":"assets/content/effects/explosions/explosion large.prefab","offsetX":6.1,"offsetY":-4.5,"offsetZ":-6.1},
        {"at":18.738,"type":"effect","label":"Split 3","marker":"roof","prefab":"assets/content/effects/explosions/explosion large.prefab","offsetX":6.1,"offsetY":-4.5,"offsetZ":6.1},
        {"at":18.832,"type":"effect","label":"Split 4","marker":"roof","prefab":"assets/content/effects/explosions/explosion large.prefab","offsetX":-6.1,"offsetY":-4.5,"offsetZ":6.1},
        {"at":21.59,"type":"effect","label":"Top floor 1","marker":"roof","prefab":"assets/prefabs/npc/patrol helicopter/effects/heli_explosion.prefab","offsetX":0,"offsetY":-1,"offsetZ":-6.3},
        {"at":21.684,"type":"effect","label":"Top floor 2","marker":"roof","prefab":"assets/prefabs/npc/patrol helicopter/effects/heli_explosion.prefab","offsetX":6.3,"offsetY":-1,"offsetZ":0},
        {"at":21.778,"type":"effect","label":"Top floor 3","marker":"roof","prefab":"assets/prefabs/npc/patrol helicopter/effects/heli_explosion.prefab","offsetX":0,"offsetY":-1,"offsetZ":6.3},
        {"at":21.872,"type":"effect","label":"Top floor 4","marker":"roof","prefab":"assets/prefabs/npc/patrol helicopter/effects/heli_explosion.prefab","offsetX":-6.3,"offsetY":-1,"offsetZ":0},
        {"at":22.46,"type":"effect","label":"Crest","marker":"roof","prefab":"assets/content/effects/explosions/explosion large.prefab","offsetX":0,"offsetY":1,"offsetZ":0},
        {"at":23.5,"type":"effect","label":"March 1","marker":"roof","prefab":"assets/prefabs/npc/m2bradley/effects/bradley_explosion.prefab","offsetX":0,"offsetY":-10,"offsetZ":-6.3},
        {"at":23.585,"type":"effect","label":"March 1","marker":"roof","prefab":"assets/prefabs/npc/m2bradley/effects/bradley_explosion.prefab","offsetX":0,"offsetY":-10,"offsetZ":6.3},
        {"at":25.12,"type":"effect","label":"March 2","marker":"roof","prefab":"assets/content/effects/explosions/explosion large.prefab","offsetX":-6.1,"offsetY":-8.5,"offsetZ":-6.1},
        {"at":25.205,"type":"effect","label":"March 2","marker":"roof","prefab":"assets/content/effects/explosions/explosion large.prefab","offsetX":6.1,"offsetY":-8.5,"offsetZ":6.1},
        {"at":26.73,"type":"effect","label":"March 3","marker":"roof","prefab":"assets/prefabs/npc/patrol helicopter/effects/heli_explosion.prefab","offsetX":6.3,"offsetY":-7,"offsetZ":0},
        {"at":26.815,"type":"effect","label":"March 3","marker":"roof","prefab":"assets/prefabs/npc/patrol helicopter/effects/heli_explosion.prefab","offsetX":-6.3,"offsetY":-7,"offsetZ":0},
        {"at":28.05,"type":"effect","label":"March 4","marker":"roof","prefab":"assets/prefabs/npc/m2bradley/effects/bradley_explosion.prefab","offsetX":6.1,"offsetY":-5.5,"offsetZ":-6.1},
        {"at":28.135,"type":"effect","label":"March 4","marker":"roof","prefab":"assets/prefabs/npc/m2bradley/effects/bradley_explosion.prefab","offsetX":-6.1,"offsetY":-5.5,"offsetZ":6.1},
        {"at":29.36,"type":"effect","label":"March 5","marker":"roof","prefab":"assets/content/effects/explosions/explosion large.prefab","offsetX":0,"offsetY":-4,"offsetZ":6.3},
        {"at":29.445,"type":"effect","label":"March 5","marker":"roof","prefab":"assets/content/effects/explosions/explosion large.prefab","offsetX":0,"offsetY":-4,"offsetZ":-6.3},
        {"at":30.61,"type":"effect","label":"March 6","marker":"roof","prefab":"assets/prefabs/npc/patrol helicopter/effects/heli_explosion.prefab","offsetX":6.1,"offsetY":-2.5,"offsetZ":6.1},
        {"at":30.695,"type":"effect","label":"March 6","marker":"roof","prefab":"assets/prefabs/npc/patrol helicopter/effects/heli_explosion.prefab","offsetX":-6.1,"offsetY":-2.5,"offsetZ":-6.1},
        {"at":31.9,"type":"effect","label":"March 7","marker":"roof","prefab":"assets/prefabs/npc/m2bradley/effects/bradley_explosion.prefab","offsetX":-6.3,"offsetY":-1,"offsetZ":0},
        {"at":31.985,"type":"effect","label":"March 7","marker":"roof","prefab":"assets/prefabs/npc/m2bradley/effects/bradley_explosion.prefab","offsetX":6.3,"offsetY":-1,"offsetZ":0},
        {"at":33.15,"type":"effect","label":"March 8","marker":"roof","prefab":"assets/content/effects/explosions/explosion large.prefab","offsetX":-6.1,"offsetY":0.5,"offsetZ":6.1},
        {"at":33.235,"type":"effect","label":"March 8","marker":"roof","prefab":"assets/content/effects/explosions/explosion large.prefab","offsetX":6.1,"offsetY":0.5,"offsetZ":-6.1},
        {"at":33.82,"type":"effect","label":"First chord 1","marker":"roof","prefab":"assets/prefabs/npc/m2bradley/effects/bradley_explosion.prefab","offsetX":-6.1,"offsetY":-7,"offsetZ":-6.1},
        {"at":33.89,"type":"effect","label":"First chord 2","marker":"roof","prefab":"assets/prefabs/npc/m2bradley/effects/bradley_explosion.prefab","offsetX":6.1,"offsetY":-7,"offsetZ":-6.1},
        {"at":33.96,"type":"effect","label":"First chord 3","marker":"roof","prefab":"assets/prefabs/npc/m2bradley/effects/bradley_explosion.prefab","offsetX":6.1,"offsetY":-7,"offsetZ":6.1},
        {"at":34.03,"type":"effect","label":"First chord 4","marker":"roof","prefab":"assets/prefabs/npc/m2bradley/effects/bradley_explosion.prefab","offsetX":-6.1,"offsetY":-7,"offsetZ":6.1},
        {"at":34.3,"type":"effect","label":"Second chord 1","marker":"roof","prefab":"assets/prefabs/npc/patrol helicopter/effects/heli_explosion.prefab","offsetX":0,"offsetY":-2,"offsetZ":-6.3},
        {"at":34.375,"type":"effect","label":"Second chord 2","marker":"roof","prefab":"assets/prefabs/npc/patrol helicopter/effects/heli_explosion.prefab","offsetX":6.3,"offsetY":-2,"offsetZ":0},
        {"at":34.45,"type":"effect","label":"Second chord 3","marker":"roof","prefab":"assets/prefabs/npc/patrol helicopter/effects/heli_explosion.prefab","offsetX":0,"offsetY":-2,"offsetZ":6.3},
        {"at":34.525,"type":"effect","label":"Second chord 4","marker":"roof","prefab":"assets/prefabs/npc/patrol helicopter/effects/heli_explosion.prefab","offsetX":-6.3,"offsetY":-2,"offsetZ":0},
        {"at":34.64,"type":"effect","label":"Cap","marker":"roof","prefab":"assets/content/effects/explosions/explosion large.prefab","offsetX":0,"offsetY":2,"offsetZ":0},
        {"at":36.21,"type":"effect","label":"Echo 1","marker":"roof","prefab":"assets/prefabs/npc/m2bradley/effects/bradley_explosion.prefab","offsetX":0,"offsetY":-5,"offsetZ":-6.3},
        {"at":36.36,"type":"effect","label":"Echo 2","marker":"roof","prefab":"assets/prefabs/npc/m2bradley/effects/bradley_explosion.prefab","offsetX":6.3,"offsetY":-5,"offsetZ":0},
        {"at":36.51,"type":"effect","label":"Echo 3","marker":"roof","prefab":"assets/prefabs/npc/m2bradley/effects/bradley_explosion.prefab","offsetX":0,"offsetY":-5,"offsetZ":6.3},
        {"at":36.66,"type":"effect","label":"Echo 4","marker":"roof","prefab":"assets/prefabs/npc/m2bradley/effects/bradley_explosion.prefab","offsetX":-6.3,"offsetY":-5,"offsetZ":0},
        {"at":38.88,"type":"effect","label":"Crown 1","marker":"roof","prefab":"assets/prefabs/npc/patrol helicopter/effects/heli_explosion.prefab","offsetX":-6.1,"offsetY":-1,"offsetZ":-6.1},
        {"at":38.985,"type":"effect","label":"Crown 2","marker":"roof","prefab":"assets/prefabs/npc/patrol helicopter/effects/heli_explosion.prefab","offsetX":6.1,"offsetY":-1,"offsetZ":-6.1},
        {"at":39.09,"type":"effect","label":"Crown 3","marker":"roof","prefab":"assets/prefabs/npc/patrol helicopter/effects/heli_explosion.prefab","offsetX":6.1,"offsetY":-1,"offsetZ":6.1},
        {"at":39.195,"type":"effect","label":"Crown 4","marker":"roof","prefab":"assets/prefabs/npc/patrol helicopter/effects/heli_explosion.prefab","offsetX":-6.1,"offsetY":-1,"offsetZ":6.1},
        {"at":41.27,"type":"effect","label":"Last call","marker":"roof","prefab":"assets/content/effects/explosions/explosion large.prefab","offsetX":0,"offsetY":1.5,"offsetZ":0},
        {"at":43.69,"type":"effect","label":"Finale 1","marker":"roof","prefab":"assets/content/effects/explosions/explosion large.prefab","offsetX":-6.1,"offsetY":-1,"offsetZ":-6.1},
        {"at":43.735,"type":"effect","label":"Finale 2","marker":"roof","prefab":"assets/content/effects/explosions/explosion large.prefab","offsetX":6.1,"offsetY":-1,"offsetZ":-6.1},
        {"at":43.78,"type":"effect","label":"Finale 3","marker":"roof","prefab":"assets/content/effects/explosions/explosion large.prefab","offsetX":6.1,"offsetY":-1,"offsetZ":6.1},
        {"at":43.825,"type":"effect","label":"Finale 4","marker":"roof","prefab":"assets/content/effects/explosions/explosion large.prefab","offsetX":-6.1,"offsetY":-1,"offsetZ":6.1},
        {"at":43.91,"type":"effect","label":"Lift","marker":"roof","prefab":"assets/prefabs/npc/patrol helicopter/effects/heli_explosion.prefab","offsetX":0,"offsetY":2,"offsetZ":0},
        {"at":44.06,"type":"effect","label":"Peak","marker":"roof","prefab":"assets/content/effects/explosions/explosion large.prefab","offsetX":0,"offsetY":5,"offsetZ":0},
      ],
    };
    await db.execute(sql`INSERT INTO resil_cinematics (id,definition)
      VALUES (${grand.id},${JSON.stringify(grand)}::jsonb) ON CONFLICT (id) DO NOTHING`);
    // Apply once to the existing show. Later edits (including removing RF) must win.
    const masterPulse = {at:0, type:'rf', label:'Master start', frequency:14387, seconds:1};
    await db.execute(sql`CREATE TABLE IF NOT EXISTS resil_cinematic_migrations (
      name TEXT PRIMARY KEY, applied_at TIMESTAMPTZ NOT NULL DEFAULT now())`);
    await db.execute(sql`WITH first_run AS (
        INSERT INTO resil_cinematic_migrations(name) VALUES ('1812-grand-start-14387-v1')
        ON CONFLICT DO NOTHING RETURNING name
      )
      UPDATE resil_cinematics AS c SET
        definition=jsonb_set(c.definition, '{cues}', ${JSON.stringify([masterPulse])}::jsonb || (c.definition->'cues')),
        revision=c.revision+1
      WHERE c.id=${grand.id} AND EXISTS (SELECT 1 FROM first_run)
        AND jsonb_array_length(c.definition->'cues') < 200
        AND (c.definition->>'duration')::numeric > 1
        AND NOT EXISTS (
          SELECT 1 FROM jsonb_array_elements(c.definition->'cues') AS item
          WHERE item->>'type'='rf' AND item->>'frequency'='14387'
            AND (item->>'at')::numeric <= 1
        )`);
    const showcase = {
      "id": "fx-showcase",
      "duration": 28,
      "cues": [
        {
          "at": 3,
          "type": "effect",
          "label": "1/5 Bradley burst",
          "marker": "roof",
          "prefab": "assets/prefabs/npc/m2bradley/effects/bradley_explosion.prefab"
        },
        {
          "at": 8,
          "type": "effect",
          "label": "2/5 Helicopter burst",
          "marker": "roof",
          "prefab": "assets/prefabs/npc/patrol helicopter/effects/heli_explosion.prefab"
        },
        {
          "at": 13,
          "type": "effect",
          "label": "3/5 Large burst",
          "marker": "roof",
          "prefab": "assets/content/effects/explosions/explosion large.prefab"
        },
        {
          "at": 18,
          "type": "effect",
          "label": "4/5 Flame",
          "marker": "roof",
          "prefab": "assets/content/effects/explosions/explosion flame.prefab"
        },
        {
          "at": 23,
          "type": "effect",
          "label": "5/5 Crash fire",
          "marker": "roof",
          "prefab": "assets/prefabs/npc/ch47/effects/crashfire.prefab"
        }
      ]
    };

    const fullShowcase = {
      "id": "fx-full",
      "duration": 63,
      "cues": [
        {
          "at": 3,
          "type": "effect",
          "label": "1/15 Bradley burst",
          "marker": "roof",
          "prefab": "assets/prefabs/npc/m2bradley/effects/bradley_explosion.prefab"
        },
        {
          "at": 7,
          "type": "effect",
          "label": "2/15 Helicopter burst",
          "marker": "roof",
          "prefab": "assets/prefabs/npc/patrol helicopter/effects/heli_explosion.prefab"
        },
        {
          "at": 11,
          "type": "effect",
          "label": "3/15 Large burst",
          "marker": "roof",
          "prefab": "assets/content/effects/explosions/explosion large.prefab"
        },
        {
          "at": 15,
          "type": "effect",
          "label": "4/15 Flame",
          "marker": "roof",
          "prefab": "assets/content/effects/explosions/explosion flame.prefab"
        },
        {
          "at": 19,
          "type": "effect",
          "label": "5/15 Crash fire",
          "marker": "roof",
          "prefab": "assets/prefabs/npc/ch47/effects/crashfire.prefab"
        },
        {
          "at": 23,
          "type": "effect",
          "label": "6/15 Distant blast",
          "marker": "roof",
          "prefab": "assets/content/effects/explosions/nukedistant/nukedistant.prefab"
        },
        {
          "at": 27,
          "type": "effect",
          "label": "7/15 Fire burst",
          "marker": "roof",
          "prefab": "assets/bundled/prefabs/fx/fire_explosion.prefab"
        },
        {
          "at": 31,
          "type": "effect",
          "label": "8/15 Fire V2",
          "marker": "roof",
          "prefab": "assets/bundled/prefabs/fx/fire/fire_v2.prefab"
        },
        {
          "at": 35,
          "type": "effect",
          "label": "9/15 Fire V3",
          "marker": "roof",
          "prefab": "assets/bundled/prefabs/fx/fire/fire_v3.prefab"
        },
        {
          "at": 39,
          "type": "effect",
          "label": "10/15 Oil barrel flame",
          "marker": "roof",
          "prefab": "assets/bundled/prefabs/fx/fire/oilbarrel-fire.prefab"
        },
        {
          "at": 43,
          "type": "effect",
          "label": "11/15 Small oil fireball",
          "marker": "roof",
          "prefab": "assets/bundled/prefabs/oilfireballsmall.prefab"
        },
        {
          "at": 47,
          "type": "effect",
          "label": "12/15 Oil fireball 2",
          "marker": "roof",
          "prefab": "assets/prefabs/npc/m2bradley/oilfireball2.prefab"
        },
        {
          "at": 51,
          "type": "effect",
          "label": "13/15 Static fire 01",
          "marker": "roof",
          "prefab": "assets/bundled/prefabs/modding/fx/fire_static_01.prefab"
        },
        {
          "at": 55,
          "type": "effect",
          "label": "14/15 Static fire 02",
          "marker": "roof",
          "prefab": "assets/bundled/prefabs/modding/fx/fire_static_02.prefab"
        },
        {
          "at": 59,
          "type": "effect",
          "label": "15/15 Static fire 03",
          "marker": "roof",
          "prefab": "assets/bundled/prefabs/modding/fx/fire_static_03.prefab"
        }
      ]
    };

    const rigCues = [["Oil Rig Exhaust Flame","assets/content/props/light_fixtures/v2/radtown work prefabs/oil rig exhaust flame.prefab"],["Oil Rig Exhaust Flame v2","assets/content/props/light_fixtures/v2/radtown work prefabs/oil rig exhaust flame v2.prefab"],["Oil Rig Exhaust Flame v2.1","assets/content/props/light_fixtures/v2/radtown work prefabs/oil rig exhaust flame v2.1.prefab"],["Oil Rig Exhaust Flame v3","assets/content/props/light_fixtures/v2/radtown work prefabs/oil rig exhaust flame v3.prefab"]].map(([name,prefab],i) => ({
      at: 3+i*4, type: 'effect', label: (i+1) + '/4 ' + name, marker: 'roof', prefab,
    }));
    const tour = { id:'fx-tour', duration:79, cues: [...fullShowcase.cues,...rigCues].map((cue,i) => ({
      ...cue, at:3+i*4, label:(i+1) + '/19 ' + cue.label.split(' ').slice(1).join(' '),
    })) };
    const oldRig = {id:'fx-rig',duration:19,cues:rigCues};
    const updated = [showcase,fullShowcase,tour].map(previous => {
      const cues = previous.cues.slice(0,14).map((cue,i,all) => ({
        ...cue, label: (i+1) + '/' + all.length + ' ' + (i === 4 ? 'Crash fire (map effect)' :
          i === 5 ? 'Distant nuke' : cue.label.split(' ').slice(1).join(' ')),
      }));
      return {previous, sample: {...previous, duration: previous.id === 'fx-showcase' ? 28 : 59,cues}};
    });
    for (const {previous,sample:intermediate} of updated) {
      const cues = intermediate.cues.filter(c => !c.prefab.endsWith('/crashfire.prefab')).map((c,i,all) => ({
        ...c, at:3+i*(previous.id==='fx-showcase'?5:4), label:(i+1)+'/'+all.length+' '+c.label.split(' ').slice(1).join(' '),
      }));
      const sample = {...intermediate, cues, duration: previous.id==='fx-showcase'?23:55};
      await db.execute(sql`INSERT INTO resil_cinematics (id, definition)
        VALUES (${sample.id}, ${JSON.stringify(sample)}::jsonb)
        ON CONFLICT (id) DO UPDATE SET definition=EXCLUDED.definition, revision=resil_cinematics.revision+1
        WHERE (resil_cinematics.revision=1 AND resil_cinematics.definition=${JSON.stringify(previous)}::jsonb)
           OR (resil_cinematics.revision<=2 AND resil_cinematics.definition=${JSON.stringify(intermediate)}::jsonb)`);
    }
    await db.execute(sql`DELETE FROM resil_cinematics WHERE id='fx-rig' AND revision=1
      AND definition=${JSON.stringify(oldRig)}::jsonb`);
    await db.execute(sql`CREATE TABLE IF NOT EXISTS resil_quests (
      id TEXT PRIMARY KEY, definition JSONB NOT NULL, revision INTEGER NOT NULL DEFAULT 1,
      published BOOLEAN NOT NULL DEFAULT false, updated_at TIMESTAMPTZ NOT NULL DEFAULT now()
    )`);
    await db.execute(
      sql`CREATE TABLE IF NOT EXISTS resil_npc_folders (id TEXT PRIMARY KEY, name TEXT NOT NULL, parent_id TEXT, created_at TIMESTAMPTZ NOT NULL DEFAULT now())`,
    );
    await db.execute(
      sql`CREATE TABLE IF NOT EXISTS resil_npc_audio (id TEXT PRIMARY KEY, filename TEXT NOT NULL, mime TEXT NOT NULL, content BYTEA NOT NULL, created_by TEXT NOT NULL, created_at TIMESTAMPTZ NOT NULL DEFAULT now())`,
    );
    await db.execute(
      sql`CREATE TABLE IF NOT EXISTS resil_npc_voice_frames (audio_id TEXT PRIMARY KEY, frames JSONB NOT NULL, created_at TIMESTAMPTZ NOT NULL DEFAULT now())`,
    );
    await db.execute(
      sql`CREATE TABLE IF NOT EXISTS resil_npc_definitions (id TEXT PRIMARY KEY, name TEXT NOT NULL, folder_id TEXT, definition JSONB NOT NULL, revision INTEGER NOT NULL DEFAULT 1, created_by TEXT NOT NULL, updated_by TEXT NOT NULL, updated_at TIMESTAMPTZ NOT NULL DEFAULT now())`,
    );
  })().catch((e) => {
    initialized = undefined;
    throw e;
  });
  return initialized;
}
export default typedPlugin(async (server) => {
  const runtimeGuard = async (
    req: Parameters<typeof authenticateUser>[0],
    res: Parameters<typeof authenticateUser>[1],
  ) => {
    const secret = process.env.RESIL_NPC_RUNTIME_TOKEN;
    if (!secret || secret.length < 32 || req.headers.authorization !== 'Bearer ' + secret)
      return res.code(401).send({ error: 'Runtime authentication required' });
  };

  const sceneSchema = z.object({
    id, duration: z.number().positive().max(600),
    quest: z.string().max(120).regex(/^[a-zA-Z0-9_-]*$/).optional(),
    step: z.number().int().min(1).max(1000).optional(),
    cues: z.array(z.object({
      at: z.number().nonnegative(), type: z.enum(['effect','note','rf']),
      label: z.string().max(160).default(''),
      frequency: z.number().int().min(0).max(999999).optional(),
      seconds: z.number().nonnegative().max(600).optional(),
      offsetX: z.number().min(-50).max(50).optional(),
      offsetY: z.number().min(-50).max(50).optional(),
      offsetZ: z.number().min(-50).max(50).optional(),
      marker: z.string().max(80).optional(), prefab: z.string().max(260).optional(),
    })).max(200),
  }).refine((s) => (!s.quest || s.step) && s.cues.every((c, i) => {
    if (c.at >= s.duration) return false;
    if (c.type === 'effect') return !!c.marker && /^[a-zA-Z0-9_-]+$/.test(c.marker) &&
      /^assets\/[a-zA-Z0-9_./ -]+\.prefab$/.test(c.prefab || '') && !c.prefab?.includes('..');
    if (c.type !== 'rf') return true;
    return !!c.frequency && (c.seconds || 0) >= .2 && c.at + (c.seconds || 0) < s.duration &&
      !s.cues.slice(0,i).some(o => o.type === 'rf' && c.frequency === o.frequency &&
        o.at <= c.at + (c.seconds || 0) && c.at <= o.at + (o.seconds || 0));
  }));
  const sceneList = async () => {
    await setup();
    const rows = await db.execute(sql`SELECT definition, revision, soundtrack->>'name' AS soundtrack_name FROM resil_cinematics ORDER BY id`);
    return rows.rows.map(r => ({ scene: r.definition, revision: Number(r.revision), soundtrack: r.soundtrack_name || null }));
  };
  server.get(PATH + '/cinematics', { preHandler: [guard] }, async (_req,res) =>
    res.header('Cache-Control','no-store').send({ items: await sceneList() }));
  server.get(PATH + '/runtime/cinematics/:id', { preHandler: [runtimeGuard] }, async (req,res) => {
    await setup();
    const key = id.safeParse((req.params as {id:string}).id);
    if (!key.success) return res.code(400).send({ error: 'Invalid scene ID' });
    const result = await db.execute(sql`SELECT definition,revision,soundtrack FROM resil_cinematics WHERE id=${key.data}`);
    const row = result.rows[0];
    if (!row) return res.code(404).send({error:'Scene not published'});
    return res.header('Cache-Control','no-store').send({scene:row.definition, revision:Number(row.revision), soundtrack:row.soundtrack});
  });
  server.post(PATH + '/cinematics/soundtrack', {preHandler:[guard], bodyLimit: 34000000}, async (req,res) => {
    const parsed = z.object({id,revision:z.number().int().positive(),name:z.string().max(200),data:z.string().max(33554432).nullable()}).safeParse(req.body);
    if (!parsed.success) return res.code(400).send({error:'Invalid soundtrack request'});
    const {id:sceneId,revision,name,data} = parsed.data;
    await setup();
    const existing = await db.execute(sql`SELECT revision,definition FROM resil_cinematics WHERE id=${sceneId} AND revision=${revision}`);
    if (!existing.rows.length) return res.code(409).send({error:'Refresh the scene before updating its soundtrack.'});
    let track: string | null = null;
    let aligned: string | null = null;
    if (data !== null) {
      const bytes = Buffer.from(data,'base64');
      if (bytes.length > 25165824 || bytes.length < 44 || bytes.toString('base64') !== data)
        return res.code(400).send({error:'Use a WAV or MP3 up to 24 MiB.'});
      const wav = bytes.toString('ascii',0,4)==='RIFF' && bytes.toString('ascii',8,12)==='WAVE';
      const mp3 = bytes.toString('ascii',0,3)==='ID3' || (bytes[0]===255 && (bytes[1]&224)===224);
      if (!wav && !mp3) return res.code(400).send({error:'Choose a WAV or MP3 recording.'});
      try {
        const packets = await encodeVoicePackets(bytes,true);
        track = JSON.stringify({name,packets});
        if (sceneId === '1812-grand' && bytes.length === 19312916 &&
            createHash('sha256').update(bytes).digest('hex') === '221215e3985f5254ac315d8817ebfa966d20b18e8ab90f432f35e3681d7eec29') {
          const current = sceneSchema.parse(existing.rows[0].definition);
          if (current.duration === 44.266) {
            aligned = JSON.stringify(sceneSchema.parse({...current, duration:100.588,
              cues:current.cues.map(c => ({...c,at:Number((c.at+19.133).toFixed(6))}))}));
          } else if (current.duration !== 100.588) {
            return res.code(409).send({error:'Unexpected timeline duration. Check alignment before attaching.'});
          }
        }
      } catch {return res.code(422).send({error:'Unable to encode soundtrack. Use a valid recording up to 120 seconds.'});}
    }
    const result = await db.execute(sql`UPDATE resil_cinematics SET soundtrack=${track}::jsonb,definition=COALESCE(${aligned}::jsonb,definition),revision=revision+1
      WHERE id=${sceneId} AND revision=${revision} RETURNING revision`);
    if (!result.rows.length) return res.code(409).send({error:'Scene changed during upload. Refresh first.'});
    return res.send({revision:Number(result.rows[0].revision),aligned:aligned ? JSON.parse(aligned) : null});
  });
  server.post(PATH + '/cinematics', { preHandler: [guard] }, async (req,res) => {
    const input = z.object({scene:sceneSchema, revision:z.number().int().nonnegative()}).safeParse(req.body);
    if (!input.success) return res.code(400).send({error:'Invalid timeline, cue, marker or trigger.'});
    await setup();
    const {scene,revision} = input.data;
    const data = JSON.stringify(scene);
    if (Buffer.byteLength(data)>131072) return res.code(413).send({error:'Scene exceeds 128 KiB'});
    const out = revision === 0
      ? await db.execute(sql`INSERT INTO resil_cinematics(id,definition) VALUES (${scene.id},${data}::jsonb) ON CONFLICT DO NOTHING RETURNING revision`)
      : await db.execute(sql`UPDATE resil_cinematics SET definition=${data}::jsonb, revision=revision+1 WHERE id=${scene.id} AND revision=${revision} RETURNING revision`);
    if (!out.rows.length) return res.code(409).send({error:'Scene changed elsewhere. Export your edits before refreshing.'});
    return res.send({revision:Number(out.rows[0].revision)});
  });

  type SqlExecutor = Pick<typeof db, 'execute'>;
  const questLock = (tx: SqlExecutor) => tx.execute(sql`SELECT pg_advisory_xact_lock(86505725)`);
  const listQuests = async (tx: SqlExecutor, onlyPublished = false): Promise<Quest[]> => {
    const result = await tx.execute(sql`SELECT id, definition, revision, published FROM resil_quests
      WHERE (${!onlyPublished} OR published) ORDER BY updated_at DESC`);
    return result.rows.map((r) => ({
      ...(r.definition as QuestDraft),
      id: String(r.id),
      revision: Number(r.revision),
      published: r.published === true,
    }));
  };
  const questIdsForNpc = (quests: Quest[], npcId: string) =>
    quests.flatMap((q) => q.objectives.filter((o) => o.target?.npcId === npcId).map((o) => o.target!));
  const fetchNpcRows = (tx: SqlExecutor) =>
    tx.execute(sql`SELECT id,name,definition,revision FROM resil_npc_definitions ORDER BY name`);

  server.get(PATH + '/quests', { preHandler: [guard] }, async (_req, res) => {
    await setup();
    return res.send({ quests: await listQuests(db) });
  });
  server.post(PATH + '/quests/example', { preHandler: [guard] }, async (req, res) => {
    await setup();
    const result = await db.transaction(async (tx) => {
      await questLock(tx);
      const existing = (await listQuests(tx)).find((quest) => quest.id === MISSING_DELIVERY_TEST_ID);
      if (existing) return { quest: existing, npcs: [], reused: true };
      const { draft, npcs } = missingDeliveryExample();
      const storedNpcs = (await fetchNpcRows(tx)).rows;
      if (storedNpcs.length + npcs.length > MAX_NPCS) return { error: 'NPC library limit reached.' };
      if (storedNpcs.some((old) => npcs.some((npc) => npc.id === old.id)))
        return { error: 'An NPC already uses a test ID.' };
      for (const npc of npcs)
        await tx.execute(sql`INSERT INTO resil_npc_definitions(id,name,definition,created_by,updated_by)
          VALUES (${npc.id},${npc.name},${JSON.stringify(npc.definition)}::jsonb,${req.user.username},${req.user.username})`);
      await tx.execute(sql`INSERT INTO resil_quests(id,definition)
        VALUES (${MISSING_DELIVERY_TEST_ID},${JSON.stringify(draft)}::jsonb)`);
      return {
        quest: { ...draft, id: MISSING_DELIVERY_TEST_ID, revision: 1, published: false },
        npcs,
        reused: false,
      };
    });
    return 'error' in result
      ? res.code(409).send({ error: result.error })
      : res.code(result.reused ? 200 : 201).send(result);
  });
  server.post(PATH + '/quests', { preHandler: [guard] }, async (req, res) => {
    const parsed = questDraft.safeParse(req.body);
    if (!parsed.success) return res.code(400).send({ error: 'Give the quest and each objective a name.' });
    await setup();
    const quest = { ...parsed.data, id: 'q-' + crypto.randomUUID(), revision: 1, published: false };
    await db.execute(
      sql`INSERT INTO resil_quests(id, definition) VALUES (${quest.id}, ${JSON.stringify(parsed.data)}::jsonb)`,
    );
    return res.code(201).send(quest);
  });
  server.put(PATH + '/quests/:id', { preHandler: [guard] }, async (req, res) => {
    const idResult = questId.safeParse((req.params as { id: string }).id);
    const parsed = questDraft.extend({ revision: z.number().int().min(1) }).safeParse(req.body);
    if (!idResult.success || !parsed.success) return res.code(400).send({ error: 'Invalid quest draft.' });
    await setup();
    const { revision, ...draft } = parsed.data;
    const result =
      await db.execute(sql`UPDATE resil_quests SET definition=${JSON.stringify(draft)}::jsonb, revision=revision+1,
      updated_at=now() WHERE id=${idResult.data} AND revision=${revision} AND NOT published RETURNING revision`);
    if (!result.rows.length)
      return res.code(409).send({ error: 'The quest changed or was published. Refresh before saving.' });
    return res.send({
      ...draft,
      id: idResult.data,
      revision: Number(result.rows[0].revision),
      published: false,
    });
  });
  server.post(PATH + '/quests/:id/publish', { preHandler: [guard] }, async (req, res) => {
    const idResult = questId.safeParse((req.params as { id: string }).id);
    const parsed = z.object({ revision: z.number().int().min(1) }).safeParse(req.body);
    if (!idResult.success || !parsed.success) return res.code(400).send({ error: 'Invalid quest revision.' });
    await setup();
    const result = await db.transaction(async (tx) => {
      await questLock(tx);
      const quests = await listQuests(tx);
      const draft = quests.find((q) => q.id === idResult.data);
      if (!draft || draft.published || draft.revision !== parsed.data.revision)
        return {
          status: 409,
          payload: { error: 'The quest changed or was published. Refresh before publishing.' },
        };
      const npcs = (await fetchNpcRows(tx)).rows as unknown as NpcQuestSource[];
      const issue = publishError(
        draft,
        npcs,
        quests.filter((q) => q.published),
      );
      if (issue) return { status: 400, payload: { error: issue } };
      const result =
        await tx.execute(sql`UPDATE resil_quests SET published=true, revision=revision+1, updated_at=now()
        WHERE id=${draft.id} AND revision=${draft.revision} AND NOT published RETURNING revision`);
      if (!result.rows.length)
        return { status: 409, payload: { error: 'The quest changed before it was published.' } };
      return {
        status: 200,
        payload: { ...draft, revision: Number(result.rows[0].revision), published: true },
      };
    });
    return res.code(result.status).send(result.payload);
  });
  server.get(PATH + '/runtime', { preHandler: [runtimeGuard] }, async (req, res) => {
    await setup();
    const feed = await db.transaction(async (tx) => {
      await questLock(tx);
      const npcs = (await fetchNpcRows(tx)).rows as unknown as NpcQuestSource[];
      const quests = await listQuests(tx, true);
      const capability = (req.query as { capabilities?: string })?.capabilities;
      const supportedClues =
        capability === QUEST_STAGES_CAPABILITY ||
        capability === QUEST_INSPECT_CAPABILITY ||
        capability === QUEST_CLUES_CAPABILITY;
      return questFeed(
        supportedClues ? npcs : npcs.filter((npc) => !definitionUsesQuestClues(npc.definition)),
        quests,
        capability,
      );
    });
    return res.header('Cache-Control', 'no-store').send({ version: 1, ...feed });
  });
  server.get(PATH + '/runtime/audio/:id', { preHandler: [runtimeGuard] }, async (req, res) => {
    const audioId = id.parse((req.params as { id: string }).id);
    await setup();
    const result = await db.execute(sql`SELECT mime,content FROM resil_npc_audio WHERE id=${audioId}`);
    if (!result.rows.length) return res.code(404).send({ error: 'Audio not found' });
    const row = result.rows[0] as { mime: string; content: Buffer };
    return res
      .header('Cache-Control', 'private, max-age=3600')
      .header('X-Content-Type-Options', 'nosniff')
      .type(row.mime)
      .send(row.content);
  });
  server.get(PATH + '/runtime/audio/:id/frames', { preHandler: [runtimeGuard] }, async (req, res) => {
    const audioId = id.parse((req.params as { id: string }).id);
    await setup();
    const result = await db.execute(sql`SELECT frames FROM resil_npc_voice_frames WHERE audio_id=${audioId}`);
    if (!result.rows.length) return res.code(404).send({ error: 'Voice packets unavailable' });
    return res.header('Cache-Control', 'no-store').send({
      version: 1,
      codec: 'steam-opus',
      sampleRate: 24000,
      frameDurationMs: 100,
      frames: result.rows[0].frames,
    });
  });
  server.post(PATH + '/audio', { preHandler: [guard], bodyLimit: 12000000 }, async (req, res) => {
    const body = audioBody.parse(req.body);
    const bytes = Buffer.from(body.data, 'base64');
    if (bytes.toString('base64') !== body.data)
      return res.code(400).send({ error: 'Invalid audio encoding' });
    if (bytes.length === 0 || bytes.length > 8 * 1024 * 1024)
      return res.code(413).send({ error: 'Audio file must be 8 MB or smaller' });
    const mime =
      body.contentType === 'audio/mp3'
        ? 'audio/mpeg'
        : body.contentType === 'audio/x-wav'
          ? 'audio/wav'
          : body.contentType;
    const mp3 =
      bytes.subarray(0, 3).toString() === 'ID3' || (bytes[0] === 0xff && (bytes[1] & 0xe0) === 0xe0);
    const wav = bytes.subarray(0, 4).toString() === 'RIFF' && bytes.subarray(8, 12).toString() === 'WAVE';
    const ogg = bytes.subarray(0, 4).toString() === 'OggS';
    if (!((mime === 'audio/mpeg' && mp3) || (mime === 'audio/wav' && wav) || (mime === 'audio/ogg' && ogg)))
      return res.code(400).send({ error: 'File contents do not match MP3, WAV, or OGG audio' });
    let frames: string[];
    try {
      frames = await encodeVoicePackets(bytes);
    } catch (e) {
      return res.code(422).send({ error: 'Unable to prepare Rust voice audio: ' + String(e) });
    }
    await setup();
    const audioId = 'voice-' + crypto.randomUUID();
    await db.transaction(async (tx) => {
      await tx.execute(
        sql`INSERT INTO resil_npc_audio(id,filename,mime,content,created_by) VALUES (${audioId},${body.filename},${mime},${bytes},${req.user.username})`,
      );
      await tx.execute(
        sql`INSERT INTO resil_npc_voice_frames(audio_id,frames) VALUES (${audioId},${JSON.stringify(frames)}::jsonb)`,
      );
    });
    return res.send({ url: PATH + '/audio/' + audioId, id: audioId });
  });
  server.get(PATH + '/audio/:id', { preHandler: [guard] }, async (req, res) => {
    const audioId = id.parse((req.params as { id: string }).id);
    await setup();
    const result = await db.execute(sql`SELECT mime,content FROM resil_npc_audio WHERE id=${audioId}`);
    if (!result.rows.length) return res.code(404).send({ error: 'Audio not found' });
    const row = result.rows[0] as { mime: string; content: Buffer };
    return res
      .header('Cache-Control', 'private, max-age=3600')
      .header('X-Content-Type-Options', 'nosniff')
      .type(row.mime)
      .send(row.content);
  });
  server.get(PATH, { preHandler: [guard] }, async (_req, res) => {
    await setup();
    const folders = await db.execute(
      sql`SELECT id,name,parent_id AS "parentId" FROM resil_npc_folders ORDER BY name`,
    );
    const npcs = await db.execute(
      sql`SELECT id,name,folder_id AS "folderId",definition,revision,created_by AS "createdBy",updated_by AS "updatedBy",updated_at AS "updatedAt" FROM resil_npc_definitions ORDER BY name`,
    );
    return res.send({ folders: folders.rows, npcs: npcs.rows });
  });
  server.post(PATH + '/folders', { preHandler: [guard] }, async (req, res) => {
    const body = folderBody.parse(req.body);
    await setup();
    const folderId = body.id || 'folder-' + crypto.randomUUID();
    if (body.parentId === folderId) return res.code(400).send({ error: 'Folder cannot contain itself' });
    if (body.parentId) {
      const ancestors = await db.execute(
        sql`WITH RECURSIVE parents AS (SELECT id,parent_id FROM resil_npc_folders WHERE id=${body.parentId} UNION SELECT f.id,f.parent_id FROM resil_npc_folders f JOIN parents p ON f.id=p.parent_id) SELECT id FROM parents WHERE id=${folderId} LIMIT 1`,
      );
      if (ancestors.rows.length)
        return res.code(400).send({ error: 'Folder hierarchy would contain a cycle' });
    }
    if (body.parentId) {
      const p = await db.execute(sql`SELECT id FROM resil_npc_folders WHERE id=${body.parentId}`);
      if (!p.rows.length) return res.code(400).send({ error: 'Parent folder does not exist' });
    }
    await db.execute(
      sql`INSERT INTO resil_npc_folders(id,name,parent_id) VALUES (${folderId},${body.name},${body.parentId || null}) ON CONFLICT (id) DO UPDATE SET name=excluded.name,parent_id=excluded.parent_id`,
    );
    return res.send({ id: folderId });
  });
  server.delete(PATH + '/folders/:id', { preHandler: [guard] }, async (req, res) => {
    const folderId = id.parse((req.params as { id: string }).id);
    await setup();
    await db.execute(sql`UPDATE resil_npc_definitions SET folder_id=NULL WHERE folder_id=${folderId}`);
    await db.execute(sql`UPDATE resil_npc_folders SET parent_id=NULL WHERE parent_id=${folderId}`);
    await db.execute(sql`DELETE FROM resil_npc_folders WHERE id=${folderId}`);
    return res.send({ ok: true });
  });
  server.put(PATH + '/:id', { preHandler: [guard] }, async (req, res) => {
    const npcId = id.parse((req.params as { id: string }).id);
    const body = npcBody.parse(req.body);
    await setup();
    if (body.id !== npcId) return res.code(400).send({ error: 'NPC ID mismatch' });
    if (Buffer.byteLength(JSON.stringify(body.definition), 'utf8') > MAX_DEFINITION_BYTES)
      return res.code(413).send({ error: 'NPC definition is too large' });
    const definition = body.definition;
    if (!validHeldWeapon(definition.heldWeapon))
      return res.code(400).send({ error: 'Invalid held weapon or skin ID' });
    if (
      !Array.isArray(definition.dialogue) ||
      definition.dialogue.length === 0 ||
      definition.dialogue.length > 128
    )
      return res.code(400).send({ error: 'NPC requires 1–128 dialogue nodes' });
    const nodes = new Set<string>();
    for (const rawNode of definition.dialogue) {
      if (!rawNode || typeof rawNode !== 'object' || Array.isArray(rawNode))
        return res.code(400).send({ error: 'Invalid dialogue node' });
      const node = rawNode as Record<string, unknown>;
      if (
        typeof node.id !== 'string' ||
        !id.safeParse(node.id).success ||
        nodes.has(node.id) ||
        typeof node.text !== 'string' ||
        !node.text.trim() ||
        node.text.length > 4096 ||
        !Array.isArray(node.choices) ||
        node.choices.length > 4
      )
        return res.code(400).send({ error: 'Invalid or duplicate dialogue node' });
      nodes.add(node.id);
    }
    for (const rawNode of definition.dialogue) {
      const node = rawNode as { choices: Array<{ text?: unknown; next?: unknown; condition?: unknown }> };
      for (const choice of node.choices) {
        if (
          !choice ||
          typeof choice !== 'object' ||
          typeof choice.text !== 'string' ||
          !choice.text.trim() ||
          choice.text.length > 300 ||
          choice.condition
        )
          return res.code(400).send({ error: 'Invalid dialogue choice or legacy condition' });
        if (!validChoiceClues(choice))
          return res.code(400).send({
            error:
              'Clue IDs must be 1–80 lowercase letters, numbers, periods, underscores, or hyphens. A reply cannot require and hide on the same clue.',
          });
        if (
          choice.next != null &&
          (typeof choice.next !== 'string' || (choice.next.length > 0 && !nodes.has(choice.next)))
        )
          return res.code(400).send({ error: 'Dialogue choice points to a missing node' });
      }
    }
    const visited = new Set<string>();
    const pending = ['start'];
    if (!nodes.has('start')) return res.code(400).send({ error: 'Dialogue must contain a start node' });
    const byId = new Map(
      (definition.dialogue as Array<{ id: string; choices: Array<{ next?: string }> }>).map((n) => [n.id, n]),
    );
    while (pending.length) {
      const current = pending.pop()!;
      if (visited.has(current)) continue;
      visited.add(current);
      for (const choice of byId.get(current)?.choices || [])
        if (choice.next && !visited.has(choice.next)) pending.push(choice.next);
    }
    if (visited.size !== nodes.size)
      return res.code(400).send({ error: 'Every dialogue node must be reachable from start' });
    const audioRefs: string[] = [];
    for (const rawNode of definition.dialogue) {
      const node = rawNode as Record<string, unknown>;
      if (node.audio == null || node.audio === '') continue;
      if (typeof node.audio !== 'string' || node.audio.length > 200 || !node.audio.trim())
        return res.code(400).send({ error: 'Invalid audio reference' });
      if (/^clip:[A-Za-z0-9_-]+$/.test(node.audio)) continue;
      const match = /^\/api\/devtools\/npcs\/audio\/(voice-[A-Za-z0-9_-]+)$/.exec(node.audio);
      if (!match)
        return res
          .code(400)
          .send({ error: 'Use uploaded audio or a native clip reference; external URLs are not playable' });
      audioRefs.push(match[1]);
    }
    if (audioRefs.length) {
      const available = await db.execute(
        sql`SELECT audio_id AS id FROM resil_npc_voice_frames WHERE audio_id IN (${sql.join(
          [...new Set(audioRefs)].map((ref) => sql`${ref}`),
          sql`,`,
        )})`,
      );
      const found = new Set(available.rows.map((row) => String(row.id)));
      if (audioRefs.some((ref) => !found.has(ref)))
        return res.code(400).send({ error: 'One or more uploaded voice recordings are unavailable' });
    }
    if (
      definition.equipment != null &&
      (!Array.isArray(definition.equipment) || definition.equipment.length > 32)
    )
      return res.code(400).send({ error: 'Too many equipment entries' });
    if (definition.equipment != null) {
      for (const raw of definition.equipment) {
        if (!raw || typeof raw !== 'object' || Array.isArray(raw))
          return res.code(400).send({ error: 'Invalid equipment entry' });
        const piece = raw as Record<string, unknown>;
        if (
          typeof piece.shortname !== 'string' ||
          piece.shortname.length > 100 ||
          (piece.shortname !== '' && !/^[a-zA-Z0-9_.-]+$/.test(piece.shortname)) ||
          (piece.skinId != null &&
            (!/^(0|[1-9][0-9]*)$/.test(String(piece.skinId)) ||
              BigInt(String(piece.skinId)) > 18446744073709551615n))
        )
          return res.code(400).send({ error: 'Invalid wearable or skin ID' });
      }
    }
    if (
      definition.hp != null &&
      (typeof definition.hp !== 'number' ||
        !Number.isFinite(definition.hp) ||
        definition.hp < 1 ||
        definition.hp > 100000)
    )
      return res.code(400).send({ error: 'NPC health must be between 1 and 100000' });
    if (definition.killable != null && typeof definition.killable !== 'boolean')
      return res.code(400).send({ error: 'Invalid NPC killable setting' });
    if (definition.repeatable != null && typeof definition.repeatable !== 'boolean')
      return res.code(400).send({ error: 'Invalid repeatable setting' });
    if (body.folderId) {
      const f = await db.execute(sql`SELECT id FROM resil_npc_folders WHERE id=${body.folderId}`);
      if (!f.rows.length) return res.code(400).send({ error: 'Folder does not exist' });
    }
    const existing = await db.execute(sql`SELECT revision FROM resil_npc_definitions WHERE id=${npcId}`);
    if (!existing.rows.length) {
      const count = await db.execute(sql`SELECT COUNT(*)::int AS total FROM resil_npc_definitions`);
      if (Number(count.rows[0]?.total ?? 0) >= MAX_NPCS)
        return res.code(409).send({ error: 'NPC limit reached' });
    }
    const expectedRevision = body.expectedRevision ?? 0;
    if (!existing.rows.length && expectedRevision > 0)
      return res.code(409).send({ error: 'NPC was deleted since it was loaded.' });
    const author = req.user.username;
    return db.transaction(async (tx) => {
      await questLock(tx);
      const references = questIdsForNpc(await listQuests(tx, true), npcId);
      if (
        references.some((ref) => {
          const reply = exactReply({ id: npcId, name: body.name, definition } as NpcQuestSource, ref);
          return !reply || reply.requiresClue || reply.grantsClue || reply.hideWithClue;
        })
      )
        return res
          .code(409)
          .send({ error: 'A published quest uses a reply you changed. Restore that reply before saving.' });
      const result =
        expectedRevision > 0
          ? await tx.execute(
              sql`UPDATE resil_npc_definitions SET name=${body.name},folder_id=${body.folderId || null},definition=${JSON.stringify(body.definition)}::jsonb,revision=revision+1,updated_by=${author},updated_at=now() WHERE id=${npcId} AND revision=${expectedRevision} RETURNING revision`,
            )
          : await tx.execute(
              sql`INSERT INTO resil_npc_definitions(id,name,folder_id,definition,created_by,updated_by) VALUES (${npcId},${body.name},${body.folderId || null},${JSON.stringify(body.definition)}::jsonb,${author},${author}) ON CONFLICT(id) DO NOTHING RETURNING revision`,
            );
      if (!result.rows.length)
        return res.code(409).send({ error: 'NPC changed since it was loaded. Refresh before saving.' });
      return res.send({ revision: result.rows[0]?.revision });
    });
  });
  server.delete(PATH + '/:id', { preHandler: [guard] }, async (req, res) => {
    const npcId = id.parse((req.params as { id: string }).id);
    await setup();
    return db.transaction(async (tx) => {
      await questLock(tx);
      if (questIdsForNpc(await listQuests(tx, true), npcId).length)
        return res.code(409).send({ error: 'This NPC is used by a published quest.' });
      await tx.execute(sql`DELETE FROM resil_npc_definitions WHERE id=${npcId}`);
      return res.send({ ok: true });
    });
  });
});
