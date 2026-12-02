import { Alert, Button, Card, Code, Group, Select, Stack, Text, Textarea, TextInput, Title } from '@mantine/core';
import { useEffect, useState } from 'react';
const path = '/api/item-studio/admin';
type Entry = { kind: 'desk' | 'mobile' | 'media' | 'key' | 'note'; id?: string; code?: number; text?: string };
export default function ItemAdmin() {
  const [collections, setCollections] = useState<{ id: string; name: string; entries: Entry[] }[]>([]),
    [audit, setAudit] = useState<{ actor: string; action: string; created_at: string; details: unknown }[]>(
      [],
    );
  const [entries, setEntries] = useState<Entry[]>([]),
    [kind, setKind] = useState<Entry['kind']>('desk'),
    [value, setValue] = useState(''),
    [name, setName] = useState('');
  const [steam, setSteam] = useState(''),
    [line, setLine] = useState('desk'),
    [number, setNumber] = useState(''),
    [busy, setBusy] = useState(true),
    [error, setError] = useState('');
  const [pattern, setPattern] = useState(''),
    [rules, setRules] = useState<string[]>([]);
  async function action(suffix = '', body?: unknown, method = 'POST') {
    setBusy(true);
    setError('');
    try {
      if (body || method === 'DELETE') {
        const r = await fetch(path + suffix, {
          method,
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify(body),
        });
        if (!r.ok) throw Error((await r.json().catch(() => ({}))).error || 'Admin action failed.');
        if (suffix === '/collections') {
          setEntries([]);
          setName('');
        }
      }
      const r = await fetch(path);
      if (!r.ok) throw Error('Unable to read administrative records.');
      const data = await r.json();
      setCollections(data.collections);
      setAudit(data.audit);
      setRules(data.rules);
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setBusy(false);
    }
  }
  useEffect(() => {
    const initialLoad = window.setTimeout(() => void action(), 0);
    return () => window.clearTimeout(initialLoad);
  }, []);
  return (
    <Stack>
      <Title order={3}>Administration</Title>
      {error && <Alert color='red'>{error}</Alert>}
      <Title order={4}>Reserved number patterns</Title>
      <TextInput
        label='Eight digits, using X for any digit'
        value={pattern}
        maxLength={8}
        onChange={(e) => setPattern(e.currentTarget.value.toUpperCase())}
      />
      <Button
        disabled={busy || !/^[0-9X]{8}$/.test(pattern)}
        onClick={() => action('/rules', { pattern, enabled: true })}
      >
        Block from player selection
      </Button>
      {rules.map((pattern) => (
        <Group key={pattern}>
          <Code>{pattern}</Code>
          <Button
            variant='subtle'
            disabled={busy}
            onClick={() => action('/rules', { pattern, enabled: false })}
          >
            Remove
          </Button>
        </Group>
      ))}
      <Title order={4}>Exact phone reservation</Title>
      <TextInput
        label='Linked player Steam ID'
        value={steam}
        onChange={(e) => setSteam(e.currentTarget.value)}
      />
      <Group>
        <Select label='Line' data={['desk', 'mobile']} value={line} onChange={(v) => setLine(v ?? 'desk')} />
        <TextInput label='Number' value={number} onChange={(e) => setNumber(e.currentTarget.value)} />
      </Group>
      <Button
        disabled={busy}
        onClick={() => action('/phone', { steamId: steam, kind: line, number: Number(number) })}
      >
        Reserve exact number
      </Button>
      <Title order={4}>Reusable collections</Title>
      <TextInput
        label='Collection name'
        maxLength={80}
        value={name}
        onChange={(e) => setName(e.currentTarget.value)}
      />
      <Select
        label='Item to add'
        data={['desk', 'mobile', 'key', 'media', 'note']}
        value={kind}
        onChange={(v) => {
          setKind(v as Entry['kind']);
          setValue('');
        }}
      />
      {(kind === 'media' || kind === 'key') && (
        <TextInput
          label={kind === 'key' ? 'Exact key ID' : 'Recording or photograph ID from your library'}
          value={value}
          onChange={(e) => setValue(e.currentTarget.value)}
        />
      )}
      {kind === 'note' && (
        <Textarea label='Note text (preserves line breaks)' minRows={6} maxLength={1024}
          value={value} onChange={(e) => setValue(e.currentTarget.value)} />
      )}
      <Button
        disabled={busy || entries.length >= 32 || (kind === 'note' && !value.trim())}
        onClick={() => {
          setEntries([
            ...entries,
            kind === 'media'
              ? { kind, id: value.trim() }
              : kind === 'key'
                ? { kind, code: Number(value) }
                : kind === 'note'
                  ? { kind, text: value }
                  : { kind },
          ]);
          setValue('');
        }}
      >
        Add item
      </Button>
      {entries.map((e, i) => (
        <Group key={i}>
          <Text>
            {i + 1}. {e.kind} {e.id ?? e.code ?? e.text}
          </Text>
          <Button variant='subtle' onClick={() => setEntries(entries.filter((_, j) => i !== j))}>
            Remove
          </Button>
        </Group>
      ))}
      <Button
        disabled={busy || !name.trim() || !entries.length}
        onClick={() => action('/collections', { name, entries })}
      >
        Save collection
      </Button>
      {collections.map((c) => (
        <Card key={c.id} withBorder>
          <Text>
            {c.name} · {c.entries.length} items
          </Text>
          <Button
            variant='subtle'
            color='red'
            disabled={busy}
            onClick={() => {
              if (window.confirm('Delete this saved collection?'))
                void action('/collections/' + c.id, undefined, 'DELETE');
            }}
          >
            Delete collection
          </Button>
          {c.entries.length === 1 && c.entries[0].kind === 'note' && (
            <>
              <Text size='sm' style={{ whiteSpace: 'pre-wrap' }}>{c.entries[0].text}</Text>
              <Text size='sm'>Restock command for authorized server staff:</Text>
              <Code>/renote spawn {c.id} 5</Code>
            </>
          )}
          <Code>/recollection {c.id} &lt;online Steam ID&gt;</Code>
        </Card>
      ))}
      <Title order={4}>Recent administrative activity</Title>
      {audit.map((a, i) => (
        <Text size='sm' key={i}>
          {new Date(a.created_at).toLocaleString()} · {a.actor} · {a.action} · {JSON.stringify(a.details)}
        </Text>
      ))}
    </Stack>
  );
}
