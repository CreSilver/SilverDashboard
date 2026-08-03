// electron/main.js
const { app, BrowserWindow, dialog, Menu, ipcMain, screen, shell } = require('electron');
const path = require('path');
const net = require('net');
const http = require('http');
const { fork } = require('child_process');
const fs = require('fs');

let mainWindow = null;
let serverProcess = null;

// -----------------------------------------------------------------------------
// 🍎 1. OŠETŘENÍ MENU PRO MACOS VS. WINDOWS / LINUX
// -----------------------------------------------------------------------------
// Na macOS vyžaduje operační systém existenci 'Edit' menu pro funkčnost Cmd+C / Cmd+V.
if (process.platform === 'darwin') {
  const template = [
    {
      label: app.name,
      submenu: [{ role: 'about' }, { type: 'separator' }, { role: 'quit' }]
    },
    {
      label: 'Úpravy',
      submenu: [
        { role: 'undo', label: 'Zpět' },
        { role: 'redo', label: 'Znovu' },
        { type: 'separator' },
        { role: 'cut', label: 'Vyjmout' },
        { role: 'copy', label: 'Kopírovat' },
        { role: 'paste', label: 'Vložit' },
        { role: 'selectAll', label: 'Vybrat vše' }
      ]
    }
  ];
  Menu.setApplicationMenu(Menu.buildFromTemplate(template));
} else {
  // Na Windows a Linuxu menu aplikace zcela skryjeme
  Menu.setApplicationMenu(null);
}

// -----------------------------------------------------------------------------
// 🌐 2. DYNAMICKÉ ZJIŠTĚNÍ VOLNÉHO PORTU
// -----------------------------------------------------------------------------
function getFreePort() {
  return new Promise((resolve, reject) => {
    const server = net.createServer();
    server.listen(0, '127.0.0.1', () => {
      const port = server.address().port;
      server.close(() => resolve(port));
    });
    server.on('error', reject);
  });
}

// -----------------------------------------------------------------------------
// ⏱️ 3. UNIVERZÁLNÍ ČEKÁNÍ NA START SERVERU
// -----------------------------------------------------------------------------
function waitForServer(port, timeoutMs = 20000) {
  const startTime = Date.now();
  return new Promise((resolve, reject) => {
    const check = () => {
      const req = http.get(`http://127.0.0.1:${port}`, (res) => {
        res.resume();
        resolve();
      });

      req.on('error', () => {
        if (Date.now() - startTime > timeoutMs) {
          reject(new Error(`Next.js server nenastartoval včas (Timeout ${timeoutMs / 1000}s).`));
        } else {
          setTimeout(check, 200);
        }
      });

      req.end();
    };
    check();
  });
}

// -----------------------------------------------------------------------------
// 🔍 4. OVLÁDÁNÍ MĚŘÍTKA (ZOOM)
// -----------------------------------------------------------------------------
function changeZoom(delta) {
  if (!mainWindow) return;
  const currentZoom = mainWindow.webContents.getZoomLevel();
  const newZoom = Math.min(Math.max(currentZoom + delta, -2.0), 3.0);
  mainWindow.webContents.setZoomLevel(newZoom);
}

function resetZoom() {
  if (!mainWindow) return;
  mainWindow.webContents.setZoomLevel(0);
}

ipcMain.on('zoom:in', () => changeZoom(0.5));
ipcMain.on('zoom:out', () => changeZoom(-0.5));
ipcMain.on('zoom:reset', () => resetZoom());

// -----------------------------------------------------------------------------
// 🖼️ 5. VYTVOŘENÍ A NAKONFIGUROVÁNÍ HLAVNÍHO OKNA
// -----------------------------------------------------------------------------
function createWindow(port) {
  mainWindow = new BrowserWindow({
    width: 1360,
    height: 720,
    minWidth: 900,
    minHeight: 550,
    title: 'Dashboard App',
    show: false,
    autoHideMenuBar: true,
    webPreferences: {
      nodeIntegration: false,
      contextIsolation: true,
      preload: path.join(__dirname, 'preload.js'),
    },
  });

  // 🚀 SMĚROVÁNÍ VYSKAKOVACÍCH OKEN A SSO DO SYSTÉMOVÉHO PROHLÍŽEČE
  mainWindow.webContents.setWindowOpenHandler(({ url }) => {
    if (url.startsWith('http://') || url.startsWith('https://')) {
      shell.openExternal(url);
    }
    return { action: 'deny' };
  });

  // ⌨️ Klávesové zkratky pro Zoom (Ctrl/Cmd +, Ctrl/Cmd -, Ctrl/Cmd 0)
  mainWindow.webContents.on('before-input-event', (event, input) => {
    if (input.type !== 'keyDown') return;
    // 'input.meta' odpovídá klávese Command na macOS, 'input.control' klávese Ctrl na Win/Linux
    const isControl = input.control || input.meta;

    if (isControl) {
      if (input.key === '+' || input.key === '=') {
        changeZoom(0.5);
        event.preventDefault();
      } else if (input.key === '-') {
        changeZoom(-0.5);
        event.preventDefault();
      } else if (input.key === '0') {
        resetZoom();
        event.preventDefault();
      }
    }
  });

  // Kolečko myši pro zoom
  mainWindow.webContents.on('zoom-changed', (event, zoomDirection) => {
    if (zoomDirection === 'in') {
      changeZoom(0.2);
    } else if (zoomDirection === 'out') {
      changeZoom(-0.2);
    }
  });

  mainWindow.loadURL(`http://127.0.0.1:${port}`);

  // Dynamická úprava rozměrů těsně před zobrazením
  mainWindow.once('ready-to-show', () => {
    try {
      const primaryDisplay = screen.getPrimaryDisplay();
      if (primaryDisplay && primaryDisplay.workAreaSize) {
        const { width: screenWidth, height: screenHeight } = primaryDisplay.workAreaSize;
        const targetWidth = Math.min(Math.max(Math.round(screenWidth * 0.85), 900), screenWidth);
        const targetHeight = Math.min(Math.max(Math.round(screenHeight * 0.70), 550), screenHeight);
        mainWindow.setSize(targetWidth, targetHeight);
        mainWindow.center();
      }
    } catch (e) {
      console.warn('[SCREEN BOUNDS WARNING] Použity výchozí rozměry.');
    }
    mainWindow.show();
  });

  mainWindow.on('closed', () => {
    mainWindow = null;
  });
}

// -----------------------------------------------------------------------------
// 🚀 6. HLAVNÍ INICIALIZAČNÍ BĚH APLIKACE
// -----------------------------------------------------------------------------
app.whenReady().then(async () => {
  try {
    if (app.isPackaged) {
      // 📂 Přenosná cesta k datům (automaticky řeší Windows, macOS i Linux)
      const isolatedDataDir = app.getPath('userData');
      const dashboardsPath = path.join(isolatedDataDir, 'data', 'dashboards');

      if (!fs.existsSync(dashboardsPath)) {
        fs.mkdirSync(dashboardsPath, { recursive: true });
      }

      const DYNAMIC_PORT = await getFreePort();
      const standaloneDir = path.join(process.resourcesPath, 'app.asar.unpacked', '.next', 'standalone');
      const serverPath = path.join(standaloneDir, 'server.js');

      let serverErrorOutput = '';

      // Spuštění serveru s přenosným nastavením
      serverProcess = fork(serverPath, [], {
        cwd: standaloneDir,
        env: {
          ...process.env,
          PORT: DYNAMIC_PORT.toString(),
          HOSTNAME: '127.0.0.1', // 🔒 Vynucení přenosného IPv4 bindingu
          NODE_ENV: 'production',
          ELECTRON_EXEC_DIR: isolatedDataDir,
        },
        silent: true,
      });

      if (serverProcess.stderr) {
        serverProcess.stderr.on('data', (data) => {
          serverErrorOutput += data.toString();
        });
      }

      let isServerDead = false;
      serverProcess.on('exit', (code, signal) => {
        if (code !== 0 && code !== null) {
          isServerDead = true;
        }
      });

      try {
        await waitForServer(DYNAMIC_PORT, 20000);
      } catch (waitErr) {
        if (isServerDead || serverErrorOutput) {
          throw new Error(`Server havaroval při startu:\n${serverErrorOutput || 'Neznámá chyba podprocesu.'}`);
        }
        throw waitErr;
      }

      createWindow(DYNAMIC_PORT);
    } else {
      createWindow(5173);
    }
  } catch (err) {
    console.error('[ELECTRON CRITICAL ERROR]', err);
    dialog.showErrorBox('Chyba při spuštění aplikace', err.stack || err.message);
  }
});

// -----------------------------------------------------------------------------
// 🧹 7. ÚKLID PROCESŮ PŘI UKONČENÍ
// -----------------------------------------------------------------------------
app.on('will-quit', () => {
  if (serverProcess) {
    serverProcess.kill();
  }
});

// Standardní chování pro macOS (aplikace zůstává aktivní, dokud ji uživatel neukončí přes Cmd+Q)
app.on('window-all-closed', () => {
  if (process.platform !== 'darwin') {
    app.quit();
  }
});