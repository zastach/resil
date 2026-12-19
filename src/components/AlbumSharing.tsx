import { type Album, categories } from '@/lib/gallery';
import { Button, Group, Paper, Select, Stack, Switch, Text, CopyButton, Badge } from '@mantine/core';
import { notifications } from '@mantine/notifications';
import { useState } from 'react';
import { Link } from 'react-router-dom';
import useSWR, { mutate } from 'swr';
export const endpoint = '/api/user/gallery';
export function useAlbums(enabled = true) {
  return useSWR<Album[]>(enabled ? endpoint + '?view=albums' : null);
}
export async function request(url: string, body: unknown, method = 'POST') {
  const r = await fetch(url, {
    method,
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(body),
  });
  if (!r.ok) throw Error((await r.json().catch(() => null))?.error || 'Could not save changes. Try again.');
  return r;
}
export async function refresh() {
  await mutate(
    (k) =>
      typeof k === 'string' &&
      (k.startsWith(endpoint) || k.startsWith('/api/user/folders') || k.startsWith('/api/user/files')),
  );
}
export function failure(e: unknown) {
  notifications.show({ color: 'red', message: e instanceof Error ? e.message : 'Could not save changes.' });
}
export function AlbumLabel({ id }: { id: string }) {
  const { data } = useAlbums();
  const album = data?.find((a) => a.id === id);
  return album ? (
    <Badge
      variant='light'
      color={album.visibility === 'Public' ? 'teal' : album.visibility === 'Personal' ? 'gray' : 'blue'}
    >
      {album.visibility}
    </Badge>
  ) : null;
}
export function Sharing({ id, compact = false }: { id: string; compact?: boolean }) {
  const { data, error } = useAlbums();
  const album = data?.find((a) => a.id === id);
  return album ? (
    <Editor key={JSON.stringify(album)} album={album} compact={compact} />
  ) : (
    <Text size='sm'>{error ? 'Sharing settings unavailable.' : 'Checking folder visibility…'}</Text>
  );
}
function Editor({ album, compact }: { album: Album; compact: boolean }) {
  const [expanded, expand] = useState(!compact);
  const [visibility, set] = useState(album.visibility),
    [category, choose] = useState(album.category),
    [reuse, permit] = useState(album.reuse),
    [busy, wait] = useState(false);
  const listed = visibility === 'Public';
  const changed = visibility !== album.visibility || category !== album.category || reuse !== album.reuse;
  async function save() {
    if (
      listed &&
      album.visibility !== 'Public' &&
      !confirm(
        'Publish “' +
          album.name +
          '”? Anyone with the folder link can browse its contents. Your username, eligible images, tags and future additions will appear in Explore.',
      )
    )
      return;
    wait(true);
    try {
      await request(endpoint, { action: 'settings', id: album.id, visibility, category, reuse });
      await refresh();
      notifications.show({ message: 'Folder sharing saved.' });
    } catch (e) {
      failure(e);
    } finally {
      wait(false);
    }
  }
  return (
    <Paper p='md' withBorder>
      <Stack gap='xs'>
        <Group justify='space-between'>
          <Group gap='xs'>
            <Text fw={600}>{album.name}</Text>
            <AlbumLabel id={album.id} />
          </Group>
          {!compact && (
            <Button component={Link} to={'/dashboard/upload/file?folder=' + album.id}>
              Upload here
            </Button>
          )}
          {album.visibility !== 'Personal' && (
            <CopyButton value={location.origin + '/folder/' + album.id}>
              {({ copy, copied }) => (
                <Button variant='light' onClick={copy}>
                  {copied ? 'Copied' : 'Copy folder link'}
                </Button>
              )}
            </CopyButton>
          )}
        </Group>
        <Text size='sm'>
          {album.visibility === 'Personal'
            ? 'Only you can browse this folder. Direct image links still work.'
            : album.visibility === 'Unlisted'
              ? 'Anyone with the folder link can browse it. Excluded from Explore.'
              : 'Anyone with the link can browse this folder. Members can find current and future images and tags in Explore.'}
        </Text>
        <details open={expanded} onToggle={(e) => expand(e.currentTarget.open)}>
          <summary style={{ cursor: 'pointer' }}>Folder sharing</summary>
          <Stack mt='sm' gap='sm'>
            <Select
              label='Visibility for the entire folder'
              data={['Personal', 'Unlisted', 'Public']}
              value={visibility}
              allowDeselect={false}
              onChange={(v) => set(v as Album['visibility'])}
            />
            {listed && (
              <>
                <Select
                  label='Explore category'
                  data={[...categories]}
                  value={category}
                  allowDeselect={false}
                  onChange={(v) => choose(v!)}
                />
                <Switch
                  label='Allow members to adapt images for other signs'
                  checked={reuse}
                  onChange={(e) => permit(e.currentTarget.checked)}
                />
              </>
            )}
            {changed && (
              <Text size='sm' c='orange'>
                Save to change sharing for existing and future files. Shared subfolders can be reached from a
                shared parent. Uploads use the saved setting.
              </Text>
            )}
            <Group>
              {changed && (
                <Button loading={busy} onClick={save}>
                  Save folder sharing
                </Button>
              )}
              {album.cover && !compact && (
                <Button
                  variant='subtle'
                  onClick={() =>
                    request(endpoint, { action: 'cover', id: album.id, image: null })
                      .then(refresh)
                      .catch(failure)
                  }
                >
                  Reset cover
                </Button>
              )}
            </Group>
          </Stack>
        </details>
      </Stack>
    </Paper>
  );
}
