import { Tag } from 'antd';
import { useTranslation } from 'react-i18next';
import type { OrderStatus } from '../api/contracts';
import { palette } from '../theme';

type StatusColors = {
  backgroundColor: string;
  color: string;
};

const statusColorMap: Record<OrderStatus, StatusColors> = {
  pendingReview: { backgroundColor: palette.surface, color: palette.primary },
  designInProgress: { backgroundColor: palette.accent, color: palette.card },
  proofUploaded: { backgroundColor: palette.accent, color: palette.card },
  awaitingDesignApproval: { backgroundColor: palette.warning, color: palette.card },
  designApproved: { backgroundColor: palette.success, color: palette.card },
  sampleInProduction: { backgroundColor: palette.accent, color: palette.card },
  sampleReady: { backgroundColor: palette.success, color: palette.card },
  awaitingSampleApproval: { backgroundColor: palette.warning, color: palette.card },
  sampleApproved: { backgroundColor: palette.success, color: palette.card },
  massProductionActive: { backgroundColor: palette.accent, color: palette.card },
  productionCompleted: { backgroundColor: palette.success, color: palette.card },
  readyForDelivery: { backgroundColor: palette.success, color: palette.card },
  deliveredAndClosed: { backgroundColor: palette.primary, color: palette.card },
  onHold: { backgroundColor: palette.muted, color: palette.primary },
  cancelled: { backgroundColor: palette.danger, color: palette.card },
};

export function StatusBadge({
  status,
  testId,
}: {
  status: OrderStatus;
  testId?: string;
}) {
  const { t } = useTranslation();
  const colors = statusColorMap[status];

  return (
    <Tag
      data-testid={testId}
      style={{
        borderRadius: 999,
        border: 'none',
        marginInlineEnd: 0,
        backgroundColor: colors.backgroundColor,
        color: colors.color,
        fontWeight: 500,
      }}
    >
      {t('orders.statuses.' + status)}
    </Tag>
  );
}
