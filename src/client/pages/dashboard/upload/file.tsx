import UploadFile from '@/components/pages/upload/File';
import { useTitle } from '@/lib/client/hooks/useTitle';
import { useTranslation } from 'react-i18next';
import { useSearchParams } from 'react-router-dom';

export function Component() {
  const { t } = useTranslation('layout');
  const [searchParams] = useSearchParams();
  useTitle(searchParams.get('purpose') !== 'image' ? 'Upload for a Rust Sign' : t('titles.uploadFile'));

  return <UploadFile />;
}

Component.displayName = 'Dashboard/Upload/File';
