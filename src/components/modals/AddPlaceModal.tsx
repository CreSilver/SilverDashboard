"use client";

import React, { useState } from 'react';
import Modal from '../others/Modal';

interface AddPlaceModalProps {
  isOpen: boolean;
  onClose: () => void;
  onConfirm: (title: string, icon: string, color: string) => void;
}

// Výchozí nabídka ikon a barevných témat pro nová místa
const AVAILABLE_ICONS = ['📊', '🏠', '🚀', '💻', '🔒', '⚙️', '📈', '🎯', '🛠️'];
const AVAILABLE_COLORS = [
  '#34d399', // Smaragdová (výchozí)
  '#60a5fa', // Modrá
  '#f472b6', // Růžová
  '#fbbf24', // Žlutá
  '#a78bfa', // Fialová
  '#f87171'  // Červená
];

export default function AddPlaceModal({ isOpen, onClose, onConfirm }: AddPlaceModalProps) {
  const [title, setTitle] = useState('');
  const [selectedIcon, setSelectedIcon] = useState('📊');
  const [selectedColor, setSelectedColor] = useState('#34d399');

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    if (!title.trim()) return;

    onConfirm(title.trim(), selectedIcon, selectedColor);
    
    // Reset formuláře po úspěšném odeslání
    setTitle('');
    setSelectedIcon('📊');
    setSelectedColor('#34d399');
    onClose();
  };

  const handleClose = () => {
    setTitle('');
    onClose();
  };

  return (
    <Modal isOpen={isOpen} onClose={handleClose} title="✨ Vytvořit nové místo">
      <form onSubmit={handleSubmit} style={{ display: 'flex', flexDirection: 'column', gap: '1.2rem' }}>
        
        {/* Vstup pro název místa */}
        <div style={{ display: 'flex', flexDirection: 'column', gap: '0.4rem' }}>
          <label htmlFor="modal-place-title" style={{ fontSize: '0.85rem', color: '#94a3b8', fontWeight: 600 }}>
            Název místa / dashboardu:
          </label>
          <input
            id="modal-place-title"
            type="text"
            placeholder="např. Osobní finance, Projekt Alpha..."
            value={title}
            onChange={(e) => setTitle(e.target.value)}
            autoFocus
            className="input-stat"
            style={{ width: '100%', boxSizing: 'border-box' }}
          />
        </div>

        {/* Výběr emotikon ikony */}
        <div style={{ display: 'flex', flexDirection: 'column', gap: '0.4rem' }}>
          <label style={{ fontSize: '0.85rem', color: '#94a3b8', fontWeight: 600 }}>
            Vyber ikonu:
          </label>
          <div style={{ display: 'flex', gap: '0.4rem', flexWrap: 'wrap' }}>
            {AVAILABLE_ICONS.map((icon) => (
              <button
                key={icon}
                type="button"
                onClick={() => setSelectedIcon(icon)}
                className={`icon-picker-btn ${selectedIcon === icon ? 'active' : ''}`}
                style={{
                  padding: '0.4rem 0.6rem',
                  fontSize: '1.2rem',
                  borderRadius: '6px',
                  border: selectedIcon === icon ? '1px solid #34d399' : '1px solid rgba(255,255,255,0.08)',
                  background: selectedIcon === icon ? 'rgba(52, 211, 153, 0.15)' : 'rgba(0,0,0,0.2)',
                  cursor: 'pointer'
                }}
              >
                {icon}
              </button>
            ))}
          </div>
        </div>

        {/* Výběr barevného podtónu */}
        <div style={{ display: 'flex', flexDirection: 'column', gap: '0.4rem' }}>
          <label style={{ fontSize: '0.85rem', color: '#94a3b8', fontWeight: 600 }}>
            Barevné téma:
          </label>
          <div style={{ display: 'flex', gap: '0.6rem' }}>
            {AVAILABLE_COLORS.map((color) => (
              <button
                key={color}
                type="button"
                onClick={() => setSelectedColor(color)}
                style={{
                  width: '24px',
                  height: '24px',
                  borderRadius: '50%',
                  backgroundColor: color,
                  border: selectedColor === color ? '2px solid #ffffff' : '2px solid transparent',
                  cursor: 'pointer',
                  boxShadow: selectedColor === color ? `0 0 10px ${color}` : 'none',
                  transition: 'transform 0.2s ease'
                }}
              />
            ))}
          </div>
        </div>

        {/* Tlačítka pro akce */}
        <div style={{ display: 'flex', gap: '0.6rem', justifyContent: 'flex-end', marginTop: '0.5rem' }}>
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
              cursor: title.trim() ? 'pointer' : 'not-allowed'
            }}
          >
            ➕ Vytvořit místo
          </button>
        </div>

      </form>
    </Modal>
  );
}