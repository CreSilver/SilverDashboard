"use client";

import React, { useState, useEffect } from 'react';
import Modal from '../others/Modal';

interface RenamePlaceModalProps {
  isOpen: boolean;
  onClose: () => void;
  currentTitle: string;
  onConfirm: (newTitle: string) => void;
}

export default function RenamePlaceModal({
  isOpen,
  onClose,
  currentTitle,
  onConfirm
}: RenamePlaceModalProps) {
  const [title, setTitle] = useState(currentTitle);

  // Synchronizace stavu při otevření okna s aktuálním názvem
  useEffect(() => {
    setTitle(currentTitle);
  }, [currentTitle, isOpen]);

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    const trimmed = title.trim();
    if (!trimmed || trimmed === currentTitle) {
      onClose();
      return;
    }

    onConfirm(trimmed);
    onClose();
  };

  const isSaveDisabled = !title.trim() || title.trim() === currentTitle;

  return (
    <Modal isOpen={isOpen} onClose={onClose} title="✏️ Přejmenovat místo">
      <form onSubmit={handleSubmit} style={{ display: 'flex', flexDirection: 'column', gap: '1.2rem' }}>
        
        <div style={{ display: 'flex', flexDirection: 'column', gap: '0.4rem' }}>
          <label htmlFor="modal-rename-title" style={{ fontSize: '0.85rem', color: '#94a3b8', fontWeight: 600 }}>
            Nový název místa / dashboardu:
          </label>
          <input
            id="modal-rename-title"
            type="text"
            value={title}
            onChange={(e) => setTitle(e.target.value)}
            autoFocus
            className="input-stat"
            style={{ width: '100%', boxSizing: 'border-box' }}
          />
        </div>

        <div style={{ display: 'flex', gap: '0.6rem', justifyContent: 'flex-end', marginTop: '0.5rem' }}>
          <button
            type="button"
            onClick={onClose}
            className="btn-secondary"
          >
            Zrušit
          </button>
          <button
            type="submit"
            disabled={isSaveDisabled}
            className="btn-secondary"
            style={{
              backgroundColor: '#34d399',
              color: '#161a22',
              borderColor: '#34d399',
              fontWeight: 'bold',
              opacity: isSaveDisabled ? 0.5 : 1,
              cursor: isSaveDisabled ? 'not-allowed' : 'pointer'
            }}
          >
            💾 Uložit nový název
          </button>
        </div>

      </form>
    </Modal>
  );
}