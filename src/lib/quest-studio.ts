import z from 'zod';

export const QUEST_STAGES_CAPABILITY = 'quest-stages-v1';
export const QUEST_INSPECT_CAPABILITY = 'quest-inspect-v1';
const target = z.object({
  npcId: z.string().regex(/^[a-z0-9][a-z0-9-]{0,119}$/),
  nodeId: z.string().regex(/^[a-zA-Z0-9_-]{1,120}$/),
  reply: z.string().min(1).max(300),
});
export const questId = z.string().regex(/^[a-z0-9][a-z0-9-]{0,59}$/);
export const questDraft = z.object({
  title: z.string().trim().min(1).max(100),
  objectives: z
    .array(
      z.object({
        title: z.string().trim().min(1).max(100),
        target: target.nullable(),
        kind: z.enum(['dialogue', 'inspect']).optional(),
        discovery: z.string().trim().max(240).optional(),
      }),
    )
    .min(1)
    .max(24),
});
export type QuestDraft = z.infer<typeof questDraft>;
export type Quest = QuestDraft & { id: string; revision: number; published: boolean };
type Choice = {
  text: string;
  next?: string;
  requiresClue?: string;
  grantsClue?: string;
  hideWithClue?: string;
  questId?: string;
  questStep?: number;
};
export type NpcQuestSource = {
  id: string;
  name: string;
  definition: Record<string, unknown> & {
    dialogue?: Array<{ id: string; text?: string; audio?: string; choices: Choice[] }>;
  };
};
type Target = z.infer<typeof target>;
export const replyKey = (ref: Target) => JSON.stringify([ref.npcId, ref.nodeId, ref.reply]);

export function exactReply(npc: NpcQuestSource | undefined, ref: Target) {
  const matching = npc?.definition.dialogue
    ?.find((node) => node.id === ref.nodeId)
    ?.choices.filter((r) => r.text === ref.reply);
  return matching?.length === 1 ? matching[0] : undefined;
}

export function publishError(
  quest: QuestDraft,
  npcs: NpcQuestSource[],
  existing: Quest[],
): string | undefined {
  const used = new Set(
    existing.flatMap((q) => q.objectives.flatMap((o) => (o.target ? [replyKey(o.target)] : []))),
  );
  const byNpc = new Map(npcs.map((npc) => [npc.id, npc]));
  for (const [index, objective] of quest.objectives.entries()) {
    const ref = objective.target;
    const choice = ref && exactReply(byNpc.get(ref.npcId), ref);
    const label = 'Objective ' + (index + 1);
    if (objective.kind === 'inspect') {
      if (index === 0) return 'Start the quest with an NPC reply before asking players to search.';
      if (ref) return label + ' must not also link to an NPC reply.';
      if (!objective.discovery?.trim()) return label + ' needs the evidence players will discover.';
      continue;
    }
    if (!ref || !choice) return label + ' needs a saved, uniquely worded NPC reply.';
    if (choice.requiresClue || choice.grantsClue || choice.hideWithClue)
      return label + ' must use a reply without legacy clue rules.';
    if (used.has(replyKey(ref))) return label + ' uses a reply already tied to an objective.';
    used.add(replyKey(ref));
  }
}

export function runtimeQuestManifest(npcs: NpcQuestSource[], quests: Quest[]) {
  const copied = structuredClone(npcs);
  for (const npc of copied)
    for (const node of npc.definition.dialogue || [])
      for (const reply of node.choices) {
        delete reply.questId;
        delete reply.questStep;
      }

  const byNpc = new Map(copied.map((npc) => [npc.id, npc]));
  // Bind published objectives only on a cloned runtime payload; keep NPC authoring data unchanged.
  for (const quest of quests) {
    for (const [step, objective] of quest.objectives.entries()) {
      if (objective.kind === 'inspect' || !objective.target) continue;
      const reply = exactReply(byNpc.get(objective.target.npcId), objective.target);
      if (!reply) continue;
      reply.questId = quest.id;
      reply.questStep = step;
    }
  }
  return {
    npcs: copied,
    quests: quests.map(({ id, title, objectives }) => ({
      id,
      title,
      objectives: objectives.map((objective) => objective.title),
      ...(objectives.some((objective) => objective.kind === 'inspect')
        ? {
            inspections: objectives.flatMap((objective, step) =>
              objective.kind === 'inspect' ? [{ step, discovery: objective.discovery }] : [],
            ),
          }
        : {}),
    })),
  };
}

export function questFeed(npcs: NpcQuestSource[], quests: Quest[], capability?: string) {
  if (capability === QUEST_INSPECT_CAPABILITY) return runtimeQuestManifest(npcs, quests);
  const oldQuest = capability === QUEST_STAGES_CAPABILITY;
  const unsupported = oldQuest
    ? quests.filter((q) => q.objectives.some((o) => o.kind === 'inspect'))
    : quests;
  // A legacy runtime must keep receiving ordinary NPCs. Remove only unsupported objective replies
  // from shared NPCs so a dialogue-only quest on the same actor can still sync.
  const filtered = structuredClone(npcs);
  for (const quest of unsupported)
    for (const objective of quest.objectives) {
      const ref = objective.target;
      if (!ref) continue;
      const node = filtered
        .find((npc) => npc.id === ref.npcId)
        ?.definition.dialogue?.find((n) => n.id === ref.nodeId);
      if (node) node.choices = node.choices.filter((reply) => reply.text !== ref.reply);
    }
  if (!oldQuest) return { npcs: filtered };
  return runtimeQuestManifest(
    filtered,
    quests.filter((quest) => !unsupported.includes(quest)),
  );
}

export const MISSING_DELIVERY_TEST_ID = 'q-missing-delivery-test';

export function missingDeliveryExample() {
  const workerReply = 'Where should I look for the delivery receipt?';
  const dispatcherReply = 'I found the receipt. Where did the delivery go?';
  const makeNpc = (
    id: string,
    name: string,
    greeting: string,
    reply: string,
    answer: string,
  ): NpcQuestSource => ({
    id,
    name,
    definition: {
      id,
      name,
      description: 'NPC for the Missing Delivery test quest.',
      equipment: [],
      backpack: '',
      killable: false,
      hp: 100,
      repeatable: true,
      dialogue: [
        {
          id: 'start',
          text: greeting,
          audio: '',
          choices: [
            { text: reply, next: 'answer' },
            { text: "I'll come back later.", next: '' },
          ],
        },
        { id: 'answer', text: answer, audio: '', choices: [] },
      ],
    },
  });
  const worker = makeNpc(
    'npc-quest-test-dock-worker',
    'Dock Worker (Quest Test)',
    'A delivery went missing this morning. The receipt might tell us where it went.',
    workerReply,
    'Open the storage box beside the loading dock. The delivery receipt should be inside.',
  );
  const dispatcher = makeNpc(
    'npc-quest-test-dispatcher',
    'Dispatcher (Quest Test)',
    'I can tell you where the delivery went if you show me the receipt.',
    dispatcherReply,
    'The receipt says Warehouse 2. The delivery went to the wrong building. Thanks for finding it.',
  );
  const draft: QuestDraft = {
    title: 'Find the Missing Delivery',
    objectives: [
      {
        title: 'Ask the dock worker where to look',
        target: { npcId: worker.id, nodeId: 'start', reply: workerReply },
      },
      {
        title: 'Open the storage box beside the loading dock',
        target: null,
        kind: 'inspect',
        discovery: 'Delivery receipt: the missing delivery was sent to Warehouse 2.',
      },
      {
        title: 'Show the delivery receipt to the dispatcher',
        target: { npcId: dispatcher.id, nodeId: 'start', reply: dispatcherReply },
      },
    ],
  };
  return { draft, npcs: [worker, dispatcher] };
}
