import { useEffect, useState } from 'react';
import {
  Alert,
  Badge,
  Button,
  Card,
  Group,
  Select,
  SimpleGrid,
  Stack,
  Text,
  TextInput,
  Textarea,
  Title,
} from '@mantine/core';
import { Link } from 'react-router-dom';
import { type NpcQuestSource, type Quest, type QuestDraft, replyKey } from '@/lib/quest-studio';

type Objective = QuestDraft['objectives'][number];
const blankObjective = (): Objective => ({ title: '', target: null });
const blankQuest = (): QuestDraft => ({ title: '', objectives: [blankObjective()] });

async function request<T>(path: string, method = 'GET', body?: unknown): Promise<T> {
  const response = await fetch('/api/devtools/npcs' + path, {
    method,
    headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
  });
  const result = await response.json();
  if (!response.ok) throw new Error(result.error || 'Request failed.');
  return result;
}

export function Component() {
  const [quests, setQuests] = useState<Quest[]>([]);
  const [npcs, setNpcs] = useState<NpcQuestSource[]>([]);
  const [draft, setDraft] = useState<QuestDraft>(blankQuest);
  const [selected, setSelected] = useState<Quest | null>(null);
  const [busy, setBusy] = useState(true);
  const [dirty, setDirty] = useState(false);
  const [message, setMessage] = useState<{ text: string; error: boolean } | null>(null);
  const [chosenNpc, setChosenNpc] = useState<Record<number, string | undefined>>({});
  useEffect(() => {
    Promise.all([request<{ quests: Quest[] }>('/quests'), request<{ npcs: NpcQuestSource[] }>('')])
      .then(([q, n]) => {
        setQuests(q.quests);
        setNpcs(n.npcs);
      })
      .catch((e) => setMessage({ text: String(e.message), error: true }))
      .finally(() => setBusy(false));
  }, []);

  function open(quest: Quest | null) {
    if (dirty && !window.confirm('Discard the unsaved changes to this quest?')) return;
    setSelected(quest);
    setDraft(quest ? { title: quest.title, objectives: quest.objectives } : blankQuest());
    setChosenNpc({});
    setDirty(false);
    setMessage(null);
  }
  async function loadExample() {
    if (dirty && !window.confirm('Discard the unsaved changes to this quest?')) return;
    setBusy(true);
    setMessage(null);
    try {
      const {
        quest,
        npcs: created,
        reused,
      } = await request<{ quest: Quest; npcs: NpcQuestSource[]; reused: boolean }>('/quests/example', 'POST');
      setQuests((previous) => [quest, ...previous.filter((item) => item.id !== quest.id)]);
      setNpcs((previous) => [
        ...previous.filter((npc) => !created.some((item) => item.id === npc.id)),
        ...created,
      ]);
      setSelected(quest);
      setDraft({ title: quest.title, objectives: quest.objectives });
      setChosenNpc({});
      setDirty(false);
      setMessage({
        text: reused
          ? 'Opened the existing test quest.'
          : 'Saved a test draft with two linked NPCs. Nothing has been published.',
        error: false,
      });
    } catch (e) {
      setMessage({ text: (e as Error).message, error: true });
    } finally {
      setBusy(false);
    }
  }
  function change(next: QuestDraft) {
    setDraft(next);
    setDirty(true);
  }
  function objectiveAt(index: number, patch: Partial<Objective>) {
    change({ ...draft, objectives: draft.objectives.map((o, i) => (i === index ? { ...o, ...patch } : o)) });
  }
  function move(index: number, offset: number) {
    const objectives = [...draft.objectives];
    const to = index + offset;
    if (
      (to === 0 && objectives[index].kind === 'inspect') ||
      (index === 0 && objectives[to].kind === 'inspect')
    ) {
      setMessage({ text: 'The first objective must be an NPC reply.', error: true });
      return;
    }
    [objectives[index], objectives[to]] = [objectives[to], objectives[index]];
    setChosenNpc({});
    change({ ...draft, objectives });
  }
  async function act(publish: boolean) {
    setBusy(true);
    setMessage(null);
    try {
      const saved =
        publish && selected
          ? await request<Quest>('/quests/' + selected.id + '/publish', 'POST', {
              revision: selected.revision,
            })
          : selected
            ? await request<Quest>('/quests/' + selected.id, 'PUT', { ...draft, revision: selected.revision })
            : await request<Quest>('/quests', 'POST', draft);
      setSelected(saved);
      setDraft({ title: saved.title, objectives: saved.objectives });
      setQuests((previous) => [saved, ...previous.filter((q) => q.id !== saved.id)]);
      setDirty(false);
      setMessage({
        text: publish ? 'Published. Available to the Rust server on its next quest sync.' : 'Draft saved.',
        error: false,
      });
    } catch (e) {
      setMessage({ text: (e as Error).message, error: true });
    } finally {
      setBusy(false);
    }
  }

  const locked = busy || !!selected?.published;
  const canSave = !!draft.title.trim() && draft.objectives.every((o) => o.title.trim());
  return (
    <Stack maw={1050} mx='auto' p='lg' gap='lg'>
      <Group justify='space-between'>
        <Title order={1}>Quest Studio</Title>
        <Button variant='light' disabled={busy} onClick={() => open(null)}>
          New quest
        </Button>
      </Group>
      {message && (
        <Alert color={message.error ? 'red' : 'teal'} role={message.error ? 'alert' : 'status'}>
          {message.text}
        </Alert>
      )}
      <SimpleGrid cols={{ base: 1, md: 2 }} spacing='lg'>
        <Stack gap='sm'>
          <Title order={2} size='h4'>
            Quests
          </Title>
          <Button variant='subtle' size='sm' disabled={busy} onClick={() => void loadExample()}>
            Open the Missing Delivery test
          </Button>
          {quests.length === 0 && (
            <Text c='dimmed' size='sm'>
              No quests saved yet.
            </Text>
          )}
          {quests.map((q) => (
            <Button
              fullWidth
              justify='space-between'
              key={q.id}
              disabled={busy}
              variant={q.id === selected?.id ? 'filled' : 'default'}
              onClick={() => open(q)}
              rightSection={
                <Badge variant='light' color={q.published ? 'teal' : 'gray'}>
                  {q.published ? 'Published' : 'Draft'}
                </Badge>
              }
            >
              {q.title}
            </Button>
          ))}
        </Stack>
        <Stack>
          <TextInput
            label='Quest name'
            disabled={locked}
            maxLength={100}
            value={draft.title}
            onChange={(e) => change({ ...draft, title: e.currentTarget.value })}
          />
          <Group justify='space-between'>
            <Title order={2} size='h4'>
              Objectives
            </Title>
            <Button component={Link} to='/devtools/npcstudio' size='compact-sm' variant='subtle'>
              Edit NPC dialogue
            </Button>
          </Group>
          <Text size='sm' c='dimmed'>
            Objectives advance in order. Start with an NPC reply, then add dialogue or in-world searches.
          </Text>
          {draft.objectives.map((obj, i) => {
            const npcId = chosenNpc[i] ?? obj.target?.npcId ?? '';
            const npc = npcs.find((n) => n.id === npcId);
            const replies =
              npc?.definition.dialogue?.flatMap((node) =>
                node.choices
                  .filter((c) => c.text && node.choices.filter((r) => r.text === c.text).length === 1)
                  .map((c) => ({ npcId, nodeId: node.id, reply: c.text })),
              ) ?? [];
            return (
              <Card key={i} withBorder padding='md' radius='md'>
                <Stack gap='xs'>
                  <TextInput
                    label={`Objective ${i + 1}`}
                    disabled={locked}
                    maxLength={100}
                    value={obj.title}
                    onChange={(e) => objectiveAt(i, { title: e.currentTarget.value })}
                  />
                  <Select
                    label='Objective type'
                    disabled={locked || i === 0}
                    allowDeselect={false}
                    data={[
                      { value: 'dialogue', label: 'NPC reply' },
                      { value: 'inspect', label: 'Search a container' },
                    ]}
                    value={obj.kind || 'dialogue'}
                    onChange={(value) => {
                      if (value === 'dialogue' || value === 'inspect')
                        objectiveAt(i, { kind: value, target: null, discovery: '' });
                    }}
                  />
                  {obj.kind === 'inspect' ? (
                    <>
                      <Textarea
                        label='Evidence found'
                        maxLength={240}
                        disabled={locked}
                        value={obj.discovery || ''}
                        onChange={(e) => objectiveAt(i, { discovery: e.currentTarget.value })}
                      />
                      {selected?.published && (
                        <Text size='sm'>
                          After syncing, look at the Rust container and run{' '}
                          <code>{'/queststudio bind ' + selected.id + ' ' + (i + 1)}</code>.
                        </Text>
                      )}
                    </>
                  ) : (
                    <>
                      <Select
                        label='NPC'
                        searchable
                        disabled={locked}
                        data={npcs.map((n) => ({ value: n.id, label: n.name + ' (' + n.id + ')' }))}
                        value={npcId || null}
                        onChange={(v) => {
                          setChosenNpc((p) => ({ ...p, [i]: v ?? '' }));
                          objectiveAt(i, { target: null });
                        }}
                      />
                      <Select
                        label='Reply that completes this objective'
                        searchable
                        disabled={locked || !npcId}
                        data={replies.map((r) => ({ value: replyKey(r), label: r.nodeId + ' · ' + r.reply }))}
                        value={obj.target ? replyKey(obj.target) : null}
                        onChange={(v) =>
                          objectiveAt(i, { target: replies.find((r) => replyKey(r) === v) ?? null })
                        }
                      />
                      {obj.target && !replies.some((r) => replyKey(r) === replyKey(obj.target!)) && (
                        <Text c='orange' size='sm'>
                          This reply is no longer available: {obj.target.reply}
                        </Text>
                      )}
                    </>
                  )}
                  {!selected?.published && (
                    <Group gap='xs'>
                      <Button
                        size='compact-xs'
                        variant='subtle'
                        disabled={busy || i === 0}
                        onClick={() => move(i, -1)}
                      >
                        Move up
                      </Button>
                      <Button
                        size='compact-xs'
                        variant='subtle'
                        disabled={busy || i === draft.objectives.length - 1}
                        onClick={() => move(i, 1)}
                      >
                        Move down
                      </Button>
                      <Button
                        size='compact-xs'
                        variant='subtle'
                        color='red'
                        disabled={
                          busy ||
                          draft.objectives.length === 1 ||
                          (i === 0 && draft.objectives[1]?.kind === 'inspect')
                        }
                        onClick={() => {
                          setChosenNpc({});
                          change({ ...draft, objectives: draft.objectives.filter((_, j) => i !== j) });
                        }}
                      >
                        Remove
                      </Button>
                    </Group>
                  )}
                </Stack>
              </Card>
            );
          })}
          {!selected?.published ? (
            <Group>
              <Button
                variant='light'
                disabled={locked || draft.objectives.length >= 24}
                onClick={() => change({ ...draft, objectives: [...draft.objectives, blankObjective()] })}
              >
                Add objective
              </Button>
              <Button disabled={locked || !canSave || !dirty} onClick={() => void act(false)}>
                Save draft
              </Button>
              <Button
                color='teal'
                disabled={
                  locked ||
                  !selected ||
                  dirty ||
                  !draft.objectives.every((o) => (o.kind === 'inspect' ? !!o.discovery?.trim() : !!o.target))
                }
                onClick={() => {
                  if (
                    window.confirm(
                      'Publish this quest? Published objectives are locked to preserve player progress.',
                    )
                  )
                    void act(true);
                }}
              >
                Publish
              </Button>
            </Group>
          ) : (
            <Text size='sm' c='dimmed'>
              Published objectives are locked to preserve player progress.
            </Text>
          )}
        </Stack>
      </SimpleGrid>
    </Stack>
  );
}
