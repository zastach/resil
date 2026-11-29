import { useEffect, useState } from 'react';
import { Alert, Button, Card, Code, Stack, Text, TextInput, Title } from '@mantine/core';
const path = '/api/item-studio/keys';
export default function Keys({ admin }: { admin: boolean }) {
  const [keys, setKeys] = useState<{ code: number; label: string }[]>([]),
    [label, setLabel] = useState(''),
    [exact, setExact] = useState('');
  const [error, setError] = useState(''),
    [busy, setBusy] = useState(true);
  async function load(method = 'GET', body?: unknown) {
    setBusy(true);
    setError('');
    try {
      const result = await fetch(path, {
        method,
        headers: body ? { 'Content-Type': 'application/json' } : undefined,
        body: body ? JSON.stringify(body) : undefined,
      });
      if (!result.ok) throw Error((await result.json().catch(() => ({}))).error || 'Unable to load keys');
      const list = method === 'GET' ? result : await fetch(path);
      if (!list.ok) throw Error('Unable to refresh keys');
      setKeys(await list.json());
      if (method === 'POST') {
        setLabel('');
        setExact('');
      }
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setBusy(false);
    }
  }
  useEffect(() => {
    const initialLoad = window.setTimeout(() => void load(), 0);
    return () => window.clearTimeout(initialLoad);
  }, []);
  return (
    <Stack>
      <Title order={3}>Keys</Title>
      {error && <Alert color='red'>{error}</Alert>}
      <TextInput
        label='Key name'
        value={label}
        maxLength={64}
        onChange={(e) => setLabel(e.currentTarget.value)}
      />
      {admin && (
        <TextInput
          label='Exact key ID (optional)'
          value={exact}
          onChange={(e) => setExact(e.currentTarget.value)}
        />
      )}
      <Button
        disabled={busy || !label.trim()}
        onClick={() => load('POST', { label, ...(exact ? { code: Number(exact) } : {}) })}
      >
        Reserve key ID
      </Button>
      {keys.map((k) => (
        <Card key={k.code} withBorder>
          <Text>
            {k.label} · {k.code}
          </Text>
          <Text>
            Make a key with <Code>/rekey make {k.code}</Code>. Look at your key lock and use{' '}
            <Code>/rekey set {k.code}</Code> to assign it.
          </Text>
          <Button
            disabled={busy}
            color='red'
            variant='subtle'
            onClick={() => {
              if (window.confirm('Release this key ID? Existing physical keys will still work.'))
                void load('DELETE', { code: k.code });
            }}
          >
            Release ID
          </Button>
        </Card>
      ))}
    </Stack>
  );
}
