"use client";

import React, { useEffect } from 'react';
import './Modal.css';

interface ModalProps {
  isOpen: boolean;
  onClose: () => void;
  title?: string;
  children: React.ReactNode;
  maxWidth?: string;
}

export default function Modal({
  isOpen,
  onClose,
  title,
  children,
  maxWidth = '460px'
}: ModalProps) {
  // Ovládání klávesnice (ESC) a zablokování scrollování na pozadí
  useEffect(() => {
    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.key === 'Escape') {
        onClose();
      }
    };

    if (isOpen) {
      window.addEventListener('keydown', handleKeyDown);
      document.body.style.overflow = 'hidden';
    }

    return () => {
      window.removeEventListener('keydown', handleKeyDown);
      document.body.style.overflow = '';
    };
  }, [isOpen, onClose]);

  if (!isOpen) return null;

  return (
    <div className="modal-backdrop" onClick={onClose}>
      <div 
        className="modal-container" 
        style={{ maxWidth }}
        onClick={(e) => e.stopPropagation()} // Zabránění zavření při kliknutí uvnitř okna
      >
        <header className="modal-header">
          {title && <h2 className="modal-title">{title}</h2>}
          <button 
            type="button" 
            onClick={onClose} 
            className="btn-modal-close" 
            title="Zavřít"
          >
            ✕
          </button>
        </header>

        <div className="modal-body">
          {children}
        </div>
      </div>
    </div>
  );
}