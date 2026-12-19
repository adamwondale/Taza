import { CheckCircleOutlined, DownloadOutlined, FileOutlined } from '@ant-design/icons';
import { Button, Card, Empty, Modal, Space, Spin, Tag, Typography } from 'antd';
import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import type { Proof, StoredFile } from '../api/contracts';
import { downloadFile, fetchFileBlob } from '../api/files';
import { DualDate } from './DualDate';

function AuthenticatedThumbnail({
  file,
  version,
  onPreview,
}: {
  file: StoredFile;
  version: number;
  onPreview: (file: StoredFile, previewUrl: string) => void;
}) {
  const { t } = useTranslation();
  const [thumbUrl, setThumbUrl] = useState<string | null>(null);
  const [loading, setLoading] = useState(file.hasThumbnail);

  useEffect(() => {
    if (!file.hasThumbnail) {
      setThumbUrl(null);
      setLoading(false);
      return;
    }

    let cancelled = false;
    let objectUrl: string | null = null;
    setLoading(true);

    fetchFileBlob(file.id, true)
      .then((blob) => {
        if (cancelled) {
          return;
        }
        objectUrl = URL.createObjectURL(blob);
        setThumbUrl(objectUrl);
      })
      .catch(() => {
        if (!cancelled) {
          setThumbUrl(null);
        }
      })
      .finally(() => {
        if (!cancelled) {
          setLoading(false);
        }
      });

    return () => {
      cancelled = true;
      if (objectUrl) {
        URL.revokeObjectURL(objectUrl);
      }
    };
  }, [file.id, file.hasThumbnail]);

  if (!file.hasThumbnail) {
    return (
      <div className="proof-thumbnail-placeholder">
        <FileOutlined />
        <Typography.Text ellipsis>{file.name}</Typography.Text>
      </div>
    );
  }

  if (loading) {
    return (
      <div className="proof-thumbnail-placeholder">
        <Spin size="small" />
      </div>
    );
  }

  if (!thumbUrl) {
    return (
      <div className="proof-thumbnail-placeholder">
        <FileOutlined />
        <Typography.Text ellipsis>{file.name}</Typography.Text>
      </div>
    );
  }

  return (
    <button
      type="button"
      className="proof-thumbnail-button"
      onClick={() => onPreview(file, thumbUrl)}
      aria-label={t('proofs.previewAlt', { version, name: file.name })}
    >
      <img
        src={thumbUrl}
        alt={t('proofs.previewAlt', { version, name: file.name })}
        className="proof-thumbnail"
      />
    </button>
  );
}

export function ProofGallery({ proofs }: { proofs: Proof[] }) {
  const { t } = useTranslation();
  const [downloadingId, setDownloadingId] = useState<string | null>(null);
  const [previewState, setPreviewState] = useState<{ file: StoredFile; url: string } | null>(null);

  const orderedProofs = [...proofs].sort((a, b) => b.version - a.version);

  async function handleDownload(file: StoredFile) {
    setDownloadingId(file.id);
    try {
      await downloadFile(file.id, file.name);
    } finally {
      setDownloadingId(null);
    }
  }

  async function handleOpenPreview(file: StoredFile, fallbackUrl: string) {
    if (file.mime.startsWith('image/')) {
      try {
        const blob = await fetchFileBlob(file.id, false);
        const fullUrl = URL.createObjectURL(blob);
        setPreviewState({ file, url: fullUrl });
        return;
      } catch {
        // Fallback to thumbnail URL if full image fetch fails
      }
    }
    setPreviewState({ file, url: fallbackUrl });
  }

  function closePreview() {
    if (previewState && previewState.file.mime.startsWith('image/')) {
      URL.revokeObjectURL(previewState.url);
    }
    setPreviewState(null);
  }

  if (orderedProofs.length === 0) {
    return <Empty description={t('proofs.empty')} />;
  }

  return (
    <>
      <div className="proof-gallery-grid">
        {orderedProofs.map((proof) => (
          <Card
            key={proof.id}
            size="small"
            data-testid={`proof-version-${proof.version}`}
            title={(
              <Space wrap size={8}>
                <Typography.Text strong>
                  {t('proofs.version', { version: proof.version })}
                </Typography.Text>
                {proof.isApproved && (
                  <Tag
                    color="success"
                    icon={<CheckCircleOutlined />}
                    data-testid="proof-approved-tag"
                  >
                    {t('proofs.approved')}
                  </Tag>
                )}
              </Space>
            )}
            extra={<DualDate value={proof.createdAt.slice(0, 10)} showBoth={false} />}
          >
            <Space direction="vertical" size={12} style={{ width: '100%' }}>
              <Typography.Text type="secondary">
                {t('proofs.uploadedBy', { actor: proof.uploadedByName })}
              </Typography.Text>
              <div className="proof-card-files">
                {proof.files.map((file) => (
                  <div key={file.id} className="proof-file-item">
                    <AuthenticatedThumbnail
                      file={file}
                      version={proof.version}
                      onPreview={(f, url) => void handleOpenPreview(f, url)}
                    />
                    <div className="proof-file-footer">
                      <Typography.Text ellipsis>{file.name}</Typography.Text>
                      <Button
                        size="large"
                        icon={<DownloadOutlined />}
                        data-testid="proof-download"
                        loading={downloadingId === file.id}
                        onClick={() => void handleDownload(file)}
                      >
                        {t('proofs.download')}
                      </Button>
                    </div>
                  </div>
                ))}
              </div>
            </Space>
          </Card>
        ))}
      </div>

      <Modal
        open={previewState !== null}
        title={previewState?.file.name ?? ''}
        footer={null}
        onCancel={closePreview}
        width="min(92vw, 760px)"
        destroyOnHidden
      >
        {previewState && (
          <img
            src={previewState.url}
            alt={previewState.file.name}
            className="proof-preview-full"
          />
        )}
      </Modal>
    </>
  );
}
