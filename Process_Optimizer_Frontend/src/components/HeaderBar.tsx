import type { ReactNode } from 'react';

export function HeaderBar({ children }: { children: ReactNode }) {
  return <header className="toolbar"><strong>Process Optimizer</strong>{children}</header>;
}
