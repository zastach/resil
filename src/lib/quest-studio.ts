import z from 'zod';

export const QUEST_STAGES_CAPABILITY = 'quest-stages-v1';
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
      }),
    )
    .min(1)
    .max(24),
});
export type QuestDraft = z.infer<typeof questDraft>;
export type Quest = QuestDraft & { id: string; revision: number; published: boolean };
type Choice = {
  text: string;
  requiresClue?: string;
  grantsClue?: string;
  hideWithClue?: string;
  questId?: string;
  questStep?: number;
};
export type NpcQuestSource = {
  id: string;
  name: string;
  definition: Record<string, unknown> & { dialogue?: Array<{ id: string; choices: Choice[] }> };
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
      if (!objective.target) continue;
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
    })),
  };
}
