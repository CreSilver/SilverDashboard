"use client";

import React from 'react';
import Modal from '../others/Modal';

interface DeletePlaceModalProps {
  isOpen: boolean;
  onClose: () => void;
  title: string;
  onConfirm: () => void;
}

export default function DeletePlaceModal({
  isOpen,
  onClose,
  title,
  onConfirm
}: DeletePlaceModalProps) {
  const handleDelete = () => {
    onConfirm();
    onClose();
  };

  return (
    <Modal isOpen={isOpen} onClose={onClose} title="🗑️ Odstranit místo">
      <div style={{ display: 'flex', flexDirection: 'column', gap: '1.2rem' }}>
        <p style={{ margin: 0, fontSize: '0.95rem', color: '#dbdee1', lineHeight: '1.5' }}>
          Opravdu chceš smazat místo <strong style={{ color: '#f8fafc' }}>"{title}"</strong>?
          <br />
          <span style={{ fontSize: '0.85rem', color: '#fca5a5', display: 'inline-block', marginTop: '0.4rem' }}>
            ⚠️ Tato akce je nevratná a smaže i všechny obsažené widgety!
          </span>
        </p>

        <div style={{ display: 'flex', gap: '0.6rem', justifyContent: 'flex-end', marginTop: '0.5rem' }}>
          <button
            type="button"
            onClick={onClose}
            className="btn-secondary"
          >
            Zrušit
          </button>
          <button
            type="button"
            onClick={handleDelete}
            className="btn-secondary"
            style={{
              backgroundColor: 'rgba(239, 68, 68, 0.2)',
              color: '#fca5a5',
              borderColor: '#ef4444',
              fontWeight: 'bold',
              cursor: 'pointer'
            }}
          >
            🗑️ Nenávratně smazat
          </button>
        </div>
      </div>
    </Modal>
  );
}