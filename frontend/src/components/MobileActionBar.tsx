import type { ReactNode } from 'react';
import { useMediaQuery } from './useMediaQuery';

export function MobileActionBar({
  children,
  testId = 'mobile-action-bar',
}: {
  children: ReactNode;
  testId?: string;
}) {
  const isNarrow = useMediaQuery('(max-width: 767px)');
  return isNarrow ? (
    <div className="mobile-action-bar" data-testid={testId}>
      {children}
    </div>
  ) : null;
}
