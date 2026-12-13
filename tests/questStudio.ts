import assert from 'node:assert/strict';
import { test } from 'node:test';
import {
  publishError,
  missingDeliveryExample,
  questFeed,
  QUEST_INSPECT_CAPABILITY,
  QUEST_STAGES_CAPABILITY,
  questDraft,
  runtimeQuestManifest,
  type NpcQuestSource,
  type Quest,
} from '../src/lib/quest-studio';

const npcs: NpcQuestSource[] = ['ledger witness', 'night dispatcher', 'hold three clerk'].map((name, i) => ({
  id: 'npc-' + i,
  name,
  definition: {
    dialogue: [{ id: 'start', choices: [{ text: 'Follow up with ' + name }, { text: 'Leave' }] }],
  },
}));
const quest: Quest = {
  id: 'q-hold-three',
  title: 'Hold Three',
  revision: 2,
  published: true,
  objectives: npcs.map((npc) => ({
    title: 'Interview the ' + npc.name,
    target: { npcId: npc.id, nodeId: 'start', reply: npc.definition.dialogue![0].choices[0].text },
  })),
};

test('validates and compiles one quest across three NPCs without mutating saved NPC dialogue', () => {
  assert(questDraft.safeParse(quest).success);
  assert.equal(publishError(quest, npcs, []), undefined);
  const output = runtimeQuestManifest(npcs, [quest]);
  assert.deepEqual(output.quests[0], {
    id: quest.id,
    title: quest.title,
    objectives: quest.objectives.map((o) => o.title),
  });
  for (const [i, npc] of npcs.entries()) {
    const raw = npc.definition.dialogue![0].choices;
    const rendered = output.npcs[i].definition.dialogue![0].choices;
    assert.equal(raw[0].questId, undefined);
    assert.equal(rendered[0].questId, quest.id);
    assert.equal(rendered[0].questStep, i);
    assert.equal(rendered[1].questId, undefined);
  }
});

test('blocks missing, ambiguous and reused replies before publishing', () => {
  assert.match(publishError(quest, npcs.slice(0, 2), [])!, /Objective 3/);
  const ambiguous = structuredClone(npcs);
  ambiguous[0].definition.dialogue![0].choices.push({ ...ambiguous[0].definition.dialogue![0].choices[0] });
  assert.match(publishError(quest, ambiguous, [])!, /uniquely/);
  assert.match(publishError(quest, npcs, [quest])!, /already tied/);
  assert.match(
    publishError({ ...quest, objectives: [quest.objectives[0], quest.objectives[0]] }, npcs, [])!,
    /already tied/,
  );
});

test('does not accept legacy clue logic or let NPC payloads invent quest bindings', () => {
  const dirty = structuredClone(npcs);
  dirty[0].definition.dialogue![0].choices[0].requiresClue = 'legacy.ledger';
  dirty[0].definition.dialogue![0].choices[1].questId = quest.id;
  dirty[0].definition.dialogue![0].choices[1].questStep = 0;
  assert.match(publishError(quest, dirty, [])!, /legacy clue/);
  assert.equal(runtimeQuestManifest(dirty, []).npcs[0].definition.dialogue![0].choices[1].questId, undefined);
});

const evidenceQuest: Quest = {
  ...quest,
  objectives: [
    quest.objectives[0],
    {
      title: 'Search Hold Three',
      kind: 'inspect',
      target: null,
      discovery: 'The night dispatcher signed the slip.',
    },
    quest.objectives[2],
  ],
};

test('a container report is a distinct step, not a fake NPC reply', () => {
  assert(questDraft.safeParse(evidenceQuest).success);
  assert.equal(publishError(evidenceQuest, npcs, []), undefined);
  const feed = questFeed(npcs, [evidenceQuest], QUEST_INSPECT_CAPABILITY);
  assert('quests' in feed && feed.quests);
  assert.deepEqual(feed.quests[0].inspections, [
    { step: 1, discovery: 'The night dispatcher signed the slip.' },
  ]);
  assert.equal(feed.npcs[2].definition.dialogue![0].choices[0].questStep, 2);
});

test('world searches need evidence, can never also target dialogue, and cannot start a quest', () => {
  const search = evidenceQuest.objectives[1];
  for (const [objectives, pattern] of [
    [[search], /Start the quest/],
    [[quest.objectives[0], { ...search, discovery: '' }], /needs the evidence/],
    [[quest.objectives[0], { ...search, target: quest.objectives[1].target }], /must not also link/],
  ] as const) {
    assert.match(publishError({ ...evidenceQuest, objectives: [...objectives] }, npcs, [])!, pattern);
  }
});

test('older plugins receive ordinary replies; a dialogue-only quest on the same NPC still works', () => {
  const dialogueOnly: Quest = {
    ...quest,
    id: 'q-second',
    objectives: [
      { title: 'Leave an answer', target: { npcId: npcs[0].id, nodeId: 'start', reply: 'Leave' } },
    ],
  };
  const legacy = questFeed(npcs, [evidenceQuest, dialogueOnly], QUEST_STAGES_CAPABILITY);
  assert('quests' in legacy && legacy.quests);
  assert.deepEqual(
    legacy.quests.map((q) => q.id),
    ['q-second'],
  );
  assert.deepEqual(
    legacy.npcs[0].definition.dialogue![0].choices.map((c) => c.text),
    ['Leave'],
  );
  assert.equal(legacy.npcs[0].definition.dialogue![0].choices[0].questId, 'q-second');
  assert.equal(npcs[0].definition.dialogue![0].choices.length, 2);
});

test('the missing-delivery example links its two prewritten characters around a real search step', () => {
  const { draft, npcs: actors } = missingDeliveryExample();
  assert(questDraft.safeParse(draft).success);
  assert.equal(publishError(draft, actors, []), undefined);
  assert.equal(draft.objectives.length, 3);
  assert.equal(draft.objectives[1].kind, 'inspect');
  assert.match(draft.objectives[1].discovery!, /Warehouse 2/);
  assert.notEqual(draft.objectives[0].target?.npcId, draft.objectives[2].target?.npcId);
  assert(
    actors.every((actor) => actor.definition.dialogue?.some((node) => node.id === 'answer' && node.text)),
  );
});
