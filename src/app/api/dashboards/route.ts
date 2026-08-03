// src/app/api/dashboards/route.ts
import { NextResponse } from 'next/server';
import { getAllDashboards, saveDashboard } from '../../../lib/storage';
import { Dashboard } from '../../../types/dashboard';

export const dynamic = 'force-dynamic';

export async function GET() {
  try {
    const dashboards = await getAllDashboards();
    return NextResponse.json(dashboards, { status: 200 });
  } catch (error) {
    console.error('API Error GET /api/dashboards:', error);
    return NextResponse.json({ error: 'Nepodařilo se načíst seznam dashboardů.' }, { status: 500 });
  }
}

export async function POST(request: Request) {
  try {
    const body = await request.json();
    // 🚀 VYTAŽENÍ IKONY A BARVY Z REQ BODY
    const { title, themeIcon, themeColor } = body;

    if (!title || typeof title !== 'string') {
      return NextResponse.json({ error: 'Název dashboardu je povinný.' }, { status: 400 });
    }

    const slug = title
      .toLowerCase()
      .normalize('NFD')
      .replace(/[\u0300-\u036f]/g, '')
      .replace(/[^a-z0-9]+/g, '-')
      .replace(/(^-|-$)+/g, '');

    const uniqueId = `${slug}-${Date.now().toString().slice(-6)}`;

    // 🚀 ULOŽENÍ IKONY A BARVY PŘÍMO DO NOVÉHO JSON SOUBORU
    const newDashboard: Dashboard = {
      id: uniqueId,
      title: title,
      createdAt: Date.now(),
      widgets: [],
      themeIcon: themeIcon || '📊',
      themeColor: themeColor || '#34d399',
    };

    await saveDashboard(newDashboard);
    return NextResponse.json(newDashboard, { status: 201 });
  } catch (error) {
    console.error('API Error POST /api/dashboards:', error);
    return NextResponse.json({ error: 'Nepodařilo se vytvořit dashboard.' }, { status: 500 });
  }
}