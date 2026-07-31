import React from 'react';
import { getAllDashboards } from '../lib/storage';
import SummaryGridClient, { PinnedWidget } from '../components/SummaryGridClient';
import '../components/DashboardWorkspace.css';

export const dynamic = 'force-dynamic';
export const revalidate = 0;

function getPinnedWidgets(dashboards: any[]): PinnedWidget[] {
  return dashboards.flatMap((d) =>
    (d.widgets || [])
      .filter((w: any) => w.isPinnedToSummary === true || w.data?.isPinnedToSummary === true)
      .map((w: any) => ({ ...w, dashboardTitle: d.title, dashboardId: d.id }))
  );
}

export default async function HomePage() {
  const dashboards = await getAllDashboards() || [];
  const pinnedWidgets = getPinnedWidgets(dashboards);

  return (
    <div className="workspace-page-container">
      <header className="dashboard-header">
        <section className="title-container">
          <h1 className="dashboard-title">Hlavní přehled</h1>
        </section>
      </header>

      <main style={{ width: '100%' }}>
        <SummaryGridClient pinnedWidgets={pinnedWidgets} />
      </main>
    </div>
  );
}