// src/components/ZoomControls.tsx
'use client';

import React from 'react';

declare global {
  interface Window {
    electronAPI?: {
      zoomIn: () => void;
      zoomOut: () => void;
      zoomReset: () => void;
    };
  }
}

export default function ZoomControls() {
  const handleZoomIn = () => {
    if (typeof window !== 'undefined' && window.electronAPI) {
      window.electronAPI.zoomIn();
    }
  };

  const handleZoomOut = () => {
    if (typeof window !== 'undefined' && window.electronAPI) {
      window.electronAPI.zoomOut();
    }
  };

  return (
    <div
      style={{
        display: 'flex',
        width: '100%',
        background: 'rgba(255, 255, 255, 0.05)',
        border: '1px solid rgba(255, 255, 255, 0.1)',
        borderRadius: '8px',
        overflow: 'hidden',
      }}
    >
      {/* Levá polovina: Zmenšit */}
      <button
        onClick={handleZoomOut}
        title="Zmenšit (Ctrl -)"
        style={{
          flex: 1,
          background: 'transparent',
          border: 'none',
          borderRight: '1px solid rgba(255, 255, 255, 0.1)',
          color: '#94a3b8',
          fontSize: '1.2rem',
          fontWeight: 'bold',
          cursor: 'pointer',
          padding: '6px 0',
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'center',
        }}
      >
        −
      </button>

      {/* Pravá polovina: Zvětšit */}
      <button
        onClick={handleZoomIn}
        title="Zvětšit (Ctrl +)"
        style={{
          flex: 1,
          background: 'transparent',
          border: 'none',
          color: '#94a3b8',
          fontSize: '1.2rem',
          fontWeight: 'bold',
          cursor: 'pointer',
          padding: '6px 0',
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'center',
        }}
      >
        +
      </button>
    </div>
  );
}