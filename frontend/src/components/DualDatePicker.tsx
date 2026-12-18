import { Input, InputNumber, Select, Typography } from 'antd';
import { useMemo } from 'react';
import { useTranslation } from 'react-i18next';
import { formatEthDate, fromGregorian, isEthLeapYear, toGregorian } from '../lib/ethiopianCalendar';
import { toLanguage } from '../providers/i18n';
import { DualDate } from './DualDate';

type DualDatePickerProps = {
  value?: string;
  onChange?: (value: string) => void;
  id?: string;
  testId?: string;
};

function safeFromGregorian(value: string | undefined) {
  if (!value) {
    return null;
  }
  try {
    return fromGregorian(value);
  } catch {
    return null;
  }
}

export function DualDatePicker({
  value,
  onChange,
  id,
  testId = 'order-form-deadline',
}: DualDatePickerProps) {
  const { t, i18n } = useTranslation();
  const language = toLanguage(i18n.resolvedLanguage);
  const ethDate = useMemo(() => safeFromGregorian(value), [value]);

  const monthOptions = useMemo(
    () =>
      Array.from({ length: 13 }, (_, index) => {
        const month = index + 1;
        const label = formatEthDate({ year: 2019, month, day: 1 }, language).split(' ')[0];
        return { value: month, label };
      }),
    [language],
  );

  const fallbackEth = ethDate ?? fromGregorian(new Date().toISOString().slice(0, 10));
  const maxDay = fallbackEth.month === 13 ? (isEthLeapYear(fallbackEth.year) ? 6 : 5) : 30;

  function updateEth(next: { year?: number; month?: number; day?: number }) {
    const year = next.year ?? fallbackEth.year;
    const month = next.month ?? fallbackEth.month;
    const limit = month === 13 ? (isEthLeapYear(year) ? 6 : 5) : 30;
    const day = Math.min(Math.max(1, next.day ?? fallbackEth.day), limit);
    try {
      const iso = toGregorian({ year, month, day });
      onChange?.(iso);
    } catch {
      // Ignore out-of-range intermediate numeric input
    }
  }

  return (
    <div className="dual-date-picker">
      <Input
        id={id}
        data-testid={testId}
        type="date"
        size="large"
        value={value ?? ''}
        onChange={(event) => onChange?.(event.target.value)}
      />
      <div className="dual-date-picker-eth">
        <Select<number>
          size="large"
          virtual={false}
          aria-label={t('orders.datePicker.month')}
          value={ethDate?.month}
          placeholder={t('orders.datePicker.month')}
          options={monthOptions}
          onChange={(month) => updateEth({ month })}
        />
        <InputNumber
          size="large"
          min={1}
          max={maxDay}
          aria-label={t('orders.datePicker.day')}
          placeholder={t('orders.datePicker.day')}
          value={ethDate?.day ?? null}
          onChange={(day) => {
            if (typeof day === 'number' && Number.isInteger(day)) {
              updateEth({ day });
            }
          }}
          style={{ width: '100%' }}
        />
        <InputNumber
          size="large"
          min={1900}
          max={2200}
          aria-label={t('orders.datePicker.year')}
          placeholder={t('orders.datePicker.year')}
          value={ethDate?.year ?? null}
          onChange={(year) => {
            if (typeof year === 'number' && Number.isInteger(year)) {
              updateEth({ year });
            }
          }}
          style={{ width: '100%' }}
        />
      </div>
      {ethDate && value ? (
        <div className="dual-date-picker-preview">
          <DualDate value={value} />
        </div>
      ) : (
        <Typography.Text type="secondary">{t('orders.datePicker.ethiopian')}</Typography.Text>
      )}
    </div>
  );
}
