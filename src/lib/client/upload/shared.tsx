import type { ImageOrganization } from '@/lib/image-organization';
import { RESIL_MAX_FILE_BYTES } from '@/lib/resil-upload-limits';
import { copyRustImage, rustImageCommand } from '@/lib/client/copyRustImage';
import SafeTrans from '@/components/SafeTrans';
import { Response } from '@/lib/api/response';
import { UploadOptionsStore } from '@/lib/client/store/uploadOptions';
import i18n from '@/lib/i18n';
import { ErrorBody } from '@/lib/response';
import { ActionIcon, Anchor, Badge, Button, Code, Group, Stack, Text, Tooltip } from '@mantine/core';
import { useClipboard } from '@mantine/hooks';
import { modals } from '@mantine/modals';
import { notifications } from '@mantine/notifications';
import { IconClipboardCopy, IconExternalLink } from '@tabler/icons-react';
import { Dispatch, SetStateAction } from 'react';
import { Link } from 'react-router-dom';
import { UploadProgress } from './useProgress';

export type UploadHeadersOptions = {
  options: UploadOptionsStore['options'];
  ephemeral: UploadOptionsStore['ephemeral'];
  folder?: string;
  partials?: number;
  organization?: ReadonlyMap<File, ImageOrganization>;
};

export type UploadHandlers = {
  setProgress: (o: UploadProgress) => void;
  setLoading?: Dispatch<SetStateAction<boolean>>;
  setFiles: Dispatch<SetStateAction<File[]>>;
};

export type UploadContextHandlers = UploadHandlers & {
  clipboard: ReturnType<typeof useClipboard>;
  clearEphemeral: () => void;
};

export function handleUploadResponse<R = Response['/api/upload']>(
  xml: XMLHttpRequest,
): { data: R | null; error: ErrorBody | null } {
  if (xml.status < 200 || xml.status >= 300) {
    try {
      const res = JSON.parse(xml.responseText) as ErrorBody;
      if (res.error) return { data: null, error: res };
    } catch (e) {
      console.error('Error while uploading', e, xml.responseText);

      return {
        data: null,
        error: {
          statusCode: xml.status,
          error: i18n.t('upload:errors.parse', { response: xml.responseText }),
        },
      };
    }
  }

  try {
    const res = JSON.parse(xml.responseText) as R | ErrorBody;

    if ((res as ErrorBody).statusCode) return { data: null, error: res as ErrorBody };

    return { data: res as R, error: null };
  } catch (e) {
    console.error('Failed to parse server response:', e, xml.responseText);

    return {
      data: null,
      error: {
        statusCode: 500,
        error: i18n.t('upload:errors.parse', { response: xml.responseText }),
      },
    };
  }
}

export function applyUploadHeaders(
  req: XMLHttpRequest,
  { options, ephemeral, folder }: UploadHeadersOptions,
) {
  options.deletesAt !== 'default' && req.setRequestHeader('x-zipline-deletes-at', options.deletesAt);
  options.format !== 'default' && req.setRequestHeader('x-zipline-format', options.format);
  options.imageCompressionPercent &&
    req.setRequestHeader('x-zipline-image-compression-percent', options.imageCompressionPercent.toString());
  options.imageCompressionFormat &&
    options.imageCompressionFormat !== 'default' &&
    req.setRequestHeader('x-zipline-image-compression-type', options.imageCompressionFormat);
  options.maxViews && req.setRequestHeader('x-zipline-max-views', options.maxViews.toString());
  options.addOriginalName && req.setRequestHeader('x-zipline-original-name', 'true');
  options.extensionless && req.setRequestHeader('x-zipline-extensionless', 'true');
  options.overrides_returnDomain && req.setRequestHeader('x-zipline-domain', options.overrides_returnDomain);
  if (options.discordPreviewMode !== 'default') {
    req.setRequestHeader('x-zipline-discord-preview-mode', options.discordPreviewMode);
  }
  if (options.discordPreviewMode === 'components') {
    req.setRequestHeader(
      'x-zipline-discord-component-embed',
      encodeURIComponent(JSON.stringify(options.discordComponentEmbed)),
    );
  }

  ephemeral.password && req.setRequestHeader('x-zipline-password', ephemeral.password);
  ephemeral.filename && req.setRequestHeader('x-zipline-filename', encodeURIComponent(ephemeral.filename));

  if (folder) {
    req.setRequestHeader('x-zipline-folder', folder);
  } else if (ephemeral.folderId) {
    req.setRequestHeader('x-zipline-folder', ephemeral.folderId);
  }
}

export function showUploadModal(
  files: Response['/api/upload']['files'],
  {
    clipboard,
    clearEphemeral,
    showCopyAll = false,
    actionIconColor,
    labels,
    signDimensions,
  }: {
    clipboard: ReturnType<typeof useClipboard>;
    clearEphemeral: () => void;
    showCopyAll?: boolean;
    actionIconColor?: string;
    labels?: (string | undefined)[];
    signDimensions?: (string | undefined)[];
  },
) {
  const open = (i: number) => window.open(files[i].url, '_blank');
  const copy = (i: number) => {
    clipboard.copy(files[i].url);

    notifications.show({
      title: i18n.t('upload:modal.notifications.copied.title'),
      message: (
        <Anchor component={Link} to={files[i].url} target='_blank'>
          {files[i].url}
        </Anchor>
      ),
      color: 'blue',
      icon: <IconClipboardCopy size='1rem' />,
    });
  };

  const signCommandAvailable = (file: Response['/api/upload']['files'][number]) =>
    !file.pending &&
    file.size !== undefined &&
    file.size <= RESIL_MAX_FILE_BYTES &&
    ['image/png', 'image/jpeg'].includes(file.type);
  const readyForRust = files.some((file, index) => signDimensions?.[index] && signCommandAvailable(file));

  const commands = files.flatMap((file, i) =>
    signDimensions?.[i] && signCommandAvailable(file) ? [rustImageCommand(file.name)] : [],
  );
  const pendingCount = files.filter((file) => file.pending).length;

  const modalId = modals.open({
    title: readyForRust ? '3. Ready to use' : i18n.t('upload:modal.title', { count: files.length }),
    size: 'auto',
    children: (
      <>
        <Stack>
          {files.map((file, i) => {
            const dimensions = signDimensions?.[i];
            if (dimensions && signCommandAvailable(file)) {
              return (
                <Stack key={file.name} gap='xs'>
                  <Anchor component={Link} to={file.url} target='_blank' fw={600}>
                    {file.originalName ?? 'Image ready for Rust'}
                  </Anchor>
                  <Text size='sm' c='dimmed'>
                    {dimensions} · Optimized for Rust
                  </Text>
                  <Code block style={{ whiteSpace: 'pre-wrap', overflowWrap: 'anywhere' }}>
                    {rustImageCommand(file.name)}
                  </Code>
                  <Group>
                    <Button size='xs' onClick={() => copyRustImage(file.name, clipboard)}>
                      Copy /sil command
                    </Button>
                    <Button size='xs' variant='subtle' onClick={() => copy(i)}>
                      Copy image link
                    </Button>
                  </Group>
                </Stack>
              );
            }
            return (
              <Group key={i} justify='space-between'>
                <Group justify='left' gap='xs'>
                  {labels?.[i] && (
                    <Badge color={labels[i] === 'Sign-ready copy' ? undefined : 'gray'} variant='light'>
                      {labels[i]}
                    </Badge>
                  )}
                  <Anchor
                    component={Link}
                    to={file.url}
                    target='_blank'
                    c={file.pending ? 'dimmed' : undefined}
                  >
                    {file.originalName ?? file.url}
                  </Anchor>
                </Group>
                <Group justify='right'>
                  {signCommandAvailable(file) && (
                    <Button size='xs' onClick={() => copyRustImage(file.name, clipboard)}>
                      {labels?.[i] === 'Sign-ready copy' ? 'Copy sign /sil' : 'Copy /sil'}
                    </Button>
                  )}
                  <Tooltip label={i18n.t('upload:modal.open')}>
                    <ActionIcon onClick={() => open(i)} variant='filled' color={actionIconColor}>
                      <IconExternalLink size='1rem' />
                    </ActionIcon>
                  </Tooltip>
                  <Tooltip label={i18n.t('upload:modal.copy')}>
                    <ActionIcon onClick={() => copy(i)} variant='filled' color={actionIconColor}>
                      <IconClipboardCopy size='1rem' />
                    </ActionIcon>
                  </Tooltip>
                </Group>
              </Group>
            );
          })}
        </Stack>
        {pendingCount > 0 && (
          <Text size='sm' c='dimmed' mt='sm'>
            <SafeTrans
              ns='upload'
              i18nKey='modal.pending'
              count={pendingCount}
              components={{
                anchor: (
                  <Anchor
                    component={Link}
                    to='/dashboard/files?pending=true'
                    onClick={() => modals.closeAll()}
                  />
                ),
              }}
            />
          </Text>
        )}
        {showCopyAll && files.length > 1 && (
          <Group justify='right'>
            {commands.length > 1 && (
              <Button
                onClick={() => {
                  clipboard.copy(commands.join('\n'));
                  notifications.show({ message: 'Copied /sil commands.' });
                }}
              >
                Copy all /sil commands
              </Button>
            )}
            <Tooltip label={i18n.t('upload:modal.copyAllTooltip')}>
              <Button
                onClick={() => {
                  clipboard.copy(files.map((file) => file.url).join('\n'));
                  notifications.show({
                    title: i18n.t('upload:modal.notifications.copiedAll.title'),
                    message: i18n.t('upload:modal.notifications.copiedAll.message'),
                    color: 'blue',
                    icon: <IconClipboardCopy size='1rem' />,
                  });
                }}
                variant={commands.length ? 'subtle' : 'filled'}
                color='blue'
                size='compact-md'
                mt='sm'
                fullWidth
                leftSection={<IconClipboardCopy size='1rem' />}
              >
                {i18n.t('upload:modal.copyAll', { total: files.length })}
              </Button>
            </Tooltip>
          </Group>
        )}
        <Group mt='md' gap='sm' grow>
          <Button
            component={Link}
            to={readyForRust ? '/dashboard/upload/file?purpose=sign' : '/dashboard/upload/file?purpose=image'}
            variant='light'
            onClick={() => modals.close(modalId)}
          >
            Upload another
          </Button>
          <Button
            component={Link}
            to='/dashboard/files'
            variant='outline'
            onClick={() => modals.close(modalId)}
          >
            View My Images
          </Button>
        </Group>
      </>
    ),
  });

  clearEphemeral();
}
