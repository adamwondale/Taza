import { App, Alert, Button, Drawer, Form, Input, InputNumber, Select, Typography } from 'antd';
import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { itemCategories } from '../../api/contracts';
import type { Item, ItemLocationInput, Location } from '../../api/contracts';
import { ApiError } from '../../api/errors';
import { createItem, listLocations, setItemLocations, updateItem } from '../../api/items';
import { useMediaQuery } from '../../components/useMediaQuery';

export type ItemFormAction =
  | { type: 'create' }
  | { type: 'edit'; target: Item };

type ItemFormValues = {
  code: string;
  nameEn: string;
  nameAm: string;
  category: string;
  unit: string;
  standardCost?: number | null;
  active: boolean;
  reorders?: Record<string, string | number | null | undefined>;
};

export function ItemDrawer({
  action,
  close,
  onSaved,
}: {
  action: ItemFormAction;
  close: () => void;
  onSaved: (saved: Item, isCreate: boolean) => void;
}) {
  const { t, i18n } = useTranslation();
  const { message } = App.useApp();
  const [form] = Form.useForm<ItemFormValues>();
  const desktop = useMediaQuery('(min-width: 768px)');
  const [locations, setLocations] = useState<Location[]>([]);
  const [error, setError] = useState<string>();
  const [pending, setPending] = useState(false);

  const target = action.type === 'edit' ? action.target : undefined;
  const required = { required: true, message: t('common.required') };

  useEffect(() => {
    let active = true;
    void listLocations().then((data) => {
      if (active) {
        setLocations(data);
      }
    }).catch(() => undefined);
    return () => { active = false; };
  }, []);

  const initialReorders: Record<string, number> = {};
  for (const loc of target?.locations ?? []) {
    initialReorders[loc.locationCode] = loc.reorderLevel;
  }

  const initialValues: Partial<ItemFormValues> = target
    ? {
        code: target.code,
        nameEn: target.nameEn,
        nameAm: target.nameAm,
        category: target.category,
        unit: target.unit,
        standardCost: target.standardCost ?? 0,
        active: target.active,
        reorders: initialReorders,
      }
    : {
        active: true,
        standardCost: 0,
        reorders: {},
      };

  async function save(values: ItemFormValues) {
    setPending(true);
    setError(undefined);
    try {
      const reorderInputs: ItemLocationInput[] = locations
        .map((loc) => {
          const raw = values.reorders?.[loc.code];
          if (raw === undefined || raw === null || raw === '') {
            return null;
          }
          const num = Number(raw);
          return Number.isNaN(num) ? null : { locationCode: loc.code, reorderLevel: num };
        })
        .filter((entry): entry is ItemLocationInput => entry !== null);

      let saved: Item;
      if (target) {
        saved = await updateItem(target.id, {
          code: values.code.trim(),
          nameEn: values.nameEn.trim(),
          nameAm: values.nameAm.trim(),
          category: values.category,
          unit: values.unit.trim(),
          standardCost: values.standardCost ?? 0,
          active: values.active,
        });
      } else {
        saved = await createItem({
          code: values.code.trim(),
          nameEn: values.nameEn.trim(),
          nameAm: values.nameAm.trim(),
          category: values.category,
          unit: values.unit.trim(),
          standardCost: values.standardCost ?? 0,
          active: true,
        });
      }

      if (reorderInputs.length > 0) {
        saved = await setItemLocations(saved.id, reorderInputs);
      }

      void message.success(t('items.saved'));
      onSaved(saved, !target);
    } catch (failure) {
      if (failure instanceof ApiError && failure.errors) {
        const fieldErrors = Object.entries(failure.errors).map(([field, msgs]) => ({
          name: field as keyof ItemFormValues,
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

  return (
    <Drawer
      title={t(target ? 'items.edit' : 'items.create')}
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
      <Form<ItemFormValues>
        form={form}
        layout="vertical"
        initialValues={initialValues}
        onFinish={(values) => void save(values)}
      >
        <div className="user-form-grid">
          <Form.Item name="code" label={t('items.code')} rules={[required]}>
            <Input data-testid="items-form-code" size="large" autoCapitalize="characters" />
          </Form.Item>
          <Form.Item name="category" label={t('items.category')} rules={[required]}>
            <Select<string>
              data-testid="items-form-category"
              size="large"
              virtual={false}
              options={itemCategories.map((value) => ({ value, label: t('items.categories.' + value) }))}
            />
          </Form.Item>
          <Form.Item name="nameEn" label={t('items.nameEn')} rules={[required]}>
            <Input data-testid="items-form-name-en" size="large" />
          </Form.Item>
          <Form.Item name="nameAm" label={t('items.nameAm')} rules={[required]}>
            <Input data-testid="items-form-name-am" size="large" />
          </Form.Item>
          <Form.Item name="unit" label={t('items.unit')} rules={[required]}>
            <Input data-testid="items-form-unit" size="large" />
          </Form.Item>
          <Form.Item name="standardCost" label={t('items.standardCost')}>
            <InputNumber
              data-testid="items-form-standard-cost"
              min={0}
              step={1}
              size="large"
              style={{ width: '100%' }}
            />
          </Form.Item>
          {target && (
            <Form.Item name="active" label={t('items.status')}>
              <Select
                data-testid="items-form-active"
                size="large"
                virtual={false}
                options={[
                  { value: true, label: t('items.active') },
                  { value: false, label: t('items.inactive') },
                ]}
              />
            </Form.Item>
          )}
        </div>

        {locations.length > 0 && (
          <div className="page-stack" style={{ marginBottom: 16 }}>
            <Typography.Text strong>{t('items.reorderLevels')}</Typography.Text>
            <div className="user-form-grid">
              {locations.map((loc) => (
                <Form.Item
                  key={loc.id}
                  name={['reorders', loc.code]}
                  label={`${loc.code} (${i18n.language === 'am' ? loc.nameAm : loc.nameEn})`}
                >
                  <Input
                    data-testid={`item-reorder-${loc.code}`}
                    type="number"
                    min={0}
                    step="any"
                    inputMode="decimal"
                    size="large"
                  />
                </Form.Item>
              ))}
            </div>
          </div>
        )}

        <Button data-testid="items-form-save" type="primary" htmlType="submit" size="large" loading={pending} block={!desktop}>
          {t('common.save')}
        </Button>
      </Form>
    </Drawer>
  );
}
