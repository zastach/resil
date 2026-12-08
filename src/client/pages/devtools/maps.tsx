import { Alert, Button, Card, FileInput, Group, Stack, Text, Title } from '@mantine/core';
import { useEffect, useState } from 'react';

type HostedMap = { name: string; size: number; createdAt: string; url: string };
const api = '/api/devtools/maps';
const mb = (size: number) => (size / 1024 / 1024).toFixed(1) + ' MB';

export function Component() {
  const [maps, setMaps] = useState<HostedMap[]>([]);
  const [file, setFile] = useState<File | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const [copied, setCopied] = useState('');
  const refresh = async () => {
    const response = await fetch(api);
    if (!response.ok) throw new Error('Could not load hosted maps.');
    setMaps((await response.json()).maps);
  };
  useEffect(() => {
    void fetch(api)
      .then(async (response) => {
        if (!response.ok) throw new Error('Could not load hosted maps.');
        setMaps((await response.json()).maps);
      })
      .catch((e: Error) => setError(e.message));
  }, []);
  async function upload() {
    if (!file) return;
    setBusy(true);
    setError('');
    try {
      const body = new FormData();
      body.append('map', file);
      const response = await fetch(api, { method: 'POST', body });
      if (!response.ok) {
        const result = await response.json().catch(() => ({}));
        throw new Error(result.error || 'Upload failed.');
      }
      setFile(null);
      await refresh();
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Upload failed.');
    } finally {
      setBusy(false);
    }
  }
  return (
    <Stack p='lg' maw={1000} mx='auto'>
      <Title order={2}>Map Hosting</Title>
      <Text c='dimmed'>
        Upload exported Rust .map files for direct server downloads. Every upload has a unique URL to avoid
        Rust map caching. Links are public to anyone who has them.
      </Text>
      <Card withBorder>
        <Stack>
          <Text size='sm'>256 MiB per map · 1 GiB total · separate from /sil</Text>
          <FileInput
            label='Rust map'
            accept='.map'
            value={file}
            onChange={setFile}
            disabled={busy}
            clearable
          />
          <Button onClick={upload} loading={busy} disabled={!file || file.size > 256 * 1024 * 1024}>
            Upload map
          </Button>
          {file && file.size > 256 * 1024 * 1024 && <Text c='red'>This file exceeds the map limit.</Text>}
          {error && <Alert color='red'>{error}</Alert>}
        </Stack>
      </Card>
      <Title order={3}>Hosted maps</Title>
      <Text size='sm' c='dimmed'>
        {mb(maps.reduce((sum, map) => sum + map.size, 0))} used
      </Text>
      {maps.length === 0 && <Text c='dimmed'>No maps hosted yet.</Text>}
      {maps.map((map) => (
        <Card withBorder key={map.name}>
          <Stack gap='xs'>
            <Text fw={600}>{map.name.slice(33)}</Text>
            <Text size='sm' c='dimmed'>
              {mb(map.size)} · {new Date(map.createdAt).toLocaleString()}
            </Text>
            <Text size='xs' style={{ overflowWrap: 'anywhere' }}>
              {window.location.origin + map.url}
            </Text>
            <Group>
              <Button
                variant='light'
                onClick={async () => {
                  try {
                    await navigator.clipboard.writeText(window.location.origin + map.url);
                    setCopied(map.name);
                  } catch {
                    setError('Could not copy. Select the URL above.');
                  }
                }}
              >
                {copied === map.name ? 'Copied' : 'Copy direct link'}
              </Button>
              <Button component='a' href={map.url} variant='default'>
                Download
              </Button>
            </Group>
          </Stack>
        </Card>
      ))}
    </Stack>
  );
}
