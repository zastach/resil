import type { ImageOrganization } from '@/lib/image-organization';
import { useConfig } from '@/components/ConfigProvider';
import { defaultEphemeralOptions, defaultUploadOptions } from '@/lib/client/store/uploadOptions';
import { uploadFileBatch } from '@/lib/client/upload/files';
import { initialState, useProgress, type UploadProgress } from '@/lib/client/upload/useProgress';
import { useClipboard } from '@mantine/hooks';
import { showNotification } from '@mantine/notifications';
import { createContext, useCallback, useContext, useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';

type FileUploadContextType = {
  files: File[];
  setFiles: React.Dispatch<React.SetStateAction<File[]>>;
  progress: UploadProgress;
  loading: boolean;
  upload: (
    files: File[],
    replacements?: ReadonlyMap<File, File>,
    destination?: string,
    labels?: ReadonlyMap<File, string>,
    organization?: ReadonlyMap<File, ImageOrganization>,
    signDimensions?: ReadonlyMap<File, string>,
  ) => Promise<void>;
};

const FileUploadContext = createContext<FileUploadContextType | null>(null);

export function useFileUpload() {
  const ctx = useContext(FileUploadContext);
  if (!ctx) throw new Error('useFileUpload must be used within a FileUploadProvider');

  return ctx;
}

export default function FileUploadProvider({
  children,
  folder,
}: {
  children: React.ReactNode;
  folder?: string;
}) {
  const config = useConfig();
  const clipboard = useClipboard();
  const { t } = useTranslation('upload');
  const [files, setFiles] = useState<File[]>([]);
  const [progress, setProgress] = useProgress();
  const [pendingUploads, setPendingUploads] = useState(0);
  const queue = useRef(Promise.resolve());

  const upload = useCallback(
    (
      batch: File[],
      replacements?: ReadonlyMap<File, File>,
      destination?: string,
      labels?: ReadonlyMap<File, string>,
      organization?: ReadonlyMap<File, ImageOrganization>,
      signDimensions?: ReadonlyMap<File, string>,
    ) => {
      if (batch.length === 0) return Promise.resolve();

      setPendingUploads((count) => count + 1);

      const next = queue.current.then(async () => {
        try {
          await uploadFileBatch(batch, {
            config,
            labels,
            organization,
            signDimensions,
            options: { ...defaultUploadOptions, addOriginalName: true },
            ephemeral: defaultEphemeralOptions,
            folder: folder ?? destination,
            clipboard,
            setFiles: replacements
              ? (update) =>
                  setFiles((previous) => {
                    const submitted = previous.map((file) => replacements.get(file) ?? file);
                    const remaining = new Set(typeof update === 'function' ? update(submitted) : update);
                    return previous.filter((file) => remaining.has(replacements.get(file) ?? file));
                  })
              : setFiles,
            setProgress,
            clearEphemeral: () => {},
          });
        } catch (error) {
          showNotification({
            title: t('notifications.error.title'),
            message: error instanceof Error ? error.message : t('errors.unknown'),
            color: 'red',
          });
        } finally {
          setProgress(initialState);
          setPendingUploads((count) => count - 1);
        }
      });

      queue.current = next;
      return next;
    },
    [config, clipboard, folder, setProgress, t],
  );

  useEffect(() => {
    const handleBeforeUnload = (event: BeforeUnloadEvent) => {
      if (files.length > 0 || pendingUploads > 0) event.preventDefault();
    };

    window.addEventListener('beforeunload', handleBeforeUnload);
    return () => window.removeEventListener('beforeunload', handleBeforeUnload);
  }, [files.length, pendingUploads]);

  return (
    <FileUploadContext.Provider value={{ files, setFiles, progress, loading: pendingUploads > 0, upload }}>
      {children}
    </FileUploadContext.Provider>
  );
}
