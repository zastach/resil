import { useState, useRef } from 'react';
import { Link, useLocation, useNavigate } from 'react-router-dom';
import {
  Badge,
  Button,
  Card,
  Checkbox,
  Group,
  Loader,
  Modal,
  Paper,
  Select,
  SimpleGrid,
  Stack,
  Text,
  TextInput,
  Title,
  Alert,
} from '@mantine/core';
import { useClipboard, useDebouncedValue } from '@mantine/hooks';
import { notifications } from '@mantine/notifications';
import { IconSearch, IconStar, IconStarFilled, IconDots } from '@tabler/icons-react';
import useSWR from 'swr';
import { type Photo, type GalleryResult, categories, signs, ratio } from '@/lib/gallery';
import { copyRustImage } from '@/lib/client/copyRustImage';
import { formatRootUrl } from '@/lib/url';
import { RESIL_MAX_FILE_BYTES } from '@/lib/resil-upload-limits';
import { endpoint, useAlbums, refresh, request, failure } from '@/components/AlbumSharing';
import { useTitle } from '@/lib/client/hooks/useTitle';
const aspects = [...new Set(signs.map((s) => ratio(s.w, s.h)))];
const empty = {
  q: '',
  category: '',
  sign: '',
  aspect: '',
  creator: '',
  folder: '',
  sort: 'Newest',
  group: 'images',
  page: 0,
};
export function Component() {
  const location = useLocation();
  const mode = location.pathname.endsWith('/favorites')
    ? 'favorites'
    : location.pathname.endsWith('/organize')
      ? 'mine'
      : 'explore';
  return (
    <Gallery
      key={location.key}
      mode={mode}
      initial={new URLSearchParams(location.search).get('folder') || ''}
    />
  );
}
function Gallery({ mode, initial }: { mode: string; initial: string }) {
  const mine = mode === 'mine';
  const [review, setReview] = useState(false);
  const title = review
    ? 'Reported images'
    : mine
      ? 'Organize images'
      : mode === 'favorites'
        ? 'Community favorites'
        : 'Explore';
  useTitle(title);
  const [p, set] = useState({ ...empty, folder: initial });
  const [selected, select] = useState<string[]>([]),
    [target, moveTo] = useState(''),
    [busy, wait] = useState(false);
  const [active, open] = useState<Photo | null>(null);
  const [term] = useDebouncedValue(p.q, 250);
  const clip = useClipboard(),
    navigate = useNavigate();
  const timer = useRef<number | undefined>(undefined);
  const { data: albums = [] } = useAlbums(mine);
  const params = new URLSearchParams({
    view: review ? 'reports' : mode,
    ...p,
    page: String(p.page),
    q: term,
  });
  for (const key of Array.from(params.keys())) if (!params.get(key)) params.delete(key);
  const { data, error, isLoading } = useSWR<GalleryResult>(endpoint + '?' + params, {
    shouldRetryOnError: false,
  });
  const items = error ? [] : data?.items || [];
  const grouped = p.group === 'folders';
  function change(patch: Partial<typeof empty>) {
    select([]);
    open(null);
    set((prev) => ({ ...prev, page: 0, ...patch }));
  }
  function toggle(id: string) {
    select((prev) => (prev.includes(id) ? prev.filter((x) => x !== id) : [...prev, id]));
  }
  async function run(fn: () => Promise<unknown>, message = '') {
    if (busy) return;
    wait(true);
    try {
      await fn();
      open(null);
      select([]);
      await refresh();
      if (message) notifications.show({ message, color: 'green' });
    } catch (e) {
      failure(e);
    } finally {
      wait(false);
    }
  }
  function act(body: unknown, message = '') {
    void run(() => request(endpoint, body), message);
  }
  function move(ids: string[], folder: string) {
    const to = albums.find((a) => a.id === folder);
    if (!to || !ids.length) return;
    if (
      to.visibility !== 'Personal' &&
      !confirm(
        'Move ' +
          ids.length +
          ' image(s) into ' +
          to.name +
          ' (' +
          to.visibility +
          ')? Anyone with the link can see them.' +
          (to.visibility === 'Public' ? ' They will also appear in Explore.' : ''),
      )
    )
      return;
    void run(
      () => request('/api/user/files/transaction', { files: ids, folder }, 'PATCH'),
      'Moved to ' + to.name,
    );
  }
  async function download() {
    const response = await request(endpoint + '-export', { ids: selected });
    const url = URL.createObjectURL(await response.blob());
    const a = document.createElement('a');
    a.href = url;
    a.download = 'images.zip';
    a.click();
    setTimeout(() => URL.revokeObjectURL(url), 30000);
  }
  function copy(f: Photo) {
    return ['image/png', 'image/jpeg'].includes(f.type) && Number(f.size) <= RESIL_MAX_FILE_BYTES ? (
      <Button size='xs' onClick={() => copyRustImage(f.name, clip)}>
        Copy /sil
      </Button>
    ) : (
      <Badge color='gray'>Needs conversion</Badge>
    );
  }
  function inspect(f: Photo) {
    if (grouped) {
      change({ ...empty, folder: f.folder! });
      return;
    }
    open(f);
  }
  const options = albums.map((a) => ({ value: a.id, label: a.name + ' · ' + a.visibility }));
  const [dimensions, setDimensions] = useState<{ id: string; w: number; h: number }>();
  const match =
    signs.find((s) => s.name === active?.variant) ?? (dimensions?.id === active?.id ? dimensions : undefined);
  const info = active && (
    <>
      <Text fw={600} lineClamp={2}>
        {active.title}
      </Text>
      <Text c='dimmed' size='sm'>
        {active.creator} · {active.album || 'My Images'}
      </Text>
    </>
  );
  return (
    <Stack gap='md'>
      <Group justify='space-between'>
        <div>
          <Title order={1}>{title}</Title>
          <Text c='dimmed' size='sm'>
            {mine
              ? 'Select images or drag them onto a folder.'
              : review
                ? 'Hiding removes an image from Explore and community favorites. Direct links still work.'
                : 'Rust Empires artwork shared by members'}
          </Text>
        </div>
        <Group gap='xs'>
          {data?.admin && !mine && (
            <Button
              variant='light'
              onClick={() => {
                setReview(!review);
                change(empty);
              }}
            >
              {review ? 'Back' : 'Review reports'}
            </Button>
          )}
          <Button
            component={Link}
            variant='light'
            to={
              mine ? '/dashboard/files' : mode === 'explore' ? '/dashboard/favorites' : '/dashboard/explore'
            }
          >
            {mine ? 'My Images' : mode === 'explore' ? 'Favorites' : 'Explore'}
          </Button>
        </Group>
      </Group>
      <Paper withBorder p='sm'>
        <Stack gap='sm'>
          <Group>
            <TextInput
              style={{ flex: '1 1 230px' }}
              maxLength={128}
              aria-label='Search images'
              leftSection={<IconSearch size={17} />}
              placeholder='Search images, tags, creators or folders'
              value={p.q}
              onChange={(e) => change({ q: e.currentTarget.value })}
            />
            {!review && !mine && (
              <Button
                variant='light'
                onClick={() => change({ group: grouped ? 'images' : 'folders', folder: '' })}
              >
                {grouped ? 'Show images' : 'Browse folders'}
              </Button>
            )}
            <Button variant='subtle' onClick={() => change(empty)}>
              Reset
            </Button>
          </Group>
          <SimpleGrid cols={{ base: 2, md: 4 }}>
            {mine ? (
              <Select
                searchable
                clearable
                aria-label='Folder'
                placeholder='All folders'
                data={options}
                value={p.folder || null}
                onChange={(v) => change({ folder: v || '' })}
              />
            ) : (
              <Select
                clearable
                aria-label='Category'
                placeholder='Category'
                data={[...categories]}
                value={p.category || null}
                onChange={(v) => change({ category: v || '' })}
              />
            )}
            <Select
              clearable
              searchable
              aria-label='Sign type'
              placeholder='Sign type'
              data={signs.map((s) => s.name)}
              value={p.sign || null}
              onChange={(v) => change({ sign: v || '' })}
            />
            <Select
              clearable
              aria-label='Aspect ratio'
              placeholder='Sign ratio'
              data={aspects}
              value={p.aspect || null}
              onChange={(v) => change({ aspect: v || '' })}
            />
            <Select
              aria-label='Sort'
              data={['Newest', 'Popular', 'Most favorited']}
              allowDeselect={false}
              value={p.sort}
              onChange={(v) => change({ sort: v! })}
            />
          </SimpleGrid>
          {p.creator && (
            <Button variant='subtle' onClick={() => change({ creator: '' })}>
              {p.creator} ×
            </Button>
          )}
          {p.folder && !mine && (
            <Group>
              <Button variant='subtle' onClick={() => change({ folder: '', group: 'folders' })}>
                {items[0]?.album || 'Folder'} ×
              </Button>
              {items.length > 0 && (
                <Button
                  variant='light'
                  onClick={() => clip.copy(window.location.origin + '/folder/' + p.folder)}
                >
                  {clip.copied ? 'Copied' : 'Copy folder link'}
                </Button>
              )}
            </Group>
          )}
        </Stack>
      </Paper>
      {mine && (
        <>
          <Group gap='xs' style={{ maxHeight: 125, overflowY: 'auto' }}>
            {albums.map((a) => (
              <Button
                key={a.id}
                variant={p.folder === a.id ? 'filled' : 'light'}
                size='xs'
                onClick={() => change({ folder: a.id })}
                onDragOver={(e) => e.preventDefault()}
                onDrop={(e) => {
                  e.preventDefault();
                  const id = e.dataTransfer.getData('application/x-resil');
                  if (items.some((i) => i.id === id)) move(selected.includes(id) ? selected : [id], a.id);
                }}
              >
                {a.name} · {a.visibility}
              </Button>
            ))}
            <Button component={Link} to='/dashboard/folders' size='xs' variant='subtle'>
              Manage folders
            </Button>
          </Group>
          <Group gap='xs'>
            <Checkbox
              label={selected.length + ' selected'}
              disabled={!items.length}
              checked={!!items.length && selected.length === items.length}
              indeterminate={!!selected.length && selected.length < items.length}
              onChange={() => select(selected.length === items.length ? [] : items.map((f) => f.id))}
            />
            <Select
              placeholder='Move to…'
              aria-label='Destination folder'
              searchable
              data={options}
              value={target || null}
              onChange={(v) => moveTo(v || '')}
            />
            <Button disabled={!target || !selected.length || busy} onClick={() => move(selected, target)}>
              Move
            </Button>
            <Button variant='light' disabled={!selected.length || busy} onClick={() => void run(download)}>
              Download ZIP
            </Button>
            <Button
              color='red'
              variant='subtle'
              disabled={!selected.length || busy}
              onClick={() => {
                if (
                  confirm(
                    'Permanently delete ' +
                      selected.length +
                      ' selected images? Their /sil links will stop working.',
                  )
                )
                  void run(
                    () =>
                      request(
                        '/api/user/files/transaction',
                        { files: selected, delete_datasourceFiles: true },
                        'DELETE',
                      ),
                    'Images deleted',
                  );
              }}
            >
              Delete
            </Button>
          </Group>
        </>
      )}
      {error ? (
        <Alert color='red'>
          {error.message || 'Cannot load images. Check your membership and try again.'}
        </Alert>
      ) : isLoading ? (
        <Loader />
      ) : !items.length ? (
        <Paper withBorder p='xl'>
          <Text fw={600}>
            {review
              ? 'No reports to review'
              : mode === 'favorites'
                ? 'No matching favorites'
                : 'No matching images'}
          </Text>
          <Text c='dimmed'>
            {mode === 'favorites'
              ? 'Tap the star on an Explore image to save it here.'
              : mine
                ? 'Try another folder or clear your search.'
                : 'Clear filters or publish a folder from My Folders.'}
          </Text>
        </Paper>
      ) : null}
      <SimpleGrid cols={{ base: 1, xs: 2, md: 3, xl: 4 }}>
        {items.map((f) => (
          <Card
            key={f.id}
            withBorder
            p='sm'
            draggable={mine}
            onDragStart={(e) => {
              clearTimeout(timer.current);
              e.dataTransfer.setData('application/x-resil', f.id);
            }}
            onContextMenu={(e) => {
              e.preventDefault();
              open(f);
            }}
            onTouchStart={() => {
              timer.current = window.setTimeout(() => open(f), 550);
            }}
            onTouchMove={() => clearTimeout(timer.current)}
            onTouchEnd={() => clearTimeout(timer.current)}
            onTouchCancel={() => clearTimeout(timer.current)}
          >
            <button
              style={{
                border: 0,
                padding: 0,
                background: 'var(--mantine-color-default-hover)',
                cursor: 'pointer',
                borderRadius: 6,
              }}
              onClick={() => inspect(f)}
            >
              <img
                draggable={false}
                loading='lazy'
                style={{ display: 'block', width: '100%', height: 176, objectFit: 'contain' }}
                src={formatRootUrl('/raw', f.name)}
                alt={f.title}
              />
            </button>
            <Group justify='space-between' wrap='nowrap' mt='xs'>
              <Text fw={600} truncate>
                {grouped ? f.album : f.title}
              </Text>
              {mine ? (
                <Checkbox
                  checked={selected.includes(f.id)}
                  aria-label={'Select ' + f.title}
                  onChange={() => toggle(f.id)}
                />
              ) : (
                !grouped && (
                  <Button
                    variant='subtle'
                    size='compact-sm'
                    aria-label={f.starred ? 'Remove favorite' : 'Save favorite'}
                    color={f.starred ? 'yellow' : 'gray'}
                    onClick={() => act({ action: 'star', id: f.id, value: !f.starred })}
                  >
                    {f.starred ? <IconStarFilled size={16} /> : <IconStar size={16} />} {f.stars}
                  </Button>
                )
              )}
            </Group>
            <Text size='sm' c='dimmed' truncate>
              {f.creator} · {grouped ? f.count + ' images' : f.variant || f.album || 'Original'}
            </Text>
            {review && (
              <Text size='sm' c='orange'>
                {f.hidden ? 'Hidden' : f.reports?.length + ' reports'}
              </Text>
            )}
            <Group mt='sm' justify='space-between'>
              {grouped ? (
                <Button variant='light' onClick={() => inspect(f)}>
                  Open folder
                </Button>
              ) : (
                <>
                  {copy(f)}
                  <Button variant='subtle' aria-label='Image actions' onClick={() => open(f)}>
                    <IconDots size={18} />
                  </Button>
                </>
              )}
            </Group>
          </Card>
        ))}
      </SimpleGrid>
      {(p.page > 0 || data?.more) && (
        <Group justify='center'>
          <Button disabled={!p.page} onClick={() => change({ page: p.page - 1 })}>
            Previous
          </Button>
          Page {p.page + 1}
          <Button disabled={!data?.more} onClick={() => change({ page: p.page + 1 })}>
            Next
          </Button>
        </Group>
      )}
      <Modal opened={!!active} onClose={() => open(null)} title='Image details' centered>
        {active && (
          <Stack>
            <img
              style={{ maxHeight: '35vh', objectFit: 'contain' }}
              src={formatRootUrl('/raw', active.name)}
              alt={active.title}
              onLoad={(e) =>
                setDimensions({
                  id: active.id,
                  w: e.currentTarget.naturalWidth,
                  h: e.currentTarget.naturalHeight,
                })
              }
            />
            {info}
            <Group>
              {active.tags.map((t) => (
                <Badge key={t}>{t}</Badge>
              ))}
            </Group>
            <Text size='sm'>
              {match
                ? 'Same proportions · ' +
                  (signs
                    .filter((s) => Math.abs((s.w * match.h) / (match.w * s.h) - 1) < 0.01)
                    .map((s) => s.name)
                    .join(', ') || 'No matching preset')
                : 'No saved sign preset'}
            </Text>
            <Group>
              {copy(active)}
              {(mine || active.reuse) && (
                <Button
                  variant='light'
                  onClick={() =>
                    navigate('/dashboard/upload/file?purpose=sign', {
                      state: {
                        signSource: {
                          id: mine ? active.id : crypto.randomUUID(),
                          name: active.name,
                          originalName: active.title,
                          folderId: mine ? active.folder : null,
                        },
                      },
                    })
                  }
                >
                  Use on another sign
                </Button>
              )}
              {mine ? (
                <>
                  <Button
                    onClick={() => {
                      toggle(active.id);
                      open(null);
                    }}
                  >
                    {selected.includes(active.id) ? 'Deselect' : 'Select for bulk actions'}
                  </Button>
                  {active.folder && (
                    <Button
                      variant='light'
                      onClick={() =>
                        act({ action: 'cover', id: active.folder, image: active.id }, 'Folder cover updated')
                      }
                    >
                      Set folder cover
                    </Button>
                  )}
                </>
              ) : (
                <>
                  <Button variant='light' onClick={() => change({ ...empty, folder: active.folder! })}>
                    Open folder
                  </Button>
                  <Button
                    variant='light'
                    onClick={() => change({ ...empty, creator: active.creator, group: 'folders' })}
                  >
                    More by {active.creator}
                  </Button>
                  {!review && (
                    <Button
                      variant='subtle'
                      color='red'
                      onClick={() => {
                        const reason = prompt(
                          'Why are you reporting this image? (300 characters maximum)',
                        )?.trim();
                        if (reason)
                          act({ action: 'report', id: active.id, reason }, 'Report sent for review');
                      }}
                    >
                      Report
                    </Button>
                  )}
                </>
              )}
            </Group>
            {review && (
              <>
                {active.reports?.map((r, i) => (
                  <Text key={i}>{r}</Text>
                ))}
                <Group>
                  {!active.hidden && (
                    <Button
                      color='red'
                      onClick={() => act({ action: 'moderate', id: active.id, hide: true })}
                    >
                      Hide from Explore
                    </Button>
                  )}
                  <Button onClick={() => act({ action: 'moderate', id: active.id, hide: false })}>
                    {active.hidden ? 'Restore' : 'Dismiss reports'}
                  </Button>
                </Group>
              </>
            )}
          </Stack>
        )}
      </Modal>
    </Stack>
  );
}
