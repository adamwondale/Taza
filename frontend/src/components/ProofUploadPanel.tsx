import { CameraOutlined, DeleteOutlined, FileOutlined, InboxOutlined, UploadOutlined } from '@ant-design/icons';
import { Alert, Button, List, Space, Typography } from 'antd';
import type { ChangeEvent, DragEvent } from 'react';
import { useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import type { StoredFile } from '../api/contracts';
import { uploadFile } from '../api/files';
import { useMediaQuery } from './useMediaQuery';

type ProofUploadPanelProps = {
  value: StoredFile[];
  onChange: (files: StoredFile[]) => void;
  multiple?: boolean;
  inputTestId?: string;
  listTestId?: string;
};

function formatFileSize(bytes: number): string {
  if (bytes < 1024) {
    return `${bytes} B`;
  }
  if (bytes < 1024 * 1024) {
    return `${(bytes / 1024).toFixed(1)} KB`;
  }
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
}

export function ProofUploadPanel({
  value,
  onChange,
  multiple = true,
  inputTestId = 'proof-upload',
  listTestId = 'proof-upload-list',
}: ProofUploadPanelProps) {
  const { t } = useTranslation();
  const desktop = useMediaQuery('(min-width: 768px)');
  const inputRef = useRef<HTMLInputElement | null>(null);
  const [uploading, setUploading] = useState(false);
  const [dragging, setDragging] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function processFiles(fileList: FileList | null) {
    if (!fileList || fileList.length === 0) {
      return;
    }

    setUploading(true);
    setError(null);
    try {
      const selected = multiple ? Array.from(fileList) : [fileList[0]];
      const uploaded: StoredFile[] = [];
      for (const file of selected) {
        const result = await uploadFile(file);
        uploaded.push(result);
      }
      if (multiple) {
        onChange([...value, ...uploaded]);
      } else {
        onChange(uploaded);
      }
    } catch (failure) {
      setError(failure instanceof Error ? failure.message : t('proofs.uploadFailed'));
    } finally {
      setUploading(false);
      if (inputRef.current) {
        inputRef.current.value = '';
      }
    }
  }

  function handleInputChange(event: ChangeEvent<HTMLInputElement>) {
    void processFiles(event.target.files);
  }

  function handleDrop(event: DragEvent<HTMLDivElement>) {
    event.preventDefault();
    setDragging(false);
    void processFiles(event.dataTransfer.files);
  }

  function handleRemove(id: string) {
    onChange(value.filter((file) => file.id !== id));
  }

  return (
    <div className="proof-upload-panel">
      {error && <Alert className="form-notice" showIcon type="error" message={error} />}

      <input
        ref={inputRef}
        type="file"
        accept=".jpg,.jpeg,.png,.pdf,.ai,.psd,.cdr"
        multiple={multiple}
        data-testid={inputTestId}
        aria-label={t('proofs.uploadButton')}
        className="proof-upload-input"
        onChange={handleInputChange}
      />

      {desktop ? (
        <div
          role="button"
          tabIndex={0}
          className={dragging ? 'proof-upload-dropzone proof-upload-dropzone-active' : 'proof-upload-dropzone'}
          onClick={() => inputRef.current?.click()}
          onKeyDown={(event) => {
            if (event.key === 'Enter' || event.key === ' ') {
              event.preventDefault();
              inputRef.current?.click();
            }
          }}
          onDragOver={(event) => {
            event.preventDefault();
            setDragging(true);
          }}
          onDragLeave={() => setDragging(false)}
          onDrop={handleDrop}
        >
          <InboxOutlined className="proof-upload-icon" />
          <Typography.Text strong>
            {uploading ? t('proofs.uploading') : t('proofs.uploadTitle')}
          </Typography.Text>
          <Typography.Text type="secondary">{t('proofs.uploadHint')}</Typography.Text>
          <Button
            type="default"
            size="large"
            icon={<UploadOutlined />}
            loading={uploading}
            onClick={(event) => {
              event.stopPropagation();
              inputRef.current?.click();
            }}
          >
            {t('proofs.uploadButton')}
          </Button>
        </div>
      ) : (
        <Space direction="vertical" size={8} style={{ width: '100%' }}>
          <Button
            type="default"
            size="large"
            block
            icon={<CameraOutlined />}
            loading={uploading}
            onClick={() => inputRef.current?.click()}
          >
            {uploading ? t('proofs.uploading') : t('proofs.cameraButton')}
          </Button>
          <Typography.Text type="secondary">{t('proofs.uploadHint')}</Typography.Text>
        </Space>
      )}

      {value.length > 0 && (
        <div data-testid={listTestId}>
          <List<StoredFile>
            size="small"
            bordered
            dataSource={value}
            rowKey={(file) => file.id}
            renderItem={(file) => (
              <List.Item
                actions={[
                  <Button
                    key="remove"
                    type="text"
                    danger
                    size="large"
                    icon={<DeleteOutlined />}
                    aria-label={t('proofs.removeFile')}
                    onClick={() => handleRemove(file.id)}
                  />,
                ]}
              >
                <Space>
                  <FileOutlined />
                  <Typography.Text>{file.name}</Typography.Text>
                  <Typography.Text type="secondary">{formatFileSize(file.size)}</Typography.Text>
                </Space>
              </List.Item>
            )}
          />
        </div>
      )}
    </div>
  );
}
