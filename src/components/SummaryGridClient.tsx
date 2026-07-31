"use client";

import React, { useState, useEffect } from 'react';
import Link from 'next/link';
import { DashboardWidget, WidgetGridSize } from '../types/dashboard';

// Import CSS mřížky z DashboardWorkspace
import './DashboardWorkspace.css';

// Import klientských widgetů
import StatWidget from './widgets/StatWidget';
import TableWidget from './widgets/TableWidget';
import ImageWidget from './widgets/ImageWidget';
import TextWidget from './widgets/TextWidget';
import TimerWidget from './widgets/TimerWidget';
import ProgressWidget from './widgets/ProgressWidget';
import BannerWidget from './widgets/BannerWidget';
import LinksWidget from './widgets/LinkWidget';
import CounterWidget from './widgets/CounterWidget';
import CountUpWidget from './widgets/CountUpWidget';
import EmbedWidget from './widgets/EmbedWidget';
import ListWidget from './widgets/ListWidget';

export type PinnedWidget = DashboardWidget & {
  dashboardId: string;
  dashboardTitle: string;
};

const WIDGET_COMPONENTS: Record<string, React.ComponentType<any>> = {
  stat: StatWidget,
  table: TableWidget,
  image: ImageWidget,
  text: TextWidget,
  timer: TimerWidget,
  progress: ProgressWidget,
  banner: BannerWidget,
  links: LinksWidget,
  counter: CounterWidget,
  countup: CountUpWidget,
  embed: EmbedWidget,
  list: ListWidget,
};

function getWidgetGridClass(widget: DashboardWidget): string {
  const defaultSize: WidgetGridSize = 
    (widget.type === 'text' || widget.type === 'banner' || widget.type === 'countup') 
      ? '2x1' 
      : (widget.type === 'counter' ? '1x1' : '2x2');
    
  const size: WidgetGridSize = widget.gridSize || defaultSize;
  const [w, h] = size.split('x');
  return `w-span-${w} h-span-${h}`;
}

interface SummaryCardProps {
  widget: PinnedWidget;
  index: number;
  totalWidgets: number;
  isEditMode: boolean;
  onMove: (index: number, direction: 'left' | 'right') => void;
  onUpdateWidget: (
    dashboardId: string, 
    widgetId: string, 
    nextTitle: string, 
    nextData: any, 
    nextGridSize?: WidgetGridSize, 
    nextIsPinned?: boolean
  ) => void;
}

function SummaryCard({ widget, index, totalWidgets, isEditMode, onMove, onUpdateWidget }: SummaryCardProps) {
  const WidgetComponent = WIDGET_COMPONENTS[widget.type];
  const gridClass = getWidgetGridClass(widget);

  return (
    <article className={`widget-card ${gridClass}`}>
      <header className="widget-card-header">
        <div style={{ display: 'flex', alignItems: 'center', gap: '0.5rem', width: '100%' }}>
          
          {/* Tlačítka pro posun zobrazená pouze v režimu úprav */}
          {isEditMode && (
            <nav className="widget-order-controls" style={{ flexShrink: 0 }}>
              <button 
                type="button" 
                onClick={() => onMove(index, 'left')} 
                disabled={index === 0} 
                className="btn-order"
                title="Posunout vlevo"
              >
                ⬅️
              </button>
              <button 
                type="button" 
                onClick={() => onMove(index, 'right')} 
                disabled={index === totalWidgets - 1} 
                className="btn-order"
                title="Posunout vpravo"
              >
                ➡️
              </button>
            </nav>
          )}

          <div style={{ display: 'flex', flexDirection: 'column', gap: '0.15rem', flex: 1, minWidth: 0 }}>
            <Link 
              href={`/dashboard/${widget.dashboardId}`} 
              style={{ 
                fontSize: '0.75rem', 
                color: '#34d399', 
                fontWeight: 600, 
                textDecoration: 'none',
                display: 'inline-flex',
                alignItems: 'center',
                gap: '0.25rem'
              }}
            >
              📍 {widget.dashboardTitle}
            </Link>
            <h3 className="widget-card-title">{widget.title}</h3>
          </div>
        </div>
      </header>
      
      <div style={{ flex: 1, width: '100%', minWidth: 0 }}>
        {WidgetComponent ? (
          <WidgetComponent 
            widget={widget} 
            isEditing={false} 
            onCloseEdit={() => {}} 
            onUpdate={(
              nextTitle: string, 
              nextData: any, 
              nextGridSize?: WidgetGridSize, 
              nextIsPinned?: boolean
            ) =>
              onUpdateWidget(widget.dashboardId, widget.id, nextTitle, nextData, nextGridSize, nextIsPinned)
            }
          />
        ) : (
          <p style={{ color: '#64748b' }}>Neznámý prvek</p>
        )}
      </div>
    </article>
  );
}

export default function SummaryGridClient({ pinnedWidgets: initialPinnedWidgets }: { pinnedWidgets: PinnedWidget[] }) {
  const [pinnedWidgets, setPinnedWidgets] = useState<PinnedWidget[]>(initialPinnedWidgets);
  const [isEditMode, setIsEditMode] = useState(false);

  // 🚀 OCHRANA PROTI ZACYKLENÍ: Vytvoříme stabilní textový řetězec z ID
  const widgetIdsKey = initialPinnedWidgets.map(w => w.id).join(',');

  useEffect(() => {
    if (!widgetIdsKey) {
      setPinnedWidgets([]);
      return;
    }

    const savedOrderJson = localStorage.getItem('summary-widgets-order');
    if (savedOrderJson) {
      try {
        const savedIds: string[] = JSON.parse(savedOrderJson);
        const sorted = [...initialPinnedWidgets].sort((a, b) => {
          const indexA = savedIds.indexOf(a.id);
          const indexB = savedIds.indexOf(b.id);
          if (indexA === -1 && indexB === -1) return 0;
          if (indexA === -1) return 1;
          if (indexB === -1) return -1;
          return indexA - indexB;
        });
        setPinnedWidgets(sorted);
      } catch (e) {
        setPinnedWidgets(initialPinnedWidgets);
      }
    } else {
      setPinnedWidgets(initialPinnedWidgets);
    }
  // 🚀 ZÁVISLOST JE POUZE TEXTOVÝ ŘETĚZEC (string) - zabrání zacyklení re-renderů!
  }, [widgetIdsKey]);

  const handleMoveWidget = (index: number, direction: 'left' | 'right') => {
    const targetIndex = direction === 'left' ? index - 1 : index + 1;
    if (targetIndex < 0 || targetIndex >= pinnedWidgets.length) return;

    const updated = [...pinnedWidgets];
    const temp = updated[index];
    updated[index] = updated[targetIndex];
    updated[targetIndex] = temp;

    setPinnedWidgets(updated);

    const orderIds = updated.map(w => w.id);
    localStorage.setItem('summary-widgets-order', JSON.stringify(orderIds));
  };

  const handleUpdateWidget = async (
    dashboardId: string,
    widgetId: string,
    nextTitle: string,
    nextData: any,
    nextGridSize?: WidgetGridSize,
    nextIsPinned?: boolean
  ) => {
    setPinnedWidgets((prev) =>
      prev.map((w) => {
        if (w.id === widgetId) {
          return {
            ...w,
            title: nextTitle,
            data: nextData,
            gridSize: nextGridSize || w.gridSize,
            isPinnedToSummary: nextIsPinned !== undefined ? nextIsPinned : w.isPinnedToSummary,
          };
        }
        return w;
      })
    );

    try {
      const res = await fetch(`/api/dashboards/${dashboardId}`);
      if (!res.ok) return;
      const dashboardData = await res.json();

      const updatedWidgets = (dashboardData.widgets || []).map((w: DashboardWidget) => {
        if (w.id === widgetId) {
          return {
            ...w,
            title: nextTitle,
            data: nextData,
            gridSize: nextGridSize || w.gridSize,
            isPinnedToSummary: nextIsPinned !== undefined ? nextIsPinned : w.isPinnedToSummary,
          };
        }
        return w;
      });

      await fetch(`/api/dashboards/${dashboardId}`, {
        method: 'PUT',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ widgets: updatedWidgets }),
      });
    } catch (error) {
      console.error('Chyba při uložení widgetu z Hlavního přehledu:', error);
    }
  };

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: '1rem', width: '100%' }}>
      
      <header className="dashboard-header" style={{ marginBottom: 0 }}>
        <section className="title-container">
          <h1 className="dashboard-title">Hlavní přehled</h1>
        </section>

        <section className="controls-section">
          <button 
            type="button"
            onClick={() => setIsEditMode(!isEditMode)} 
            className="btn-add"
            style={{
              borderColor: isEditMode ? '#34d399' : undefined,
              color: isEditMode ? '#34d399' : undefined,
              background: isEditMode ? 'rgba(52, 211, 153, 0.12)' : undefined
            }}
          >
            {isEditMode ? '✅ Dokončit úpravy' : '✏️ Upravit pořadí'}
          </button>
        </section>
      </header>

      {pinnedWidgets.length === 0 ? (
        <div className="empty-state">
          <p>Žádné metriky zatím nebyly připnuty. Přejdi do libovolného místa, klikni na ozubené kolečko `⚙️` a zvol "Připnout".</p>
        </div>
      ) : (
        <section className="widgets-grid">
          {pinnedWidgets.map((widget, idx) => (
            <SummaryCard 
              key={widget.id} 
              widget={widget} 
              index={idx}
              totalWidgets={pinnedWidgets.length}
              isEditMode={isEditMode}
              onMove={handleMoveWidget}
              onUpdateWidget={handleUpdateWidget}
            />
          ))}
        </section>
      )}
    </div>
  );
}