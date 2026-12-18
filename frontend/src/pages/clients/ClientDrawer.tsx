import { App, Alert, Button, Drawer, Form, Input, InputNumber, Select, Space } from 'antd';
import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { checkDuplicateClient, createClient, updateClient } from '../../api/clients';
import { clientTypes } from '../../api/contracts';
import type { Client, ClientType, DuplicateClientMatch } from '../../api/contracts';
import { ApiError } from '../../api/errors';
import { useMediaQuery } from '../../components/useMediaQuery';

export type ClientFormAction =
  | { type: 'create' }
  | { type: 'edit'; target: Client };

type ClientFormValues = {
  name: string;
  type: ClientType;
  phone: string;
  contactPerson?: string;
  tin?: string;
  telegram?: string;
  whatsApp?: string;
  email?: string;
  address?: string;
  creditLimit?: number | null;
  notes?: string;
};

function isValidEthiopianPhone(value: string): boolean {
  const cleaned = value.trim().replace(/[\s\-()]/g, '');
  return /^(0[79]\d{8}|\+251[79]\d{8})$/.test(cleaned);
}

export function ClientDrawer({
  action,
  close,
  onSaved,
}: {
  action: ClientFormAction;
  close: () => void;
  onSaved: (saved: Client, isCreate: boolean) => void;
}) {
  const { t } = useTranslation();
  const { message } = App.useApp();
  const [form] = Form.useForm<ClientFormValues>();
  const desktop = useMediaQuery('(min-width: 768px)');
  const [error, setError] = useState<string>();
  const [duplicates, setDuplicates] = useState<DuplicateClientMatch[]>([]);
  const [pendingValues, setPendingValues] = useState<ClientFormValues | null>(null);
  const [pending, setPending] = useState(false);

  const target = action.type === 'edit' ? action.target : undefined;
  const required = { required: true, message: t('common.required') };

  const initialValues: Partial<ClientFormValues> = target
    ? {
        name: target.name,
        type: target.type,
        phone: target.phones[0] ?? '',
        contactPerson: target.contactPerson ?? '',
        tin: target.tin ?? '',
        telegram: target.telegram ?? '',
        whatsApp: target.whatsApp ?? '',
        email: target.email ?? '',
        address: target.address ?? '',
        creditLimit: target.creditLimit ?? null,
        notes: target.notes ?? '',
      }
    : { type: 'company' };

  function toPayload(values: ClientFormValues) {
    return {
      name: values.name.trim(),
      type: values.type,
      phones: [values.phone.trim()],
      contactPerson: values.contactPerson?.trim() || null,
      tin: values.tin?.trim() || null,
      telegram: values.telegram?.trim() || null,
      whatsApp: values.whatsApp?.trim() || null,
      email: values.email?.trim() || null,
      address: values.address?.trim() || null,
      creditLimit: values.creditLimit ?? null,
      notes: values.notes?.trim() || null,
    };
  }

  async function saveClient(values: ClientFormValues) {
    setPending(true);
    setError(undefined);
    try {
      const payload = toPayload(values);
      const saved = target
        ? await updateClient(target.id, payload)
        : await createClient(payload);
      void message.success(t('clients.saved'));
      onSaved(saved, !target);
    } catch (failure) {
      if (failure instanceof ApiError && failure.errors) {
        const fieldErrors = Object.entries(failure.errors).map(([field, msgs]) => ({
          name: (field === 'phones' ? 'phone' : field) as keyof ClientFormValues,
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

  async function handleFinish(values: ClientFormValues) {
    setPending(true);
    setError(undefined);
    try {
      const result = await checkDuplicateClient({
        phones: [values.phone.trim()],
        tin: values.tin?.trim() || null,
        excludeClientId: target?.id,
      });

      if (result.duplicates.length > 0) {
        setDuplicates(result.duplicates);
        setPendingValues(values);
        setPending(false);
        return;
      }
    } catch (failure) {
      setError(failure instanceof Error ? failure.message : t('errors.UNKNOWN'));
      setPending(false);
      return;
    }

    await saveClient(values);
  }

  return (
    <Drawer
      title={t(target ? 'clients.edit' : 'clients.create')}
      open
      placement={desktop ? 'right' : 'bottom'}
      width={desktop ? 520 : undefined}
      height={desktop ? undefined : 'min(90dvh, 760px)'}
      onClose={pending ? undefined : close}
      maskClosable={!pending}
      keyboard={!pending}
      closable={!pending}
    >
      {error && <Alert className="form-notice" showIcon type="error" message={error} />}
      {duplicates.length > 0 && pendingValues && (
        <Alert
          className="form-notice"
          data-testid="client-duplicate-warning"
          type="warning"
          showIcon
          message={t('clients.duplicateWarning')}
          description={(
            <Space direction="vertical" size="small" style={{ width: '100%' }}>
              <ul style={{ margin: 0, paddingInlineStart: 18 }}>
                {duplicates.map((dup) => (
                  <li key={`${dup.id}-${dup.matchedOn}`}>
                    {dup.name} ({t(dup.matchedOn === 'tin' ? 'clients.matchedOnTin' : 'clients.matchedOnPhone')})
                  </li>
                ))}
              </ul>
              <Button
                data-testid="client-save-anyway"
                type="primary"
                size="large"
                loading={pending}
                onClick={() => void saveClient(pendingValues)}
              >
                {t('clients.saveAnyway')}
              </Button>
            </Space>
          )}
        />
      )}
      <Form<ClientFormValues>
        form={form}
        layout="vertical"
        initialValues={initialValues}
        onValuesChange={() => {
          if (duplicates.length > 0) {
            setDuplicates([]);
            setPendingValues(null);
          }
        }}
        onFinish={(values) => void handleFinish(values)}
      >
        <div className="user-form-grid">
          <Form.Item name="name" label={t('clients.name')} rules={[required]}>
            <Input data-testid="clients-form-name" size="large" />
          </Form.Item>
          <Form.Item name="type" label={t('clients.type')} rules={[required]}>
            <Select<ClientType>
              data-testid="clients-form-type"
              size="large"
              virtual={false}
              options={clientTypes.map((value) => ({ value, label: t('clients.types.' + value) }))}
            />
          </Form.Item>
          <Form.Item
            name="phone"
            label={t('clients.phone')}
            rules={[
              required,
              {
                validator: (_, value: string | undefined) =>
                  !value || isValidEthiopianPhone(value)
                    ? Promise.resolve()
                    : Promise.reject(new Error(t('clients.invalidEthiopianPhone'))),
              },
            ]}
          >
            <Input data-testid="clients-form-phone" size="large" autoComplete="tel" inputMode="tel" />
          </Form.Item>
          <Form.Item name="contactPerson" label={t('clients.contactPerson')}>
            <Input data-testid="clients-form-contact-person" size="large" />
          </Form.Item>
          <Form.Item name="tin" label={t('clients.tin')}>
            <Input data-testid="clients-form-tin" size="large" />
          </Form.Item>
          <Form.Item name="telegram" label={t('clients.telegram')}>
            <Input size="large" />
          </Form.Item>
          <Form.Item name="whatsApp" label={t('clients.whatsApp')}>
            <Input size="large" />
          </Form.Item>
          <Form.Item name="email" label={t('clients.email')} rules={[{ type: 'email' }]}>
            <Input size="large" type="email" />
          </Form.Item>
          <Form.Item name="address" label={t('clients.address')}>
            <Input size="large" />
          </Form.Item>
          <Form.Item name="creditLimit" label={t('clients.creditLimit')}>
            <InputNumber min={0} step={100} size="large" style={{ width: '100%' }} />
          </Form.Item>
        </div>
        <Form.Item name="notes" label={t('clients.notes')}>
          <Input.TextArea rows={2} />
        </Form.Item>
        <Button data-testid="clients-form-save" type="primary" htmlType="submit" size="large" loading={pending} block={!desktop}>
          {t('common.save')}
        </Button>
      </Form>
    </Drawer>
  );
}
