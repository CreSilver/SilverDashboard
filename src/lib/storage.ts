// src/lib/storage.ts
import fs from 'fs/promises';
import existsSync from 'fs';
import path from 'path';
import { Dashboard } from '../types/dashboard';

/**
 * Zjišťuje kořenový adresář pro data (Localhost vs. zkompilovaný Electron).
 */
const getBaseDirectory = (): string => {
  if (process.env.ELECTRON_EXEC_DIR) {
    return process.env.ELECTRON_EXEC_DIR;
  }

  let cwd = process.cwd();
  if (cwd.endsWith(path.join('.next', 'standalone')) || cwd.endsWith('.next/standalone')) {
    return path.resolve(cwd, '..', '..');
  }

  return cwd;
};

const getDashboardsDir = (): string => {
  return path.join(getBaseDirectory(), 'data', 'dashboards');
};

/**
 * Bezpečně zajistí existenci datových adresářů na disku.
 */
const ensureDirectoriesExist = async () => {
  try {
    const dir = getDashboardsDir();
    if (!existsSync.existsSync(dir)) {
      await fs.mkdir(dir, { recursive: true });
    }
  } catch (err) {
    console.error('[STORAGE ERROR] Nelze vytvořit datové složky:', err);
  }
};

/**
 * Načte všechny dashboardy paralelně a asynchronně bez blokování serveru.
 */
export const getAllDashboards = async (): Promise<Dashboard[]> => {
  await ensureDirectoriesExist();
  const dir = getDashboardsDir();

  try {
    if (!existsSync.existsSync(dir)) return [];

    const files = await fs.readdir(dir);
    const jsonFiles = files.filter((file) => file.endsWith('.json'));

    const dashboards = await Promise.all(
      jsonFiles.map(async (file) => {
        try {
          const filePath = path.join(dir, file);
          const fileContent = await fs.readFile(filePath, 'utf-8');
          if (!fileContent.trim()) return null;

          const parsed = JSON.parse(fileContent) as Dashboard;
          if (parsed && typeof parsed === 'object' && parsed.id) {
            parsed.widgets = Array.isArray(parsed.widgets) ? parsed.widgets : [];
            return parsed;
          }
        } catch (err) {
          console.error(`[STORAGE ERROR] Chyba v JSON souboru "${file}":`, err);
        }
        return null;
      })
    );

    return (dashboards.filter(Boolean) as Dashboard[]).sort(
      (a, b) => (b.createdAt || 0) - (a.createdAt || 0)
    );
  } catch (error) {
    console.error('[STORAGE ERROR] Chyba při načítání dashboardů:', error);
    return [];
  }
};

/**
 * Načte konkrétní dashboard podle ID.
 */
export const getDashboard = async (id: string): Promise<Dashboard | null> => {
  if (!id || typeof id !== 'string') return null;

  await ensureDirectoriesExist();
  const dir = getDashboardsDir();
  const cleanId = decodeURIComponent(id);
  const filePath = path.join(dir, `${cleanId}.json`);

  try {
    if (!existsSync.existsSync(filePath)) return null;

    const fileContent = await fs.readFile(filePath, 'utf-8');
    if (!fileContent.trim()) return null;

    const parsed = JSON.parse(fileContent) as Dashboard;
    if (parsed && typeof parsed === 'object') {
      parsed.widgets = Array.isArray(parsed.widgets) ? parsed.widgets : [];
      return parsed;
    }
    return null;
  } catch (error) {
    console.error(`[STORAGE ERROR] Chyba při čtení dashboardu "${id}":`, error);
    return null;
  }
};

/**
 * Uloží kompletní data dashboardu na disk.
 */
export const saveDashboard = async (dashboard: Dashboard): Promise<void> => {
  if (!dashboard || !dashboard.id) return;

  await ensureDirectoriesExist();
  const dir = getDashboardsDir();
  const cleanId = decodeURIComponent(dashboard.id);
  const filePath = path.join(dir, `${cleanId}.json`);

  try {
    await fs.writeFile(filePath, JSON.stringify(dashboard, null, 2), 'utf-8');
  } catch (err) {
    console.error(`[STORAGE ERROR] Chyba při zápisu do "${filePath}":`, err);
    throw err;
  }
};

/**
 * Smaže dashboard z disku.
 */
export const deleteDashboard = async (id: string): Promise<boolean> => {
  if (!id || typeof id !== 'string') return false;

  await ensureDirectoriesExist();
  const dir = getDashboardsDir();
  const cleanId = decodeURIComponent(id);
  const filePath = path.join(dir, `${cleanId}.json`);

  try {
    if (existsSync.existsSync(filePath)) {
      await fs.unlink(filePath);
      return true;
    }
  } catch (err) {
    console.error(`[STORAGE ERROR] Chyba při mazání "${filePath}":`, err);
  }
  return false;
};