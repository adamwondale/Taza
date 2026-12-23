import { DownloadOutlined, FilePdfOutlined, FilterOutlined } from '@ant-design/icons';
import { useQuery } from '@tanstack/react-query';
import { Alert, App as AntApp, Button, Card, Drawer, Input, Select, Space, Spin, Typography } from 'antd';
import type { TableProps } from 'antd';
import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { REPORT_DEFINITIONS, downloadReport, getReport } from '../../api/reports';
import type { ReportName } from '../../api/reports';
import { useSession } from '../../api/session';
import { ResponsiveList } from '../../components/ResponsiveList';
import { useMediaQuery } from '../../components/useMediaQuery';

type ReportRowItem = Record<string, string | number | boolean | null> & { __key: string };

export function ReportsPage() {
  const { t } = useTranslation();
  const { message } = AntApp.useApp();
  const { user } = useSession();
  const isTabletUp = useMediaQuery('(min-width: 768px)');
  const [drawerOpen, setDrawerOpen] = useState(false);

  const permissions = user?.permissions ?? [];
  const canOperational = permissions.includes('reports.operational');
  const canFinance = permissions.includes('reports.finance') && permissions.includes('prices.view');
  const canStock = permissions.includes('reports.stock-own') || canOperational;

  const allowedReports = useMemo(
    () =>
      REPORT_DEFINITIONS.filter((def) => {
        if (def.category === 'finance') return canFinance;
        if (def.category === 'stock') return canStock;
        return canOperational;
      }),
    [canFinance, canOperational, canStock],
  );

  const defaultReport: ReportName = allowedReports[0]?.name ?? 'orders';
  const [selectedReport, setSelectedReport] = useState<string>(defaultReport);
  const [fromDraft, setFromDraft] = useState('');
  const [toDraft, setToDraft] = useState('');
  const [appliedFrom, setAppliedFrom] = useState('');
  const [appliedTo, setAppliedTo] = useState('');
  const [exporting, setExporting] = useState<'xlsx' | 'pdf' | null>(null);

  const activeReport = allowedReports.some((r) => r.name === selectedReport)
    ? selectedReport
    : (allowedReports[0]?.name ?? '');

  const reportQuery = useQuery({
    queryKey: ['report', activeReport, appliedFrom, appliedTo],
    queryFn: () =>
      getReport(activeReport, {
        from: appliedFrom || undefined,
        to: appliedTo || undefined,
      }),
    enabled: Boolean(activeReport),
  });

  const rows: ReportRowItem[] = useMemo(() => {
    if (!reportQuery.data) return [];
    return reportQuery.data.rows.map((row, rowIndex) => {
      const item: ReportRowItem = { __key: String(rowIndex) };
      reportQuery.data.columns.forEach((col, colIndex) => {
        item[col] = row[colIndex] ?? null;
      });
      return item;
    });
  }, [reportQuery.data]);

  const columns: NonNullable<TableProps<ReportRowItem>['columns']> = useMemo(() => {
    if (!reportQuery.data) return [];
    return reportQuery.data.columns.map((col) => ({
      title: col,
      dataIndex: col,
      key: col,
      render: (value: string | number | boolean | null) =>
        value === null || value === undefined ? '—' : String(value),
    }));
  }, [reportQuery.data]);

  async function handleExport(format: 'xlsx' | 'pdf') {
    if (!activeReport) return;
    setExporting(format);
    try {
      const file = await downloadReport(activeReport, format, {
        from: appliedFrom || undefined,
        to: appliedTo || undefined,
      });
      void message.success(t('reports.exported', { file }));
    } catch (error) {
      void message.error(error instanceof Error ? error.message : t('errors.UNKNOWN'));
    } finally {
      setExporting(null);
    }
  }

  function applyFilters() {
    setAppliedFrom(fromDraft);
    setAppliedTo(toDraft);
    setDrawerOpen(false);
  }

  function resetFilters() {
    setFromDraft('');
    setToDraft('');
    setAppliedFrom('');
    setAppliedTo('');
    setDrawerOpen(false);
  }

  const filterForm = (
    <Space
      direction={isTabletUp ? 'horizontal' : 'vertical'}
      wrap={isTabletUp}
      size={12}
      style={{ width: isTabletUp ? 'auto' : '100%' }}
      data-testid="report-filters"
    >
      <Input
        type="date"
        value={fromDraft}
        aria-label={t('reports.from')}
        placeholder={t('reports.from')}
        onChange={(e) => setFromDraft(e.target.value)}
        style={{ width: isTabletUp ? 170 : '100%', minHeight: 44 }}
      />
      <Input
        type="date"
        value={toDraft}
        aria-label={t('reports.to')}
        placeholder={t('reports.to')}
        onChange={(e) => setToDraft(e.target.value)}
        style={{ width: isTabletUp ? 170 : '100%', minHeight: 44 }}
      />
      <Button type="primary" size="large" style={{ minHeight: 44 }} onClick={applyFilters}>
        {t('reports.apply')}
      </Button>
      <Button size="large" style={{ minHeight: 44 }} onClick={resetFilters}>
        {t('reports.reset')}
      </Button>
    </Space>
  );

  return (
    <section className="page-stack">
      <div className="page-title users-page-heading">
        <Typography.Title level={1}>{t('reports.title')}</Typography.Title>
        <Space wrap>
          <Button
            data-testid="report-export-xlsx"
            size="large"
            icon={<DownloadOutlined />}
            loading={exporting === 'xlsx'}
            disabled={!activeReport || exporting !== null}
            onClick={() => void handleExport('xlsx')}
          >
            {t('reports.exportXlsx')}
          </Button>
          <Button
            data-testid="report-export-pdf"
            size="large"
            icon={<FilePdfOutlined />}
            loading={exporting === 'pdf'}
            disabled={!activeReport || exporting !== null}
            onClick={() => void handleExport('pdf')}
          >
            {t('reports.exportPdf')}
          </Button>
        </Space>
      </div>

      <Card>
        <Space direction="vertical" size={12} style={{ width: '100%' }}>
          <Space wrap style={{ width: '100%', justifyContent: 'space-between' }}>
            <Select
              data-testid="report-select"
              value={activeReport}
              onChange={(value) => setSelectedReport(value)}
              aria-label={t('reports.selectReport')}
              style={{ minWidth: isTabletUp ? 280 : '100%', width: isTabletUp ? 320 : '100%' }}
              options={allowedReports.map((def) => ({
                value: def.name,
                label: t('reports.names.' + def.name, { defaultValue: def.name }),
              }))}
            />
            {!isTabletUp && (
              <Button
                icon={<FilterOutlined />}
                size="large"
                style={{ minHeight: 44 }}
                onClick={() => setDrawerOpen(true)}
                data-testid="report-filters-trigger"
              >
                {t('reports.openFilters')}
              </Button>
            )}
          </Space>
          {isTabletUp && filterForm}
        </Space>
      </Card>

      {!isTabletUp && (
        <Drawer
          title={t('reports.filters')}
          placement="bottom"
          open={drawerOpen}
          onClose={() => setDrawerOpen(false)}
          height="auto"
        >
          {filterForm}
        </Drawer>
      )}

      {reportQuery.isPending && <Spin aria-label={t('common.loading')} />}
      {reportQuery.error && <Alert showIcon type="error" message={reportQuery.error.message} />}
      {reportQuery.data && (
        <Card title={t('reports.names.' + reportQuery.data.name, { defaultValue: reportQuery.data.title })}>
          <ResponsiveList<ReportRowItem>
            items={rows}
            columns={columns}
            rowKey={(row) => row.__key}
            loading={reportQuery.isFetching}
            emptyText={t('reports.empty')}
            renderCard={(row) => (
              <Card size="small">
                <Space direction="vertical" size={4} style={{ width: '100%' }}>
                  {reportQuery.data.columns.map((col) => (
                    <div
                      key={col}
                      style={{ display: 'flex', justifyContent: 'space-between', gap: 8, flexWrap: 'wrap' }}
                    >
                      <Typography.Text type="secondary">{col}</Typography.Text>
                      <Typography.Text strong>{row[col] === null || row[col] === undefined ? '—' : String(row[col])}</Typography.Text>
                    </div>
                  ))}
                </Space>
              </Card>
            )}
          />
        </Card>
      )}
    </section>
  );
}
