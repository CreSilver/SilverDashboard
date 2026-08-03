// src/components/modals/AddWidgetModal.tsx
'use client';

import React, { useState, useEffect } from 'react';
import Modal from '../others/Modal';
import { WidgetType } from '../../types/dashboard';

interface AddWidgetModalProps {
  isOpen: boolean;
  widgetType: WidgetType | null;
  onClose: () => void;
  onConfirm: (title: string) => void;
}

// Přehledný mapovací slovník ikon a názvů pro nadpis modálního okna
const WIDGET_LABELS: Record<WidgetType, string> = {
  stat: '📊 Graf',
  progress: '🎯 Progress bar',
  table: '📅 Tabulka',
  image: '🖼️ Obrázek',
  text: '📝 Textový box',
  timer: '⏳ Odpočet času',
  links: '🔗 Odkazy',
  counter: '🔢 Počítadlo',
  countup: '⏱️ Čas od milníku',
  embed: '🌐 Webový Embed',
  list: '📋 Seznam / ToDo',
  banner: '📣 Banner',
};

export default function AddWidgetModal({
  isOpen,
  widgetType,
  onClose,
  onConfirm,
}: AddWidgetModalProps) {
  const [title, setTitle] = useState('');

  // Při otevření okna vyčistíme textové pole
  useEffect(() => {
    if (isOpen) {
      setTitle('');
    }
  }, [isOpen]);

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    const trimmed = title.trim();
    if (!trimmed) return;

    onConfirm(trimmed);
    setTitle('');
    onClose();
  };

  const handleClose = () => {
    setTitle('');
    onClose();
  };

  const currentLabel = widgetType ? WIDGET_LABELS[widgetType] : 'prvek';

  return (
    <Modal
      isOpen={isOpen}
      onClose={handleClose}
      title={`✨ Přidat ${currentLabel}`}
    >
      <form
        onSubmit={handleSubmit}
        style={{ display: 'flex', flexDirection: 'column', gap: '1.2rem' }}
      >
        <div style={{ display: 'flex', flexDirection: 'column', gap: '0.4rem' }}>
          <label
            htmlFor="modal-widget-title"
            style={{ fontSize: '0.85rem', color: '#94a3b8', fontWeight: 600 }}
          >
            Název prvku:
          </label>
          <input
            id="modal-widget-title"
            type="text"
            placeholder="např. Měsíční cíl, Moje úkoly..."
            value={title}
            onChange={(e) => setTitle(e.target.value)}
            autoFocus
            className="input-stat"
            style={{ width: '100%', boxSizing: 'border-box' }}
          />
        </div>

        <div
          style={{
            display: 'flex',
            gap: '0.6rem',
            justifyContent: 'flex-end',
            marginTop: '0.5rem',
          }}
        >
          <button
            type="button"
            onClick={handleClose}
            className="btn-secondary"
          >
            Zrušit
          </button>
          <button
            type="submit"
            disabled={!title.trim()}
            className="btn-secondary"
            style={{
              backgroundColor: '#34d399',
              color: '#161a22',
              borderColor: '#34d399',
              fontWeight: 'bold',
              opacity: title.trim() ? 1 : 0.5,
              cursor: title.trim() ? 'pointer' : 'not-allowed',
            }}
          >
            ➕ Přidat prvek
          </button>
        </div>
      </form>
    </Modal>
  );
}