import { useQuery } from '@tanstack/react-query';
import { Alert, Button, Card, Input, Space, Tag, Typography } from 'antd';
import type { TableProps } from 'antd';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { listAuditLogs } from '../../api/audit';
import type { AuditLogDto } from '../../api/audit';
import { DualDate } from '../../components/DualDate';
import { ResponsiveList } from '../../components/ResponsiveList';

function formatJsonText(value: string | null): string {
  if (!value) return '—';
  try {
    return JSON.stringify(JSON.parse(value), null, 2);
  } catch {
    return value;
  }
}

export function AuditPage() {
  const { t } = useTranslation();
  const [entityDraft, setEntityDraft] = useState('');
  const [entityIdDraft, setEntityIdDraft] = useState('');
  const [userIdDraft, setUserIdDraft] = useState('');
  const [fromDraft, setFromDraft] = useState('');
  const [toDraft, setToDraft] = useState('');
  const [filters, setFilters] = useState<{
    entity?: string;
    entityId?: string;
    userId?: string;
    from?: string;
    to?: string;
  }>({});

  const query = useQuery({
    queryKey: ['audit-logs', filters],
    queryFn: () => listAuditLogs({ ...filters, page: 1, pageSize: 50 }),
  });

  const columns: NonNullable<TableProps<AuditLogDto>['columns']> = [
    {
      title: t('audit.columns.at'),
      key: 'at',
      width: 170,
      render: (_, entry) => <DualDate value={entry.at.slice(0, 10)} showBoth={false} />,
    },
    {
      title: t('audit.columns.user'),
      key: 'user',
      width: 150,
      render: (_, entry) => entry.userName ?? t('audit.systemUser'),
    },
    {
      title: t('audit.columns.entity'),
      dataIndex: 'entityName',
      key: 'entityName',
      width: 140,
    },
    {
      title: t('audit.columns.action'),
      key: 'action',
      width: 100,
      render: (_, entry) => <Tag>{entry.action}</Tag>,
    },
    {
      title: t('audit.columns.oldValues'),
      key: 'oldValues',
      render: (_, entry) => (
        <pre style={{ margin: 0, maxWidth: 280, whiteSpace: 'pre-wrap', wordBreak: 'break-word', fontSize: 12 }}>
          {formatJsonText(entry.oldValuesJson)}
        </pre>
      ),
    },
    {
      title: t('audit.columns.newValues'),
      key: 'newValues',
      render: (_, entry) => (
        <pre style={{ margin: 0, maxWidth: 280, whiteSpace: 'pre-wrap', wordBreak: 'break-word', fontSize: 12 }}>
          {formatJsonText(entry.newValuesJson)}
        </pre>
      ),
    },
  ];

  function applyFilters() {
    setFilters({
      entity: entityDraft.trim() || undefined,
      entityId: entityIdDraft.trim() || undefined,
      userId: userIdDraft.trim() || undefined,
      from: fromDraft ? `${fromDraft}T00:00:00+03:00` : undefined,
      to: toDraft ? `${toDraft}T23:59:59+03:00` : undefined,
    });
  }

  function resetFilters() {
    setEntityDraft('');
    setEntityIdDraft('');
    setUserIdDraft('');
    setFromDraft('');
    setToDraft('');
    setFilters({});
  }

  return (
    <section className="page-stack">
      <div className="page-title">
        <Typography.Title level={1}>{t('audit.title')}</Typography.Title>
      </div>

      <Card>
        <Space wrap size={12}>
          <Input
            placeholder={t('audit.entityPlaceholder')}
            aria-label={t('audit.entity')}
            value={entityDraft}
            onChange={(e) => setEntityDraft(e.target.value)}
            style={{ width: 160, minHeight: 44 }}
          />
          <Input
            placeholder={t('audit.entityIdPlaceholder')}
            aria-label={t('audit.entityId')}
            value={entityIdDraft}
            onChange={(e) => setEntityIdDraft(e.target.value)}
            style={{ width: 220, minHeight: 44 }}
          />
          <Input
            placeholder={t('audit.userIdPlaceholder')}
            aria-label={t('audit.userId')}
            value={userIdDraft}
            onChange={(e) => setUserIdDraft(e.target.value)}
            style={{ width: 220, minHeight: 44 }}
          />
          <Input
            type="date"
            aria-label={t('audit.from')}
            value={fromDraft}
            onChange={(e) => setFromDraft(e.target.value)}
            style={{ width: 160, minHeight: 44 }}
          />
          <Input
            type="date"
            aria-label={t('audit.to')}
            value={toDraft}
            onChange={(e) => setToDraft(e.target.value)}
            style={{ width: 160, minHeight: 44 }}
          />
          <Button type="primary" size="large" style={{ minHeight: 44 }} onClick={applyFilters}>
            {t('audit.apply')}
          </Button>
          <Button size="large" style={{ minHeight: 44 }} onClick={resetFilters}>
            {t('audit.reset')}
          </Button>
        </Space>
      </Card>

      {query.error && <Alert showIcon type="error" message={query.error.message} />}

      <Card>
        <div data-testid="audit-table">
          <ResponsiveList<AuditLogDto>
            items={query.data?.items ?? []}
            columns={columns}
            rowKey={(entry) => entry.id}
            loading={query.isLoading || query.isFetching}
            emptyText={t('audit.empty')}
            renderCard={(entry) => (
              <Card size="small">
                <Space direction="vertical" size={6} style={{ width: '100%' }}>
                  <Space wrap style={{ justifyContent: 'space-between', width: '100%' }}>
                    <Typography.Text strong>{entry.entityName}</Typography.Text>
                    <Tag>{entry.action}</Tag>
                  </Space>
                  <Typography.Text type="secondary">
                    {entry.userName ?? t('audit.systemUser')}
                  </Typography.Text>
                  <DualDate value={entry.at.slice(0, 10)} showBoth={false} />
                  <Typography.Text type="secondary">{t('audit.columns.oldValues')}</Typography.Text>
                  <pre style={{ margin: 0, whiteSpace: 'pre-wrap', wordBreak: 'break-word', fontSize: 12 }}>
                    {formatJsonText(entry.oldValuesJson)}
                  </pre>
                  <Typography.Text type="secondary">{t('audit.columns.newValues')}</Typography.Text>
                  <pre style={{ margin: 0, whiteSpace: 'pre-wrap', wordBreak: 'break-word', fontSize: 12 }}>
                    {formatJsonText(entry.newValuesJson)}
                  </pre>
                </Space>
              </Card>
            )}
          />
        </div>
      </Card>
    </section>
  );
}
