import { rotateImage } from '@/lib/client/upload/rotate';
import { IconRotateClockwise, IconRotate } from '@tabler/icons-react';
import { Sharing, useAlbums } from '@/components/AlbumSharing';
import useLogin from '@/lib/client/hooks/useLogin';
import { suggestImageName, type ImageOrganization } from '@/lib/image-organization';
import { formatRootUrl } from '@/lib/url';
import { useFolders } from '@/lib/client/hooks/useFolders';
import type { Folder } from '@/lib/db/models/folder';
import { fetchApi } from '@/lib/fetchApi';
import { buildFolderHierarchy } from '@/lib/folderHierarchy';
import { useDebouncedValue } from '@mantine/hooks';
import { formatResilFileLimit } from '@/lib/resil-upload-limits';
import { useConfig } from '@/components/ConfigProvider';
import SafeTrans from '@/components/SafeTrans';
import { useFileUpload } from '@/components/upload/FileUploadProvider';
import { bytes } from '@/lib/bytes';
import { getPastedContent } from '@/lib/client/upload/paste';
import { humanizeDuration } from '@/lib/relativeTime';
import {
  Alert,
  Anchor,
  Select,
  Stack,
  Button,
  Collapse,
  Container,
  Grid,
  Group,
  Kbd,
  Image,
  NumberInput,
  SimpleGrid,
  Slider,
  Switch,
  Paper,
  Progress,
  Popover,
  UnstyledButton,
  Radio,
  Text,
  Title,
  Tooltip,
  TextInput,
  rem,
  useMantineTheme,
} from '@mantine/core';
import { Dropzone } from '@mantine/dropzone';
import { useColorScheme } from '@mantine/hooks';
import { showNotification } from '@mantine/notifications';
import { IconFiles, IconTrashFilled, IconUpload, IconX } from '@tabler/icons-react';
import { useEffect, useMemo, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Link, useLocation } from 'react-router-dom';
import {
  defaultSignAdjustments,
  fitImageToUploadLimit,
  getSignPreset,
  isNeonSign,
  makeSignCopy,
  signOptions,
  type SignPreset,
} from '@/lib/client/upload/rust-sign';
import DropzoneFile from './DropzoneFile';
import SignReadability from './SignReadability';
type Turns = ReadonlyMap<File, { turns: number; image: File }>;
type UploadVersion = 'both' | 'original' | 'sign';
type SignCopy = Awaited<ReturnType<typeof makeSignCopy>>;

const initialVisible = 24;
const customSize = 'Custom size';
const uploadOptions = [...signOptions, { value: customSize, label: customSize }];
const maxCustomDimension = 2048;

type SignPreview = {
  rotations: Turns;
  files: File[];
  preset: SignPreset;
  limit: number;
  pairs: { original: File; copy: SignCopy }[];
};

function PreviewBitmap({
  file,
  height,
  actualSize,
}: {
  file: File;
  height: number | string;
  actualSize?: boolean;
}) {
  const imageRef = useRef<HTMLImageElement>(null);

  useEffect(() => {
    const image = imageRef.current;
    if (!image) return;
    const preview = URL.createObjectURL(file);
    image.src = preview;
    return () => URL.revokeObjectURL(preview);
  }, [file]);

  return (
    <Image
      ref={imageRef}
      alt={file.name}
      fit='contain'
      h={actualSize ? 'auto' : height}
      w={actualSize ? 'auto' : '100%'}
      style={actualSize ? { maxWidth: 'none' } : undefined}
    />
  );
}

function PreviewImage({
  file,
  label,
  actualSize,
  magnify,
}: {
  file: File;
  label: string;
  actualSize?: boolean;
  magnify?: boolean;
}) {
  const [opened, setOpened] = useState(false);
  const bitmap = <PreviewBitmap file={file} height={260} actualSize={actualSize} />;

  return (
    <Stack gap='xs'>
      <Group justify='space-between' gap='xs'>
        <Text size='sm' fw={600}>
          {label}
        </Text>
        {magnify && (
          <Text size='xs' c='dimmed'>
            Hover or tap to enlarge
          </Text>
        )}
      </Group>
      <div>
        {magnify ? (
          <Popover
            opened={opened}
            onChange={setOpened}
            position='top'
            width='min(640px, calc(100vw - 2rem))'
            withArrow
            shadow='lg'
            withinPortal={false}
          >
            <Popover.Target>
              <UnstyledButton
                w={actualSize ? undefined : '100%'}
                style={{
                  cursor: 'zoom-in',
                  maxWidth: '100%',
                  ...(actualSize && { overflow: 'auto', maxHeight: 320 }),
                }}
                aria-label='Enlarge sign copy'
                onPointerEnter={(event) => {
                  if (event.pointerType === 'mouse') setOpened(true);
                }}
                onPointerLeave={(event) => {
                  if (event.pointerType === 'mouse') setOpened(false);
                }}
                onClick={() => setOpened(true)}
              >
                {bitmap}
              </UnstyledButton>
            </Popover.Target>
            <Popover.Dropdown p='xs'>
              <PreviewBitmap file={file} height='min(55vh, 440px)' />
            </Popover.Dropdown>
          </Popover>
        ) : (
          bitmap
        )}
      </div>
      <Text size='xs' c='dimmed' style={{ overflowWrap: 'anywhere' }}>
        {file.name} · {bytes(file.size)}
      </Text>
    </Stack>
  );
}

export default function UploadFile({ title, folder }: { title?: string; folder?: string }) {
  const { t } = useTranslation('upload');
  const theme = useMantineTheme();
  const colorScheme = useColorScheme();
  const config = useConfig();
  const { files, setFiles, progress, loading, upload } = useFileUpload();
  const { data: folders, error: foldersError, mutate: refreshFolders } = useFolders(undefined, !folder);
  const location = useLocation();
  const edit = (
    location.state as {
      signSource?: {
        id: string;
        name: string;
        originalName?: string | null;
        folderId?: string | null;
        organization?: ImageOrganization | null;
      };
    } | null
  )?.signSource;
  const [editSource, setEditSource] = useState<File>();
  const [displayNames, setDisplayNames] = useState<ReadonlyMap<File, string>>(new Map());
  const groupIds = useRef(new WeakMap<File, string>());
  const { user } = useLogin();
  const pref = 'resil.upload.' + user?.id;
  const { data: albums, mutate: reloadAlbums } = useAlbums(!folder);
  const requested = new URLSearchParams(location.search).get('folder');
  const [choice, setDestination] = useState<string | null>(edit ? (edit.folderId ?? 'root') : requested);
  const remembered = localStorage.getItem(pref + '.folder');
  const destination =
    choice ?? albums?.find((a) => a.id === remembered && a.visibility === 'Personal')?.id ?? 'root';
  const chosen = albums?.find((a) => a.id === destination);
  const [creatingFolder, setCreatingFolder] = useState(false);
  const [savingFolder, setSavingFolder] = useState(false);
  const [folderName, setFolderName] = useState('');
  const [folderError, setFolderError] = useState('');
  const folderOptions = buildFolderHierarchy(folders ?? []).map(({ id, path }) => ({
    value: id,
    label: path,
  }));
  const destinationId = folder ?? (destination === 'root' ? undefined : destination);
  const signMode = Boolean(edit) || new URLSearchParams(location.search).get('purpose') === 'sign';
  const [sign, setSign] = useState<string | null>(() =>
    folder ? null : (getSignPreset(localStorage.getItem(pref + '.sign'))?.[0] ?? null),
  );
  const [width, setWidth] = useState<number | string>('');
  const [height, setHeight] = useState<number | string>('');
  const preset = useMemo<SignPreset | undefined>(() => {
    if (!signMode) return undefined;
    if (sign !== customSize) return getSignPreset(sign);
    if (
      typeof width === 'number' &&
      typeof height === 'number' &&
      Number.isInteger(width) &&
      Number.isInteger(height) &&
      width >= 1 &&
      height >= 1 &&
      width <= maxCustomDimension &&
      height <= maxCustomDimension
    ) {
      return [customSize, width, height];
    }
  }, [signMode, sign, width, height]);
  function rememberDestination() {
    if (folder || !user) return;
    localStorage.setItem(pref + '.folder', chosen?.visibility === 'Personal' ? destination : 'root');
    if (signMode && sign && sign !== customSize) localStorage.setItem(pref + '.sign', sign);
  }
  async function confirmSharing() {
    if (folder || destination === 'root') return true;
    const current = (await reloadAlbums())?.find((a) => a.id === destination);
    if (!current) {
      setError('Select an available folder first.');
      return false;
    }
    return (
      current.visibility === 'Personal' ||
      confirm(
        'Upload to ' +
          current.name +
          ' (' +
          current.visibility +
          ')? Anyone with the folder link can view these files.' +
          (current.visibility === 'Public' ? ' Eligible images and tags will appear in Explore.' : ''),
      )
    );
  }
  const [preparing, setPreparing] = useState(false);
  const [error, setError] = useState('');
  const limit = config ? bytes(config.files.maxFileSize) : 0;
  const [rotations, setRotations] = useState<Turns>(new Map());
  async function turn(file: File, delta: number) {
    if (busy) return;
    const turns = ((rotations.get(file)?.turns ?? 0) + delta + 4) % 4;
    setPreparing(true);
    try {
      const image = await rotateImage(file, turns);
      const next = new Map(rotations);
      if (turns) next.set(file, { turns, image });
      else next.delete(file);
      setRotations(next);
      setPreviewUploadError('');
    } catch (e) {
      showNotification({ color: 'red', message: e instanceof Error ? e.message : 'Rotation failed.' });
    } finally {
      setPreparing(false);
    }
  }
  if (rotations.size && [...rotations.keys()].some((file) => !files.includes(file))) {
    setRotations(new Map([...rotations].filter(([file]) => files.includes(file))));
  }
  const [generated, setGenerated] = useState<SignPreview>();
  const [generationError, setGenerationError] = useState<{
    rotations: Turns;
    files: File[];
    preset: SignPreset;
    limit: number;
    message: string;
  }>();
  const preview =
    generated?.rotations === rotations &&
    generated.files === files &&
    generated.preset === preset &&
    generated.limit === limit
      ? generated
      : undefined;
  const previewError =
    generationError?.rotations === rotations &&
    generationError.files === files &&
    generationError.preset === preset &&
    generationError.limit === limit
      ? generationError.message
      : undefined;
  const generating = !!preset && limit > 0 && files.length > 0 && !preview && !previewError;
  const [uploadVersion, setUploadVersion] = useState<UploadVersion>('sign');
  const [previewUploadError, setPreviewUploadError] = useState('');
  const [showAdjustments, setShowAdjustments] = useState(false);
  const [adjustments, setAdjustments] = useState(defaultSignAdjustments);
  const [debouncedAdjustments] = useDebouncedValue(adjustments, 150);
  const [adjusted, setAdjusted] = useState<{
    preview: NonNullable<typeof preview>;
    adjustments: typeof defaultSignAdjustments;
    copies?: SignCopy[];
    error?: string;
  } | null>(null);
  const [actualSize, setActualSize] = useState(false);
  const currentAdjustment =
    adjusted?.preview === preview && adjusted?.adjustments === adjustments ? adjusted : null;
  const adjusting = adjustments !== defaultSignAdjustments && !currentAdjustment;
  const busy = loading || preparing;
  const [visibleCount, setVisibleCount] = useState(initialVisible);

  const isMac = typeof navigator !== 'undefined' && navigator.userAgent.includes('Macintosh');

  const visibleFiles = files.slice(0, visibleCount);
  const hiddenFiles = Math.max(0, files.length - visibleFiles.length);

  const aggSize = files.reduce((acc, file) => acc + file.size, 0);

  useEffect(() => {
    if (!edit) return;
    const controller = new AbortController();
    let source: File | undefined;
    async function loadSource() {
      if (!edit) return;
      try {
        const response = await fetch(formatRootUrl('/raw', edit.name), { signal: controller.signal });
        if (!response.ok) throw new Error('Could not open the saved image.');
        const blob = await response.blob();
        if (controller.signal.aborted) return;
        if (!blob.type.startsWith('image/')) throw new Error('The saved file is no longer an image.');
        const file = new File([blob], edit.originalName || edit.name, { type: blob.type });
        source = file;
        setEditSource(file);
        setDestination(edit.folderId ?? 'root');
        setFiles((previous) => [file, ...previous]);
      } catch (error) {
        if (!controller.signal.aborted)
          setError(error instanceof Error ? error.message : 'Could not open the saved image.');
      }
    }
    void loadSource();
    return () => {
      controller.abort();
      if (source) setFiles((previous) => previous.filter((file) => file !== source));
    };
  }, [edit, setFiles]);

  function organizationFor(file: File, variant: string | null): ImageOrganization {
    if (edit && file === editSource) {
      const sourceName = edit.organization?.sourceName ?? file.name;
      return {
        groupId: edit.organization?.groupId ?? edit.id,
        displayName: edit.organization?.displayName ?? suggestImageName(sourceName),
        sourceName,
        variant,
      };
    }
    let groupId = groupIds.current.get(file);
    if (!groupId) {
      groupId = crypto.randomUUID();
      groupIds.current.set(file, groupId);
    }
    return {
      groupId,
      displayName: displayNames.get(file)?.trim() || suggestImageName(file.name),
      sourceName: file.name.slice(0, 512),
      variant,
    };
  }

  async function uploadSelection() {
    if (!config || busy || creatingFolder || !files.length) return;
    setPreparing(true);
    setError('');
    try {
      const replacements = new Map<File, File>();
      const organization = new Map<File, ImageOrganization>();
      const batch: File[] = [];
      for (const file of files) {
        const input = rotations.get(file)?.image ?? file;
        const saved = await fitImageToUploadLimit(input, limit);
        if (saved !== file) replacements.set(file, saved);
        if (saved.type.startsWith('image/')) organization.set(saved, organizationFor(file, null));
        batch.push(saved);
      }
      if (batch.some((saved, i) => saved !== (rotations.get(files[i])?.image ?? files[i]))) {
        showNotification({ message: 'Large images were compressed to fit the upload limit.' });
      }
      if (!(await confirmSharing())) return;
      rememberDestination();
      await upload(
        batch,
        replacements,
        destinationId,
        undefined,
        organization.size ? organization : undefined,
      );
    } catch (error) {
      setError(error instanceof Error ? error.message : 'Could not prepare the upload.');
    } finally {
      setPreparing(false);
    }
  }

  useEffect(() => {
    if (busy || creatingFolder) return;
    const handlePaste = (event: ClipboardEvent) => {
      const pasted = getPastedContent(event)?.files.filter((file) => file.type.startsWith('image/')) ?? [];
      if (!pasted.length) return;

      event.preventDefault();
      setError('');
      setFiles((prev) => [...prev, ...pasted]);
      setVisibleCount(initialVisible);
      for (const file of pasted) {
        showNotification({
          message: t('file.notifications.pasted.message', { name: file.name }),
          color: 'blue',
        });
      }
    };

    document.addEventListener('paste', handlePaste);
    return () => document.removeEventListener('paste', handlePaste);
  }, [busy, creatingFolder, setFiles, t]);

  useEffect(() => {
    if (!preset || !files.length || !limit) return;
    let active = true;
    async function generate(selectedPreset: SignPreset) {
      try {
        const pairs: SignPreview['pairs'] = [];
        for (const original of files) {
          if (!active) return;
          pairs.push({
            original,
            copy: await makeSignCopy(rotations.get(original)?.image ?? original, selectedPreset, limit),
          });
        }
        if (active) setGenerated({ rotations, files, preset: selectedPreset, limit, pairs });
      } catch (error) {
        if (active) {
          setGenerationError({
            rotations,
            files,
            preset: selectedPreset,
            limit,
            message: error instanceof Error ? error.message : 'Could not prepare the sign preview.',
          });
        }
      }
    }
    void generate(preset);
    return () => {
      active = false;
    };
  }, [preset, files, limit, rotations]);

  useEffect(() => {
    if (!preview || debouncedAdjustments === defaultSignAdjustments) return;
    let active = true;
    async function render() {
      if (!preview) return;
      try {
        const copies: SignCopy[] = [];
        for (const { original } of preview.pairs) {
          if (!active) return;
          copies.push(
            await makeSignCopy(
              preview.rotations.get(original)?.image ?? original,
              preview.preset,
              preview.limit,
              debouncedAdjustments,
            ),
          );
        }
        if (active) setAdjusted({ preview, adjustments: debouncedAdjustments, copies });
      } catch (error) {
        if (active)
          setAdjusted({
            preview,
            adjustments: debouncedAdjustments,
            error: error instanceof Error ? error.message : 'Could not update the preview.',
          });
      }
    }
    void render();
    return () => {
      active = false;
    };
  }, [preview, debouncedAdjustments]);

  if (!config) return null;

  async function createFolder(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const name = folderName.trim();
    if (!name || savingFolder) return;
    setSavingFolder(true);
    setFolderError('');
    try {
      const { data, error } = await fetchApi<Folder>('/api/user/folders', 'POST', { name, isPublic: false });
      if (error || !data) throw new Error(error?.error ?? 'Could not create the folder.');
      await refreshFolders(
        (current) => [...(current ?? []).filter((folder) => folder.id !== data.id), data],
        { revalidate: false },
      );
      await reloadAlbums();
      setDestination(data.id);
      setCreatingFolder(false);
      setFolderName('');
    } catch (error) {
      setFolderError(error instanceof Error ? error.message : 'Could not create the folder.');
    } finally {
      setSavingFolder(false);
    }
  }

  const allSourcesSaved = preview?.pairs.every(({ original }) => original === editSource);
  const needsSignCopy = allSourcesSaved || uploadVersion !== 'original';

  async function uploadPreview(version: UploadVersion) {
    if (
      !preview ||
      busy ||
      creatingFolder ||
      (version !== 'original' && (adjusting || currentAdjustment?.error))
    )
      return;
    setPreparing(true);
    setPreviewUploadError('');
    try {
      const replacements = new Map<File, File>();
      const labels = new Map<File, string>();
      const signDimensions = new Map<File, string>();
      const organization = new Map<File, ImageOrganization>();
      const batch: File[] = [];

      for (const [index, { original, copy }] of preview.pairs.entries()) {
        const source =
          version !== 'sign' && original !== editSource
            ? await fitImageToUploadLimit(original, preview.limit)
            : undefined;
        const signCopy = version !== 'original' ? (currentAdjustment?.copies?.[index] ?? copy) : undefined;
        const signFile = signCopy?.file;
        const submitted = source ?? signFile;
        if (submitted) replacements.set(original, submitted);
        if (source) {
          batch.push(source);
          labels.set(source, source === original ? 'Original' : 'Compressed original');
          organization.set(source, organizationFor(original, null));
        }
        if (signFile && signCopy) {
          batch.push(signFile);
          labels.set(signFile, 'Sign-ready copy');
          signDimensions.set(signFile, `${signCopy.width} × ${signCopy.height}`);
          organization.set(signFile, organizationFor(original, preview.preset[0]));
        }
      }

      if (!(await confirmSharing())) return;
      rememberDestination();
      await upload(batch, replacements, destinationId, labels, organization, signDimensions);
    } catch (error) {
      setPreviewUploadError(error instanceof Error ? error.message : 'Could not prepare the upload.');
    } finally {
      setPreparing(false);
    }
  }

  return (
    <>
      <Container size={820} px={{ base: 0, sm: 'sm' }} py='sm'>
        <Group gap='sm'>
          <Title order={1}>{title ?? 'Upload'}</Title>

          {!folder && (
            <Button
              variant='outline'
              size='compact-sm'
              component={Link}
              to='/dashboard/files'
              leftSection={<IconFiles size='1rem' />}
            >
              {t('actions.goToFiles')}
            </Button>
          )}
        </Group>

        {!edit && !folder && (
          <Group grow my='sm' gap='xs'>
            {['Image', 'Rust sign'].map((label, index) => {
              const params = new URLSearchParams(location.search);
              if (index) params.set('purpose', 'sign');
              else params.delete('purpose');
              return (
                <Button
                  key={label}
                  component={Link}
                  to={{ pathname: location.pathname, search: params.toString() }}
                  variant={signMode === Boolean(index) ? 'filled' : 'light'}
                  aria-pressed={signMode === Boolean(index)}
                >
                  {label}
                </Button>
              );
            })}
          </Group>
        )}
        {signMode && (
          <Paper withBorder p='md' my='md'>
            <Stack gap='sm'>
              <Title order={2} size='h4'>
                1. What are you decorating?
              </Title>
              <Select
                aria-label='In-game item'
                placeholder='Choose a sign, frame, canvas, or custom size'
                data={uploadOptions}
                value={sign}
                onChange={(value) => {
                  setSign(value);
                  setAdjustments(defaultSignAdjustments);
                  setPreviewUploadError('');
                }}
                disabled={busy}
                searchable
              />
              {sign === customSize && (
                <Group grow align='flex-start'>
                  <NumberInput
                    label='Width (px)'
                    min={1}
                    max={maxCustomDimension}
                    allowDecimal={false}
                    value={width}
                    onChange={setWidth}
                    disabled={busy}
                  />
                  <NumberInput
                    label='Height (px)'
                    min={1}
                    max={maxCustomDimension}
                    allowDecimal={false}
                    value={height}
                    onChange={setHeight}
                    disabled={busy}
                  />
                </Group>
              )}
              <Anchor
                component={Link}
                to='/auth/image-guide'
                target='_blank'
                rel='noopener noreferrer'
                size='sm'
              >
                View sign dimensions
              </Anchor>
            </Stack>
          </Paper>
        )}

        {signMode && (
          <Title order={2} size='h4' mt='lg'>
            2. Upload and adjust
          </Title>
        )}
        {error && (
          <Alert color='red' role='alert' my='sm'>
            {error}
          </Alert>
        )}
        <Dropzone
          onDrop={(f) => {
            setError('');
            setFiles((prev) => [...f, ...prev]);
            setVisibleCount(initialVisible);
          }}
          accept={signMode ? ['image/*'] : undefined}
          onReject={signMode ? () => setError('Choose an image file for your Rust sign.') : undefined}
          my='sm'
          loading={busy}
          disabled={busy || creatingFolder}
          style={{ zIndex: 1 }}
        >
          <Group justify='center' gap='md' style={{ minHeight: rem(108), pointerEvents: 'none' }}>
            <Dropzone.Accept>
              <IconUpload
                size='2.2rem'
                stroke={1.5}
                color={theme.colors[theme.primaryColor][colorScheme === 'dark' ? 4 : 6]}
              />
            </Dropzone.Accept>
            <Dropzone.Reject>
              <IconX size='2.2rem' stroke={1.5} color={theme.colors.red[colorScheme === 'dark' ? 4 : 6]} />
            </Dropzone.Reject>
            <Dropzone.Idle>
              <IconFiles size='2.2rem' stroke={1.5} />
            </Dropzone.Idle>

            <div>
              <Text size='md' fw={600} inline>
                {signMode ? 'Drop your image here or browse' : t('file.dropzone.title')}
              </Text>
              <Text size='sm' inline mt='xs'>
                <SafeTrans
                  t={t}
                  i18nKey='file.dropzone.paste'
                  values={{ mod: isMac ? '⌘' : 'Ctrl' }}
                  components={{ kbd: <Kbd size='xs' /> }}
                />
              </Text>
              {!signMode && (
                <Text size='xs' c='dimmed' mt={7}>
                  Large images are resized to fit the {formatResilFileLimit(limit, bytes(limit))} upload
                  limit.
                </Text>
              )}
            </div>
          </Group>
        </Dropzone>
        <Collapse expanded={progress.percent > 0 && progress.percent < 100}>
          {progress.percent > 0 && progress.percent < 100 && (
            <Progress.Root my='sm' size='xl'>
              <Progress.Section value={progress.percent} animated>
                <Progress.Label>{Math.floor(progress.percent)}%</Progress.Label>
              </Progress.Section>
            </Progress.Root>
          )}
        </Collapse>

        <Collapse expanded={progress.speed > 0 && progress.remaining > 0}>
          <Paper withBorder p='xs'>
            <Text ta='center' size='sm'>
              {t('file.progress.speed', {
                speed: bytes(progress.speed),
                remaining: humanizeDuration(progress.remaining),
              })}
            </Text>
          </Paper>
        </Collapse>

        <Collapse expanded={progress.percent === 100}>
          <Paper withBorder p='xs'>
            <Text ta='center' size='sm' c='yellow' fw={500}>
              {t('file.progress.finalizing')}
            </Text>
          </Paper>
        </Collapse>

        <Grid grow my='sm'>
          {visibleFiles.map((file, i) => (
            <Grid.Col span={{ base: 12, xs: 6, md: 4 }} key={i}>
              {['image/png', 'image/jpeg', 'image/webp', 'image/avif', 'image/bmp'].includes(file.type) ? (
                <Paper withBorder p='xs'>
                  <Stack gap='xs'>
                    <Group wrap='nowrap' justify='space-between'>
                      <Text size='xs' truncate title={file.name}>
                        {file.name}
                      </Text>
                      <Button
                        size='compact-xs'
                        variant='subtle'
                        color='red'
                        aria-label={'Remove ' + file.name}
                        disabled={busy}
                        onClick={() => setFiles((prev) => prev.filter((_, j) => j !== i))}
                      >
                        <IconX size={16} />
                      </Button>
                    </Group>
                    <PreviewBitmap file={rotations.get(file)?.image ?? file} height={132} />
                    <Group grow gap={4}>
                      <Button
                        disabled={busy}
                        variant='light'
                        size='xs'
                        px={4}
                        aria-label={'Rotate ' + file.name + ' left 90°'}
                        onClick={() => turn(file, -1)}
                        leftSection={<IconRotate size={15} />}
                      >
                        90°
                      </Button>
                      <Button
                        disabled={busy || !rotations.has(file)}
                        variant='subtle'
                        size='xs'
                        px={2}
                        onClick={() => turn(file, 0 - (rotations.get(file)?.turns ?? 0))}
                      >
                        Reset
                      </Button>
                      <Button
                        disabled={busy}
                        variant='light'
                        size='xs'
                        px={4}
                        aria-label={'Rotate ' + file.name + ' right 90°'}
                        onClick={() => turn(file, 1)}
                        rightSection={<IconRotateClockwise size={15} />}
                      >
                        90°
                      </Button>
                    </Group>
                  </Stack>
                </Paper>
              ) : (
                <DropzoneFile
                  loading={busy}
                  file={file}
                  onDelete={() => setFiles((prev) => prev.filter((_, j) => i !== j))}
                />
              )}
            </Grid.Col>
          ))}
        </Grid>

        {rotations.size > 0 && (
          <Text size='sm' c='dimmed'>
            {signMode
              ? 'Rotation applies to the sign copy. The original keeps its orientation.'
              : 'Rotated images are saved as still PNGs and compressed if needed.'}
          </Text>
        )}
        {hiddenFiles > 0 && (
          <Group justify='center' gap='xs' my='xs'>
            <Text size='sm' c='dimmed'>
              {t('file.hidden', { count: hiddenFiles })}{' '}
            </Text>
            <Button
              size='compact-sm'
              variant='light'
              disabled={loading}
              onClick={() => setVisibleCount((prev) => Math.min(files.length, prev + initialVisible))}
            >
              {t('file.showMore')}
            </Button>
            <Tooltip label={t('file.showAllTooltip')} hidden={loading}>
              <Button
                size='compact-sm'
                variant='subtle'
                disabled={loading}
                onClick={() => setVisibleCount(files.length)}
              >
                {t('file.showAll')}
              </Button>
            </Tooltip>
          </Group>
        )}

        {signMode && generating && (
          <Text size='sm' component='output'>
            Preparing sign preview…
          </Text>
        )}
        {previewError && (
          <Alert color='red' role='alert'>
            {previewError}
          </Alert>
        )}
        {preview && (
          <Stack my='lg'>
            {preview.pairs.some(({ original }) => original === editSource) && (
              <Text size='sm'>Your original is already saved. You can add a new /sil-ready copy.</Text>
            )}
            {preview.pairs.length > 1 && <Text size='sm'>Adjustments apply to all sign copies.</Text>}
            {isNeonSign(preview.preset[0]) && (
              <Alert color='yellow' title='Neon sign brightness'>
                <Stack gap='xs'>
                  <Text size='sm'>
                    Neon signs can glow much brighter in Rust and wash out fine details. We recommend 50%
                    brightness for better readability.
                  </Text>
                  <Group gap='xs'>
                    <Button
                      size='sm'
                      color='yellow'
                      disabled={busy || adjustments.brightness === 50}
                      onClick={() => setAdjustments((previous) => ({ ...previous, brightness: 50 }))}
                    >
                      {adjustments.brightness === 50 ? '50% brightness applied' : 'Apply 50% brightness'}
                    </Button>
                    <Text size='sm' fw={600}>
                      Current: {adjustments.brightness}%
                    </Text>
                    {adjustments.brightness !== 100 && (
                      <Button
                        size='compact-xs'
                        variant='subtle'
                        disabled={busy}
                        onClick={() => setAdjustments((previous) => ({ ...previous, brightness: 100 }))}
                      >
                        Restore 100%
                      </Button>
                    )}
                  </Group>
                </Stack>
              </Alert>
            )}
            <Group gap='sm'>
              <Button
                size='compact-sm'
                variant='light'
                onClick={() => setShowAdjustments((show) => !show)}
                aria-expanded={showAdjustments}
              >
                {showAdjustments ? 'Hide advanced options' : 'Advanced options'}
              </Button>
            </Group>
            <Collapse expanded={showAdjustments}>
              <Stack gap='md'>
                <Group justify='space-between'>
                  <Switch
                    label='Show preview at actual pixel size'
                    checked={actualSize}
                    onChange={(event) => setActualSize(event.currentTarget.checked)}
                  />
                  <Button variant='subtle' size='xs' onClick={() => setAdjustments(defaultSignAdjustments)}>
                    Reset adjustments
                  </Button>
                </Group>
                <Switch
                  label='Preserve proportions'
                  description='Fit the entire image with margins when needed.'
                  checked={adjustments.preserveProportions}
                  onChange={(event) => {
                    const checked = event.currentTarget.checked;
                    setAdjustments((previous) => ({ ...previous, preserveProportions: checked }));
                  }}
                />
                <SimpleGrid cols={{ base: 1, sm: 2 }} spacing='lg'>
                  {(
                    [
                      ['zoom', 'Zoom', 50, 200],
                      ['x', 'Move left or right', -50, 50],
                      ['y', 'Move up or down', -50, 50],
                      ['sharpness', 'Sharpness', 0, 100],
                      ['contrast', 'Contrast', -30, 50],
                      ...(isNeonSign(preview.preset[0])
                        ? [['brightness', 'Brightness', 10, 100] as const]
                        : []),
                    ] as const
                  ).map(([key, label, min, max]) => (
                    <div key={key}>
                      <Group justify='space-between' gap='xs' mb={4}>
                        <Text size='sm' fw={600}>
                          {label} · {adjustments[key]}%
                        </Text>
                        <Button
                          variant='subtle'
                          size='compact-xs'
                          aria-label={`Reset ${label.toLowerCase()} to default`}
                          disabled={adjustments[key] === defaultSignAdjustments[key]}
                          onClick={() =>
                            setAdjustments((previous) => ({
                              ...previous,
                              [key]: defaultSignAdjustments[key],
                            }))
                          }
                        >
                          Reset to default
                        </Button>
                      </Group>
                      <Slider
                        aria-label={label}
                        min={min}
                        max={max}
                        value={adjustments[key]}
                        marks={key === 'brightness' ? [{ value: 50, label: 'Recommended · 50%' }] : undefined}
                        mb={key === 'brightness' ? 'md' : undefined}
                        label={(value) => `${value}%`}
                        onChange={(value) => setAdjustments((previous) => ({ ...previous, [key]: value }))}
                      />
                    </div>
                  ))}
                </SimpleGrid>
              </Stack>
            </Collapse>
            {currentAdjustment?.error && (
              <Alert color='red' role='alert'>
                {currentAdjustment.error}
              </Alert>
            )}
            {!adjusting &&
              preview.pairs.some(
                ({ copy }, index) => (currentAdjustment?.copies?.[index] ?? copy).clipped,
              ) && (
                <Alert color='yellow' title='Part of the image is outside the sign'>
                  <Button
                    size='compact-sm'
                    variant='light'
                    onClick={() =>
                      setAdjustments((previous) => ({
                        ...previous,
                        preserveProportions: true,
                        zoom: 100,
                        x: 0,
                        y: 0,
                      }))
                    }
                  >
                    Fit whole image
                  </Button>
                </Alert>
              )}
            {preview.pairs.map(({ original, copy }, index) => (
              <Paper key={index} withBorder p='sm'>
                <SimpleGrid cols={{ base: 1, sm: 2 }}>
                  <PreviewImage file={original} label='Original' />
                  <Stack gap='xs'>
                    <PreviewImage
                      file={(currentAdjustment?.copies?.[index] ?? copy).file}
                      label={`Sign preview · ${(currentAdjustment?.copies?.[index] ?? copy).width} × ${(currentAdjustment?.copies?.[index] ?? copy).height}`}
                      magnify
                      actualSize={actualSize}
                    />
                    {!adjusting && !currentAdjustment?.error && (
                      <SignReadability
                        original={rotations.get(original)?.image ?? original}
                        copy={(currentAdjustment?.copies?.[index] ?? copy).file}
                      />
                    )}
                  </Stack>
                </SimpleGrid>
                {original !== editSource && original.size > preview.limit && (
                  <Text size='sm' mt='xs' c='dimmed'>
                    If you upload the original, Resil will compress it to fit the upload limit.
                  </Text>
                )}
              </Paper>
            ))}
          </Stack>
        )}

        {!folder && (
          <Paper withBorder p='sm' my='sm'>
            <Stack gap='sm'>
              <Group align='flex-end' gap='sm'>
                <Select
                  label='Save to folder'
                  data={[{ value: 'root', label: 'My Images (no folder)' }, ...folderOptions]}
                  value={destination}
                  onChange={(value) => setDestination(value ?? 'root')}
                  allowDeselect={false}
                  searchable
                  disabled={busy || creatingFolder}
                  style={{ flex: '1 1 14rem' }}
                />
                {!creatingFolder && (
                  <Button variant='light' disabled={busy} onClick={() => setCreatingFolder(true)}>
                    New folder
                  </Button>
                )}
              </Group>
              {destinationId ? (
                <Sharing compact key={destinationId} id={destinationId} />
              ) : (
                <Text size='sm' c='dimmed'>
                  Personal · Direct image links work. Choose a folder to share by link or publish to Explore.
                </Text>
              )}
              {foldersError && (
                <Text size='sm' c='red'>
                  Could not load your folders.
                </Text>
              )}
              {creatingFolder && (
                <form onSubmit={createFolder}>
                  <Group align='flex-end' gap='sm'>
                    <TextInput
                      label='New folder name'
                      value={folderName}
                      onChange={(event) => setFolderName(event.currentTarget.value)}
                      error={folderError || undefined}
                      disabled={savingFolder}
                      required
                      style={{ flex: '1 1 14rem' }}
                    />
                    <Button type='submit' loading={savingFolder} disabled={!folderName.trim()}>
                      Create and select
                    </Button>
                    <Button
                      variant='subtle'
                      disabled={savingFolder}
                      onClick={() => {
                        setCreatingFolder(false);
                        setFolderName('');
                        setFolderError('');
                      }}
                    >
                      Cancel
                    </Button>
                  </Group>
                </form>
              )}
            </Stack>
          </Paper>
        )}

        {!folder && files.some((file) => file !== editSource && file.type.startsWith('image/')) && (
          <Paper withBorder p='sm' my='sm'>
            <Stack gap='xs'>
              <Text fw={600}>
                Name your images{' '}
                <Text component='span' size='sm' c='dimmed'>
                  (optional)
                </Text>
              </Text>
              {files
                .filter((file) => file !== editSource && file.type.startsWith('image/'))
                .map((file, index) => (
                  <TextInput
                    key={index}
                    label={file.name}
                    value={displayNames.get(file) ?? suggestImageName(file.name)}
                    maxLength={120}
                    disabled={busy}
                    onChange={(event) => {
                      const name = event.currentTarget.value;
                      setDisplayNames((current) => new Map(current).set(file, name));
                    }}
                  />
                ))}
            </Stack>
          </Paper>
        )}

        {preview && !allSourcesSaved && (
          <Radio.Group
            label='Save versions'
            value={uploadVersion}
            onChange={(value) => setUploadVersion(value as UploadVersion)}
          >
            <Group gap='sm' mt='xs'>
              <Radio value='sign' label='Sign copy' disabled={busy} />
              <Radio value='both' label='Sign copy and original' disabled={busy} />
              <Radio value='original' label='Original only' disabled={busy} />
            </Group>
          </Radio.Group>
        )}
        {previewUploadError && signMode && (
          <Alert color='red' role='alert'>
            {previewUploadError}
          </Alert>
        )}
        <Group justify='right' gap='sm' my='md'>
          <Button
            variant='outline'
            color='red'
            leftSection={<IconTrashFilled size='1rem' />}
            disabled={files.length === 0 || busy}
            onClick={() => {
              setFiles([]);
              setVisibleCount(initialVisible);
            }}
          >
            {t('actions.clearAll')}
          </Button>
          <Button
            variant='filled'
            leftSection={<IconUpload size='1rem' />}
            disabled={
              files.length === 0 ||
              creatingFolder ||
              busy ||
              (signMode && (!preview || (needsSignCopy && (adjusting || !!currentAdjustment?.error))))
            }
            loading={busy}
            onClick={() => {
              if (signMode) void uploadPreview(allSourcesSaved ? 'sign' : uploadVersion);
              else void uploadSelection();
            }}
          >
            {signMode
              ? needsSignCopy
                ? 'Save sign image'
                : 'Upload original'
              : t('actions.upload', { count: files.length, size: bytes(aggSize) })}
          </Button>
        </Group>
      </Container>
    </>
  );
}
