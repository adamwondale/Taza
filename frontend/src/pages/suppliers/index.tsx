import { PlusOutlined } from '@ant-design/icons';
import { useList } from '@refinedev/core';
import type { CrudFilters } from '@refinedev/core';
import { App, Alert, Button, Drawer, Form, Input, Space, Typography } from 'antd';
import type { TableProps } from 'antd';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import type { Supplier } from '../../api/contracts';
import { ApiError } from '../../api/errors';
import { useSession } from '../../api/session';
import { createSupplier } from '../../api/suppliers';
import { MobileActionBar } from '../../components/MobileActionBar';
import { ResponsiveList } from '../../components/ResponsiveList';
import { useMediaQuery } from '../../components/useMediaQuery';

const pageSize = 20;

type SupplierFormValues = {
  name: string;
  phone?: string;
  itemsNote?: string;
};

function isOptionalEthiopianPhoneValid(value: string | undefined): boolean {
  if (!value || !value.trim()) {
    return true;
  }
  const cleaned = value.trim().replace(/[\s\-()]/g, '');
  return /^(0[79]\d{8}|\+251[79]\d{8})$/.test(cleaned);
}

export function SuppliersPage() {
  const { t } = useTranslation();
  const { message } = App.useApp();
  const { user } = useSession();
  const desktop = useMediaQuery('(min-width: 768px)');
  const [form] = Form.useForm<SupplierFormValues>();
  const [page, setPage] = useState(1);
  const [search, setSearch] = useState('');
  const [drawerOpen, setDrawerOpen] = useState(false);
  const [error, setError] = useState<string>();
  const [pending, setPending] = useState(false);

  const filters: CrudFilters = [];
  if (search) filters.push({ field: 'q', operator: 'eq', value: search });

  const { query, result } = useList<Supplier>({
    resource: 'suppliers',
    filters,
    pagination: { currentPage: page, pageSize, mode: 'server' },
    meta: { sessionUser: user?.id },
    queryOptions: { retry: false, gcTime: 0 },
  });

  const required = { required: true, message: t('common.required') };

  async function saveSupplier(values: SupplierFormValues) {
    setPending(true);
    setError(undefined);
    try {
      await createSupplier({
        name: values.name.trim(),
        phone: values.phone?.trim() || null,
        itemsNote: values.itemsNote?.trim() || null,
      });
      setDrawerOpen(false);
      form.resetFields();
      void message.success(t('suppliers.saved'));
      void query.refetch();
    } catch (failure) {
      if (failure instanceof ApiError && failure.errors) {
        const fieldErrors = Object.entries(failure.errors).map(([field, msgs]) => ({
          name: field as keyof SupplierFormValues,
          errors: msgs,
        }));
        form.setFields(fieldErrors);
      } else {
        setError(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
      }
    } finally {
      setPending(false);
    }
  }

  const columns: NonNullable<TableProps<Supplier>['columns']> = [
    {
      title: t('suppliers.name'),
      key: 'name',
      render: (_, target) => <Typography.Text strong>{target.name}</Typography.Text>,
    },
    { title: t('suppliers.phone'), key: 'phone', dataIndex: 'phone' },
    { title: t('suppliers.itemsNote'), key: 'itemsNote', dataIndex: 'itemsNote' },
  ];

  function renderCard(target: Supplier) {
    return (
      <div className="user-card-content">
        <Typography.Text strong>{target.name}</Typography.Text>
        <dl className="user-details">
          {target.phone && (<><dt>{t('suppliers.phone')}</dt><dd>{target.phone}</dd></>)}
          {target.itemsNote && (<><dt>{t('suppliers.itemsNote')}</dt><dd>{target.itemsNote}</dd></>)}
        </dl>
      </div>
    );
  }

  const createButton = (
    <Button
      data-testid="suppliers-create"
      type="primary"
      size="large"
      block={!desktop}
      icon={<PlusOutlined />}
      onClick={() => {
        setError(undefined);
        form.resetFields();
        setDrawerOpen(true);
      }}
    >
      {t('suppliers.create')}
    </Button>
  );

  const total = result.total ?? 0;

  return (
    <section className="page-stack">
      <div className="page-title users-page-heading">
        <Typography.Title level={1}>{t('suppliers.title')}</Typography.Title>
        {desktop && createButton}
      </div>
      <div className="master-filters">
        <Input
          data-testid="suppliers-search"
          aria-label={t('suppliers.search')}
          size="large"
          allowClear
          placeholder={t('suppliers.search')}
          value={search}
          onChange={(event) => { setSearch(event.target.value); setPage(1); }}
        />
      </div>
      {query.error && <Alert showIcon type="error" message={query.error.message} />}
      <ResponsiveList
        items={result.data}
        columns={columns}
        rowKey={(target) => target.id}
        renderCard={renderCard}
        cardTestId="supplier-card"
        loading={query.isFetching}
        emptyText={t('suppliers.noSuppliers')}
      />
      {total > pageSize && (
        <Space wrap className="users-pagination">
          <Button size="large" disabled={page <= 1} onClick={() => setPage(page - 1)}>{t('common.previousPage')}</Button>
          <span aria-live="polite">{page}</span>
          <Button size="large" disabled={page * pageSize >= total} onClick={() => setPage(page + 1)}>{t('common.nextPage')}</Button>
        </Space>
      )}
      {!desktop && <MobileActionBar>{createButton}</MobileActionBar>}
      <Drawer
        title={t('suppliers.create')}
        open={drawerOpen}
        placement={desktop ? 'right' : 'bottom'}
        width={desktop ? 480 : undefined}
        height={desktop ? undefined : 'min(86dvh, 640px)'}
        onClose={pending ? undefined : () => setDrawerOpen(false)}
        maskClosable={!pending}
        keyboard={!pending}
        closable={!pending}
      >
        {error && <Alert className="form-notice" showIcon type="error" message={error} />}
        <Form<SupplierFormValues>
          form={form}
          layout="vertical"
          onFinish={(values) => void saveSupplier(values)}
        >
          <Form.Item name="name" label={t('suppliers.name')} rules={[required]}>
            <Input data-testid="suppliers-form-name" size="large" />
          </Form.Item>
          <Form.Item
            name="phone"
            label={t('suppliers.phone')}
            rules={[
              {
                validator: (_, value: string | undefined) =>
                  isOptionalEthiopianPhoneValid(value)
                    ? Promise.resolve()
                    : Promise.reject(new Error(t('clients.invalidEthiopianPhone'))),
              },
            ]}
          >
            <Input data-testid="suppliers-form-phone" size="large" autoComplete="tel" inputMode="tel" />
          </Form.Item>
          <Form.Item name="itemsNote" label={t('suppliers.itemsNote')}>
            <Input.TextArea data-testid="suppliers-form-items-note" rows={3} />
          </Form.Item>
          <Button data-testid="suppliers-form-save" type="primary" htmlType="submit" size="large" loading={pending} block={!desktop}>
            {t('common.save')}
          </Button>
        </Form>
      </Drawer>
    </section>
  );
}
