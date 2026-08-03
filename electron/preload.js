// electron/preload.js
const { contextBridge, ipcRenderer } = require('electron');

// 🚀 Bezpečné propojení mezi Reactem a Electronem
contextBridge.exposeInMainWorld('electronAPI', {
  zoomIn: () => ipcRenderer.send('zoom:in'),
  zoomOut: () => ipcRenderer.send('zoom:out'),
  zoomReset: () => ipcRenderer.send('zoom:reset'),
  // 🚀 NOVINKA: Bezpečné předání URL pro otevření v prohlížeči
  openExternal: (url) => ipcRenderer.send('open:external', url),
});