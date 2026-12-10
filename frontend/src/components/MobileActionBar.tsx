import type { ReactNode } from 'react';
import { useMediaQuery } from './useMediaQuery';

export function MobileActionBar({ children }: { children: ReactNode }) {
  const isNarrow = useMediaQuery('(max-width: 767px)');
  return isNarrow ? <div className="mobile-action-bar">{children}</div> : null;
}
