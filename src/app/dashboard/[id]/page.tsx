// src/app/dashboard/[id]/page.tsx
import React from 'react';
import { notFound } from 'next/navigation';
import { getDashboard } from '../../../lib/storage';
import DashboardWorkspace from '../../../components/DashboardWorkspace';

export const dynamic = 'force-dynamic';

interface PageProps {
  params: { id: string } | Promise<{ id: string }>;
}

export default async function DashboardPage({ params }: PageProps) {
  const resolvedParams = params ? await params : null;
  const id = resolvedParams?.id;

  if (!id) {
    notFound();
  }

  // Načtení dat z JSONu na disku
  const dashboard = await getDashboard(id);

  if (!dashboard) {
    notFound();
  }

  // 🚀 OPRAVA: Název prop musí být přesně initialData
  return <DashboardWorkspace initialData={dashboard} />;
}