import { useEffect, useState } from 'react';
import { Alert, Button, Card, Code, Group, Stack, Text, TextInput, Title } from '@mantine/core';

const path = '/api/item-studio/media';
type Media = {
  id: string;
  kind: 'photo' | 'tape';
  title: string;
  seconds: number | null;
  folder_id: string | null;
  share_id: string | null;
};
function base64(bytes: Uint8Array) {
  let text = '';
  for (let i = 0; i < bytes.length; i += 8192) text += String.fromCharCode(...bytes.subarray(i, i + 8192));
  return btoa(text);
}
async function send(url: string, method: string, body?: unknown) {
  const response = await fetch(url, {
    method,
    headers: body ? { 'Content-Type': 'application/json' } : undefined,
    body: body ? JSON.stringify(body) : undefined,
  });
  if (!response.ok) throw Error((await response.json().catch(() => ({}))).error || 'Media request failed.');
  return response.status === 204 ? null : response.json();
}
export default function MediaLibrary({ admin, section }: { admin: boolean; section: 'tape' | 'photo' }) {
  const [items, setItems] = useState<Media[]>([]),
    [clip, setClip] = useState<AudioBuffer | null>(null),
    [title, setTitle] = useState(''),
    [start, setStart] = useState('0'),
    [end, setEnd] = useState('0');
  const [busy, setBusy] = useState(true),
    [error, setError] = useState('');
  const [folders, setFolders] = useState<{ id: string; name: string; parent_id: string | null }[]>([]),
    [folder, setFolder] = useState(new URLSearchParams(location.search).get('folder') ?? ''),
    [folderName, setFolderName] = useState('');
  const album = '/api/item-studio/album';
  const root = folders.find((f) => !f.parent_id);
  const selectedFolder = folders.some((f) => f.id === folder) ? folder : (root?.id ?? '');
  async function refresh() {
    setFolders(await send(album, 'GET'));
    setItems(await send(path, 'GET'));
  }
  async function run(fn: () => Promise<void>) {
    setBusy(true);
    setError('');
    try {
      await fn();
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setBusy(false);
    }
  }
  useEffect(() => {
    const initialLoad = window.setTimeout(() => void run(refresh), 0);
    return () => window.clearTimeout(initialLoad);
  }, []);
  async function choose(file?: File) {
    setClip(null);
    if (!file) return;
    if (file.size > 16 * 1024 * 1024) throw Error('Select a recording under 16 MiB.');
    const context = new AudioContext();
    try {
      const audio = await context.decodeAudioData(await file.arrayBuffer());
      setClip(audio);
      setTitle(file.name.slice(0, 80));
      setStart('0');
      setEnd(String(Math.min(30, audio.duration)));
    } finally {
      await context.close();
    }
  }
  async function save(next = false) {
    const from = Number(start),
      to = Number(end);
    if (
      !clip ||
      !Number.isFinite(from) ||
      !Number.isFinite(to) ||
      from < 0 ||
      to > clip.duration + 0.00001 ||
      to <= from ||
      to - from > 30
    )
      throw Error('Select a section of up to 30 seconds within the recording.');
    const frames = Math.max(1, Math.round((to - from) * 24000));
    const context = new OfflineAudioContext(1, frames, 24000);
    const source = context.createBufferSource();
    source.buffer = clip;
    source.connect(context.destination);
    source.start(0, from, to - from);
    const samples = (await context.startRendering()).getChannelData(0);
    const bytes = new Uint8Array(samples.length * 2),
      view = new DataView(bytes.buffer);
    for (let i = 0; i < samples.length; i++)
      view.setInt16(i * 2, Math.round(Math.max(-1, Math.min(1, samples[i])) * 32767), true);
    await send(path + '/tape', 'POST', { title, data: base64(bytes) });
    if (next) {
      setStart(String(to));
      setEnd(String(Math.min(to + 30, clip.duration)));
    }
    await refresh();
  }
  return (
    <Stack>
      {error && <Alert color='red'>{error}</Alert>}
      {section === 'tape' && (
        <>
          <Title order={3}>Audio library</Title>
          <label>
            Choose a recording{' '}
            <input
              type='file'
              accept='audio/*'
              disabled={busy}
              onChange={(e) => {
                const f = e.target.files?.[0];
                void run(() => choose(f));
              }}
            />
          </label>
          {clip && (
            <>
              <TextInput
                label='Recording title'
                value={title}
                maxLength={80}
                onChange={(e) => setTitle(e.currentTarget.value)}
              />
              <Group>
                <TextInput
                  type='number'
                  step='0.01'
                  label='Start (seconds)'
                  value={start}
                  onChange={(e) => setStart(e.currentTarget.value)}
                />
                <TextInput
                  type='number'
                  step='0.01'
                  label='End (seconds)'
                  value={end}
                  onChange={(e) => setEnd(e.currentTarget.value)}
                />
              </Group>
              <Button disabled={busy || !title.trim()} onClick={() => run(() => save())}>
                Save cassette recording
              </Button>
            </>
          )}
          {clip && Number(end) < clip.duration && (
            <Button disabled={busy || !title.trim()} variant='light' onClick={() => run(() => save(true))}>
              Save segment and select next segment
            </Button>
          )}
          <Text>
            Redeem a recording with a blank cassette of the displayed length in your active belt slot.
          </Text>
        </>
      )}
      {[section].map((kind) => (
        <Stack key={kind}>
          {kind === 'photo' && (
            <>
              <Title order={3}>Photographs</Title>
              {root && (
                <>
                  <label>
                    Album folder{' '}
                    <select value={selectedFolder} onChange={(e) => setFolder(e.currentTarget.value)}>
                      {folders.map((f) => (
                        <option key={f.id} value={f.id}>
                          {f.parent_id ? folders.find((p) => p.id === f.parent_id)?.name + ' / ' : ''}
                          {f.name}
                        </option>
                      ))}
                    </select>
                  </label>
                  <Group>
                    <TextInput
                      label='New subfolder'
                      value={folderName}
                      maxLength={64}
                      onChange={(e) => setFolderName(e.currentTarget.value)}
                    />
                    <Button
                      disabled={busy || !folderName.trim()}
                      onClick={() =>
                        run(async () => {
                          const f = await send(album, 'POST', { name: folderName, parent: selectedFolder });
                          setFolder(f.id);
                          setFolderName('');
                          await refresh();
                        })
                      }
                    >
                      Create subfolder
                    </Button>
                  </Group>
                </>
              )}
              <Text>
                Select a photograph you took in Rust and use <Code>/photo save</Code>, or use{' '}
                <Code>/rephoto capture</Code> before taking the picture.
              </Text>
              {admin && (
                <label>
                  Import an image as administrator{' '}
                  <input
                    type='file'
                    accept='image/jpeg,image/png,image/webp'
                    disabled={busy}
                    onChange={(e) => {
                      const f = e.target.files?.[0];
                      if (f)
                        void run(async () => {
                          if (f.size > 1440000) throw Error('Select an image under 1.44 MB.');
                          await send(path + '/import', 'POST', {
                            title: f.name.slice(0, 80),
                            data: base64(new Uint8Array(await f.arrayBuffer())),
                          });
                          await refresh();
                        });
                    }}
                  />
                </label>
              )}
            </>
          )}
          {items
            .filter((i) => i.kind === kind && (kind === 'tape' || i.folder_id === selectedFolder))
            .map((i) => (
              <Card withBorder key={i.id}>
                <Stack>
                  <Text fw={600}>{i.title}</Text>
                  {kind === 'tape' ? (
                    <>
                      <audio controls preload='none' src={path + '/' + i.id} />
                      <Text>{i.seconds}-second blank required</Text>
                    </>
                  ) : (
                    <img
                      loading='lazy'
                      alt={i.title}
                      src={path + '/' + i.id}
                      style={{ maxWidth: 320, maxHeight: 220, objectFit: 'contain' }}
                    />
                  )}
                  {kind === 'photo' && (
                    <Group>
                      <a href={path + '/' + i.id} download={i.title + '.jpg'}>
                        Download
                      </a>
                      <Button
                        variant='light'
                        disabled={busy}
                        onClick={() => {
                          const title = window.prompt('Photograph name', i.title);
                          if (title?.trim())
                            void run(async () => {
                              await send(album + '/organize', 'POST', {
                                id: i.id,
                                folder: i.folder_id,
                                title,
                              });
                              await refresh();
                            });
                        }}
                      >
                        Rename
                      </Button>
                      <label>
                        Move to{' '}
                        <select
                          value={i.folder_id ?? ''}
                          disabled={busy}
                          onChange={(e) => {
                            const folder = e.target.value;
                            void run(async () => {
                              await send(album + '/organize', 'POST', { id: i.id, folder, title: i.title });
                              await refresh();
                            });
                          }}
                        >
                          {folders.map((f) => (
                            <option value={f.id} key={f.id}>
                              {f.name}
                            </option>
                          ))}
                        </select>
                      </label>
                    </Group>
                  )}
                  {kind === 'tape' && (
                    <Button
                      variant='light'
                      disabled={busy}
                      onClick={() =>
                        run(async () => {
                          const r = await fetch(path + '/' + i.id);
                          if (!r.ok) throw Error('Unable to open recording');
                          await choose(new File([await r.blob()], i.title, { type: 'audio/ogg' }));
                        })
                      }
                    >
                      Open in editor
                    </Button>
                  )}
                  <Code>
                    /{kind === 'photo' ? 'photo' : 'tape'} redeem {i.id}
                  </Code>
                  {kind === 'photo' && (
                    <>
                      <Button
                        disabled={busy}
                        variant='light'
                        onClick={() =>
                          run(async () => {
                            await send(path + '/share', 'POST', { id: i.id, share: !i.share_id });
                            await refresh();
                          })
                        }
                      >
                        {i.share_id ? 'Revoke shared link' : 'Share photo'}
                      </Button>
                      {i.share_id && (
                        <Code block>
                          /sil {location.origin}
                          {path}/shared/{i.share_id}
                        </Code>
                      )}
                    </>
                  )}
                  <Button
                    color='red'
                    variant='subtle'
                    disabled={busy}
                    onClick={() => {
                      if (window.confirm('Delete ' + i.title + ' from your library?'))
                        void run(async () => {
                          await send(path + '/' + i.id, 'DELETE');
                          await refresh();
                        });
                    }}
                  >
                    Delete
                  </Button>
                </Stack>
              </Card>
            ))}
        </Stack>
      ))}
    </Stack>
  );
}
