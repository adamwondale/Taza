import { Typography } from 'antd';
import { useTranslation } from 'react-i18next';
import type { CalendarPreference } from '../api/contracts';
import { useSession } from '../api/session';
import { formatEthDate, formatGregorianDate, fromGregorian } from '../lib/ethiopianCalendar';
import { toLanguage } from '../providers/i18n';

type DualDateProps = {
  value: string;
  calendarPref?: CalendarPreference;
  showBoth?: boolean;
};

export function DualDate({ value, calendarPref, showBoth = true }: DualDateProps) {
  const { i18n } = useTranslation();
  const { user } = useSession();
  const language = toLanguage(i18n.resolvedLanguage);
  const gregorian = formatGregorianDate(value, language);
  const ethiopian = formatEthDate(fromGregorian(value), language);
  const gregorianFirst = (calendarPref ?? user?.calendarPref) === 'gregorian';

  return (
    <time dateTime={value} className="dual-date">
      <span>{gregorianFirst ? gregorian : ethiopian}</span>
      {showBoth && (
        <Typography.Text type="secondary" className="dual-date-secondary">
          {gregorianFirst ? ethiopian : gregorian}
        </Typography.Text>
      )}
    </time>
  );
}
