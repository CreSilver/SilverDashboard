// src/app/page.tsx
import React from 'react';
import { getAllDashboards } from '../lib/storage';
import SummaryGridClient, { PinnedWidget } from '../components/SummaryGridClient';
import '../components/DashboardWorkspace.css';

export const dynamic = 'force-dynamic';
export const revalidate = 0;

/**
 * Bezpečně vyextrahujeme připnuté widgety ze všech dashboardů.
 */
function getPinnedWidgets(dashboards: any[]): PinnedWidget[] {
  if (!Array.isArray(dashboards)) return [];

  return dashboards.flatMap((d) => {
    // BEZPEČNOSTNÍ POJISTKA: Ujistíme se, že d.widgets je platné pole
    if (!d || !Array.isArray(d.widgets)) return [];

    return d.widgets
      .filter((w: any) => w && (w.isPinnedToSummary === true || w.data?.isPinnedToSummary === true))
      .map((w: any) => ({
        ...w,
        dashboardTitle: d.title || 'Místo',
        dashboardId: d.id,
      }));
  });
}

export default async function HomePage() {
  const dashboards = (await getAllDashboards()) || [];
  const pinnedWidgets = getPinnedWidgets(dashboards);

  return (
    <div className="workspace-page-container">
      <main style={{ width: '100%' }}>
        <SummaryGridClient pinnedWidgets={pinnedWidgets} />
      </main>
    </div>
  );
}