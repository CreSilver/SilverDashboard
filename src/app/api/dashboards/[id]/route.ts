// src/app/api/dashboards/[id]/route.ts
import { NextResponse } from 'next/server';
import { getDashboard, saveDashboard, deleteDashboard } from '../../../../lib/storage';

export const dynamic = 'force-dynamic';

interface RouteContext {
  params: { id: string } | Promise<{ id: string }>;
}

export async function GET(request: Request, context: RouteContext) {
  try {
    const resolvedParams = context.params ? await context.params : null;
    const rawId = resolvedParams?.id;

    if (!rawId || typeof rawId !== 'string' || rawId === 'undefined') {
      return NextResponse.json({ error: 'Neplatné ID.' }, { status: 400 });
    }

    const id = decodeURIComponent(rawId);
    const dashboard = await getDashboard(id);

    if (!dashboard) {
      return NextResponse.json({ error: 'Dashboard nebyl nalezen.' }, { status: 404 });
    }

    return NextResponse.json(dashboard, { status: 200 });
  } catch (error: any) {
    console.error('[ROUTE ERROR GET /api/dashboards/[id]]:', error);
    return NextResponse.json({ error: 'Chyba serveru při načítání detailu.' }, { status: 500 });
  }
}

export async function PUT(request: Request, context: RouteContext) {
  try {
    const resolvedParams = context.params ? await context.params : null;
    const rawId = resolvedParams?.id;

    if (!rawId || typeof rawId !== 'string' || rawId === 'undefined') {
      return NextResponse.json({ error: 'Neplatné ID.' }, { status: 400 });
    }

    const id = decodeURIComponent(rawId);
    const body = await request.json();
    const existing = await getDashboard(id);

    if (!existing) {
      return NextResponse.json({ error: 'Dashboard neexistuje.' }, { status: 404 });
    }

    const updated = {
      ...existing,
      title: body.title ?? existing.title,
      widgets: body.widgets ?? existing.widgets,
      themeColor: body.themeColor ?? existing.themeColor,
      themeIcon: body.themeIcon ?? existing.themeIcon,
    };

    await saveDashboard(updated);
    return NextResponse.json(updated, { status: 200 });
  } catch (error: any) {
    console.error('[ROUTE ERROR PUT /api/dashboards/[id]]:', error);
    return NextResponse.json({ error: 'Chyba při aktualizaci na disk.' }, { status: 500 });
  }
}

export async function DELETE(request: Request, context: RouteContext) {
  try {
    const resolvedParams = context.params ? await context.params : null;
    const rawId = resolvedParams?.id;

    if (!rawId || typeof rawId !== 'string' || rawId === 'undefined') {
      return NextResponse.json({ error: 'Neplatné ID.' }, { status: 400 });
    }

    const id = decodeURIComponent(rawId);
    const deleted = await deleteDashboard(id);

    if (!deleted) {
      return NextResponse.json({ error: 'Dashboard se nepodařilo smazat.' }, { status: 404 });
    }

    return NextResponse.json({ message: 'Smazáno.' }, { status: 200 });
  } catch (error: any) {
    console.error('[ROUTE ERROR DELETE /api/dashboards/[id]]:', error);
    return NextResponse.json({ error: 'Chyba při mazání.' }, { status: 500 });
  }
}